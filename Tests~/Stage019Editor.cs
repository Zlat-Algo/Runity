#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage019Editor
{
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    const string Folder = "Assets/__Runity019";
    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
    static object Call(object obj, string name, params object[] args) =>
        obj.GetType().GetMethod(name, Hidden).Invoke(obj, args);
    static T Get<T>(object obj, string name) => (T)obj.GetType().GetField(name, Hidden).GetValue(obj);
    static void Set(object obj, string name, object value) => obj.GetType().GetField(name, Hidden).SetValue(obj, value);

    static void Water()
    {
        var go = new GameObject("Вода");
        try
        {
            var collider = go.AddComponent<BoxCollider>();
            collider.size = new Vector3(10, 3, 10);
            collider.isTrigger = true;
            var water = go.AddComponent<Вода>();
            water.скоростьПереноса = 7;
            water.направлениеВолн = Vector3.forward;
            water.режимПереноса = РежимПереносаВоды.СВолнами;
            water.скоростьВолн = 1;
            Physics.SyncTransforms();
            float k = .7f, g = Mathf.Max(.01f, Mathf.Abs(Physics.gravity.y));
            float c = Mathf.Sqrt(g * k * (float)Math.Tanh(k * 3)) / k;
            Check(((Vector3)water.течение - Vector3.forward * c).sqrMagnitude < .0001f, "Скорость гребня");
            water.скоростьВолн = 2;
            water.направлениеВолн = Vector3.left;
            Check(((Vector3)water.течение - Vector3.left * (2 * c)).sqrMagnitude < .0001f, "Наследование темпа и направления");
            water.скоростьВолн = -1;
            Check(((Vector3)water.течение - Vector3.right * c).sqrMagnitude < .0001f, "Обратный темп");
            water.скоростьВолн = 0;
            Check(((Vector3)water.течение).sqrMagnitude == 0, "Нулевой темп");
            water.скоростьВолн = 1;
            water.рисоватьВолны = false;
            Check(((Vector3)water.течение).sqrMagnitude == 0, "Нет волн");
            water.рисоватьВолны = true;
            water.режимПереноса = РежимПереносаВоды.ПоНаправлениюВолн;
            Check(((Vector3)water.течение - Vector3.left * 7).sqrMagnitude < .0001f, "Прежняя скорость сохранена");
            water.течение = new Vector3(2, 0, 3);
            Check(((Vector3)water.течение - new Vector3(2, 0, 3)).sqrMagnitude < .0001f, "Совместимый API");
        }
        finally { Object.DestroyImmediate(go); }
    }

    static void Images()
    {
        var window = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            window.Новая(6, 5);
            Set(window, "путь", Folder + "/Plain.png");
            var transparent = new Color32(11, 22, 33, 0);
            Get<Color32[]>(window, "пиксели")[0] = transparent;
            Check((bool)Call(window, "Сохранить", false), "PNG");
            var texture = new Texture2D(2, 2);
            try
            {
                Check(texture.LoadImage(File.ReadAllBytes(Folder + "/Plain.png")), "Чтение PNG");
                Check(texture.GetPixels32()[0].Equals(transparent), "Прозрачный RGB сохранён");
            }
            finally { Object.DestroyImmediate(texture); }

            Call(window, "ДобавитьКадр");
            Get<Color32[]>(window, "пиксели")[3] = new Color32(255, 0, 0, 255);
            Set(window, "путьПроекта", Folder + "/Animation.runityimage.json");
            Check((bool)Call(window, "Сохранить", false), "Запись проекта");
            Call(window, "ЗаписатьКадры", Folder + "/Export.png");
            Call(window, "ПрочитатьПроект", Folder + "/Animation.runityimage.json");
            Check(Get<IList>(window, "длительности").Count == 2 && Get<IList>(window, "слои").Count == 1, "Открытие проекта");
            Call(window, "ПрочитатьПроект", Folder + "/Export.frames.json");
            Check(Get<IList>(window, "длительности").Count == 2 && Get<IList>(window, "слои").Count == 1, "Импорт кадров");
            Check(Get<string>(window, "путьПроекта") == null && Get<bool>(window, "изменено"), "Экспорт не перезаписывается");
            Call(window, "ВыбратьКадрИСлой", 1, 0);
            Check(Get<Color32[]>(window, "пиксели")[3].r == 255, "Пиксели кадра");
            string wrong = Folder + "/Wrong.json";
            File.WriteAllText(wrong, "{\"version\":1}");
            var method = typeof(РедакторКартинок).GetMethod("ПрочитатьОписание", BindingFlags.Static | BindingFlags.NonPublic);
            try { method.Invoke(null, new object[] { wrong, null, false }); throw new Exception("Принят посторонний JSON"); }
            catch (TargetInvocationException e) { Check(e.InnerException is InvalidDataException && e.InnerException.Message.Contains("не проект"), "Диагностика формата"); }
        }
        finally { Object.DestroyImmediate(window); }
    }

    public static void Run()
    {
        try
        {
            Check(Application.isBatchMode && Application.dataPath.Contains("Runity-1135"), "Нужен отдельный проверочный проект");
            Check(!AssetDatabase.IsValidFolder(Folder), "Папка уже существует");
            AssetDatabase.CreateFolder("Assets", "__Runity019");
            Water(); Images();
            Debug.Log("RUNITY_STAGE019_EDITOR_PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
#endif
