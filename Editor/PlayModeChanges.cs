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
        public string Id, ObjectId, ComponentId, ObjectName, ComponentName, SceneName;
        public string PropertyPath, Label, Before, After, Problem;
        public string ComponentType, ParentId;
        public bool Transform;
        public PlayModeValue Original, Modified;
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
        public List<string> SceneObjectIds = new();
        public List<PlayModeComponentSnapshot> Components = new();
        public int SkippedScenes;
    }

    /// <summary>Сравнение сериализованных полей объектов, существовавших до запуска игры.</summary>
    public static class PlayModeChangeSession
    {
        sealed class SceneIndex
        {
            public readonly Dictionary<Object, string> Ids = new();
            public readonly Dictionary<string, Object> Objects = new(StringComparer.Ordinal);
            public readonly List<Component> Components = new();
            public int SkippedScenes;
        }

        static bool SceneId(string id) =>
            !string.IsNullOrEmpty(id) && id.StartsWith("GlobalObjectId_V1-2-", StringComparison.Ordinal) &&
            !id.StartsWith("GlobalObjectId_V1-2-00000000000000000000000000000000-", StringComparison.Ordinal);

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
            for (int i = 0; i < objects.Count; i++)
            {
                string id = ids[i].ToString();
                if (!SceneId(id)) continue;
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
            var baseline = new PlayModeBaseline { SkippedScenes = index.SkippedScenes };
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
            var index = IndexScenes();
            var allowed = new HashSet<string>(baseline.SceneObjectIds, StringComparer.Ordinal);
            foreach (var snapshot in baseline.Components)
            {
                if (!index.Objects.TryGetValue(snapshot.ComponentId, out var obj) || !(obj is Component component) ||
                    component == null || component.GetType().AssemblyQualifiedName != snapshot.ComponentType)
                {
                    changes.Add(Change(snapshot, null, null, "Объект или компонент исчез во время игры."));
                    continue;
                }
                string structuralProblem = snapshot.Transform && component is Transform tr && Parent(tr, index) != snapshot.ParentId
                    ? "Родитель изменился во время игры. Локальные координаты нельзя безопасно перенести." : null;
                List<PlayModeValue> current;
                try { current = Read(component, o => Identify(o, index, allowed)); }
                catch (Exception e) { changes.Add(Change(snapshot, null, null, "Не удалось прочитать компонент: " + e.Message)); continue; }
                var byPath = current.ToDictionary(v => v.Path, StringComparer.Ordinal);
                var blockedPaths = new List<string>();
                foreach (var before in snapshot.Values)
                {
                    if (blockedPaths.Any(path => before.Path.StartsWith(path + ".", StringComparison.Ordinal))) continue;
                    if (!byPath.TryGetValue(before.Path, out var after))
                    {
                        changes.Add(Change(snapshot, before, null, "Поле исчезло или изменило структуру."));
                        continue;
                    }
                    if (before.IsManaged && after.IsManaged)
                    {
                        if ((before.ManagedType ?? "") == (after.ManagedType ?? "")) continue;
                        blockedPaths.Add(before.Path);
                        changes.Add(Change(snapshot, before, after, "Тип SerializeReference изменился. Восстановите его вручную."));
                        continue;
                    }
                    if (before.IsArray && after.IsArray && before.ArraySize == after.ArraySize) continue;
                    if (before.IsArray) blockedPaths.Add(before.Path);
                    if (!PlayModePropertyCodec.Equal(before, after))
                        changes.Add(Change(snapshot, before, after, structuralProblem));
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

        /// <summary>Применяет выбранные поля к загруженным сценам одной операцией Undo.</summary>
        public static string ApplyChanges(IEnumerable<PlayModeChange> changes)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Остановите игру перед сохранением.";
            var selected = (changes ?? Enumerable.Empty<PlayModeChange>()).Where(c => c != null && !c.Applied)
                .GroupBy(c => c.Id).Select(g => g.First()).ToList();
            if (selected.Count == 0) return "Изменения не выбраны.";
            var index = IndexScenes();
            int applied = 0, rejected = 0;
            var errors = new List<string>();
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Сохранить изменения Play Mode");
            try
            {
                foreach (var group in selected.GroupBy(c => c.ComponentId))
                {
                    var fields = group.ToList();
                    string error = null;
                    try
                    {
                        if (fields.Any(c => !string.IsNullOrEmpty(c.Problem) || c.Original == null || c.Modified == null))
                            error = "Выбрано недоступное поле.";
                        else if (!(Resolve(group.Key, index) is Component component) || component == null ||
                                 component.GetType().AssemblyQualifiedName != fields[0].ComponentType)
                            error = "Компонент отсутствует в загруженной сцене.";
                        else if (component is Transform tr && Parent(tr, index) != fields[0].ParentId)
                            error = "Родитель объекта изменился.";
                        else
                        {
                            using var so = new SerializedObject(component);
                            var currentValues = Read(component, o => Identify(o, index))
                                .ToDictionary(v => v.Path, StringComparer.Ordinal);
                            // Сначала проверяем все поля относительно исходного состояния.
                            foreach (var field in fields)
                            {
                                if (!currentValues.TryGetValue(field.PropertyPath, out var current) ||
                                    !PlayModePropertyCodec.Equal(field.Original, current))
                                { error = "Исходное значение уже изменилось: " + field.Label; break; }
                            }
                            if (error == null)
                            {
                                foreach (var field in fields)
                                {
                                    if (!PlayModePropertyCodec.TryWrite(so, field.Modified, id => Resolve(id, index), out string writeError))
                                    { error = string.IsNullOrEmpty(writeError) ? "Не удалось записать поле." : writeError; break; }
                                }
                            }
                            if (error == null)
                            {
                                bool changed = so.ApplyModifiedProperties();
                                if (changed)
                                {
                                    if (PrefabUtility.IsPartOfPrefabInstance(component))
                                        PrefabUtility.RecordPrefabInstancePropertyModifications(component);
                                    EditorSceneManager.MarkSceneDirty(component.gameObject.scene);
                                }
                                foreach (var field in fields) field.Applied = true;
                                applied += fields.Count;
                            }
                        }
                    }
                    catch (Exception e) { error = e.Message; }
                    if (error != null)
                    {
                        rejected += fields.Count;
                        if (!errors.Contains(error)) errors.Add(error);
                    }
                }
            }
            finally { Undo.CollapseUndoOperations(undoGroup); }
            string result = $"Применено: {applied}. Пропущено: {rejected}.";
            if (errors.Count > 0) result += " " + string.Join(" ", errors.Take(3));
            return result;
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
