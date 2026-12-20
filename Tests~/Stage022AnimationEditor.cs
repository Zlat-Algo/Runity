#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage022AnimationEditor
{
    const string Folder = "Assets/__RunityStage022";
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    static void Guard() => Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/Stage022-"),
        "Нужен отдельный проверочный проект RunityTemp/Stage022-.");
    static void Field(object obj, string name, object value) =>
        obj.GetType().GetField(name, Hidden).SetValue(obj, value);
    static void Call(object obj, string name, params object[] args) =>
        obj.GetType().GetMethod(name, Hidden).Invoke(obj, args);
    static void Near(float actual, float expected, string message) =>
        Check(Mathf.Abs(actual - expected) < .00001f, message + " " + actual);
    static void Conflict(Action action)
    {
        try { action(); } catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("Конфликт списков не обнаружен");
    }

    static void TimingAndApi()
    {
        var a = ScriptableObject.CreateInstance<КадроваяАнимация>();
        var t = new Texture2D(2, 2);
        var s1 = Sprite.Create(t, new Rect(0, 0, 1, 1), Vector2.one * .5f);
        var s2 = Sprite.Create(t, new Rect(1, 0, 1, 1), Vector2.one * .5f);
        try
        {
            a.кадровВСекунду = 20;
            a.кадры.Add(new КадрАнимации());
            a.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), .37f));
            Check(!a.кадры[0].индивидуальнаяДлительность && a.кадры[1].индивидуальнаяДлительность, "Режимы");
            Near(a.ДлительностьКадра(0), .05f, "Авто");
            a.кадровВСекунду = 40;
            Near(a.ДлительностьКадра(0), .025f, "Изменение FPS");
            Near(a.ДлительностьКадра(1), .37f, "Индивидуальная длительность");
            Near(a.общаяДлительность, .395f, "Полная длительность");
            a.кадры[1].длительность = 0;
            Near(a.ДлительностьКадра(1), .025f, "Возврат к авто");

            var old = ScriptableObject.CreateInstance<КадроваяАнимация>();
            try
            {
                // Явные типы и операции List проверяют исходную совместимость.
                List<Sprite> sprites = old.спрайты;
                sprites.AddRange(new[] { s1, s2, s1 });
                List<float> times = old.длительности;
                times.AddRange(new[] { .2f, .4f, .6f });
                Check(old.количествоКадров == 3 && old.ПолучитьСпрайт(1) == s2, "Старые списки");
                Near(old.ДлительностьКадра(2), .6f, "Старые длительности");
                sprites.RemoveAt(1);
                Check(old.количествоКадров == 2 && old.ПолучитьСпрайт(1) == s1, "Удаление через сохранённый список");
                Near(old.ДлительностьКадра(1), .4f, "Позиционная длительность старого API");
                sprites.Insert(1, s2);
                Check(old.количествоКадров == 3 && old.ПолучитьСпрайт(1) == s2, "Вставка");
                times = old.длительности;
                times[0] = .7f;
                Near(old.ДлительностьКадра(0), .7f, "Запись по индексу");
                times.Clear();
                old.кадровВСекунду = 25;
                Near(old.ДлительностьКадра(0), .04f, "Очистка длительностей");
                sprites = old.спрайты;
                sprites.Clear();
                Check(old.количествоКадров == 0, "Очистка кадров");
                old.длительности.Add(.8f);
                Check(old.количествоКадров == 0, "Длительности до кадров");
                old.спрайты.Add(s2);
                Near(old.ДлительностьКадра(0), .8f, "Отложенная длительность");
                var legacy = old.спрайты;
                var modern = old.кадры;
                legacy.Add(s1);
                modern[0].длительность = .9f;
                Conflict(() => { var ignored = old.количествоКадров; });
            }
            finally { Object.DestroyImmediate(old); }

            var textures = ScriptableObject.CreateInstance<КадроваяАнимация>();
            try
            {
                List<Texture2D> list = textures.картинки;
                list.Add(t);
                Check(textures.количествоКадров == 1 && textures.кадры[0].картинка == t, "Текстуры");
                list[0] = t;
                textures.длительности.Add(.3f);
                Near(textures.ДлительностьКадра(0), .3f, "Время текстуры");
                list.Insert(0, null);
                Check(textures.количествоКадров == 2 && textures.кадры[1].картинка == t &&
                    textures.картинки.Count == 2, "Пустая текстура сохраняет позицию");
            }
            finally { Object.DestroyImmediate(textures); }
        }
        finally { Object.DestroyImmediate(s1); Object.DestroyImmediate(s2); Object.DestroyImmediate(t); Object.DestroyImmediate(a); }
    }

    static void Migrations()
    {
        var old = ScriptableObject.CreateInstance<КадроваяАнимация>();
        try
        {
            var frames = old.кадры;
            frames.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), .1f));
            frames.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), .37f));
            foreach (var f in frames) Field(f, "_индивидуальнаяДлительность", false);
            Field(old, "_версияДлительностей", 0);
            Call(old, "OnEnable");
            old.кадровВСекунду = 30;
            Check(old.кадры.All(f => f.индивидуальнаяДлительность), "Миграция 1.13.9");
            Near(old.ДлительностьКадра(0), .1f, "Сохранённое значение");
            Near(old.ДлительностьКадра(1), .37f, "Сохранённое индивидуальное значение");
        }
        finally { Object.DestroyImmediate(old); }

        var texture = new Texture2D(1, 1);
        var sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), Vector2.one * .5f);
        var legacy = ScriptableObject.CreateInstance<КадроваяАнимация>();
        try
        {
            legacy.кадры.Clear();
            Field(legacy, "_спрайты", new List<Sprite> { sprite, sprite });
            Field(legacy, "_длительности", new List<float> { 0, .37f });
            Field(legacy, "_кадрыПеренесены", false);
            Field(legacy, "_версияДлительностей", 0);
            Call(legacy, "OnEnable");
            legacy.кадровВСекунду = 20;
            Check(legacy.кадры.Count == 2 && legacy.кадры[0].идентификатор != legacy.кадры[1].идентификатор, "Старые списки");
            Near(legacy.ДлительностьКадра(0), .05f, "Старый автоматический кадр");
            Near(legacy.ДлительностьКадра(1), .37f, "Старое индивидуальное время");
        }
        finally { Object.DestroyImmediate(legacy); Object.DestroyImmediate(sprite); Object.DestroyImmediate(texture); }
    }

    static void Imports()
    {
        var texture = new Texture2D(2, 1);
        AssetDatabase.CreateAsset(texture, Folder + "/Atlas.asset");
        for (int i = 0; i < 2; i++)
        {
            var sprite = Sprite.Create(texture, new Rect(i, 0, 1, 1), Vector2.one * .5f);
            sprite.name = "Frame" + i;
            AssetDatabase.AddObjectToAsset(sprite, texture);
        }
        AssetDatabase.SaveAssets();
        var a = ScriptableObject.CreateInstance<КадроваяАнимация>();
        AssetDatabase.CreateAsset(a, Folder + "/Import.asset");
        a.кадры.Add(new КадрАнимации());
        a.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), .37f));
        var inspector = Editor.CreateEditor(a);
        try
        {
            Field(inspector, "атлас", texture);
            Call(inspector, "ВзятьКадрыИзАтласа");
            Check(a.кадры.Count == 2 && !a.кадры[0].индивидуальнаяДлительность, "Импорт атласа");
            Near(a.ДлительностьКадра(1), .37f, "Время после атласа");
            var type = typeof(ИмпортГифки).Assembly.GetType("ДекодерГифок").GetNestedType("Результат", Hidden);
            object gif = Activator.CreateInstance(type, true);
            type.GetField("ширина").SetValue(gif, 1);
            type.GetField("высота").SetValue(gif, 1);
            ((List<Color32[]>)type.GetField("кадры").GetValue(gif)).AddRange(new[] { new Color32[1], new Color32[1] });
            ((List<int>)type.GetField("задержки").GetValue(gif)).AddRange(new[] { 200, 100 });
            typeof(ИмпортГифки).GetMethod("ЗаполнитьКадрами", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new[] { (object)a, gif });
            Near(a.ДлительностьКадра(0), .2f, "Задержка GIF");
            Near(a.ДлительностьКадра(1), .37f, "Индивидуальное время после GIF");
        }
        finally { Object.DestroyImmediate(inspector); }
    }

    static void EditorRoundTrip()
    {
        var w = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            w.Новая(3, 3);
            Call(w, "ДобавитьКадр");
            var frames = (List<КадрАнимации>)w.GetType().GetField("кадрыПроекта", Hidden).GetValue(w);
            Check(frames.Count == 2 && !frames[0].индивидуальнаяДлительность, "Новые кадры");
            frames[1].длительность = .37f;
            Field(w, "частотаПроекта", 24f);
            var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
            AssetDatabase.CreateAsset(animation, Folder + "/Editor.asset");
            Call(w, "ЗаписатьАнимацию", animation);
            Near(animation.ДлительностьКадра(0), 1f / 24, "Сохранённая частота");
            Near(animation.ДлительностьКадра(1), .37f, "Сохранённое время");
            Check(!animation.кадры[0].индивидуальнаяДлительность, "Авто после записи");
            AssetDatabase.SaveAssets();
            Call(w, "ЗагрузитьАссет", animation);
            Near((float)w.GetType().GetField("частотаПроекта", Hidden).GetValue(w), 24, "Частота после открытия");
            Field(w, "частотаПроекта", 48f);
            Call(w, "ЗаписатьАнимацию", animation);
            Near(animation.ДлительностьКадра(0), 1f / 48, "Авто после редактирования");
            Near(animation.ДлительностьКадра(1), .37f, "Индивидуальное время после редактирования");
        }
        finally { Object.DestroyImmediate(w); }
    }

    public static void Run()
    {
        try
        {
            Guard(); Check(!AssetDatabase.IsValidFolder(Folder), "Папка уже существует");
            AssetDatabase.CreateFolder("Assets", "__RunityStage022");
            try { TimingAndApi(); Migrations(); Imports(); EditorRoundTrip(); }
            finally { AssetDatabase.DeleteAsset(Folder); }
            Debug.Log("RUNITY_STAGE022_PASS"); EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    public static void CreatePersistent()
    {
        try
        {
            Guard(); Check(!AssetDatabase.IsValidFolder(Folder), "Папка уже существует");
            AssetDatabase.CreateFolder("Assets", "__RunityStage022");
            var a = ScriptableObject.CreateInstance<КадроваяАнимация>();
            AssetDatabase.CreateAsset(a, Folder + "/Timing.asset");
            a.кадровВСекунду = 20;
            a.кадры.Add(new КадрАнимации());
            a.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), .37f));
            EditorUtility.SetDirty(a); AssetDatabase.SaveAssets();
            Debug.Log("RUNITY_STAGE022_CREATED"); EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    public static void VerifyPersistent()
    {
        try
        {
            Guard();
            var a = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(Folder + "/Timing.asset");
            Check(a != null && a.кадры.Count == 2 && !a.кадры[0].индивидуальнаяДлительность, "Загрузка");
            a.кадровВСекунду = 50;
            Near(a.ДлительностьКадра(0), .02f, "Авто после загрузки");
            Near(a.ДлительностьКадра(1), .37f, "Время после загрузки");
            AssetDatabase.DeleteAsset(Folder);
            Debug.Log("RUNITY_STAGE022_RESTART_PASS"); EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
#endif
