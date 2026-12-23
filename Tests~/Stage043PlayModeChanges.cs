#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Runity.PlayModeChanges.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Проверки сравнения и применения снимка. Только в отдельном проверочном проекте.</summary>
public static class Stage043PlayModeChanges
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static string Id(Object obj) => GlobalObjectId.GetGlobalObjectIdSlow(obj).ToString();

    static T Resolve<T>(string id) where T : Object
    {
        Check(GlobalObjectId.TryParse(id, out var global), "Неверный идентификатор объекта.");
        return GlobalObjectId.GlobalObjectIdentifierToObjectSlow(global) as T;
    }

    static PlayModeChange Find(IEnumerable<PlayModeChange> changes, string component, string path)
    {
        var matches = changes.Where(c => c.ComponentId == component && c.PropertyPath == path).ToList();
        Check(matches.Count == 1, $"Ожидалось одно изменение {path}, найдено {matches.Count}.");
        return matches[0];
    }

    static GameObject Create(string name, Scene scene)
    {
        var go = new GameObject(name);
        if (go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
        return go;
    }

    static int ReadInt(Component component, string path)
    {
        using var so = new SerializedObject(component);
        return so.FindProperty(path).intValue;
    }

    static void WriteInt(Component component, string path, int value)
    {
        using var so = new SerializedObject(component);
        so.FindProperty(path).intValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static RectTransform CreateRect(string name, Scene scene)
    {
        var go = new GameObject(name, typeof(RectTransform));
        if (go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
        return (RectTransform)go.transform;
    }

    static void CheckRect(PlayModeBaseline baseline, RectTransform rect, string rectId)
    {
        var originalMin = rect.anchorMin; var originalMax = rect.anchorMax;
        var originalPivot = rect.pivot; var originalSize = rect.sizeDelta;
        var originalPosition = rect.anchoredPosition3D;
        rect.anchorMin = new Vector2(.1f, .2f); rect.anchorMax = new Vector2(.7f, .8f);
        rect.pivot = new Vector2(.25f, .75f); rect.sizeDelta = new Vector2(123, 87);
        rect.anchoredPosition3D = new Vector3(17, -29, 13);
        var min = rect.anchorMin; var max = rect.anchorMax; var pivot = rect.pivot;
        var size = rect.sizeDelta; var position = rect.anchoredPosition3D;
        var changes = PlayModeChangeSession.Compare(baseline);
        var paths = new[] { "m_AnchorMin", "m_AnchorMax", "m_Pivot", "m_SizeDelta", "m_AnchoredPosition", "m_LocalPosition.z" };
        var chosen = paths.Select(path => Find(changes, rectId, path)).ToArray();
        Check(chosen.All(c => c.IsTransform && string.IsNullOrEmpty(c.Problem)), "Поля RectTransform недоступны.");
        rect.anchorMin = originalMin; rect.anchorMax = originalMax; rect.pivot = originalPivot;
        rect.sizeDelta = originalSize; rect.anchoredPosition3D = originalPosition;
        Undo.IncrementCurrentGroup();
        PlayModeChangeSession.ApplyChanges(chosen);
        Check(rect.anchorMin == min && rect.anchorMax == max && rect.pivot == pivot && rect.sizeDelta == size &&
            rect.anchoredPosition3D == position, "RectTransform потерял якоря, опорную точку или глубину.");
        Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
        Check(rect.anchorMin == originalMin && rect.anchorMax == originalMax && rect.pivot == originalPivot &&
            rect.sizeDelta == originalSize && rect.anchoredPosition3D == originalPosition, "Undo RectTransform не восстановил исходные значения.");
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Запускайте только в проверочном проекте RunityTemp.");
        string folder = "Assets/Stage043PlayMode-" + Guid.NewGuid().ToString("N");
        string folderGuid = AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
        Check(!string.IsNullOrEmpty(folderGuid), "Не удалось создать папку проверки.");
        Scene a = default, b = default;
        try
        {
            a = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Check(EditorSceneManager.SaveScene(a, folder + "/First.unity"), "Не удалось создать первую сцену.");
            b = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            Check(EditorSceneManager.SaveScene(b, folder + "/Second.unity"), "Не удалось создать вторую сцену.");
            var root = Create("Одинаковое имя", a);
            var first = root.AddComponent<Stage043Fixture>();
            var second = root.AddComponent<Stage043Fixture>();
            var collider = root.AddComponent<BoxCollider>();
            var target = Create("Цель", a);
            var victim = Create("Удаляемый", a).AddComponent<Stage043Fixture>();
            var other = Create("Одинаковое имя", b).AddComponent<Stage043Fixture>();
            // В полном пакете дополнительно проверяем сериализованные поля Runity.
            Type healthType = Type.GetType("Здоровье, com.zlatalgo.runity");
            Component runityHealth = healthType == null ? null : Create("Runity", a).AddComponent(healthType);
            var rectParent = CreateRect("Родитель интерфейса", a);
            rectParent.sizeDelta = new Vector2(640, 480);
            var rect = CreateRect("Элемент интерфейса", a);
            rect.SetParent(rectParent, false);
            rect.anchorMin = new Vector2(.2f, .3f); rect.anchorMax = new Vector2(.6f, .7f);
            rect.pivot = new Vector2(.3f, .4f); rect.sizeDelta = new Vector2(40, 60);
            rect.anchoredPosition3D = new Vector3(4, 8, 2);

            var prefabSource = Create("Префаб", a);
            prefabSource.AddComponent<Stage043Fixture>();
            string prefabPath = folder + "/Object.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(prefabSource, prefabPath);
            Check(prefab != null, "Не удалось создать префаб.");
            Object.DestroyImmediate(prefabSource);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, a);
            var prefabComponent = instance.GetComponent<Stage043Fixture>();

            Check(EditorSceneManager.SaveScene(a, folder + "/First.unity") &&
                EditorSceneManager.SaveScene(b, folder + "/Second.unity"), "Не удалось сохранить тестовые сцены.");
            string firstId = Id(first), secondId = Id(second), colliderId = Id(collider),
                transformId = Id(root.transform), otherId = Id(other), prefabId = Id(prefabComponent), victimId = Id(victim), rectId = Id(rect);
            Check(firstId != secondId && firstId != otherId, "Идентификаторы объектов совпали.");

            var baseline = PlayModeChangeSession.CaptureBaseline();
            Check(!PlayModeChangeSession.Compare(baseline).Any(c => c.ComponentId == firstId),
                "Без правок найдены изменения компонента.");

            if (runityHealth != null)
            {
                string id = Id(runityHealth);
                int originalMax = ReadInt(runityHealth, "_максимальное");
                int originalCurrent = ReadInt(runityHealth, "_текущее");
                WriteInt(runityHealth, "_максимальное", originalMax + 5);
                WriteInt(runityHealth, "_текущее", 0);
                var runityChanges = PlayModeChangeSession.Compare(baseline);
                var maximum = Find(runityChanges, id, "_максимальное");
                Find(runityChanges, id, "_текущее");
                WriteInt(runityHealth, "_максимальное", originalMax);
                WriteInt(runityHealth, "_текущее", originalCurrent);
                Undo.IncrementCurrentGroup();
                PlayModeChangeSession.ApplyChanges(new[] { maximum });
                Check(ReadInt(runityHealth, "_максимальное") == originalMax + 5 &&
                    ReadInt(runityHealth, "_текущее") == originalCurrent, "Поля Runity перенесены неверно.");
                Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
                Check(ReadInt(runityHealth, "_максимальное") == originalMax, "Undo поля Runity не сработал.");
                Debug.Log("STAGE043 RUNITY COMPONENT PASS");
            }

            first.managed.coefficient = 7; first.managed.target = target;
            var managedChanges = PlayModeChangeSession.Compare(baseline);
            var coefficient = Find(managedChanges, firstId, "managed.coefficient");
            Check(string.IsNullOrEmpty(coefficient.Problem), "Поле SerializeReference недоступно.");
            first.managed.coefficient = 2; first.managed.target = null;
            string managedResult = PlayModeChangeSession.ApplyChanges(new[] { coefficient });
            Check(first.managed.coefficient == 7 && first.managed.target == null, "Поле SerializeReference не восстановлено. " + managedResult);
            Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
            Check(first.managed.coefficient == 2, "Undo поля SerializeReference не сработал.");
            first.managed = new Stage043Fixture.OtherSettings();
            var changedType = Find(PlayModeChangeSession.Compare(baseline), firstId, "managed");
            Check(!string.IsNullOrEmpty(changedType.Problem), "Смена типа SerializeReference доступна для переноса.");
            first.managed = new Stage043Fixture.ManagedSettings();

            // Один изменённый индекс можно выбрать отдельно.
            first.values[0] = 12;
            var elements = PlayModeChangeSession.Compare(baseline);
            var element = Find(elements, firstId, "values.Array.data[0]");
            Check(!elements.Any(c => c.ComponentId == firstId && c.PropertyPath == "values"),
                "Один изменённый индекс заменён всем массивом.");
            // Несколько индексов могут быть перестановкой с правками.
            first.values[1] = 13;
            Find(PlayModeChangeSession.Compare(baseline), firstId, "values");
            first.values[0] = 2; first.values[1] = 4;

            // Имитируем изменения во время игры, включая обычный игровой счётчик.
            first.speed = 9; first.health = 0; first.link = target;
            first.settings = new Stage043Fixture.Settings { multiplier = 5 };
            first.values.Add(8);
            second.speed = 7; other.speed = 6; collider.isTrigger = true;
            root.transform.localPosition = new Vector3(3, 4, 5);
            prefabComponent.speed = 11; victim.speed = 42;
            var spawned = Create("Созданный во время игры", a).AddComponent<Stage043Fixture>();
            spawned.speed = 99;
            second.link = spawned;
            var changes = PlayModeChangeSession.Compare(baseline);
            Check(changes.Any(c => c.ObjectName == spawned.name && c.PropertyPath == "@structure.new" &&
                !string.IsNullOrEmpty(c.Problem)), "Созданный объект не показан как недоступный.");
            var speed = Find(changes, firstId, "speed");
            var reference = Find(changes, firstId, "link");
            var position = Find(changes, transformId, "m_LocalPosition");
            var prefabSpeed = Find(changes, prefabId, "speed");
            var otherSpeed = Find(changes, otherId, "speed");
            var duplicateSpeed = Find(changes, secondId, "speed");
            var trigger = Find(changes, colliderId, "m_IsTrigger");
            var health = Find(changes, firstId, "health");
            var nested = Find(changes, firstId, "settings.multiplier");
            var array = Find(changes, firstId, "values");
            var victimChange = Find(changes, victimId, "speed");
            Check(position.IsTransform && !speed.IsTransform && speed.Id != duplicateSpeed.Id,
                "Трансформация или повторные компоненты распознаны неверно.");
            Check(!string.IsNullOrEmpty(speed.Before) && !string.IsNullOrEmpty(speed.After) && speed.Before != speed.After,
                "Не показаны значения до и после.");
            Check(changes.Any(c => c.ComponentId == firstId && c.PropertyPath.StartsWith("settings.", StringComparison.Ordinal)) &&
                changes.Any(c => c.ComponentId == firstId && c.PropertyPath.StartsWith("values", StringComparison.Ordinal)),
                "Вложенные поля или массив пропущены.");
            Check(string.IsNullOrEmpty(speed.Problem) && string.IsNullOrEmpty(reference.Problem) &&
                string.IsNullOrEmpty(position.Problem) && string.IsNullOrEmpty(prefabSpeed.Problem) &&
                string.IsNullOrEmpty(otherSpeed.Problem) && string.IsNullOrEmpty(trigger.Problem),
                "Доступные изменения помечены недоступными.");
            Check(string.IsNullOrEmpty(duplicateSpeed.Problem) && string.IsNullOrEmpty(health.Problem),
                "Обычные поля недоступны для выбора.");
            var runtimeReference = changes.FirstOrDefault(c => c.ComponentId == secondId && c.PropertyPath == "link");
            Check(runtimeReference == null || !string.IsNullOrEmpty(runtimeReference.Problem),
                "Ссылка на временный объект доступна для сохранения.");

            // Сохраняем ссылку на исчезающий объект, затем имитируем остановку игры.
            first.link = victim;
            var disappearingReference = Find(PlayModeChangeSession.Compare(baseline), firstId, "link");
            first.speed = 3; first.health = 100; first.link = null;
            first.settings = new Stage043Fixture.Settings { multiplier = 1 }; first.values.RemoveAt(2);
            second.speed = 3; second.link = null; other.speed = 3; collider.isTrigger = false;
            root.transform.localPosition = Vector3.zero; prefabComponent.speed = 3;
            string victimObjectId = Id(victim.gameObject);
            Object.DestroyImmediate(spawned.gameObject); Object.DestroyImmediate(victim.gameObject);
            var missing = PlayModeChangeSession.Compare(baseline).SingleOrDefault(c =>
                c.ObjectId == victimObjectId && c.PropertyPath == "@structure.missing");
            Check(missing != null && !string.IsNullOrEmpty(missing.Problem), "Исчезнувший объект не показан как недоступный.");

            // Применяем лишь выбранные поля и проверяем единую отмену.
            Undo.IncrementCurrentGroup();
            PlayModeChangeSession.ApplyChanges(new[] { speed, reference, position, prefabSpeed, otherSpeed, trigger });
            Check(first.speed == 9 && first.link == target && root.transform.localPosition == new Vector3(3, 4, 5) &&
                prefabComponent.speed == 11 && other.speed == 6 && collider.isTrigger, "Выбранные изменения не применены.");
            Check(first.health == 100 && second.speed == 3 && first.settings.multiplier == 1 && first.values.Count == 2,
                "Изменились невыбранные данные.");
            Check(PrefabUtility.GetPropertyModifications(instance)?.Any(m => m.propertyPath == "speed") == true,
                "Не записано переопределение префаба.");
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Check(first.speed == 3 && first.link == null && root.transform.localPosition == Vector3.zero &&
                prefabComponent.speed == 3 && other.speed == 3 && !collider.isTrigger, "Undo не восстановил значения.");
            Undo.PerformRedo();
            Check(first.speed == 9 && first.link == target && prefabComponent.speed == 11 && other.speed == 6 && collider.isTrigger,
                "Redo не восстановил значения и ссылки.");

            Undo.IncrementCurrentGroup();
            PlayModeChangeSession.ApplyChanges(new[] { nested, array });
            Check(first.settings.multiplier == 5 && first.values.SequenceEqual(new[] { 2, 4, 8 }),
                "Вложенные поля или массив не восстановлены.");
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Check(first.settings.multiplier == 1 && first.values.SequenceEqual(new[] { 2, 4 }),
                "Undo не восстановил вложенные данные.");

            Undo.IncrementCurrentGroup();
            PlayModeChangeSession.ApplyChanges(new[] { element });
            Check(first.values.SequenceEqual(new[] { 12, 4 }), "Выбор элемента изменил соседний элемент массива.");
            Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
            Check(first.values.SequenceEqual(new[] { 2, 4 }), "Undo элемента массива не восстановил исходные данные.");
            CheckRect(baseline, rect, rectId);

            // Конфликт и устаревшие ссылки не должны перезаписывать текущие значения.
            first.health = 42;
            PlayModeChangeSession.ApplyChanges(new[] { health, disappearingReference, victimChange });
            Check(first.health == 42 && first.link == target && root != null,
                "Конфликт или исчезнувшая ссылка перезаписали сцену.");
            string targetId = Id(target);
            Check(EditorSceneManager.SaveScene(a) && EditorSceneManager.SaveScene(b), "Не удалось сохранить тестовые сцены.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            a = EditorSceneManager.OpenScene(folder + "/First.unity", OpenSceneMode.Additive);
            b = EditorSceneManager.OpenScene(folder + "/Second.unity", OpenSceneMode.Additive);
            var reloaded = Resolve<Stage043Fixture>(firstId);
            var reloadedPrefab = Resolve<Stage043Fixture>(prefabId);
            var reloadedOther = Resolve<Stage043Fixture>(otherId);
            Check(reloaded != null && reloaded.speed == 9 && reloaded.link == Resolve<GameObject>(targetId) &&
                reloaded.transform.localPosition == new Vector3(3, 4, 5) && reloadedPrefab != null &&
                reloadedPrefab.speed == 11 && reloadedOther != null && reloadedOther.speed == 6,
                "После повторного открытия потерялись значения или ссылки.");
            Debug.Log("STAGE043 PASS");
        }
        finally
        {
            // Проверочный проект изолирован. Оставляем открытую сцену перед удалением файлов теста.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Удаляем исключительно папку этого запуска.
            if (AssetDatabase.GUIDToAssetPath(folderGuid) == folder) AssetDatabase.DeleteAsset(folder);
        }
    }
}
#endif
