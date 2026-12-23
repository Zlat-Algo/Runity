using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Runity.GameData.Editor
{
    /// <summary>Работа с обычными ассетами Unity. Все изменения полей проходят через сериализацию Unity.</summary>
    public static class GameDataStore
    {
        static readonly string[] AssetsFolder = { "Assets" };
        static readonly Dictionary<(Type, string), FieldInfo> FieldCache = new();
        static readonly Dictionary<string, string> Versions = new(StringComparer.Ordinal);
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        public static List<Type> FindTypes()
        {
            return TypeCache.GetTypesDerivedFrom<ScriptableObject>().Where(IsDataType)
                .OrderBy(t => t == typeof(Вещь) ? 0 : t == typeof(Задание) ? 1 : t == typeof(Диалог) ? 2 : 3)
                .ThenBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(t => t.FullName).ToList();
        }

        public static bool IsDataType(Type type)
        {
            if (type == null || !typeof(ScriptableObject).IsAssignableFrom(type) || type == typeof(ScriptableObject) ||
                type.IsAbstract || type.IsGenericType || type.ContainsGenericParameters) return false;
            string assembly = type.Assembly.GetName().Name;
            return assembly != "UnityEngine" && assembly != "UnityEditor" &&
                !assembly.StartsWith("Unity.", StringComparison.Ordinal) &&
                !assembly.StartsWith("UnityEngine.", StringComparison.Ordinal) &&
                !assembly.StartsWith("UnityEditor.", StringComparison.Ordinal) &&
                !assembly.EndsWith(".Editor", StringComparison.Ordinal) && assembly != "Assembly-CSharp-Editor";
        }

        /// <summary>При type == null возвращает все игровые ScriptableObject, включая вложенные ассеты.</summary>
        public static List<ScriptableObject> FindAssets(Type type, string[] folders = null)
        {
            if (type != null && !IsDataType(type)) return new List<ScriptableObject>();
            string[] roots = (folders ?? AssetsFolder).Where(AssetDatabase.IsValidFolder).Distinct().ToArray();
            if (roots.Length == 0) return new List<ScriptableObject>();
            var result = new List<ScriptableObject>();
            var paths = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", roots))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!paths.Add(path)) continue;
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path).OfType<ScriptableObject>())
                    if (asset != null && IsDataType(asset.GetType()) && (type == null || asset.GetType() == type))
                        result.Add(asset);
            }
            return result.OrderBy(a => a.name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(a => AssetDatabase.GetAssetPath(a), StringComparer.Ordinal).ToList();
        }

        public static bool IsEditable(ScriptableObject asset)
        {
            if (asset == null || EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorUtility.IsPersistent(asset) || (asset.hideFlags & HideFlags.NotEditable) != 0) return false;
            string path = AssetDatabase.GetAssetPath(asset);
            Observe(path);
            return path.StartsWith("Assets/", StringComparison.Ordinal) &&
                path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) && AssetDatabase.IsOpenForEdit(path);
        }

        public static bool IsStandalone(ScriptableObject asset)
            => asset != null && AssetDatabase.IsMainAsset(asset) &&
                AssetDatabase.GetAssetPath(asset).EndsWith(".asset", StringComparison.OrdinalIgnoreCase);

        static string ProjectPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Укажите путь к ассету.");
            path = path.Replace('\\', '/');
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) ||
                !path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) ||
                path.Split('/').Any(s => s == "" || s == "." || s == ".."))
                throw new ArgumentException("Ассет должен находиться в папке Assets и иметь расширение .asset.");
            string folder = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder)) throw new ArgumentException("Папка не существует.");
            if (!AssetDatabase.IsOpenForEdit(folder)) throw new InvalidOperationException("Папка недоступна для записи.");
            return path;
        }

        static bool Occupied(string path)
            => !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path)) || File.Exists(Absolute(path)) ||
                File.Exists(Absolute(path) + ".meta") || Directory.Exists(Absolute(path));

        internal static string Absolute(string path)
            => Path.GetFullPath(Path.Combine(Application.dataPath, "..", path));

        // Запоминаем версию при первом показе или редактировании файла.
        internal static void Observe(string path)
        {
            if (!string.IsNullOrEmpty(path) && !Versions.ContainsKey(path))
                Versions[path] = RunityAssetVersion.FileVersion(path);
        }

        internal static void Imported(string path)
        {
            if (!Versions.ContainsKey(path)) return;
            // Сохраняем прежний отпечаток, если в памяти остались несохранённые данные.
            if (AssetDatabase.LoadAllAssetsAtPath(path).Any(a => a != null && EditorUtility.IsDirty(a))) return;
            Versions[path] = RunityAssetVersion.FileVersion(path);
        }

        internal static void RequireCurrent(string path)
        {
            Observe(path);
            string current = RunityAssetVersion.FileVersion(path);
            if (current == null || !Versions.TryGetValue(path, out var previous) || previous != current)
                throw new IOException("Файл игровых данных изменён вне Runity. Обновите ассет перед сохранением.");
        }

        internal static void Saved(string path) => Versions[path] = RunityAssetVersion.FileVersion(path);

        internal static void SaveFile(string path)
        {
            RequireCurrent(path);
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset != null && EditorUtility.IsDirty(asset))
                {
                    RequireCurrent(path);
                    AssetDatabase.SaveAssetIfDirty(asset);
                    Versions[path] = RunityAssetVersion.FileVersion(path);
                }
        }

        internal static string MoveAsset(string from, string to)
        {
            if (!string.Equals(from, to, StringComparison.OrdinalIgnoreCase) || from == to)
                return AssetDatabase.MoveAsset(from, to);
            // Windows может считать исходный и целевой путь одним файлом.
            string temporary = AssetDatabase.GenerateUniqueAssetPath(Path.GetDirectoryName(from).Replace('\\', '/') +
                "/RunityRename.asset");
            string error = AssetDatabase.MoveAsset(from, temporary);
            if (!string.IsNullOrEmpty(error)) return error;
            error = AssetDatabase.MoveAsset(temporary, to);
            if (string.IsNullOrEmpty(error)) return "";
            string rollback = AssetDatabase.MoveAsset(temporary, from);
            return string.IsNullOrEmpty(rollback) ? error : error + " Откат не удался: " + rollback + " Путь: " + temporary;
        }

        public static ScriptableObject Create(Type type, string path)
        {
            if (!IsDataType(type)) throw new ArgumentException("Выберите конкретный тип ScriptableObject.");
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Выйдите из режима игры.");
            path = ProjectPath(path);
            if (Occupied(path)) throw new InvalidOperationException("Файл с таким именем уже существует.");
            var asset = ScriptableObject.CreateInstance(type);
            if (asset == null) throw new InvalidOperationException("Unity не создала объект.");
            try
            {
                if (MonoScript.FromScriptableObject(asset) == null)
                    throw new InvalidOperationException("Для типа не найден файл скрипта Unity.");
                asset.name = Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(asset, path);
                if (AssetDatabase.GetAssetPath(asset) != path) throw new IOException("Unity не создала ассет.");
                AssetDatabase.SaveAssetIfDirty(asset);
                Observe(path);
                GameDataFileUndo.Created(path);
                return asset;
            }
            catch
            {
                if (asset != null && !EditorUtility.IsPersistent(asset)) Object.DestroyImmediate(asset);
                throw;
            }
        }

        static void RequireStandalone(ScriptableObject asset)
        {
            if (!IsEditable(asset) || !IsStandalone(asset))
                throw new InvalidOperationException("Операция доступна для отдельных редактируемых .asset файлов.");
        }

        public static ScriptableObject Duplicate(ScriptableObject asset)
        {
            RequireStandalone(asset);
            string source = AssetDatabase.GetAssetPath(asset);
            string target = AssetDatabase.GenerateUniqueAssetPath(source);
            if (Occupied(target)) throw new IOException("Путь копии уже занят.");
            SaveFile(source);
            if (!AssetDatabase.CopyAsset(source, target)) throw new IOException("Не удалось скопировать ассет.");
            GameDataFileUndo.SetName(target, Path.GetFileNameWithoutExtension(target));
            GameDataFileUndo.Created(target);
            return AssetDatabase.LoadAssetAtPath<ScriptableObject>(target);
        }

        public static void Rename(ScriptableObject asset, string name)
        {
            RequireStandalone(asset);
            if (string.IsNullOrWhiteSpace(name) || name != name.Trim() || name == "." || name == ".." ||
                name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Contains("/") || name.Contains("\\") ||
                name.EndsWith(".", StringComparison.Ordinal))
                throw new ArgumentException("Введите допустимое имя файла без расширения.");
            string oldPath = AssetDatabase.GetAssetPath(asset);
            string newPath = Path.GetDirectoryName(oldPath).Replace('\\', '/') + "/" + name + Path.GetExtension(oldPath);
            if (oldPath == newPath) return;
            string destinationGuid = AssetDatabase.AssetPathToGUID(newPath);
            string sourceGuid = AssetDatabase.AssetPathToGUID(oldPath);
            bool sameName = string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase);
            if (Occupied(newPath) && !(sameName && (destinationGuid == sourceGuid ||
                string.IsNullOrEmpty(destinationGuid) && Application.platform == RuntimePlatform.WindowsEditor)))
                throw new InvalidOperationException("Файл с таким именем уже существует.");
            string guid = AssetDatabase.AssetPathToGUID(oldPath);
            string oldName = asset.name;
            SaveFile(oldPath);
            string error = MoveAsset(oldPath, newPath);
            if (!string.IsNullOrEmpty(error)) throw new IOException(error);
            Versions.Remove(oldPath);
            Saved(newPath);
            GameDataFileUndo.Renamed(guid, oldPath, newPath, oldName);
        }

        public static FieldInfo Field(Type type, string name)
        {
            if (type == null) return null;
            var key = (type, name);
            if (FieldCache.TryGetValue(key, out var cached)) return cached;
            for (; type != null; type = type.BaseType)
            {
                var field = type.GetField(name, Fields);
                if (field != null) { FieldCache[key] = field; return field; }
            }
            FieldCache[key] = null;
            return null;
        }

        /// <summary>Только видимые поля верхнего уровня. Массивы и структуры редактируются штатным инспектором.</summary>
        public static bool IsCell(SerializedProperty p)
        {
            if (p == null || p.depth != 0 || p.propertyPath == "m_Script" || !p.editable || p.isArray && p.propertyType != SerializedPropertyType.String)
                return false;
            var field = Field(p.serializedObject.targetObject.GetType(), p.propertyPath);
            if (field == null || field.IsDefined(typeof(СкрытьAttribute), true) ||
                field.IsDefined(typeof(HideInInspector), true) || field.FieldType == typeof(ulong) ||
                field.FieldType.IsEnum && field.FieldType.IsDefined(typeof(FlagsAttribute), false)) return false;
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.Boolean:
                case SerializedPropertyType.Float:
                case SerializedPropertyType.String:
                case SerializedPropertyType.Enum:
                case SerializedPropertyType.ObjectReference: return true;
                default: return false;
            }
        }

        public static object ReadValue(SerializedProperty p)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer: return p.longValue;
                case SerializedPropertyType.Boolean: return p.boolValue;
                case SerializedPropertyType.Float: return p.doubleValue;
                case SerializedPropertyType.String: return p.stringValue;
                case SerializedPropertyType.Enum: return p.enumValueIndex;
                case SerializedPropertyType.ObjectReference: return p.objectReferenceValue;
                default: throw new ArgumentException("Поле нельзя редактировать в таблице.");
            }
        }

        static void WriteValue(SerializedProperty p, FieldInfo field, object value)
        {
            Type t = field.FieldType;
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer:
                    if (value == null || value is bool || value is string || value is float || value is double)
                        throw new ArgumentException("Ожидается целое число.");
                    long n = Convert.ToInt64(value);
                    // Convert.ChangeType проверяет переполнение для исходного типа поля.
                    Convert.ChangeType(n, t);
                    CheckBounds(field, n);
                    p.longValue = n; break;
                case SerializedPropertyType.Float:
                    if (value == null || value is bool || value is string) throw new ArgumentException("Ожидается число.");
                    double f = Convert.ToDouble(value);
                    if (double.IsNaN(f) || double.IsInfinity(f) || t == typeof(float) && Math.Abs(f) > float.MaxValue)
                        throw new ArgumentException("Число должно быть конечным.");
                    CheckBounds(field, f);
                    p.doubleValue = f; break;
                case SerializedPropertyType.Boolean:
                    if (!(value is bool b)) throw new ArgumentException("Ожидается флажок.");
                    p.boolValue = b; break;
                case SerializedPropertyType.String:
                    if (!(value is string s)) throw new ArgumentException("Ожидается текст.");
                    p.stringValue = s; break;
                case SerializedPropertyType.Enum:
                    if (!(value is int index) || index < 0 || index >= p.enumDisplayNames.Length)
                        throw new ArgumentException("Недопустимый вариант перечисления.");
                    p.enumValueIndex = index; break;
                case SerializedPropertyType.ObjectReference:
                    if (value != null && (!(value is Object obj) || obj == null || !t.IsInstanceOfType(obj) ||
                        !EditorUtility.IsPersistent(obj))) throw new ArgumentException("Выберите подходящий ассет из Project.");
                    p.objectReferenceValue = value as Object; break;
                default: throw new ArgumentException("Тип поля не поддерживается.");
            }
        }

        static void CheckBounds(FieldInfo field, double value)
        {
            var min = field.GetCustomAttribute<MinAttribute>();
            var max = field.GetCustomAttribute<RangeAttribute>();
            var runMin = field.GetCustomAttribute<МинимумAttribute>();
            var runRange = field.GetCustomAttribute<ДиапазонAttribute>();
            if (min != null && value < min.min || max != null && (value < max.min || value > max.max) ||
                runMin != null && value < runMin.минимум || runRange != null && (value < runRange.минимум || value > runRange.максимум))
                throw new ArgumentException("Значение выходит за допустимые границы поля.");
        }

        /// <summary>Проверяет все записи до применения. Изменения объединяются в одну операцию Undo.</summary>
        public static int SetValues(IReadOnlyList<ScriptableObject> assets, string propertyPath, object value)
        {
            if (assets == null || assets.Count == 0) return 0;
            if (string.IsNullOrEmpty(propertyPath) || propertyPath == "m_Script" || propertyPath.Contains("."))
                throw new ArgumentException("Выберите видимое поле верхнего уровня.");
            var objects = new List<SerializedObject>();
            var seen = new HashSet<ScriptableObject>();
            Type fieldType = null;
            Type declaringType = null;
            try
            {
                foreach (var asset in assets)
                {
                    if (!IsEditable(asset)) throw new InvalidOperationException("Один из ассетов недоступен для записи.");
                    RequireCurrent(AssetDatabase.GetAssetPath(asset));
                    if (!seen.Add(asset)) continue;
                    var so = new SerializedObject(asset);
                    objects.Add(so);
                    var p = so.FindProperty(propertyPath);
                    var field = Field(asset.GetType(), propertyPath);
                    if (!IsCell(p) || field == null ||
                        field.IsDefined(typeof(ТолькоДляЧтенияAttribute), true) || field.IsDefined(typeof(СкрытьAttribute), true) ||
                        field.IsDefined(typeof(HideInInspector), true) || fieldType != null &&
                        (fieldType != field.FieldType || declaringType != field.DeclaringType))
                        throw new ArgumentException("Поле скрыто, недоступно или имеет разные типы.");
                    fieldType = field.FieldType;
                    declaringType = field.DeclaringType;
                    WriteValue(p, field, value);
                }
                Undo.IncrementCurrentGroup();
                int group = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Изменить игровые данные");
                int count = 0;
                try
                {
                    foreach (var so in objects) if (so.ApplyModifiedProperties()) count++;
                    Undo.CollapseUndoOperations(group);
                    if (count > 0) GameDataFileUndo.ReleaseAbandoned();
                    return count;
                }
                catch { Undo.RevertAllDownToGroup(group); throw; }
            }
            finally { foreach (var so in objects) so.Dispose(); }
        }
    }

    internal sealed class GameDataVersionImporter : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (string path in imported.Concat(moved))
                if (path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)) GameDataStore.Imported(path);
        }
    }
}
