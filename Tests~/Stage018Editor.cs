#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage018Editor
{
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    const string Folder = "Assets/__Runity018";
    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    static object Call(object obj, string name, params object[] args) =>
        obj.GetType().GetMethod(name, Hidden).Invoke(obj, args);
    static T Get<T>(object obj, string name) => (T)obj.GetType().GetField(name, Hidden).GetValue(obj);
    static void Set(object obj, string name, object value) => obj.GetType().GetField(name, Hidden).SetValue(obj, value);

    static void Images()
    {
        var window = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            window.Новая(6, 5);
            Check(!(bool)Call(window, "НуженПроект"), "Один слой сохраняется в PNG");
            Set(window, "путь", Folder + "/Plain.png");
            Get<Color32[]>(window, "пиксели")[7] = new Color32(255, 0, 0, 255);
            Check((bool)Call(window, "Сохранить", false), "Сохранение PNG");
            Check(File.Exists(Folder + "/Plain.png") && !File.Exists(Folder + "/Plain.runityimage.json"), "Формат PNG");
            Get<Color32[]>(window, "пиксели")[7] = new Color32(0, 255, 0, 255);
            Check((bool)Call(window, "Сохранить", false), "Повторная запись PNG");

            Call(window, "ДобавитьСлой", false);
            Call(window, "ДобавитьКадр");
            Check((bool)Call(window, "НуженПроект"), "Слои и кадры требуют проекта");
            var layers = Get<IList>(window, "слои");
            object hidden = layers[1];
            hidden.GetType().GetField("виден").SetValue(hidden, false);
            Get<Color32[]>(window, "пиксели")[4 * 6 + 5] = new Color32(0, 0, 255, 255);
            Call(window, "ВыбратьКадрИСлой", 0, 0);
            var bounds = (RectInt)Call(window, "ГраницыСодержимого");
            Check(bounds == new RectInt(1, 1, 5, 4), "Границы всех слоёв и кадров, включая скрытые");
            Call(window, "ОбрезатьПустое");
            Check(Get<int>(window, "ш") == 5 && Get<int>(window, "в") == 4, "Размер после обрезки");
            Call(window, "ВыбратьКадрИСлой", 1, 1);
            Check(Get<Color32[]>(window, "пиксели")[19].b == 255, "Скрытый кадр сохранён при обрезке");
            Call(window, "Отменить");
            Check(Get<int>(window, "ш") == 6 && Get<int>(window, "в") == 5, "Отмена обрезки");

            Call(window, "ВыбратьКадрИСлой", 0, 1);
            Get<Color32[]>(window, "пиксели")[7] = new Color32(0, 0, 255, 128);
            hidden = Get<IList>(window, "слои")[1];
            hidden.GetType().GetField("виден").SetValue(hidden, true);
            var merged = (Color32[])Call(window, "СобратьКадр", 0, false);
            var sampled = (Color32)Call(window, "ЦветКадра", 0, 7);
            Check(sampled.Equals(merged[7]) && sampled.g > 0 && sampled.b > 0, "Пипетка берёт объединённый цвет");
            Set(window, "играет", true);
            Set(window, "кадрПросмотра", 1);
            Call(window, "ОстановитьПросмотр");
            Check(!Get<bool>(window, "играет") && Get<int>(window, "кадр") == 1, "Остановка выбирает показанный кадр");
            Call(window, "Запомнить");
            Get<Color32[]>(window, "пиксели")[0] = new Color32(255, 255, 0, 255);
            Call(window, "Отменить");
            Check(Get<Color32[]>(window, "пиксели")[0].a == 0, "Отмена редактирования после просмотра");

            Set(window, "путьПроекта", Folder + "/Layers.runityimage.json");
            Check((bool)Call(window, "Сохранить", false), "Сохранение редактируемого проекта");
            Check(File.Exists(Folder + "/Layers.runityimage.json") && File.Exists(Folder + "/Layers.runityimage.png"), "Файлы проекта");
            Call(window, "ЗаписатьКадры", Folder + "/Animation.png");
            var sprites = AssetDatabase.LoadAllAssetsAtPath(Folder + "/Animation.png").OfType<Sprite>().OrderBy(s => s.name).ToArray();
            Check(sprites.Length == 2 && sprites[0].name == "Кадр_001" && sprites[1].name == "Кадр_002", "Нарезка кадров Unity");
            Check(sprites[0].rect == new Rect(0, 0, 6, 5) && sprites[1].rect == new Rect(6, 0, 6, 5), "Области спрайтов");
            Check(File.Exists(Folder + "/Animation.frames.json"), "Длительности атласа");
            Check((AssetImporter.GetAtPath(Folder + "/Animation.png") as TextureImporter).spriteImportMode == SpriteImportMode.Multiple, "Режим Multiple");
        }
        finally { Object.DestroyImmediate(window); }
    }

    static void WindAndMenus()
    {
        var go = new GameObject("Ветер");
        try
        {
            go.transform.rotation = Quaternion.Euler(12, 35, 8);
            var wind = go.AddComponent<Ветер>();
            wind.направление = new Vector3(1, 0, 1);
            wind.наклон = 35;
            Vector3 direction = wind.направление;
            Check(Mathf.Abs((float)wind.наклон - 35) < .01f && direction.x > 0 && direction.z > 0, "Наклон сохраняет азимут");
            wind.наклон = -90;
            wind.наклон = 0;
            direction = wind.направление;
            Check(direction.x > .6f && direction.z > .6f, "Азимут сохраняется у вертикали");
            var menuType = typeof(EditorApplication).Assembly.GetType("UnityEditor.Unsupported");
            var method = menuType.GetMethod("GetSubmenus", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                null, new[] { typeof(string) }, null);
            var items = (string[])method.Invoke(null, new object[] { "GameObject/Runity" });
            Check(items.Any(p => p.EndsWith("Интерфейс/Основа/Экран загрузки")), "Меню экрана загрузки");
            var methodMan = typeof(МанекенRunity).GetMethod("СоздатьМанекена2", BindingFlags.Static | BindingFlags.NonPublic);
            var item = methodMan.GetCustomAttributes(typeof(MenuItem), false).Cast<MenuItem>().Single();
            Check(item.priority == -400, "Приоритет манекена");
        }
        finally { Object.DestroyImmediate(go); }
    }

    public static void Run()
    {
        try
        {
            Check(Application.isBatchMode && Application.dataPath.Contains("Runity-1134"), "Нужен отдельный проверочный проект");
            Check(!AssetDatabase.IsValidFolder(Folder), "Проверочная папка уже существует");
            AssetDatabase.CreateFolder("Assets", "__Runity018");
            Images();
            WindAndMenus();
            Debug.Log("RUNITY_STAGE018_EDITOR_PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
#endif
