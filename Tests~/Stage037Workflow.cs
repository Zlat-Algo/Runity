#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

// Проверочный проект должен находиться в RunityTemp. Все файлы создаются в собственной папке.
public static class Stage037Workflow
{
    internal const string Folder = "Assets/__RunityStage037";
    internal const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    internal static int checks;
    internal static void Check(bool value, string message)
    { checks++; if (!value) throw new Exception("Stage037: " + message); }
    internal static object Call(РедакторКартинок window, string name, params object[] args) =>
        (window.GetType().GetMethod(name, Hidden) ?? throw new MissingMethodException(name)).Invoke(window, args);
    internal static T Field<T>(РедакторКартинок window, string name) =>
        (T)(window.GetType().GetField(name, Hidden) ?? throw new MissingFieldException(name)).GetValue(window);
    internal static void Set(РедакторКартинок window, string name, object value) =>
        (window.GetType().GetField(name, Hidden) ?? throw new MissingFieldException(name)).SetValue(window, value);
    internal static (string, long) Id(Object asset)
    {
        Check(asset != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long id), "постоянный ID");
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string g, out long n); return (g, n);
    }
    internal static void Stroke(РедакторКартинок window, Color color, float x = .5f, float y = .5f)
    {
        var pixels = Field<Color32[]>(window, "пиксели");
        Call(window, "ВыбратьИнструмент", ИнструментКартинки.Карандаш);
        Call(window, "Запомнить");
        Set(window, "доДействия", pixels.Clone()); Set(window, "покрытие", new float[pixels.Length]);
        Set(window, "цветДействия", color); Set(window, "размер", 1f); Set(window, "непрозрачность", 1f);
        Call(window, "Штамп", new Vector2(x, y)); Call(window, "ПрименитьПокрытие");
    }
    internal static bool Save(РедакторКартинок window, string atlas, string animation, bool copy = false) =>
        (bool)Call(window, "СохранитьПодготовленные", atlas, animation, copy);
    internal static Color32 Pixel(string path, Rect rect, int x = 0, int y = 0)
    {
        var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            Check(image.LoadImage(File.ReadAllBytes(path)), "PNG читается");
            return image.GetPixel(Mathf.RoundToInt(rect.x) + x, Mathf.RoundToInt(rect.y) + y);
        }
        finally { Object.DestroyImmediate(image); }
    }
    internal static void Guard()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"), "отдельный проект");
        Check(!Directory.Exists(Folder) && AssetDatabase.LoadMainAssetAtPath(Folder) == null, "папка занята");
    }
    public static void Run()
    {
        checks = 0; Guard();
        bool created = false; РедакторКартинок window = null;
        try
        {
            AssetDatabase.CreateFolder("Assets", "__RunityStage037"); created = true;
            window = ScriptableObject.CreateInstance<РедакторКартинок>();
            string atlas = Folder + "/Actors.png", walk = Folder + "/Walk.asset", run = Folder + "/Run.asset";
            Call(window, "НачатьЧерновуюАнимацию", 16, 16, null, 37.5f);
            Stroke(window, Color.red);
            Call(window, "ДобавитьПустойЧерновик"); Stroke(window, Color.blue);
            Call(window, "ДобавитьНезависимуюКопиюКадра"); Stroke(window, Color.yellow);
            Call(window, "ДобавитьКадр");
            Check(Save(window, atlas, walk), "первое сохранение");
            var a = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(walk);
            Check(a != null && a.кадры.Count == 4 && Mathf.Approximately(a.пикселейНаЕдиницу, 37.5f), "кадры и PPU");
            Check(a.кадры.All(f => f.спрайт != null && AssetDatabase.GetAssetPath(f.спрайт) == atlas), "один атлас");
            Check(a.кадры[0].спрайт != a.кадры[1].спрайт && a.кадры[1].спрайт != a.кадры[2].спрайт &&
                a.кадры[2].спрайт == a.кадры[3].спрайт, "независимость и повтор");
            Check(Pixel(atlas, a.кадры[0].спрайт.rect).r > 200 && Pixel(atlas, a.кадры[1].спрайт.rect).b > 200 &&
                Pixel(atlas, a.кадры[2].спрайт.rect).g > 200, "нарисованные пиксели");
            var original = a.кадры[0].спрайт; var originalId = Id(original); var rect = original.rect;
            var go = new GameObject("Reference"); go.AddComponent<SpriteRenderer>().sprite = original;
            PrefabUtility.SaveAsPrefabAsset(go, Folder + "/Reference.prefab"); Object.DestroyImmediate(go);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(atlas);
            Call(window, "НачатьЧерновуюАнимацию", 16, 16, texture, 37.5f);
            string baseline = Field<string>(window, "отпечатокЧерновогоАтласа");
            Stroke(window, Color.cyan); Call(window, "ДобавитьПустойЧерновик"); Stroke(window, Color.magenta);
            var hash = (string)typeof(РедакторКартинок).GetMethod("ОтпечатокФайловогоАтласа", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { atlas });
            Check(baseline == hash && Field<string>(window, "отпечатокЧерновогоАтласа") == hash,
                "версия атласа стабильна при рисовании " + baseline + " / " + hash);
            Check(Save(window, atlas, run), "вторая анимация на том же атласе");
            var b = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(run);
            Check(b != null && b.кадры.Count == 2 && b.кадры.All(f => AssetDatabase.GetAssetPath(f.спрайт) == atlas), "вторая последовательность");
            a = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(walk);
            Check(Id(a.кадры[0].спрайт) == originalId && a.кадры[0].спрайт.rect == rect, "ID и область после расширения");
            Check(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/Reference.prefab").GetComponent<SpriteRenderer>().sprite ==
                a.кадры[0].спрайт, "внешняя ссылка");
            Call(window, "ЗагрузитьАссет", b);
            var sharedId = Id(b.кадры[0].спрайт);
            Stroke(window, Color.yellow, 1.5f, 1.5f);
            Call(window, "ДобавитьПустойЧерновик"); Stroke(window, Color.green);
            Check(Save(window, atlas, null), "правка и добавление в одном атласе");
            b = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(run);
            Check(b.кадры.Count == 3 && Id(b.кадры[0].спрайт) == sharedId &&
                Pixel(atlas, b.кадры[0].спрайт.rect, 1, 1).g > 200 &&
                Pixel(atlas, b.кадры[1].спрайт.rect).g > 200, "обе правки сохранены");
            Call(window, "ЗагрузитьАссет", a);
            Call(window, "ВыбратьКадрИСлой", 0, 0);
            Call(window, "ИзменитьРазмер", 20, 20, false);
            Call(window, "ДобавитьНезависимуюКопиюКадра");
            Stroke(window, Color.white, 19.5f, 19.5f);
            Check(Save(window, atlas, null), "копия с рисунком за исходными границами");
            a = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(walk);
            Check(a.кадры.Count == 5 && Id(a.кадры[0].спрайт) == originalId, "исходный кадр сохранён");
            var last = a.кадры[1].спрайт;
            Check(last != a.кадры[0].спрайт && last.rect.width >= 20, "полный холст независимой копии");
            Call(window, "ЗагрузитьАссет", a);
            Check(Save(window, null, Folder + "/WalkCopy.asset", true), "копия анимации");
            var copy = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(Folder + "/WalkCopy.asset");
            Check(copy != null && Mathf.Approximately(copy.пикселейНаЕдиницу, 37.5f) &&
                copy.кадры[0].спрайт == a.кадры[0].спрайт, "PPU и ссылки копии");
            Call(window, "ЗагрузитьАссет", b);
            Check(Field<List<КадрАнимации>>(window, "кадрыПроекта").Count == 3, "повторное открытие");
            DetachOverflow(window, walk, atlas);
            ManualAtlas(window);
            ReuseSpace(window);
            NewFromDrawing(window);
            EmptyAsset(window);
            Debug.Log("RUNITY_STAGE037_WORKFLOW_PASSED " + checks);
        }
        finally
        {
            if (window != null) Object.DestroyImmediate(window);
            if (created) AssetDatabase.DeleteAsset(Folder);
        }
    }
    static void ManualAtlas(РедакторКартинок window)
    {
        string path = Folder + "/Manual.png", animation = Folder + "/ManualRun.asset";
        var image = new Texture2D(16, 8, TextureFormat.RGBA32, false);
        image.SetPixels32(Enumerable.Repeat(new Color32(80, 90, 100, 255), 128).ToArray()); image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG()); Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 48; importer.SaveAndReimport();
        var factory = new SpriteDataProviderFactories(); factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
        var cuts = new[] {
            new SpriteRect { name = "Left", spriteID = GUID.Generate(), rect = new Rect(0, 0, 8, 8),
                alignment = SpriteAlignment.Custom, pivot = new Vector2(.25f, .75f), border = new Vector4(1, 1, 1, 1) },
            new SpriteRect { name = "Right", spriteID = GUID.Generate(), rect = new Rect(8, 0, 8, 8),
                alignment = SpriteAlignment.Center, pivot = new Vector2(.5f, .5f) } };
        provider.SetSpriteRects(cuts);
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(cuts.Select(c => new SpriteNameFileIdPair(c.name, c.spriteID)).ToList());
        provider.Apply(); importer.SaveAndReimport();
        var original = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(s => s.name == "Left");
        var id = Id(original); var rect = original.rect; var pivot = original.pivot; var border = original.border;
        var go = new GameObject("Manual reference"); go.AddComponent<SpriteRenderer>().sprite = original;
        PrefabUtility.SaveAsPrefabAsset(go, Folder + "/ManualReference.prefab"); Object.DestroyImmediate(go);
        Call(window, "НачатьЧерновуюАнимацию", 8, 8, AssetDatabase.LoadAssetAtPath<Texture2D>(path), 48f);
        Stroke(window, Color.green);
        Check(Save(window, path, animation), "расширение ручного атласа");
        var after = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(s => s.name == "Left");
        Check(Id(after) == id && after.rect == rect && after.pivot == pivot && after.border == border &&
            Mathf.Approximately(after.pixelsPerUnit, 48), "нарезка, ID и параметры исходника");
        Check(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/ManualReference.prefab").GetComponent<SpriteRenderer>().sprite == after,
            "ссылка на ручной спрайт");
        // Изменение целой текстуры должно сохранить данные срезов и скрытые слои.
        Call(window, "ЗагрузитьАссет", after);
        Call(window, "ДобавитьСлой", false);
        Stroke(window, Color.magenta, 1.5f, 1.5f);
        var layers = Field<System.Collections.IList>(window, "слои");
        var hidden = layers[layers.Count - 1];
        hidden.GetType().GetField("виден").SetValue(hidden, false);
        Check((bool)Call(window, "СохранитьАссет", false), "сохранение скрытого слоя среза");
        Call(window, "ЗагрузитьАссет", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        Stroke(window, Color.cyan, 4.5f, 4.5f);
        Check((bool)Call(window, "СохранитьАссет", false), "сохранение целого атласа");
        after = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(s => s.name == "Left");
        Check(Id(after) == id && after.rect == rect && after.pivot == pivot && after.border == border,
            "параметры среза после правки целой текстуры");
        Call(window, "ЗагрузитьАссет", after);
        layers = Field<System.Collections.IList>(window, "слои");
        hidden = layers.Cast<object>().FirstOrDefault(l => !(bool)l.GetType().GetField("виден").GetValue(l));
        Check(hidden != null, "скрытый слой после правки целого атласа");
        var frames = (System.Collections.Generic.List<Color32[]>)hidden.GetType().GetField("кадры").GetValue(hidden);
        Check(frames[0][9].r > 200 && frames[0][9].b > 200, "пиксели скрытого слоя сохранены");

    }
    static void DetachOverflow(РедакторКартинок window, string path, string atlas)
    {
        var animation = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(path);
        var original = Id(animation.кадры[4].спрайт);
        Call(window, "ЗагрузитьАссет", animation);
        int width = Field<int>(window, "ш");
        Call(window, "ИзменитьРазмер", 8, 8, false);
        Check(Field<int>(window, "ш") == width, "уменьшение не обрезает общие спрайты");
        Call(window, "Обрезать", new RectInt(0, 0, 8, 8));
        Check(Field<int>(window, "ш") == width, "обрезка не сдвигает общие спрайты");
        var beforeRotate = (Color32[])Field<Color32[]>(window, "пиксели").Clone();
        Call(window, "Повернуть", true);
        Check(Field<int>(window, "ш") == width && beforeRotate.SequenceEqual(Field<Color32[]>(window, "пиксели")), "поворот не меняет соседние области");
        Call(window, "ИзменитьРазмер", 24, 24, false);
        Call(window, "ВыбратьКадрИСлой", 3, 0);
        Stroke(window, Color.green, 23.5f, 23.5f);
        Call(window, "СоздатьНезависимыйЧерновикКадра");
        Check(Save(window, atlas, null), "отделение после рисования за границами");
        animation = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(path);
        Check(Id(animation.кадры[4].спрайт) == original && animation.кадры[3].спрайт != animation.кадры[4].спрайт &&
            Pixel(atlas, animation.кадры[3].спрайт.rect, 23, 23).g > 200, "полный рисунок отделён от общего спрайта");
        Call(window, "ВыбратьКадрИСлой", 4, 0);
        Call(window, "ИзменитьРазмер", 28, 28, false);
        Stroke(window, Color.blue, 27.5f, 27.5f);
        Call(window, "ДобавитьНезависимуюКопиюКадра");
        Check(Save(window, atlas, null), "копия после рисования за границами");
        animation = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(path);
        Check(animation.кадры.Count == 6 && Id(animation.кадры[4].спрайт) == original &&
            Pixel(atlas, animation.кадры[5].спрайт.rect, 27, 27).b > 200, "исходный спрайт и копия сохранены");
    }

    static void EmptyAsset(РедакторКартинок window)
    {
        string path = Folder + "/Empty.asset", atlas = Folder + "/Empty.png";
        var empty = ScriptableObject.CreateInstance<КадроваяАнимация>();
        var serialized = new SerializedObject(empty);
        serialized.FindProperty("_пикселейНаЕдиницу").floatValue = 72;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(empty, path);
        Call(window, "ЗагрузитьАссет", empty);
        Check(Field<int>(window, "ш") == 32 && Field<int>(window, "в") == 32, "размер пустой анимации");
        Stroke(window, Color.red);
        Call(window, "ДобавитьПустойЧерновик"); Stroke(window, Color.blue);
        Check(Save(window, atlas, null), "рисование в пустом ассете анимации");
        var saved = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(path);
        Check(saved.кадры.Count == 2 && saved.кадры.All(f => f.спрайт != null) &&
            Mathf.Approximately(saved.пикселейНаЕдиницу, 72), "пустая анимация и PPU");
    }

    static void NewFromDrawing(РедакторКартинок window)
    {
        window.Новая(8, 8); Stroke(window, Color.red);
        Call(window, "СоздатьСвязаннуюАнимацию");
        Check(Field<Color32[]>(window, "пиксели")[0].r > 200, "первый рисунок сохранён в анимации");
        Call(window, "ДобавитьПустойЧерновик"); Stroke(window, Color.blue);
        string atlas = Folder + "/Drawing.png", animation = Folder + "/Drawing.asset";
        Check(Save(window, atlas, animation), "сохранение рисунка как анимации");
        var saved = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(animation);
        Check(saved.кадры.Count == 2 && Pixel(atlas, saved.кадры[0].спрайт.rect).r > 200 &&
            Pixel(atlas, saved.кадры[1].спрайт.rect).b > 200, "оба рисунка сохранены");
    }

    static void ReuseSpace(РедакторКартинок window)
    {
        string path = Folder + "/Space.png", animation = Folder + "/Space.asset";
        var image = new Texture2D(32, 16, TextureFormat.RGBA32, false);
        var pixels = new Color32[32 * 16]; pixels[0] = new Color32(255, 0, 0, 255);
        pixels[15 * 32 + 31] = new Color32(0, 0, 255, 255);
        pixels[8] = new Color32(17, 33, 55, 255);
        image.SetPixels32(pixels); image.Apply(); File.WriteAllBytes(path, image.EncodeToPNG()); Object.DestroyImmediate(image);
        НарезкаАтласа.Импортировать(path, new[] { ("Left", new Rect(0, 0, 8, 8)), ("Right", new Rect(24, 8, 8, 8)) }, 32, 16);
        var original = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(s => s.name == "Left");
        var id = Id(original);
        Call(window, "НачатьЧерновуюАнимацию", 8, 8, AssetDatabase.LoadAssetAtPath<Texture2D>(path), 100f);
        Stroke(window, Color.green); Check(Save(window, path, animation), "заполнение свободного места");
        for (int i = 0; i < 3; i++)
        {
            Call(window, "ДобавитьПустойЧерновик"); Stroke(window, Color.yellow);
            Check(Save(window, path, null), "повторное расширение");
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Check(texture.width == 32 && texture.height == 16, "используется свободное место");
        }
        var left = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(s => s.name == "Left");
        Check(Id(left) == id && Pixel(path, new Rect(0, 0, 32, 16), 8, 0).Equals(new Color32(17, 33, 55, 255)),
            "исходный срез и пиксели вне срезов сохранены");
    }
}
#endif
