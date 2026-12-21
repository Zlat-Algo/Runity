#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage035ImageState
{
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    static void Near(float value, float expected, string message)
    {
        Check(Mathf.Abs(value - expected) < .008f, message + " " + value);
    }
    static FieldInfo Field(object o, string name) => o.GetType().GetField(name, Instance)
        ?? throw new MissingFieldException(name);
    static object Get(object o, string name) => Field(o, name).GetValue(o);
    static void Set(object o, string name, object value) => Field(o, name).SetValue(o, value);
    static object Call(object o, string name, params object[] args) =>
        (o.GetType().GetMethod(name, Instance) ?? throw new MissingMethodException(name)).Invoke(o, args);
    static Color Normalize(object o, Color color) => (Color)Call(o, "ПривестиЦвет", color);

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"),
            "Нужен отдельный проверочный проект в RunityTemp.");
        var editor = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            editor.Новая(4, 4);
            Set(editor, "режимКартинки", РежимРедактораИзображений.Цвет);
            var parse = typeof(РедакторКартинок).GetMethod("ПопробоватьHex", Static);
            Check(parse != null, "HEX parser");
            object[] hex = { " 12345678 ", null };
            Check((bool)parse.Invoke(null, hex), "HEX без #");
            Color parsed = (Color)hex[1];
            Near(parsed.r, 0x12 / 255f, "HEX R");
            Near(parsed.a, 0x78 / 255f, "HEX alpha");
            hex = new object[] { "#xyz", null };
            Check(!(bool)parse.Invoke(null, hex), "Некорректный HEX");
            Color rgb = Normalize(editor, new Color(.2f, .4f, .8f, .3f));
            Near(rgb.b, .8f, "Цветовой режим");
            foreach (var mode in new[] { РежимРедактораИзображений.Серый, РежимРедактораИзображений.Высота, РежимРедактораИзображений.Маска })
            {
                Set(editor, "режимКартинки", mode);
                Color gray = Normalize(editor, new Color(1, 0, 0, .3f));
                Near(gray.r, gray.g, "Яркость R/G");
                Near(gray.g, gray.b, "Яркость G/B");
                Near(gray.a, .3f, "Альфа яркости");
            }
            Set(editor, "режимКартинки", РежимРедактораИзображений.Нормали);
            Set(editor, "просмотрНормалейИзВысот", false);
            Color normal = Normalize(editor, new Color(.9f, .6f, .7f, .25f));
            Vector3 n = new Vector3(normal.r * 2 - 1, normal.g * 2 - 1, normal.b * 2 - 1);
            Near(n.magnitude, 1, "Нормаль единичной длины");
            Near(normal.a, .25f, "Альфа нормали");
            Check(n.x > n.y && n.z > 0, "Направление нормали");

            Set(editor, "режимКартинки", РежимРедактораИзображений.Цвет);
            var history = (IList)Get(editor, "историяЦветов");
            history.Clear();
            var active = typeof(РедакторКартинок).GetProperty("АктивныйЦвет", Instance);
            for (int i = 0; i <= 20; i++) active.SetValue(editor, new Color(i / 20f, 0, 0));
            Check(history.Count == 0, "Изменение цвета не должно заполнять историю");
            active.SetValue(editor, Color.red);
            Set(editor, "инструмент", ИнструментКартинки.Кисть);
            Set(editor, "размер", 1f);
            Set(editor, "жёсткость", 1f);
            Set(editor, "непрозрачность", 1f);
            Set(editor, "мышьВКартинке", new Vector2(1.5f, 1.5f));
            var down = new Event { type = EventType.MouseDown, button = 0 };
            Call(editor, "НачатьДействие", down);
            Call(editor, "ЗакончитьДействие", new Event { type = EventType.MouseUp, button = 0 });
            Check(history.Count == 1, "Изменённый мазок записывается один раз");

            var frames = (IList)Get(editor, "кадрыПроекта");
            frames.Add(new КадрАнимации());
            var layers = (IList)Get(editor, "слои");
            object layer = layers[0];
            var layerFrames = (IList)layer.GetType().GetField("кадры").GetValue(layer);
            layerFrames.Add(new Color32[16]);
            Set(editor, "повторятьКадры", false);
            Set(editor, "играет", true);
            Set(editor, "кадрПросмотра", 0);
            Set(editor, "следующийКадр", 0d);
            Call(editor, "ОбновитьПроигрывание");
            Check((bool)Get(editor, "играет") && (int)Get(editor, "кадрПросмотра") == 1, "Последний кадр показан");
            Set(editor, "следующийКадр", 0d);
            Call(editor, "ОбновитьПроигрывание");
            Check(!(bool)Get(editor, "играет") && (int)Get(editor, "кадр") == 1, "Однократное воспроизведение остановлено");
            Set(editor, "повторятьКадры", true);
            Set(editor, "играет", true);
            Set(editor, "следующийКадр", 0d);
            Call(editor, "ОбновитьПроигрывание");
            Check((bool)Get(editor, "играет") && (int)Get(editor, "кадрПросмотра") == 0, "Цикл возвращается к началу");
            Call(editor, "ОстановитьПросмотр");
            Debug.Log("Stage035ImageState PASS");
        }
        finally { Object.DestroyImmediate(editor); }
    }
}
#endif
