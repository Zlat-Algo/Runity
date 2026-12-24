using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;

namespace Runity.PlayModeChanges.Editor
{
    [Serializable]
    internal sealed class PlayModeStructureSnapshot
    {
        public List<string> Scenes = new();
        public List<string> UnidentifiedScenes = new();
        public List<string> UnidentifiedComponentOwners = new();
        public List<PlayModeStructureObject> Objects = new();
        public List<PlayModeStructureComponent> Components = new();
    }

    [Serializable]
    internal sealed class PlayModeStructureObject
    {
        public string Id, Name, Scene, ParentId, ParentName;
        public bool Active;
    }

    [Serializable]
    internal sealed class PlayModeStructureComponent
    {
        public string Id, ObjectId, Type, Name;
    }

    /// <summary>Показывает структурные изменения, которые нельзя перенести как поля компонентов.</summary>
    internal static class PlayModeStructureChanges
    {
        static string Id(Object obj, Dictionary<Object, string> ids, bool runtime)
        {
            if (obj == null) return "";
            if (ids.TryGetValue(obj, out string id) && !string.IsNullOrEmpty(id)) return id;
            // Временный идентификатор нужен только для группировки недоступных записей текущего кадра.
            return runtime ? "runtime:" + obj.GetEntityId() : "";
        }

        static string ParentId(Transform parent, Dictionary<Object, string> ids)
        {
            if (parent == null) return "";
            return ids.TryGetValue(parent.gameObject, out string id) && !string.IsNullOrEmpty(id) ? id : "!unavailable";
        }

