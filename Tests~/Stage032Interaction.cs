#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class Stage032Interaction
{
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    static РедакторКартинок window;
    static КадроваяАнимация animation;
    static double deadline;
    static int phase, frame, frameCount;
    static Color before;
    static T Get<T>(object o, string name) => (T)o.GetType().GetField(name, Hidden).GetValue(o);
    static void Set(object o, string name, object value) => o.GetType().GetField(name, Hidden).SetValue(o, value);
    static void Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Hidden).Invoke(o, args);
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static void Mouse(EventType type, Vector2 p, int button = 0, Vector2 delta = default)
    { window.SendEvent(new Event { type = type, mousePosition = p, button = button, clickCount = 1, delta = delta }); }
    static void Click(Vector2 p, int button = 0)
    { Mouse(EventType.MouseDown, p, button); Mouse(EventType.MouseUp, p, button); }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Нужен проверочный проект.");
        window = ScriptableObject.CreateInstance<РедакторКартинок>();
        window.Новая(32, 32);
        animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
        Set(window, "целевойАссет", animation);
        Call(window, "ДобавитьСлой", false); Call(window, "ДобавитьКадр");
        Call(window, "ВыбратьИнструмент", ИнструментКартинки.Карандаш);
        Set(window, "размер", 3f); Set(window, "основной", Color.red);
        Set(window, "панельОткрыта", true); Set(window, "показыватьПредпросмотр", true);
        object settings = Get<object>(window, "рабочие");
        foreach (string flag in new[] { "цвета", "просмотр", "шкала" }) settings.GetType().GetField(flag).SetValue(settings, true);
        foreach (string flag in new[] { "свернутыЦвета", "свернутПросмотр", "свернутаШкала" }) settings.GetType().GetField(flag).SetValue(settings, false);
        settings.GetType().GetField("ширинаПанели").SetValue(settings, 244f);
        settings.GetType().GetField("высотаШкалы").SetValue(settings, 186f);
        Set(window, "прокруткаЦветов", Vector2.zero);
        window.ShowUtility(); window.position = new Rect(30, 30, 1000, 700);
        Call(window, "ВписатьВОкно");
        deadline = EditorApplication.timeSinceStartup + 90; phase = 0;
        EditorApplication.update += Tick;
    }
    static void Finish(int code)
    {
        EditorApplication.update -= Tick;
        if (window != null) { window.DiscardChanges(); window.Close(); }
        if (animation != null) UnityEngine.Object.DestroyImmediate(animation);
        EditorApplication.Exit(code);
    }
    static void Tick()
    {
        try
        {
            Check(window != null && EditorApplication.timeSinceStartup < deadline, "Тайм-аут окна.");
            Rect canvas = Get<Rect>(window, "областьХолста");
            if (canvas.width < 100 || canvas.height < 100) { window.Repaint(); return; }
            if (phase == 0)
            {
                frame = Get<int>(window, "кадр");
                frameCount = Get<List<КадрАнимации>>(window, "кадрыПроекта").Count;
                Call(window, "ПереключитьПросмотр");
                Vector2 p = canvas.center;
                Mouse(EventType.MouseDown, p);
                Mouse(EventType.MouseDrag, p + new Vector2(12, 0), 0, new Vector2(12, 0));
                Mouse(EventType.MouseUp, p + new Vector2(12, 0));
                Check(!Get<bool>(window, "играет") && Get<int>(window, "кадр") == frame, "Редактирование остановило просмотр.");
                Check(Get<Color32[]>(window, "пиксели").Any(c => c.r > 0 && c.a > 0), "Мазок мышью не записан.");
                phase = 1; return;
            }
            if (phase == 1)
            {
                before = Get<Color>(window, "основной");
                Vector2 wheel = new Vector2(canvas.xMax + 5 + 5 + 66, canvas.y + 24 + 5 + 44);
                Click(wheel);
                Check(Get<Color>(window, "основной") != before, "Цветовой круг не изменил цвет.");
                Set(window, "повторКартинки", ПовторКартинки.ПоXY);
                float zoom = Get<float>(window, "масштаб");
                Vector2 pan = Get<Vector2>(window, "сдвиг");
                Vector2 edge = canvas.center + pan + new Vector2(-16 * zoom + .5f * zoom, 0);
                Click(edge);
                var pixels = Get<Color32[]>(window, "пиксели");
                Check(Enumerable.Range(0, 32).Any(y => pixels[y * 32 + 31].a > 0), "Мазок через край не повторился.");
                phase = 2; return;
            }
            if (phase == 2)
            {
                Call(window, "ДобавитьКадр");
                Check(Get<List<КадрАнимации>>(window, "кадрыПроекта").Count == frameCount + 1, "Кнопка добавления кадра не сработала.");
                Debug.Log("RUNITY_STAGE032_INTERACTION_PASSED"); Finish(0);
            }
        }
        catch (Exception e) { Debug.LogException(e); Finish(1); }
    }
}
#endif
