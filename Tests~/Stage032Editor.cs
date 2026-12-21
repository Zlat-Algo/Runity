#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class Stage032Editor
{
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    const BindingFlags Methods = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception("Stage032: " + message);
    }
    static T Get<T>(object o, string name) => (T)o.GetType().GetField(name, Fields).GetValue(o);
    static void Set(object o, string name, object value) => o.GetType().GetField(name, Fields).SetValue(o, value);
    static object Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Methods).Invoke(o, args);
    static object Kind(string name) => Enum.Parse(typeof(РедакторКартинок).GetNestedType("ВыборШкалы", BindingFlags.NonPublic), name);

    static void Stroke(РедакторКартинок window, int x, int y, Color color)
    {
        var pixels = Get<Color32[]>(window, "пиксели");
        Call(window, "Запомнить");
        Set(window, "доДействия", pixels.Clone());
        Set(window, "покрытие", new float[pixels.Length]);
        Set(window, "цветДействия", color);
        Set(window, "инструмент", ИнструментКартинки.Карандаш);
        Set(window, "размер", 1f);
        Set(window, "непрозрачность", 1f);
        Call(window, "Штамп", new Vector2(x + .5f, y + .5f));
        Call(window, "ПрименитьПокрытие");
    }
    static void SharedPalette(РедакторКартинок window)
    {
        const string path = "Assets/__Runity032Palette.asset";
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "нужен проверочный проект");
        Check(AssetDatabase.LoadMainAssetAtPath(path) == null && !System.IO.File.Exists(path), "путь палитры занят");
        var asset = ScriptableObject.CreateInstance<ПалитраRunity>();
        bool created = false;
        try
        {
            AssetDatabase.CreateAsset(asset, path); created = true;
            Set(window, "общаяПалитра", asset);
            Call(window, "ИзменитьПалитру", (Action)(() => asset.цвета.Add(Color.magenta)));
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var loaded = AssetDatabase.LoadAssetAtPath<ПалитраRunity>(path);
            Check(loaded != null && loaded.цвета.Count == 1 && loaded.цвета[0] == Color.magenta, "общая палитра сохранена");
        }
        finally
        {
            Set(window, "общаяПалитра", null);
            if (created) AssetDatabase.DeleteAsset(path); else UnityEngine.Object.DestroyImmediate(asset);
        }
    }
    public static void Run()
    {
        checks = 0;
        var window = ScriptableObject.CreateInstance<РедакторКартинок>();
        var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
        try
        {
            Call(window, "ВыбратьИнструмент", ИнструментКартинки.Карандаш);
            Set(window, "размер", 3f);
            Call(window, "ВыбратьИнструмент", ИнструментКартинки.Кисть);
            Call(window, "ВыбратьИнструмент", ИнструментКартинки.Карандаш);
            Check(Mathf.Approximately(Get<float>(window, "размер"), 3), "настройки инструментов независимы");
            window.Новая(8, 8);
            Set(window, "целевойАссет", animation);
            Stroke(window, 2, 3, Color.red);
            Check(Get<Color32[]>(window, "пиксели")[26].r == 255, "рисование карандашом");
            Call(window, "Отменить");
            Check(Get<Color32[]>(window, "пиксели")[26].a == 0, "отмена");
            Call(window, "Повторить");
            Check(Get<Color32[]>(window, "пиксели")[26].r == 255, "повтор");
            Call(window, "ДобавитьСлой", false);
            Call(window, "ДобавитьКадр");
            int layer = Get<int>(window, "слой"), frame = Get<int>(window, "кадр");
            Call(window, "ПереключитьПросмотр");
            Check(Get<bool>(window, "играет"), "предпросмотр включён");
            Set(window, "следующийКадр", -1d);
            Call(window, "ОбновитьПроигрывание");
            Check(Get<int>(window, "слой") == layer && Get<int>(window, "кадр") == frame, "воспроизведение не меняет холст");
            Call(window, "ОстановитьПросмотр");
            Stroke(window, 1, 1, Color.green);
            Check(!Get<bool>(window, "играет") && Get<Color32[]>(window, "пиксели")[9].g == 255, "рисование после остановки");
            Set(window, "повторКартинки", ПовторКартинки.ПоXY);
            object[] coordinates = { -1, 8, 0 };
            Check((bool)typeof(РедакторКартинок).GetMethod("КоординатыПикселя", Methods).Invoke(window, coordinates) && (int)coordinates[2] == 7, "бесшовные координаты");
            var pixels = Get<Color32[]>(window, "пиксели");
            Call(window, "Запомнить");
            Set(window, "доДействия", pixels.Clone()); Set(window, "покрытие", new float[pixels.Length]);
            Set(window, "цветДействия", Color.blue); Set(window, "размер", 3f);
            Call(window, "Штамп", new Vector2(.5f, .5f)); Call(window, "ПрименитьПокрытие");
            Check(pixels[7].b > 0 && pixels[56].b > 0 && pixels[63].b > 0, "мазок проходит через обе границы");
            var preview = (Texture2D)Call(window, "ОбновитьТекстуруПросмотра", Get<int>(window, "кадр"));
            Check(preview.width == 8 && preview.height == 8 && preview.GetPixels32().Any(c => c.b > 0), "предпросмотр обновлён");
            var colors = (List<Color>)Call(window, "ИзвлечьПалитру", new Color32[] {
                new Color32(255, 0, 0, 255), new Color32(255, 0, 0, 255), new Color32(0, 0, 255, 255), default }, 8);
            Check(colors.Count == 2 && ((Color32)colors[0]).r == 255, "извлечение палитры");
            SharedPalette(window);
            var order = (List<int>)Call(window, "ПорядокПеремещения", 6, new[] { 1, 3 }, 6);
            Check(order.SequenceEqual(new[] { 0, 2, 4, 5, 1, 3 }), "перемещение нескольких элементов");
            string activeId = Get<List<КадрАнимации>>(window, "кадрыПроекта")[Get<int>(window, "кадр")].идентификатор;
            Call(window, "ПереставитьШкалу", Kind("Кадры"), new[] { 0 }, 2);
            Check(Get<List<КадрАнимации>>(window, "кадрыПроекта")[Get<int>(window, "кадр")].идентификатор == activeId, "активный кадр следует за перестановкой");
            Call(window, "ИзменитьВыборШкалы", Kind("Кадры"), new[] { 0, 1 }, true);
            Check(Get<List<КадрАнимации>>(window, "кадрыПроекта").Count == 4, "дублирование нескольких кадров");
            Call(window, "ИзменитьВыборШкалы", Kind("Кадры"), new[] { 1, 3 }, false);
            Check(Get<List<КадрАнимации>>(window, "кадрыПроекта").Count == 2, "удаление нескольких кадров");
            Call(window, "Отменить");
            Check(Get<List<КадрАнимации>>(window, "кадрыПроекта").Count == 4, "отмена изменения шкалы");
            Call(window, "ВыбратьНаШкале", 0, 0, Kind("Ячейки"), false, false);
            Call(window, "ВыбратьНаШкале", 1, 1, Kind("Ячейки"), true, false);
            Check(Get<HashSet<Vector2Int>>(window, "выбранныеЯчейки").Count == 4, "диапазон ячеек");
            Debug.Log("RUNITY_STAGE032_CHECKS_PASSED " + checks);
        }
        finally { UnityEngine.Object.DestroyImmediate(window); UnityEngine.Object.DestroyImmediate(animation); }
    }
}
#endif
