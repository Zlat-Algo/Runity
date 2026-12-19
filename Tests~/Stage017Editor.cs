#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class Stage017Editor
{
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    const string Folder = "Assets/__Runity017";
    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    static object Call(object obj, string name, params object[] args) =>
        obj.GetType().GetMethod(name, Hidden).Invoke(obj, args);
    static T Get<T>(object obj, string name) => (T)obj.GetType().GetField(name, Hidden).GetValue(obj);
    static void Set(object obj, string name, object value) => obj.GetType().GetField(name, Hidden).SetValue(obj, value);

    static void WaterAndWind()
    {
        var go = new GameObject("Вода");
        go.AddComponent<BoxCollider>().isTrigger = true;
        var water = go.AddComponent<Вода>();
        Check(water.режимПереноса == РежимПереносаВоды.ПоНаправлениюВолн, "Режим новой воды");
        water.направлениеВолн = Vector3.forward;
        water.скоростьПереноса = 3;
        water.скоростьВолн = 0;
        Check(((Vector3)water.течение - Vector3.forward * 3).sqrMagnitude < .0001f, "Скорость переноса независима от волн");
        water.режимПереноса = РежимПереносаВоды.Отключён;
        Check(((Vector3)water.течение).sqrMagnitude == 0, "Отключение переноса");
        water.течение = new Vector3(2, 0, -1);
        Check(water.режимПереноса == РежимПереносаВоды.НезависимоеНаправление &&
            ((Vector3)water.течение - new Vector3(2, 0, -1)).sqrMagnitude < .0001f, "Старый API");
        var wind = new GameObject("Ветер").AddComponent<Ветер>();
        wind.направление = new Vector3(1, .2f, 1);
        wind.скорость = 7;
        string scenePath = Folder + "/Старая.unity";
        Check(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), scenePath), "Сохранение сцены");
        string yaml = File.ReadAllText(scenePath);
        yaml = Regex.Replace(yaml, @"(?m)^  _(режимПереноса|скоростьПереноса|направлениеПереноса|версияПереноса|смещатьВолныПереносом):[^\r\n]*\r?\n", "");
        File.WriteAllText(scenePath, yaml);
        AssetDatabase.ImportAsset(scenePath, ImportAssetOptions.ForceUpdate);
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        water = GameObject.Find("Вода").GetComponent<Вода>();
        wind = GameObject.Find("Ветер").GetComponent<Ветер>();
        Check(water.режимПереноса == РежимПереносаВоды.НезависимоеНаправление &&
            ((Vector3)water.течение - new Vector3(2, 0, -1)).sqrMagnitude < .0001f, "Миграция старой сцены");
        Check(Mathf.Abs((float)wind.скорость - 7) < .001f && ((Vector3)wind.направление).y > 0, "Старый ветер");
        var prefab = PrefabUtility.SaveAsPrefabAsset(water.gameObject, Folder + "/Вода.prefab");
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var instanceWater = instance.GetComponent<Вода>();
        instanceWater.режимПереноса = РежимПереносаВоды.Отключён;
        PrefabUtility.RecordPrefabInstancePropertyModifications(instanceWater);
        Check(PrefabUtility.HasPrefabInstanceAnyOverrides(instance, false), "Переопределение префаба");
        var second = new GameObject("Вторая вода").AddComponent<Вода>();
        var inspector = UnityEditor.Editor.CreateEditor(new Object[] { instanceWater, second });
        try
        {
            var change = inspector.GetType().BaseType.GetMethod("ИзменитьИзИнспектора", Hidden);
            Check(change != null, "Общий механизм инспектора");
            change.Invoke(inspector, new object[] { "Скорость переноса", (Action<Вода>)(w => w.скоростьПереноса = 4) });
            Undo.FlushUndoRecordObjects();
            Check(Mathf.Abs((float)instanceWater.скоростьПереноса - 4) < .001f &&
                Mathf.Abs((float)second.скоростьПереноса - 4) < .001f, "Несколько объектов");
            Undo.PerformUndo();
            Check(Mathf.Abs((float)second.скоростьПереноса) < .001f, "Отмена инспектора");
        }
        finally { Object.DestroyImmediate(inspector); }
    }

    static void Menus()
    {
        var type = typeof(EditorApplication).Assembly.GetType("UnityEditor.Unsupported");
        var method = type?.GetMethod("GetSubmenus", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
            null, new[] { typeof(string) }, null);
        var items = method?.Invoke(null, new object[] { "Assets/Runity" }) as string[];
        var images = method?.Invoke(null, new object[] { "Assets/Runity/Изображения" }) as string[];
        Check(images != null && images.Any(p => p.EndsWith("Создать атлас")), "Меню изображений");
        Check(items != null, "Меню Runity");
        Check(!items.Any(p => p.Contains("Runity/Создать/") || p.Contains("Runity/Действия/")), "Группы меню");
        int предыдущий = -1;
        foreach (string группа in new[] { "Сцены", "Материалы", "Игровые данные", "Изображения", "Анимация", "Звук", "Персонажи", "Настройки" })
        {
            int индекс = Array.FindIndex(items, p => p.Contains("Runity/" + группа + "/"));
            Check(индекс > предыдущий, "Порядок группы " + группа);
            предыдущий = индекс;
        }
    }

    static void ImageProject()
    {
        var window = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            window.Новая(4, 3);
            Call(window, "ДобавитьСлой", false);
            Call(window, "ДобавитьКадр");
            var pixels = Get<Color32[]>(window, "пиксели");
            pixels[0] = new Color32(20, 40, 60, 128);
            Get<System.Collections.Generic.List<КадрАнимации>>(window, "кадрыПроекта")[1].длительность = .37f;
            var layers = Get<System.Collections.IList>(window, "слои");
            object layer = layers[1];
            layer.GetType().GetField("имя").SetValue(layer, "Блики");
            layer.GetType().GetField("виден").SetValue(layer, false);
            layer.GetType().GetField("прозрачность").SetValue(layer, .42f);
            Call(window, "ЗаписатьИзображение", Folder + "/Анимация.png", true);
            Call(window, "ДобавитьКадр");
            Call(window, "Отменить");
            Check(Get<System.Collections.Generic.List<КадрАнимации>>(window, "кадрыПроекта").Count == 2, "Отмена кадра");
            Call(window, "Повторить");
            Check(Get<System.Collections.Generic.List<КадрАнимации>>(window, "кадрыПроекта").Count == 3, "Повтор кадра");
            window.DiscardChanges();
            Call(window, "ЗагрузитьАссет", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Анимация.png"));
            Check(Get<System.Collections.Generic.List<КадрАнимации>>(window, "кадрыПроекта").Count == 2, "Повторное открытие кадров");
            Check(Mathf.Abs(Get<System.Collections.Generic.List<КадрАнимации>>(window, "кадрыПроекта")[1].длительность - .37f) < .001f, "Длительность кадра");
            layer = Get<System.Collections.IList>(window, "слои")[1];
            Check((string)layer.GetType().GetField("имя").GetValue(layer) == "Блики" &&
                !(bool)layer.GetType().GetField("виден").GetValue(layer) &&
                Mathf.Abs((float)layer.GetType().GetField("прозрачность").GetValue(layer) - .42f) < .001f, "Свойства слоя");
            Call(window, "ВыбратьКадрИСлой", 1, 1);
            Check(Get<Color32[]>(window, "пиксели")[0].Equals(new Color32(20, 40, 60, 128)), "Пиксели слоя и кадра");
            Call(window, "ДобавитьСлой", true);
            Call(window, "Отменить");
            Check(((System.Collections.ICollection)Get<object>(window, "слои")).Count == 2, "Отмена слоя");
        }
        finally { Object.DestroyImmediate(window); }
    }

    public static void Run()
    {
        try
        {
            Check(Application.isBatchMode, "Запускайте в отдельном проверочном проекте");
            Check(!AssetDatabase.IsValidFolder(Folder), "Проверочная папка уже существует");
            AssetDatabase.CreateFolder("Assets", "__Runity017");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            WaterAndWind();
            Menus();
            ImageProject();
            AssetDatabase.DeleteAsset(Folder);
            Debug.Log("RUNITY_STAGE017_PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
#endif
