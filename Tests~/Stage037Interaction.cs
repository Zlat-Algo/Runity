#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Реальное окно Unity, события мыши и импорт результата.
public static class Stage037Interaction
{
    const string Folder = "Assets/__RunityStage037UI";
    static РедакторКартинок window;
    static bool created;
    static int phase;
    static double deadline;
    static void Check(bool value, string message) => Stage037Workflow.Check(value, "окно, " + message);
    static void Mouse(EventType type, Vector2 p, int button = 0) =>
        window.SendEvent(new Event { type = type, mousePosition = p, button = button, clickCount = 1 });
    static void Click(Vector2 p, int button = 0)
    { Mouse(EventType.MouseDown, p, button); Mouse(EventType.MouseUp, p, button); }
    static Vector2 Pixel(Rect canvas, float x, float y)
    {
        int w = Stage037Workflow.Field<int>(window, "ш"), h = Stage037Workflow.Field<int>(window, "в");
        float zoom = Stage037Workflow.Field<float>(window, "масштаб");
        Vector2 pan = Stage037Workflow.Field<Vector2>(window, "сдвиг");
        return canvas.center + pan + new Vector2((x - w / 2f) * zoom, (h / 2f - y) * zoom);
    }
    static Color32[] Pixels() => Stage037Workflow.Field<Color32[]>(window, "пиксели");
    static void Finish(int code)
    {
        EditorApplication.update -= Tick;
        if (window != null) { window.DiscardChanges(); window.Close(); }
        if (created) AssetDatabase.DeleteAsset(Folder);
        EditorApplication.Exit(code);
    }
    public static void Run()
    {
        Stage037Workflow.Guard();
        Check(!Directory.Exists(Folder) && AssetDatabase.LoadMainAssetAtPath(Folder) == null, "папка занята");
        AssetDatabase.CreateFolder("Assets", "__RunityStage037UI"); created = true;
        window = ScriptableObject.CreateInstance<РедакторКартинок>();
        Stage037Workflow.Call(window, "НачатьЧерновуюАнимацию", 16, 16, null, 50f);
        Stage037Workflow.Call(window, "ВыбратьИнструмент", ИнструментКартинки.Карандаш);
        Stage037Workflow.Set(window, "размер", 1f);
        Stage037Workflow.Set(window, "основной", Color.red); Stage037Workflow.Set(window, "второй", Color.blue);
        window.ShowUtility(); window.position = new Rect(30, 30, 1000, 700);
        Stage037Workflow.Call(window, "ВписатьВОкно");
        phase = 0; deadline = EditorApplication.timeSinceStartup + 120;
        EditorApplication.update += Tick;
    }
    static void Tick()
    {
        try
        {
            Check(window != null && EditorApplication.timeSinceStartup < deadline, "тайм-аут");
            Rect canvas = Stage037Workflow.Field<Rect>(window, "областьХолста");
            if (canvas.width < 100 || canvas.height < 100) { window.Repaint(); return; }
            if (phase == 0)
            {
                float side = canvas.xMax + 5;
                float wheel = Mathf.Clamp((window.position.width - side - 19) * .43f, 65, 110);
                var center = new Vector2(side + 5 + wheel / 2, canvas.y + 24 + 47 + wheel / 2);
                Color left = Stage037Workflow.Field<Color>(window, "основной"), right = Stage037Workflow.Field<Color>(window, "второй");
                Click(center + Vector2.right * wheel * .35f);
                Check(Stage037Workflow.Field<Color>(window, "основной") != left &&
                    Stage037Workflow.Field<Color>(window, "второй") == right, "круг ЛКМ");
                left = Stage037Workflow.Field<Color>(window, "основной");
                Click(center + Vector2.up * wheel * .35f, 1);
                Check(Stage037Workflow.Field<Color>(window, "второй") != right &&
                    Stage037Workflow.Field<Color>(window, "основной") == left, "круг ПКМ");
                Click(new Vector2(side + 5 + 3 * 25 + 11, canvas.y + 24 + wheel + 137));
                Click(new Vector2(side + 5 + 7 * 25 + 11, canvas.y + 24 + wheel + 137), 1);
                Check(Stage037Workflow.Field<Color>(window, "основной") == Color.red &&
                    Stage037Workflow.Field<Color>(window, "второй") == Color.blue, "палитра ЛКМ и ПКМ");
                Click(Pixel(canvas, 2.5f, 2.5f)); Click(Pixel(canvas, 3.5f, 2.5f), 1);
                Check(Pixels()[2 * 16 + 2].r > 200 && Pixels()[2 * 16 + 3].b > 200, "ЛКМ и ПКМ");
                Stage037Workflow.Call(window, "ДобавитьПустойЧерновик"); phase++; window.Repaint(); return;
            }
            if (phase == 1)
            {
                Check(Pixels().All(c => c.a == 0), "пустой кадр");
                Click(Pixel(canvas, 5.5f, 5.5f), 1);
                Stage037Workflow.Call(window, "ДобавитьНезависимуюКопиюКадра"); phase++; window.Repaint(); return;
            }
            if (phase == 2)
            {
                Click(Pixel(canvas, 6.5f, 5.5f));
                Check(Pixels()[5 * 16 + 6].r > 200, "рисование независимой копии");
                string atlas = Folder + "/Actors.png", walk = Folder + "/Walk.asset";
                Check(Stage037Workflow.Save(window, atlas, walk), "сохранение рисунков");
                var animation = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(walk);
                Check(animation != null && animation.кадры.Count == 3 && animation.кадры[1].спрайт != animation.кадры[2].спрайт, "сохранённые кадры");
                Stage037Workflow.Call(window, "НачатьЧерновуюАнимацию", 16, 16, AssetDatabase.LoadAssetAtPath<Texture2D>(atlas), 50f);
                Stage037Workflow.Set(window, "размер", 1f); phase++; window.Repaint(); return;
            }
            if (phase == 3)
            {
                Click(Pixel(canvas, 4.5f, 4.5f)); Stage037Workflow.Call(window, "ДобавитьПустойЧерновик");
                phase++; window.Repaint(); return;
            }
            if (phase == 4)
            {
                Click(Pixel(canvas, 7.5f, 7.5f), 1);
                string atlas = Folder + "/Actors.png", run = Folder + "/Run.asset";
                Check(Stage037Workflow.Save(window, atlas, run), "вторая анимация");
                var animation = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(run);
                Check(animation != null && animation.кадры.Count == 2 &&
                    animation.кадры.All(f => AssetDatabase.GetAssetPath(f.спрайт) == atlas), "расширенный атлас");
                Stage037Workflow.Call(window, "ЗагрузитьАссет", animation);
                Check(Stage037Workflow.Field<System.Collections.Generic.List<КадрАнимации>>(window, "кадрыПроекта").Count == 2, "повторное открытие");
                Debug.Log("RUNITY_STAGE037_INTERACTION_PASSED"); Finish(0);
            }
        }
        catch (Exception e) { Debug.LogException(e); Finish(1); }
    }
}
#endif
