#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class Stage015Editor
{
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const string Folder = "Assets/__Runity015Verification";
    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static void Parent(GameObject obj, GameObject parent) =>
        typeof(RunityCustomObjects).GetMethod("РазместитьВИерархии", Static).Invoke(null, new object[] { obj, parent });

    static void SetBoat(UnityEditor.Editor editor, float value)
    {
        MethodInfo method = editor.GetType().BaseType.GetMethod("ИзменитьИзИнспектора", Hidden);
        Check(method != null, "Общий механизм записи инспектора");
        method.Invoke(editor, new object[] { "Тяга", new Action<Лодка>(b => b.тяга = value) });
        Undo.FlushUndoRecordObjects();
    }

    static void SceneAndInspector()
    {
        AssetDatabase.CreateFolder("Assets", "__Runity015Verification");
        string scenePath = Folder + "/Сцена.unity", prefabPath = Folder + "/Лодка.prefab";
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var parent = new GameObject("Родитель");
        parent.transform.SetPositionAndRotation(new Vector3(3, 4, 5), Quaternion.Euler(0, 40, 0));
        parent.transform.localScale = new Vector3(2, 3, 4);
        var create = typeof(RunityCustomObjects).GetMethod("Пустой", Static);
        create.Invoke(null, new object[] { new MenuCommand(parent) });
        var child = Selection.activeGameObject;
        Check(child.transform.parent == parent.transform && child.transform.localPosition == Vector3.zero &&
            child.transform.localRotation == Quaternion.identity, "Контекстное создание и выравнивание");
        Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
        Check(child == null, "Отмена создания");
        Undo.PerformRedo();
        Check(parent.transform.childCount == 1, "Повтор создания");
        Selection.activeGameObject = null;
        Check(EditorApplication.ExecuteMenuItem("GameObject/Runity/Пустой объект"), "Верхнее меню");
        Check(Selection.activeGameObject != null && Selection.activeTransform.parent == null, "Корень без контекста");
        var boat = new GameObject("Лодка");
        boat.AddComponent<BoxCollider>();
        var component = boat.AddComponent<Лодка>();
        var editor = UnityEditor.Editor.CreateEditor(component);
        try { SetBoat(editor, 6200); } finally { Object.DestroyImmediate(editor); }
        Check(Mathf.Abs((float)component.тяга - 6200) < .001f, "Редактирование лодки без оригинала Unity");
        Check(EditorSceneManager.SaveScene(scene, scenePath), "Сохранение сцены");
        scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        boat = GameObject.Find("Лодка");
        component = boat.GetComponent<Лодка>();
        Check(Mathf.Abs((float)component.тяга - 6200) < .001f, "Параметр сохранён в сцене");
        var prefab = PrefabUtility.SaveAsPrefabAsset(boat, prefabPath);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        component = instance.GetComponent<Лодка>();
        editor = UnityEditor.Editor.CreateEditor(component);
        try { SetBoat(editor, 7800); } finally { Object.DestroyImmediate(editor); }
        Check(PrefabUtility.HasPrefabInstanceAnyOverrides(instance, false), "Изменение экземпляра записано как override");
        Check(EditorSceneManager.SaveScene(scene), "Сохранение экземпляра");
        scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        var roots = scene.GetRootGameObjects();
        Check(roots.Any(g => g.GetComponent<Лодка>() != null && Mathf.Abs((float)g.GetComponent<Лодка>().тяга - 7800) < .001f),
            "Параметр экземпляра сохранён");
        var stage = PrefabStageUtility.OpenPrefab(prefabPath);
        var nested = new GameObject("Дочерний в префабе");
        Parent(nested, stage.prefabContentsRoot);
        Check(nested.transform.parent == stage.prefabContentsRoot.transform && nested.scene == stage.scene, "Prefab Mode");
        StageUtility.GoToMainStage();
        Scene additive = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var context = new GameObject("Контекст второй сцены");
        SceneManager.MoveGameObjectToScene(context, additive);
        var created = new GameObject("Дочерний второй сцены");
        Parent(created, context);
        Check(created.scene == additive && created.transform.parent == context.transform, "Аддитивная сцена");
        typeof(RunityCustomObjects).GetMethod("СоздатьКнопку", Static).Invoke(null, new object[] { new MenuCommand(context) });
        var button = Selection.activeGameObject;
        Check(button.scene == additive && button.GetComponentInParent<Canvas>() != null, "Кнопка в холсте нужной сцены");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
    }

    static void Inspect()
    {
        var sb = new StringBuilder();
        var assembly = typeof(RunityComponent).Assembly;
        Type help = assembly.GetType("Справка");
        MethodInfo get = help.GetMethod("Получить", Static);
        FieldInfo desc = get.ReturnType.GetField("описание");
        MethodInfo describe = help.GetMethod("Описание", Static, null, new[] { typeof(Type), typeof(string) }, null);
        int types = 0, missingTypes = 0, properties = 0, missing = 0, icons = 0, noIcons = 0;
        foreach (Type t in TypeCache.GetTypesDerivedFrom<RunityComponent>().Where(t => !t.IsAbstract).OrderBy(t => t.Name))
        {
            types++;
            var section = get.Invoke(null, new object[] { t });
            if (string.IsNullOrWhiteSpace((string)desc.GetValue(section))) { missingTypes++; sb.AppendLine("Нет описания компонента: " + t.Name); }
            foreach (var p in t.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                if (!p.CanRead || !p.CanWrite || p.GetIndexParameters().Length != 0) continue;
                properties++;
                if (string.IsNullOrWhiteSpace((string)describe.Invoke(null, new object[] { t, p.Name })))
                { missing++; sb.AppendLine("Нет подсказки: " + t.Name + "." + p.Name); }
            }
        }
        foreach (string guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Packages/com.zlatalgo.runity/Runtime/Scripts/Компоненты", "Packages/com.zlatalgo.runity/Runtime/Scripts/Сеть" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            Type type = script != null ? script.GetClass() : null;
            if (type == null || !typeof(RunityComponent).IsAssignableFrom(type) || type.IsAbstract) continue;
            icons++;
            var importer = AssetImporter.GetAtPath(path) as MonoImporter;
            Texture2D icon = importer != null ? importer.GetIcon() : null;
            if (icon == null) { noIcons++; sb.AppendLine("Нет импортированной иконки: " + type.Name); }
            if (type == typeof(Лодка) || type == typeof(Ветер) || type == typeof(Вода))
                sb.AppendLine($"Иконка {type.Name}: {icon?.name ?? "нет"}, GUI={EditorGUIUtility.GetIconForObject(script)?.name ?? "нет"}");
        }
        sb.Insert(0, $"Компоненты={types}, без описания={missingTypes}, свойства={properties}, без подсказки={missing}, скрипты={icons}, без иконки={noIcons}\n");
        Type unsupported = typeof(EditorApplication).Assembly.GetType("UnityEditor.Unsupported");
        MethodInfo menus = unsupported?.GetMethod("GetSubmenus", Static, null, new[] { typeof(string) }, null);
        foreach (string root in new[] { "GameObject/Runity", "Assets/Create/Runity", "Assets/Runity" })
        {
            string[] items = menus?.Invoke(null, new object[] { root }) as string[];
            sb.AppendLine($"Меню {root}: {items?.Length ?? -1}");
            if (items != null) foreach (string item in items) sb.AppendLine(item);
        }
        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../stage015-audit.txt")), sb.ToString());
        Check(icons > 0 && noIcons == 0, "Unity не импортировала все иконки компонентов");
        if (menus != null)
        {
            var assets = menus.Invoke(null, new object[] { "Assets/Runity" }) as string[];
            Check(assets != null && assets.Any(x => x.Contains("Создать/Скрипт")) &&
                assets.Any(x => x.Contains("Создать/Сцены/Сцена")) && assets.Any(x => x.Contains("Действия/Изображения/Редактировать")),
                "Создание и действия в одном контекстном меню");
            var hierarchy = menus.Invoke(null, new object[] { "GameObject/Runity" }) as string[];
            Check(hierarchy != null && hierarchy.Any(x => x.Contains("Эффекты/Источник звука")) &&
                !hierarchy.Any(x => x.Contains("Звук/Источник звука")), "Источник звука в эффектах");
        }
        var listener = new GameObject("Проверка слушателя").AddComponent<СлушательЗвука>();
        var listenerEditor = UnityEditor.Editor.CreateEditor(listener);
        try
        {
            var method = listenerEditor.GetType().BaseType.GetMethod("ЕстьНастройкаUnity", Static);
            using (var serialized = new SerializedObject(listener.GetComponent<AudioListener>()))
            {
                var property = serialized.GetIterator();
                for (bool valid = property.NextVisible(true); valid; valid = property.NextVisible(false))
                    Check(!(bool)method.Invoke(null, new object[] { property, "AudioListener", new HashSet<string>() }),
                        "У слушателя нет дополнительных настроек: " + property.name);
            }
        }
        finally { Object.DestroyImmediate(listenerEditor); Object.DestroyImmediate(listener.gameObject); }

    }

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("Runity-1131-Verification-"))
            throw new InvalidOperationException("Нужен отдельный проверочный проект.");
        try
        {
            SceneAndInspector();
            Inspect();
            Debug.Log("PASS Runity 015 Editor");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(Folder);
        }
    }
}
#endif
