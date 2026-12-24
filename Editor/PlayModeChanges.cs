using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Runity.PlayModeChanges.Editor
{
    [Serializable]
    public sealed class PlayModeChange
    {
        public int FormatVersion;
        public string Id, ObjectId, ComponentId, ObjectName, ComponentName, SceneName;
        public string PropertyPath, Label, Before, After, Problem;
        public string ComponentType, ParentId;
        public bool Transform;
        public PlayModeValue Original, Modified;
        public List<PlayModeValue> Guards = new();
        [NonSerialized] public bool Applied;
        public bool IsTransform => Transform;
    }

    [Serializable]
    public sealed class PlayModeComponentSnapshot
    {
        public string ObjectId, ComponentId, ObjectName, ComponentName, SceneName, ComponentType, ParentId;
        public bool Transform;
        public List<PlayModeValue> Values = new();
    }

    [Serializable]
    public sealed class PlayModeBaseline
    {
        public int FormatVersion;
        public List<string> SceneObjectIds = new();
        public List<PlayModeComponentSnapshot> Components = new();
        [SerializeField] internal PlayModeStructureSnapshot Structure;
        public int SkippedScenes;
    }

    /// <summary>Сравнение сериализованных полей объектов, существовавших до запуска игры.</summary>
    public static class PlayModeChangeSession
    {
        const int FormatVersion = 2;
        sealed class SceneIndex
        {
            public readonly Dictionary<Object, string> Ids = new();
            public readonly Dictionary<string, Object> Objects = new(StringComparer.Ordinal);
            public readonly List<Component> Components = new();
            public int SkippedScenes;
        }

        static bool SceneId(string id) =>
            !string.IsNullOrEmpty(id) && id.StartsWith("GlobalObjectId_V1-2-", StringComparison.Ordinal) &&
            !id.StartsWith("GlobalObjectId_V1-2-00000000000000000000000000000000-", StringComparison.Ordinal) &&
            GlobalObjectId.TryParse(id, out var global) && global.targetObjectId != 0;

        static SceneIndex IndexScenes()
        {
            var index = new SceneIndex();
            var objects = new List<Object>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
                if (string.IsNullOrEmpty(scene.path)) { index.SkippedScenes++; continue; }
                foreach (var root in scene.GetRootGameObjects())
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                {
                    if (tr == null || (tr.gameObject.hideFlags & HideFlags.DontSaveInEditor) != 0) continue;
                    var go = tr.gameObject;
                    objects.Add(go);
                    foreach (var component in go.GetComponents<Component>())
                    {
                        if (component == null || (component.hideFlags & HideFlags.DontSaveInEditor) != 0) continue;
                        objects.Add(component);
                        index.Components.Add(component);
                    }
                }
            }
            var ids = new GlobalObjectId[objects.Count];
            if (objects.Count != 0) GlobalObjectId.GetGlobalObjectIdsSlow(objects.ToArray(), ids);
            var collisions = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < objects.Count; i++)
            {
                string id = ids[i].ToString();
                if (!SceneId(id) || collisions.Contains(id)) continue;
                if (index.Objects.TryGetValue(id, out var previous))
                {
                    index.Ids.Remove(previous);
                    index.Objects.Remove(id);
                    collisions.Add(id);
                    continue;
                }
                index.Ids[objects[i]] = id;
                index.Objects[id] = objects[i];
            }
            return index;
        }

        static string Identify(Object obj, SceneIndex index, HashSet<string> allowed = null)
        {
            if (obj == null) return "";
            if (index.Ids.TryGetValue(obj, out string id))
                return allowed == null || allowed.Contains(id) ? id : null;
            if (!EditorUtility.IsPersistent(obj)) return null;
            id = GlobalObjectId.GetGlobalObjectIdSlow(obj).ToString();
            return id.StartsWith("GlobalObjectId_V1-1-", StringComparison.Ordinal) ||
                   id.StartsWith("GlobalObjectId_V1-3-", StringComparison.Ordinal) ? id : null;
        }

        static string Parent(Transform transform, SceneIndex index)
        {
            if (transform.parent == null) return "";
            return index.Ids.TryGetValue(transform.parent, out string id) ? id : "!unavailable";
        }

        static string HierarchyName(Transform transform)
        {
            string Part(Transform t)
            {
                int same = 0;
                if (t.parent != null)
                {
                    for (int i = 0; i < t.parent.childCount; i++)
                        if (t.parent.GetChild(i).name == t.name) same++;
                }
                else
                {
                    foreach (var root in t.gameObject.scene.GetRootGameObjects())
                        if (root.name == t.name) same++;
                }
                return same > 1 ? t.name + " [" + t.GetSiblingIndex() + "]" : t.name;
            }
            string name = Part(transform);
            for (var p = transform.parent; p != null; p = p.parent) name = Part(p) + "/" + name;
            return name;
        }

        static string ComponentName(Component component)
        {
            Type type = component.GetType();
            var same = component.GetComponents(type).Where(c => c != null && c.GetType() == type).ToList();
            string name = ObjectNames.NicifyVariableName(type.Name);
            return same.Count > 1 ? name + " #" + (same.IndexOf(component) + 1) : name;
        }

        static List<PlayModeValue> Read(Component component, Func<Object, string> identify)
        {
            using var so = new SerializedObject(component);
            if (!(component is Transform)) return PlayModePropertyCodec.Read(so, identify);
            var values = new List<PlayModeValue>();
            // Transform хранит эти свойства в скрытой части SerializedObject.
            string[] paths = component is RectTransform
                ? new[] { "m_AnchorMin", "m_AnchorMax", "m_Pivot", "m_SizeDelta", "m_AnchoredPosition",
                    "m_LocalPosition.z", "m_LocalRotation", "m_LocalScale" }
                : new[] { "m_LocalPosition", "m_LocalRotation", "m_LocalScale" };
            foreach (string path in paths)
            {
                var property = so.FindProperty(path);
                if (property != null) values.Add(PlayModePropertyCodec.Capture(property, identify));
            }
            return values;
        }

        static string Label(string path, PlayModeValue value)
        {
            switch (path)
            {
                case "m_LocalPosition": return "Локальная позиция";
                case "m_AnchoredPosition": return "Позиция относительно якорей";
                case "m_LocalPosition.z": return "Локальная глубина";
                case "m_LocalRotation": return "Локальный поворот";
                case "m_LocalScale": return "Локальный масштаб";
                case "m_AnchorMin": return "Минимум якорей";
                case "m_AnchorMax": return "Максимум якорей";
                case "m_SizeDelta": return "Размер";
                case "m_Pivot": return "Опорная точка";
                default:
                    if (path.Contains(".Array.data["))
                        return path.Replace(".Array.data[", "[");
                    if (path.Contains(".")) return path.Replace(".", " / ");
                    return !string.IsNullOrEmpty(value?.Label) ? value.Label : ObjectNames.NicifyVariableName(path);
            }
        }

        public static PlayModeBaseline CaptureBaseline()
        {
            var index = IndexScenes();
            var baseline = new PlayModeBaseline
            {
                FormatVersion = FormatVersion, SkippedScenes = index.SkippedScenes,
                Structure = PlayModeStructureChanges.Capture(index.Ids)
            };
            baseline.SceneObjectIds.AddRange(index.Objects.Keys);
            foreach (var component in index.Components)
            {
                if (component == null || !index.Ids.TryGetValue(component, out string id) ||
                    !index.Ids.TryGetValue(component.gameObject, out string objectId)) continue;
                var snapshot = new PlayModeComponentSnapshot
                {
                    ObjectId = objectId, ComponentId = id,
                    ObjectName = HierarchyName(component.transform),
                    ComponentName = ComponentName(component),
                    ComponentType = component.GetType().AssemblyQualifiedName,
                    SceneName = component.gameObject.scene.path, Transform = component is Transform,
                    ParentId = component is Transform tr ? Parent(tr, index) : ""
                };
                try { snapshot.Values = Read(component, obj => Identify(obj, index)); }
                catch (Exception e) { Debug.LogWarning("Runity: не удалось прочитать " + snapshot.ComponentName + ": " + e.Message); continue; }
                baseline.Components.Add(snapshot);
            }
            return baseline;
        }

        static PlayModeChange Change(PlayModeComponentSnapshot component, PlayModeValue before, PlayModeValue after, string problem = null)
        {
            string path = before?.Path ?? "@component";
            return new PlayModeChange
            {
                FormatVersion = FormatVersion,
                Id = component.ComponentId + "|" + path,
                ObjectId = component.ObjectId, ComponentId = component.ComponentId,
                ObjectName = component.ObjectName, ComponentName = component.ComponentName,
                ComponentType = component.ComponentType, SceneName = component.SceneName,
                ParentId = component.ParentId, Transform = component.Transform,
                PropertyPath = path, Label = before == null ? "Компонент" : Label(path, before),
                Before = before?.Display ?? "", After = after?.Display ?? "Отсутствует",
                Original = before, Modified = after,
                Problem = !string.IsNullOrEmpty(problem) ? problem :
                    !string.IsNullOrEmpty(before?.Problem) ? before.Problem : after?.Problem ?? ""
            };
        }

        public static List<PlayModeChange> Compare(PlayModeBaseline baseline)
        {
            var changes = new List<PlayModeChange>();
            if (baseline == null) return changes;
            if (baseline.FormatVersion != FormatVersion || baseline.Structure == null)
                throw new InvalidOperationException("Снимок создан старой версией Runity. Повторите вход в Play Mode.");
            var index = IndexScenes();
            var allowed = new HashSet<string>(baseline.SceneObjectIds, StringComparer.Ordinal);
            var structural = PlayModeStructureChanges.Compare(baseline.Structure, index.Ids);
            changes.AddRange(structural);
            var missingObjects = new HashSet<string>(structural.Where(c => c.PropertyPath == "@structure.missing")
                .Select(c => c.ObjectId), StringComparer.Ordinal);
            var missingComponents = new HashSet<string>(structural.Where(c => c.PropertyPath == "@structure.missingComponent")
                .Select(c => c.ComponentId), StringComparer.Ordinal);
            var unloadedScenes = new HashSet<string>(structural.Where(c => c.PropertyPath == "@structure.unloadedScene")
                .Select(c => c.SceneName), StringComparer.Ordinal);
            foreach (var snapshot in baseline.Components)
            {
                if (unloadedScenes.Contains(snapshot.SceneName)) continue;
                if (!index.Objects.TryGetValue(snapshot.ComponentId, out var obj) || !(obj is Component component) ||
                    component == null || component.GetType().AssemblyQualifiedName != snapshot.ComponentType)
                {
                    if (missingObjects.Contains(snapshot.ObjectId) || missingComponents.Contains(snapshot.ComponentId)) continue;
                    changes.Add(Change(snapshot, null, null, "Объект или компонент исчез во время игры."));
                    continue;
                }
                string structuralProblem = snapshot.Transform && component is Transform tr && Parent(tr, index) != snapshot.ParentId
                    ? "Родитель изменился во время игры. Локальные координаты нельзя безопасно перенести." : null;
                List<PlayModeValue> current;
                try { current = Read(component, o => Identify(o, index, allowed)); }
                catch (Exception e) { changes.Add(Change(snapshot, null, null, "Не удалось прочитать компонент: " + e.Message)); continue; }
                var byPath = current.ToDictionary(v => v.Path, StringComparer.Ordinal);
                var originalByPath = snapshot.Values.ToDictionary(v => v.Path, StringComparer.Ordinal);
                var blockedPaths = new List<string>();
                void Add(PlayModeValue before, PlayModeValue after, string problem = null)
                {
                    var change = Change(snapshot, before, after, problem ?? structuralProblem);
                    string path = before?.Path;
                    while (!string.IsNullOrEmpty(path))
                    {
                        int dot = path.LastIndexOf('.');
                        if (dot < 0) break;
                        path = path.Substring(0, dot);
                        if (originalByPath.TryGetValue(path, out var parent) && (parent.IsArray || parent.IsManaged))
                            change.Guards.Add(parent);
                    }
                    changes.Add(change);
                }
                foreach (var before in snapshot.Values)
                {
                    if (blockedPaths.Any(path => before.Path.StartsWith(path + ".", StringComparison.Ordinal))) continue;
                    if (!byPath.TryGetValue(before.Path, out var after))
                    {
                        Add(before, null, "Поле исчезло или изменило структуру.");
                        continue;
                    }
                    if (before.Incomplete || after.Incomplete)
                    {
                        blockedPaths.Add(before.Path);
                        Add(before, after, "Поле нельзя полностью сравнить. " +
                            (before.Incomplete ? before.Problem : after.Problem));
                        continue;
                    }
                    if (before.IsManaged && after.IsManaged)
                    {
                        if ((before.ManagedType ?? "") == (after.ManagedType ?? "") &&
                            before.ManagedId == after.ManagedId &&
                            (string.IsNullOrEmpty(before.ManagedType) || before.ManagedId >= 0)) continue;
                        blockedPaths.Add(before.Path);
                        Add(before, after, "Ссылка или тип SerializeReference изменились. Восстановите их вручную.");
                        continue;
                    }
                    if (before.IsArray && after.IsArray)
                    {
                        if (before.ArraySize == after.ArraySize && !PlayModePropertyCodec.RequiresWholeArrayTransfer(before, after)) continue;
                        blockedPaths.Add(before.Path);
                    }
                    if (!PlayModePropertyCodec.Equal(before, after))
                        Add(before, after);
                }
            }
            return changes;
        }

        static Object Resolve(string id, SceneIndex index)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (index.Objects.TryGetValue(id, out var obj) && obj != null) return obj;
            if (SceneId(id) || !GlobalObjectId.TryParse(id, out var global)) return null;
            var asset = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(global);
            return asset != null && EditorUtility.IsPersistent(asset) ? asset : null;
        }

        sealed class PendingComponent : IDisposable
        {
            public Component Component;
            public SerializedObject Serialized;
            public List<PlayModeChange> Fields;
            public Dictionary<string, PlayModeValue> Before;
            public void Dispose() => Serialized?.Dispose();
        }

        // OnValidate может изменить другой компонент или GameObject, в том числе в другой сцене.
        // Снимок ограничен загруженными сценами. Произвольные внешние эффекты Unity не откатывает.
        sealed class SceneState
        {
            public readonly Dictionary<Object, string> Values = new();
            public readonly Dictionary<Object, string> Names = new();
        }

        static SceneState CaptureSceneState()
        {
            var state = new SceneState();
            void Add(Object obj, string context)
            {
                if (obj == null || (obj.hideFlags & HideFlags.DontSaveInEditor) != 0) return;
                string json = EditorJsonUtility.ToJson(obj);
                if (string.IsNullOrEmpty(json))
                    throw new InvalidOperationException("Не удалось проверить состояние: " + obj.name);
                state.Values[obj] = context + "\n" + json;
                state.Names[obj] = obj.name + " (" + obj.GetType().Name + ")";
            }
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
                foreach (var root in scene.GetRootGameObjects())
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                {
                    if (tr == null || (tr.gameObject.hideFlags & HideFlags.DontSaveInEditor) != 0) continue;
                    var go = tr.gameObject;
                    string context = scene.handle + "|" + tr.GetSiblingIndex() + "|" +
                        (tr.parent != null ? tr.parent.GetEntityId().ToString() : "root") + "|" + go.name + "|" + go.activeSelf;
                    Add(go, context);
                    foreach (var component in go.GetComponents<Component>()) Add(component, context);
                }
            }
            return state;
        }

        static string SceneDifference(SceneState before, SceneState after, HashSet<Object> selected = null)
        {
            foreach (var pair in before.Values)
            {
                if (pair.Key == null || !after.Values.TryGetValue(pair.Key, out string value))
                    return before.Names[pair.Key];
                if ((selected == null || !selected.Contains(pair.Key)) && pair.Value != value)
                    return before.Names[pair.Key];
            }
            foreach (var pair in after.Values)
                if (!before.Values.ContainsKey(pair.Key)) return after.Names[pair.Key];
            return null;
        }

        static void MarkLoadedScenesDirty()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.IsValid() && scene.isLoaded && !EditorSceneManager.IsPreviewScene(scene))
                    EditorSceneManager.MarkSceneDirty(scene);
            }
        }

        static void CheckCurrent(PendingComponent pending, SceneIndex index, bool modified)
        {
            var component = pending.Component;
            if (component == null || !component.gameObject.scene.IsValid() || !component.gameObject.scene.isLoaded)
                throw new InvalidOperationException("Компонент больше не находится в загруженной сцене.");
            var current = Read(component, o => Identify(o, index)).ToDictionary(v => v.Path, StringComparer.Ordinal);
            foreach (var field in pending.Fields)
            {
                if (component.GetType().AssemblyQualifiedName != field.ComponentType ||
                    (component is Transform tr && Parent(tr, index) != field.ParentId))
                    throw new InvalidOperationException("Компонент или родитель объекта изменился.");
                var expected = modified ? field.Modified : field.Original;
                if (!current.TryGetValue(field.PropertyPath, out var actual) || !PlayModePropertyCodec.Equal(expected, actual))
                    throw new InvalidOperationException((modified ? "Не удалось подтвердить запись: " :
                        "Исходное значение уже изменилось: ") + field.Label);
                if (modified || field.Guards == null) continue;
                foreach (var guard in field.Guards)
                    if (guard == null || !current.TryGetValue(guard.Path, out var parent) ||
                        !PlayModePropertyCodec.Equal(guard, parent))
                        throw new InvalidOperationException("Изменился содержащий массив или ссылочная структура: " + field.Label);
            }
        }

        static void CheckUnselected(PendingComponent pending, SceneIndex index)
        {
            bool Overlaps(string path) => pending.Fields.Any(f => path == f.PropertyPath ||
                path.StartsWith(f.PropertyPath + ".", StringComparison.Ordinal) ||
                f.PropertyPath.StartsWith(path + ".", StringComparison.Ordinal));
            var current = Read(pending.Component, o => Identify(o, index)).ToDictionary(v => v.Path, StringComparer.Ordinal);
            foreach (var path in pending.Before.Keys.Union(current.Keys, StringComparer.Ordinal))
            {
                if (Overlaps(path)) continue;
                if (!pending.Before.TryGetValue(path, out var before) || !current.TryGetValue(path, out var after) ||
                    !PlayModePropertyCodec.Equal(before, after))
                    throw new InvalidOperationException("При переносе изменилось невыбранное поле: " + path);
            }
        }

        /// <summary>Проверяет всю выборку и переносит её одной операцией Undo.</summary>
        public static string ApplyChanges(IEnumerable<PlayModeChange> changes)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Остановите игру перед сохранением.";
            var selected = (changes ?? Enumerable.Empty<PlayModeChange>()).Where(c => c != null && !c.Applied)
                .Distinct().ToList();
            if (selected.Count == 0) return "Изменения не выбраны.";
            var pending = new List<PendingComponent>();
            int undoGroup = -1;
            SceneState sceneBefore = null;
            try
            {
                if (selected.Any(c => c.FormatVersion != FormatVersion || string.IsNullOrEmpty(c.Id) ||
                    string.IsNullOrEmpty(c.ComponentId) || string.IsNullOrEmpty(c.PropertyPath) ||
                    !string.IsNullOrEmpty(c.Problem) || c.Original == null || c.Modified == null) ||
                    selected.Select(c => c.Id).Distinct(StringComparer.Ordinal).Count() != selected.Count)
                    throw new InvalidOperationException("Выбрано недоступное поле или устаревший снимок. Повторите вход в Play Mode.");
                var index = IndexScenes();
                foreach (var group in selected.GroupBy(c => c.ComponentId))
                {
                    if (!(Resolve(group.Key, index) is Component component) || component == null ||
                        !index.Ids.ContainsKey(component))
                        throw new InvalidOperationException("Компонент отсутствует в загруженной сцене.");
                    var fields = group.ToList();
                    foreach (var field in fields)
                        if (fields.Any(other => other != field &&
                            other.PropertyPath.StartsWith(field.PropertyPath + ".", StringComparison.Ordinal)))
                            throw new InvalidOperationException("Выбраны пересекающиеся поля.");
                    var item = new PendingComponent
                    {
                        Component = component, Fields = fields,
                        Before = Read(component, o => Identify(o, index)).ToDictionary(v => v.Path, StringComparer.Ordinal)
                    };
                    pending.Add(item);
                    CheckCurrent(item, index, false);
                    item.Serialized = new SerializedObject(component);
                    foreach (var field in fields)
                        if (!PlayModePropertyCodec.TryWrite(item.Serialized, field.Modified, id => Resolve(id, index), out string error))
                            throw new InvalidOperationException(string.IsNullOrEmpty(error) ? "Не удалось подготовить поле." : error);
                }

                // Запись начинается только после проверки всех компонентов и ссылок.
                sceneBefore = CaptureSceneState();
                var selectedObjects = new HashSet<Object>(pending.Select(p => (Object)p.Component));
                Undo.IncrementCurrentGroup();
                undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Сохранить изменения Play Mode");
                Undo.RegisterCompleteObjectUndo(pending.Select(p => (Object)p.Component).ToArray(), "Сохранить изменения Play Mode");
                // Записываем изменения остальных объектов сцены через сравнение Undo.
                // Это помогает откатить обычные сериализованные изменения OnValidate.
                var otherObjects = sceneBefore.Values.Keys.Where(o => !selectedObjects.Contains(o) &&
                    (o.hideFlags & HideFlags.NotEditable) == 0).ToArray();
                if (otherObjects.Length > 0) Undo.RecordObjects(otherObjects, "Сохранить изменения Play Mode");
                foreach (var item in pending)
                {
                    // OnValidate предыдущего компонента мог изменить следующий.
                    CheckCurrent(item, index, false);
                    item.Serialized.ApplyModifiedProperties();
                    if (PrefabUtility.IsPartOfPrefabInstance(item.Component))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(item.Component);
                }
                foreach (var item in pending)
                {
                    CheckCurrent(item, index, true);
                    CheckUnselected(item, index);
                }
                string difference = SceneDifference(sceneBefore, CaptureSceneState(), selectedObjects);
                if (difference != null)
                    throw new InvalidOperationException("При переносе изменился другой объект сцены: " + difference);
                foreach (var item in pending) EditorSceneManager.MarkSceneDirty(item.Component.gameObject.scene);
                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(undoGroup);
                foreach (var field in selected) field.Applied = true;
                return $"Применено: {selected.Count}. Пропущено: 0.";
            }
            catch (Exception e)
            {
                string rollback = "";
                if (undoGroup >= 0)
                {
                    try
                    {
                        Undo.FlushUndoRecordObjects();
                        Undo.RevertAllDownToGroup(undoGroup);
                    }
                    catch (Exception rollbackError) { rollback = " Не удалось завершить откат Undo: " + rollbackError.Message; }
                    if (sceneBefore != null)
                    {
                        try
                        {
                            string remaining = SceneDifference(sceneBefore, CaptureSceneState());
                            if (remaining != null)
                            {
                                MarkLoadedScenesDirty();
                                rollback += " После Undo состояние сцены отличается: " + remaining + ". Проверьте сцену вручную.";
                            }
                        }
                        catch (Exception checkError) { rollback += " Не удалось проверить откат сцены: " + checkError.Message; }
                    }
                }
                return $"Применено: 0. Пропущено: {selected.Count}. " + e.Message + rollback;
            }
            finally { foreach (var item in pending) item.Dispose(); }
        }
    }

    /// <summary>Состояние сеанса переживает перезагрузку домена в пределах открытого редактора.</summary>
    [InitializeOnLoad]
    public static class PlayModeChanges
    {
        const string BaselineKey = "Runity.PlayModeChanges.Baseline.v1";
        const string ResultsKey = "Runity.PlayModeChanges.Results.v1";
        const string StatusKey = "Runity.PlayModeChanges.Status.v1";
        [Serializable] sealed class Results { public List<PlayModeChange> Items = new(); }
        static List<PlayModeChange> changes = new();
        static string status = "";
        static bool hasSnapshot;

        static PlayModeChanges()
        {
            LoadResults();
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        public static bool IsPlaying => EditorApplication.isPlaying;
        public static bool HasSnapshot => hasSnapshot || !string.IsNullOrEmpty(SessionState.GetString(BaselineKey, ""));
        public static string Status => status;
        public static IReadOnlyList<PlayModeChange> Changes => changes;

        static void LoadResults()
        {
            string json = SessionState.GetString(ResultsKey, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { changes = JsonUtility.FromJson<Results>(json)?.Items ?? new(); }
                catch (Exception) { changes = new(); }
                hasSnapshot = true;
            }
            status = SessionState.GetString(StatusKey, "");
        }

        static void SaveResults()
        {
            SessionState.SetString(ResultsKey, JsonUtility.ToJson(new Results { Items = changes }));
            SessionState.SetString(StatusKey, status ?? "");
            hasSnapshot = true;
        }

        static PlayModeBaseline LoadBaseline()
        {
            string json = SessionState.GetString(BaselineKey, "");
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<PlayModeBaseline>(json); }
            catch (Exception) { return null; }
        }

        static void OnPlayMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                Clear();
                try
                {
                    var baseline = PlayModeChangeSession.CaptureBaseline();
                    SessionState.SetString(BaselineKey, JsonUtility.ToJson(baseline));
                    status = baseline.SkippedScenes == 0 ? "" : $"Сцен без сохранённого файла пропущено: {baseline.SkippedScenes}.";
                    SessionState.SetString(StatusKey, status);
                }
                catch (Exception e) { status = "Не удалось создать снимок: " + e.Message; SessionState.SetString(StatusKey, status); }
            }
            else if (state == PlayModeStateChange.ExitingPlayMode) Refresh();
            else if (state == PlayModeStateChange.EnteredEditMode) SessionState.EraseString(BaselineKey);
        }

        public static void Refresh()
        {
            if (!EditorApplication.isPlaying) return;
            var baseline = LoadBaseline();
            if (baseline == null) { status = "Исходный снимок отсутствует."; return; }
            try
            {
                changes = PlayModeChangeSession.Compare(baseline);
                status = baseline.SkippedScenes == 0 ? $"Изменений: {changes.Count}." :
                    $"Изменений: {changes.Count}. Сцен без сохранённого файла пропущено: {baseline.SkippedScenes}.";
                SaveResults();
            }
            catch (Exception e) { status = "Не удалось сравнить снимки: " + e.Message; SessionState.SetString(StatusKey, status); }
        }

        public static string Apply(IEnumerable<PlayModeChange> selected)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Остановите игру перед сохранением.";
            var ids = new HashSet<string>((selected ?? Enumerable.Empty<PlayModeChange>()).Where(c => c != null).Select(c => c.Id), StringComparer.Ordinal);
            string result = PlayModeChangeSession.ApplyChanges(changes.Where(c => ids.Contains(c.Id)));
            changes.RemoveAll(c => c.Applied);
            status = result;
            SaveResults();
            return result;
        }

        public static void Clear()
        {
            changes = new();
            status = "";
            hasSnapshot = false;
            SessionState.EraseString(BaselineKey);
            SessionState.EraseString(ResultsKey);
            SessionState.EraseString(StatusKey);
        }
    }
}