        static PlayModeStructureSnapshot Read(Dictionary<Object, string> ids, bool runtime, HashSet<string> scenes)
        {
            var result = new PlayModeStructureSnapshot();
            var unidentifiedScenes = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded || EditorSceneManager.IsPreviewScene(scene) ||
                    string.IsNullOrEmpty(scene.path) || (scenes != null && !scenes.Contains(scene.path))) continue;
                result.Scenes.Add(scene.path);
                foreach (var root in scene.GetRootGameObjects())
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                {
                    if (tr == null || (tr.gameObject.hideFlags & HideFlags.DontSaveInEditor) != 0) continue;
                    var go = tr.gameObject;
                    string id = Id(go, ids, runtime);
                    if (string.IsNullOrEmpty(id))
                    {
                        // В сохранённой сцене могут быть ещё не сохранённые объекты.
                        // После перезагрузки домена их нельзя надёжно сопоставить с текущими.
                        unidentifiedScenes.Add(scene.path);
                        continue;
                    }
                    result.Objects.Add(new PlayModeStructureObject
                    {
                        Id = id, Name = go.name, Scene = scene.path, Active = go.activeSelf,
                        ParentId = ParentId(tr.parent, ids), ParentName = tr.parent != null ? tr.parent.name : "Корень сцены"
                    });
                    bool unidentifiedComponent = false;
                    foreach (var component in go.GetComponents<Component>())
                    {
                        if (component == null || (component.hideFlags & HideFlags.DontSaveInEditor) != 0) continue;
                        string componentId = Id(component, ids, runtime);
                        if (string.IsNullOrEmpty(componentId))
                        {
                            unidentifiedComponent = true;
                            continue;
                        }
                        result.Components.Add(new PlayModeStructureComponent
                        {
                            Id = componentId, ObjectId = id, Type = component.GetType().AssemblyQualifiedName,
                            Name = component.GetType().Name
                        });
                    }
                    if (unidentifiedComponent) result.UnidentifiedComponentOwners.Add(id);
                }
            }
            result.UnidentifiedScenes.AddRange(unidentifiedScenes);
            return result;
        }

        public static PlayModeStructureSnapshot Capture(Dictionary<Object, string> ids) => Read(ids, false, null);

        static void Add(List<PlayModeChange> changes, string objectId, string componentId, string objectName,
            string componentName, string componentType, string scene, string path, string label, string before,
            string after, string problem)
        {
            changes.Add(new PlayModeChange
            {
                Id = componentId + "|" + path, ObjectId = objectId, ComponentId = componentId,
                ObjectName = objectName, ComponentName = componentName, ComponentType = componentType,
                SceneName = scene, PropertyPath = path, Label = label, Before = before, After = after, Problem = problem
            });
        }

        static void ObjectChange(List<PlayModeChange> changes, PlayModeStructureObject obj, string path,
            string label, string before, string after, string problem)
        {
            Add(changes, obj.Id, obj.Id, obj.Name, "Объект", typeof(GameObject).AssemblyQualifiedName,
                obj.Scene, path, label, before, after, problem);
        }

        static void ComponentChange(List<PlayModeChange> changes, PlayModeStructureObject owner,
            PlayModeStructureComponent component, string path, string before, string after, string problem)
        {
            Add(changes, owner.Id, component.Id, owner.Name, component.Name, component.Type, owner.Scene,
                path, "Компонент", before, after, problem);
        }

        public static List<PlayModeChange> Compare(PlayModeStructureSnapshot baseline, Dictionary<Object, string> ids)
        {
            var changes = new List<PlayModeChange>();
            // Старые снимки сеанса не содержат структуры.
            if (baseline?.Scenes == null || baseline.Objects == null || baseline.Components == null) return changes;
            var current = Read(ids, true, new HashSet<string>(baseline.Scenes, StringComparer.Ordinal));
            var oldObjects = new Dictionary<string, PlayModeStructureObject>(StringComparer.Ordinal);
            var newObjects = new Dictionary<string, PlayModeStructureObject>(StringComparer.Ordinal);
            var oldComponents = new Dictionary<string, PlayModeStructureComponent>(StringComparer.Ordinal);
            var newComponents = new Dictionary<string, PlayModeStructureComponent>(StringComparer.Ordinal);
            foreach (var obj in baseline.Objects) oldObjects[obj.Id] = obj;
            foreach (var obj in current.Objects) newObjects[obj.Id] = obj;
            foreach (var component in baseline.Components) oldComponents[component.Id] = component;
            foreach (var component in current.Components) newComponents[component.Id] = component;

            var uncertainScenes = new HashSet<string>(baseline.UnidentifiedScenes ?? new List<string>(), StringComparer.Ordinal);
            var uncertainOwners = new HashSet<string>(baseline.UnidentifiedComponentOwners ?? new List<string>(), StringComparer.Ordinal);
            var loadedScenes = new HashSet<string>(current.Scenes, StringComparer.Ordinal);
            foreach (string scene in baseline.Scenes)
            {
                if (loadedScenes.Contains(scene)) continue;
                string id = "@scene:" + scene;
                Add(changes, id, id, scene, "Сцена", "", scene, "@structure.unloadedScene", "Сцена загружена",
                    "Загружена", "Выгружена", "Сцена выгружена во время игры. Откройте её и проверьте изменения вручную.");
            }
            foreach (string scene in uncertainScenes)
            {
                string id = "@scene:" + scene;
                Add(changes, id, id, scene, "Сцена", "", scene, "@structure.unidentified", "Идентификаторы сцены",
                    "Есть объекты без постоянного идентификатора", "Недоступно",
                    "Часть объектов сцены нельзя сопоставить после запуска. Остановите игру, сохраните сцену и повторите проверку.");
            }
            foreach (string id in uncertainOwners)
                if (oldObjects.TryGetValue(id, out var uncertainOwner))
                    ObjectChange(changes, uncertainOwner, "@structure.unidentifiedComponent", "Идентификаторы компонентов",
                        "Есть компоненты без постоянного идентификатора", "Недоступно",
                        "Часть компонентов нельзя сопоставить после запуска. Остановите игру, сохраните сцену и повторите проверку.");

            const string manual = "Структурные изменения нельзя перенести автоматически. Восстановите изменение вручную.";
            foreach (var obj in current.Objects)
            {
                if (!oldObjects.TryGetValue(obj.Id, out var old))
                {
                    // Объект мог существовать до игры без постоянного идентификатора.
                    if (uncertainScenes.Contains(obj.Scene)) continue;
                    ObjectChange(changes, obj, "@structure.new", "Объект появился в сцене", "Отсутствует", obj.Name,
                        "Объект создан или перемещён в сцену. Восстановите изменение вручную.");
                    continue;
                }
                if (old.Name != obj.Name)
                    ObjectChange(changes, obj, "@structure.name", "Имя объекта", old.Name, obj.Name, manual);
                if (old.Active != obj.Active)
                    ObjectChange(changes, obj, "@structure.active", "Активность объекта",
                        old.Active ? "Включён" : "Выключен", obj.Active ? "Включён" : "Выключен", manual);
                if (old.ParentId != "!unavailable" && old.ParentId != obj.ParentId)
                    ObjectChange(changes, obj, "@structure.parent", "Родитель объекта", old.ParentName, obj.ParentName, manual);
                if (old.Scene != obj.Scene)
                    ObjectChange(changes, obj, "@structure.scene", "Сцена объекта", old.Scene, obj.Scene, manual);
            }
            foreach (var obj in baseline.Objects)
                if (loadedScenes.Contains(obj.Scene) && !newObjects.ContainsKey(obj.Id))
                    ObjectChange(changes, obj, "@structure.missing", "Исчезнувший объект", obj.Name, "Отсутствует",
                        "Объект исчез, перемещён или его сцена выгружена. Восстановите изменение вручную.");

            foreach (var component in current.Components)
                if (!oldComponents.ContainsKey(component.Id) && oldObjects.ContainsKey(component.ObjectId) &&
                    !uncertainOwners.Contains(component.ObjectId) &&
                    newObjects.TryGetValue(component.ObjectId, out var newOwner))
                    ComponentChange(changes, newOwner, component, "@structure.newComponent", "Отсутствует", component.Name, manual);
            foreach (var component in baseline.Components)
                if (!newComponents.ContainsKey(component.Id) && newObjects.TryGetValue(component.ObjectId, out var oldOwner))
                    ComponentChange(changes, oldOwner, component, "@structure.missingComponent", component.Name, "Отсутствует",
                        "Компонент исчез или перемещён. Восстановите изменение вручную.");
            return changes;
        }
    }
}
