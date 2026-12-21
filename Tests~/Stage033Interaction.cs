#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Сценарий с событиями мыши в настоящем окне Unity. Запускать с графическим устройством.
public static class Stage033Interaction
{
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    static РедакторКартинок window;
    static int phase;
    static double deadline;
    static Color sliderBefore;
    static Vector2 sliderPoint;
    static T Field<T>(object target, string name) =>
        (T)target.GetType().GetField(name, Hidden).GetValue(target);
    static void Set(object target, string name, object value) =>
        target.GetType().GetField(name, Hidden).SetValue(target, value);
    static object Call(string name, params object[] args) =>
        window.GetType().GetMethod(name, Hidden).Invoke(window, args);
    static void Check(bool value, string message)
    { if (!value) throw new Exception("Stage033 UI: " + message); }
    static void Mouse(EventType type, Vector2 p, int button = 0, Vector2 delta = default) =>
        window.SendEvent(new Event { type = type, mousePosition = p, button = button, clickCount = 1, delta = delta });
    static void Click(Vector2 p, int button = 0)
    { Mouse(EventType.MouseDown, p, button); Mouse(EventType.MouseUp, p, button); }
    static void Key(KeyCode key, char character = '\0', EventModifiers modifiers = EventModifiers.None) =>
        window.SendEvent(new Event { type = EventType.KeyDown, keyCode = key, character = character, modifiers = modifiers });
    static void Drag(Vector2 a, Vector2 b)
    {
        Mouse(EventType.MouseDown, a);
        Mouse(EventType.MouseDrag, b, 0, b - a);
        Mouse(EventType.MouseUp, b);
    }
    static Vector2 Pixel(Rect canvas, float x, float y)
    {
        float zoom = Field<float>(window, "масштаб");
        Vector2 pan = Field<Vector2>(window, "сдвиг");
        return canvas.center + pan + new Vector2((x - 8) * zoom, (8 - y) * zoom);
    }
    static void Finish(int code)
    {
        EditorApplication.update -= Tick;
        if (window != null) { window.DiscardChanges(); window.Close(); }
        EditorApplication.Exit(code);
    }
    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"), "нужен проверочный проект");
        window = ScriptableObject.CreateInstance<РедакторКартинок>();
        window.Новая(16, 16);
        var settings = Field<object>(window, "рабочие");
        foreach (string flag in new[] { "инструменты", "подписи", "цвета", "шкала" })
            settings.GetType().GetField(flag).SetValue(settings, true);
        foreach (string flag in new[] { "свернутыЦвета", "свернутаШкала" })
            settings.GetType().GetField(flag).SetValue(settings, false);
        settings.GetType().GetField("ширинаПанели").SetValue(settings, 244f);
        Set(window, "показыватьПредпросмотр", false);
        Set(window, "прокруткаЦветов", Vector2.zero);
        Set(window, "основной", Color.red); Set(window, "второй", Color.blue);
        Field<List<Color>>(window, "историяЦветов").Clear();
        window.ShowUtility(); window.position = new Rect(30, 30, 1000, 700);
        Call("ВписатьВОкно");
        phase = 0; deadline = EditorApplication.timeSinceStartup + 120;
        EditorApplication.update += Tick;
    }
    static void Tick()
    {
        try
        {
            Check(window != null && EditorApplication.timeSinceStartup < deadline, "тайм-аут окна");
            Rect canvas = Field<Rect>(window, "областьХолста");
            if (canvas.width < 100 || canvas.height < 100) { window.Repaint(); return; }
            object settings = Field<object>(window, "рабочие");
            bool Flag(string name) => (bool)settings.GetType().GetField(name).GetValue(settings);
            if (phase == 0)
            {
                Click(new Vector2(20, canvas.y + 13));
                Check(!Flag("подписи") && Flag("инструменты"), "свёрнутая панель сохраняет значки");
                phase++; window.Repaint(); return;
            }
            if (phase == 1)
            {
                Click(new Vector2(20, canvas.y + 13));
                Check(Flag("подписи"), "подписи развёрнуты");
                phase++; window.Repaint(); return;
            }
            if (phase == 2)
            {
                var history = Field<List<Color>>(window, "историяЦветов");
                float sideX = canvas.xMax + 5;
                float wheel = Mathf.Clamp((window.position.width - sideX - 19) * .43f, 65, 110);
                Vector2 center = new Vector2(sideX + 5 + wheel / 2, canvas.y + 24 + 47 + wheel / 2);
                Color left = Field<Color>(window, "основной"), right = Field<Color>(window, "второй");
                Click(center + Vector2.right * wheel * .35f);
                Check(Field<Color>(window, "основной") != left && Field<Color>(window, "второй") == right, "круг ЛКМ");
                left = Field<Color>(window, "основной");
                Click(center + Vector2.up * wheel * .35f, 1);
                Check(Field<Color>(window, "второй") != right && Field<Color>(window, "основной") == left, "круг ПКМ");
                Check(history.Count == 0, "изменение цвета не пополняет историю");
                // Перетаскивание яркости должно менять активный цвет без записи в историю.
                sliderBefore = Field<Color>(window, "второй");
                sliderPoint = new Vector2(sideX + 5 + wheel + 6 + 100, canvas.y + 24 + 47 + 13);
                phase++; window.Repaint(); return;
            }
            if (phase == 3)
            {
                Mouse(EventType.MouseDown, sliderPoint);
                phase++; return;
            }
            if (phase == 4)
            {
                Mouse(EventType.MouseDrag, sliderPoint - Vector2.right * 35, 0, Vector2.left * 35);
                phase++; return;
            }
            if (phase == 5)
            {
                Mouse(EventType.MouseUp, sliderPoint - Vector2.right * 35);
                Check(Field<Color>(window, "второй") != sliderBefore, "яркость активного цвета");
                float sideX = canvas.xMax + 5;
                float wheel = Mathf.Clamp((window.position.width - sideX - 19) * .43f, 65, 110);
                var history = Field<List<Color>>(window, "историяЦветов");
                Vector2 sample = new Vector2(sideX + 5 + 3 * 25 + 11, canvas.y + 24 + wheel + 126 + 11);
                Click(sample);
                Check(Field<Color>(window, "основной") == Color.red, "палитра ЛКМ");
                Click(sample, 1);
                Check(Field<Color>(window, "второй") == Color.red, "палитра ПКМ");
                Vector2 hex = new Vector2(sideX + 5 + 65, canvas.y + 24 + 47 + wheel + 14);
                Click(hex);
                Key(KeyCode.A, '\0', EventModifiers.Control);
                foreach (char c in "33AA77FF") Key(KeyCode.None, c);
                Key(KeyCode.Return, '\n');
                Check(ColorUtility.ToHtmlStringRGBA(Field<Color>(window, "второй")) == "33AA77FF", "HEX активного цвета");
                Check(history.Count == 0, "ползунок не записывает промежуточные цвета");
                phase++; window.Repaint(); return;
            }
            if (phase == 6)
            {
                Call("ВыбратьИнструмент", ИнструментКартинки.Карандаш);
                Set(window, "размер", 1f);
                Set(window, "основной", Color.red); Set(window, "второй", Color.blue);
                Click(Pixel(canvas, 7.5f, 8.5f)); Click(Pixel(canvas, 8.5f, 8.5f), 1);
                var pixels = Field<Color32[]>(window, "пиксели");
                Check(pixels[8 * 16 + 7].r > 200 && pixels[8 * 16 + 8].b > 200, "рисование ЛКМ и ПКМ");
                Check(Field<List<Color>>(window, "историяЦветов").Count == 2, "история содержит использованные цвета");
                Call("ВыбратьИнструмент", ИнструментКартинки.Пипетка);
                Click(Pixel(canvas, 7.5f, 8.5f), 1);
                Check(Field<Color>(window, "второй").r > .8f, "пипетка ПКМ");
                Check(Field<List<Color>>(window, "историяЦветов").Count == 2, "пипетка не записывает историю");
                phase++; return;
            }
            if (phase == 7)
            {
                Call("ВыбратьИнструмент", ИнструментКартинки.Размытие); Set(window, "размер", 5f);
                var before = (Color32[])Field<Color32[]>(window, "пиксели").Clone();
                Drag(Pixel(canvas, 7.5f, 8.5f), Pixel(canvas, 9.5f, 8.5f));
                Check(!before.SequenceEqual(Field<Color32[]>(window, "пиксели")), "размытие изменяет пиксели");
                Call("Отменить");
                Check(before.SequenceEqual(Field<Color32[]>(window, "пиксели")), "отмена размытия");
                Call("ВыбратьИнструмент", ИнструментКартинки.Палец);
                Drag(Pixel(canvas, 7.5f, 8.5f), Pixel(canvas, 10.5f, 8.5f));
                Check(!before.SequenceEqual(Field<Color32[]>(window, "пиксели")), "палец переносит пиксели");
                Call("Отменить");
                Check(before.SequenceEqual(Field<Color32[]>(window, "пиксели")), "отмена пальца");
                Check(Field<List<Color>>(window, "историяЦветов").Count == 2, "ретушь не добавляет цвет");
                phase++; return;
            }
            if (phase == 8)
            {
                var lower = Field<Color32[]>(window, "пиксели");
                var lowerBefore = (Color32[])lower.Clone();
                Call("ДобавитьСлой", false);
                Call("ВыбратьИнструмент", ИнструментКартинки.Карандаш); Set(window, "размер", 1f);
                Click(Pixel(canvas, .5f, 4.5f)); Click(Pixel(canvas, 1.5f, 4.5f), 1);
                Call("ВыбратьИнструмент", ИнструментКартинки.Выделение);
                Drag(Pixel(canvas, .1f, 3.1f), Pixel(canvas, 1.8f, 5.8f));
                var mask = Field<bool[]>(window, "выделение");
                Check(mask != null && mask.Any(x => x), "выделение мышью");
                Call("ВыбратьИнструмент", ИнструментКартинки.Размытие); Set(window, "размер", 5f);
                Set(window, "повторКартинки", ПовторКартинки.ПоXY);
                var before = (Color32[])Field<Color32[]>(window, "пиксели").Clone();
                Drag(Pixel(canvas, .5f, 4.5f), Pixel(canvas, 1.5f, 4.5f));
                var after = Field<Color32[]>(window, "пиксели");
                Check(Enumerable.Range(0, after.Length).All(i => mask[i] || before[i].Equals(after[i])), "размытие сохраняет пиксели вне выделения");
                Check(lower.SequenceEqual(lowerBefore), "нижний слой не изменён");
                Call("Отменить");
                Check(before.SequenceEqual(Field<Color32[]>(window, "пиксели")), "отмена ретуши слоя");
                Call("СнятьВыделение");
                Drag(Pixel(canvas, .5f, 4.5f), Pixel(canvas, 1.5f, 4.5f));
                after = Field<Color32[]>(window, "пиксели");
                Check(Enumerable.Range(0, 16).Any(y => !before[y * 16 + 15].Equals(after[y * 16 + 15])), "размытие через край");
                phase++; return;
            }
            if (phase == 9)
            {
                foreach (РежимРедактораИзображений mode in Enum.GetValues(typeof(РежимРедактораИзображений)))
                {
                    Call("ВыбратьРежим", mode);
                    Check(Field<РежимРедактораИзображений>(window, "режимКартинки") == mode, "режим " + mode);
                }
                Debug.Log("RUNITY_STAGE033_INTERACTION_PASSED"); Finish(0);
            }
        }
        catch (Exception e) { Debug.LogException(e); Finish(1); }
    }
}
#endif
