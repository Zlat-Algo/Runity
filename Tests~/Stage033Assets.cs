#if UNITY_EDITOR
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

// Запуск в отдельном проекте Unity под RunityTemp. Ассеты создаются обычным импортом Unity.
public static class Stage033Assets
{
    const string Folder = "Assets/__RunityStage033";
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception("Stage033: " + message);
    }
    static object Call(object target, string name, params object[] args)
    {
        var method = target.GetType().GetMethod(name, Hidden);
        if (method == null) throw new MissingMethodException(name);
        return method.Invoke(target, args);
    }
    static T Field<T>(object target, string name) =>
        (T)target.GetType().GetField(name, Hidden).GetValue(target);
    static void Set(object target, string name, object value) =>
        target.GetType().GetField(name, Hidden).SetValue(target, value);

    static Sprite[] ImportAtlas(string path, int count)
    {
        var image = new Texture2D(count * 4, 4, TextureFormat.RGBA32, false);
        var pixels = new Color32[count * 16];
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < count * 4; x++)
                pixels[y * count * 4 + x] = x < 4 ? new Color32(220, 30, 20, 255) : new Color32(20, 40, 220, 255);
        image.SetPixels32(pixels); image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG()); Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        var factory = new SpriteDataProviderFactories(); factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();
        var rects = Enumerable.Range(0, count).Select(i => new SpriteRect {
            name = "Manual_" + i, spriteID = GUID.Generate(), rect = new Rect(i * 4, 0, 4, 4),
            alignment = SpriteAlignment.Center, pivot = new Vector2(.5f, .5f) }).ToArray();
        provider.SetSpriteRects(rects);
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
            rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToList());
        provider.Apply(); importer.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
    }

    static КадроваяАнимация Animation(string path, params Sprite[] sprites)
    {
        var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
        foreach (var sprite in sprites)
            animation.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), 0, sprite));
        AssetDatabase.CreateAsset(animation, path);
        AssetDatabase.SaveAssetIfDirty(animation);
        return animation;
    }
    static (string, long) Id(Object asset)
    {
        Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long id), "нет постоянного ID");
        return (guid, id);
    }
    static void Stroke(РедакторКартинок window, Color color)
    {
        var pixels = Field<Color32[]>(window, "пиксели");
        Call(window, "Запомнить");
        Set(window, "доДействия", pixels.Clone());
        Set(window, "покрытие", new float[pixels.Length]);
        Set(window, "цветДействия", color);
        Set(window, "инструмент", ИнструментКартинки.Карандаш);
        Set(window, "размер", 1f); Set(window, "непрозрачность", 1f);
        Call(window, "Штамп", new Vector2(.5f, .5f));
        Call(window, "ПрименитьПокрытие");
    }
    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"), "нужен проверочный проект");
        Check(!Directory.Exists(Folder) && AssetDatabase.LoadMainAssetAtPath(Folder) == null, "папка проверки занята");
        bool created = false;
        РедакторКартинок window = null;
        try
        {
            AssetDatabase.CreateFolder("Assets", "__RunityStage033"); created = true;
            var a = ImportAtlas(Folder + "/ManualA.png", 2);
            var b = ImportAtlas(Folder + "/ManualB.png", 1);
            Check(a.Length == 2 && b.Length == 1, "ручная нарезка");
            var first = Animation(Folder + "/Walk.asset", a[0], a[1], a[0], b[0]);
            var second = Animation(Folder + "/Run.asset", a[0], b[0]);
            var other = Animation(Folder + "/Other.asset", b[0]);
            var otherSlice = Animation(Folder + "/OtherSlice.asset", a[1]);
            var go = new GameObject("Reference");
            go.AddComponent<SpriteRenderer>().sprite = a[0];
            PrefabUtility.SaveAsPrefabAsset(go, Folder + "/Reference.prefab");
            Object.DestroyImmediate(go);
            var originalId = Id(a[0]); var originalRect = a[0].rect; var secondId = Id(a[1]);
            window = ScriptableObject.CreateInstance<РедакторКартинок>();
            Call(window, "ЗагрузитьАссет", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/ManualA.png"));
            var linked = ((System.Collections.IEnumerable)Call(window, "СвязанныеАнимации")).Cast<КадроваяАнимация>().ToArray();
            Check(linked.Contains(first) && linked.Contains(second) && linked.Contains(otherSlice) && !linked.Contains(other), "поиск ручных связей");
            Call(window, "ВыбратьАнимацию", first);
            Check(Field<System.Collections.Generic.List<КадрАнимации>>(window, "кадрыПроекта").Count == 4, "открытие нескольких атласов");
            Call(window, "ПереместитьКадр", 1);
            Check((bool)Call(window, "СохранитьАссет", false), "сохранение порядка");
            Check(first.кадры[0].спрайт == a[1] && first.кадры[1].спрайт == a[0] &&
                first.кадры[2].спрайт == a[0] && first.кадры[3].спрайт == b[0], "порядок и повторы");
            Check(second.кадры.Count == 2 && second.кадры[0].спрайт == a[0], "другая анимация не изменилась");
            Check(Id(a[0]) == originalId && Id(a[1]) == secondId && a[0].rect == originalRect, "нарезка не переместилась");
            Selection.objects = new Object[] { a[0], b[0] };
            Call(window, "ДобавитьВыделенныеСпрайты");
            Check(Field<System.Collections.Generic.List<КадрАнимации>>(window, "кадрыПроекта").Count == 6, "добавление выбранных спрайтов");
            Call(window, "Отменить");
            Check(Field<System.Collections.Generic.List<КадрАнимации>>(window, "кадрыПроекта").Count == 4, "отмена добавления одной командой");
            Check(!(bool)window.GetType().GetProperty("изменено", Hidden).GetValue(window), "отмена вернула сохранённое состояние");
            Call(window, "ЗагрузитьАссет", a[0]);
            linked = ((System.Collections.IEnumerable)Call(window, "СвязанныеАнимации")).Cast<КадроваяАнимация>().ToArray();
            Check(linked.Contains(first) && linked.Contains(second) && !linked.Contains(otherSlice), "связи выбранного спрайта");
            Stroke(window, Color.green);
            Check((bool)Call(window, "СохранитьАссет", false), "сохранение общего спрайта");
            AssetDatabase.ImportAsset(Folder + "/ManualA.png", ImportAssetOptions.ForceSynchronousImport);
            var reloaded = AssetDatabase.LoadAllAssetsAtPath(Folder + "/ManualA.png").OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
            Check(Id(reloaded[0]) == originalId && reloaded[0].rect == originalRect, "ID после редактирования");
            Check(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/Reference.prefab").GetComponent<SpriteRenderer>().sprite == reloaded[0], "внешняя ссылка");
            Check(AssetDatabase.MoveAsset(Folder + "/ManualA.png", Folder + "/Moved.png") == "", "перемещение");
            var moved = AssetDatabase.LoadAllAssetsAtPath(Folder + "/Moved.png").OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
            Check(Id(moved[0]) == originalId, "ID после перемещения");
            Call(window, "ЗагрузитьАссет", moved[0]);
            linked = ((System.Collections.IEnumerable)Call(window, "СвязанныеАнимации")).Cast<КадроваяАнимация>().ToArray();
            Check(linked.Contains(first) && linked.Contains(second), "связи после перемещения");
            Call(window, "ЗагрузитьАссет", first);
            Check(Field<System.Collections.Generic.List<КадрАнимации>>(window, "кадрыПроекта").Any(f => f.спрайт == b[0]), "открытие анимации после перемещения");
            var animationId = Id(first);
            Check(AssetDatabase.RenameAsset(Folder + "/Walk.asset", "WalkRenamed") == "", "переименование анимации");
            Check(Id(AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(Folder + "/WalkRenamed.asset")) == animationId, "ID анимации после переименования");
            WholeAtlasLayers(window, Folder + "/Moved.png");
            ResizeSingle(window);
            EmbeddedMigration(window);
            Debug.Log("RUNITY_STAGE033_ASSETS_PASSED " + checks);
        }
        finally
        {
            if (window != null) Object.DestroyImmediate(window);
            if (created) AssetDatabase.DeleteAsset(Folder);
        }
    }

    static void ResizeSingle(РедакторКартинок window)
    {
        string path = Folder + "/Single.png";
        var image = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        image.SetPixels32(Enumerable.Repeat(new Color32(90, 60, 30, 255), 16).ToArray()); image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG()); Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
        importer.SaveAndReimport();
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        var id = Id(sprite);
        var go = new GameObject("Resize reference"); go.AddComponent<SpriteRenderer>().sprite = sprite;
        PrefabUtility.SaveAsPrefabAsset(go, Folder + "/ResizeReference.prefab"); Object.DestroyImmediate(go);
        Call(window, "ЗагрузитьАссет", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        Call(window, "ИзменитьРазмер", 6, 6, true);
        Check((bool)Call(window, "СохранитьАссет", false), "изменение размера целой картинки");
        var resized = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        Check(resized.rect.width == 6 && Id(resized) == id &&
            AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/ResizeReference.prefab").GetComponent<SpriteRenderer>().sprite == resized,
            "ссылки после изменения размера");
    }

    static void WholeAtlasLayers(РедакторКартинок window, string path)
    {
        Call(window, "ЗагрузитьАссет", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        Check(Field<int>(window, "ш") == 8, "весь атлас открывается целиком");
        Call(window, "ДобавитьСлой", false);
        Stroke(window, Color.magenta);
        Check((bool)Call(window, "СохранитьАссет", false), "сохранение слоёв атласа");
        var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
        Call(window, "ЗагрузитьАссет", sprites[1]);
        Stroke(window, Color.yellow);
        Check((bool)Call(window, "СохранитьАссет", false), "сохранение соседнего спрайта");
        sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
        Call(window, "ЗагрузитьАссет", sprites[0]);
        Check(Field<System.Collections.IList>(window, "слои").Count >= 2, "слои соседнего спрайта сохранены");
        var composite = (Color32[])Call(window, "СобратьКадр", 0, false);
        Check(composite[0].r > 200 && composite[0].b > 200, "пиксели соседнего спрайта сохранены");
    }

    static void EmbeddedMigration(РедакторКартинок window)
    {
        string path = Folder + "/Legacy.asset";
        var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
        AssetDatabase.CreateAsset(animation, path);
        var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "Legacy pixels" };
        texture.SetPixels32(Enumerable.Repeat(new Color32(80, 90, 100, 255), 16).ToArray()); texture.Apply();
        AssetDatabase.AddObjectToAsset(texture, animation);
        var sprite = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f), 100);
        sprite.name = "Legacy sprite"; AssetDatabase.AddObjectToAsset(sprite, animation);
        animation.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), 0, sprite));
        animation.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), .25f, sprite));
        animation.данныеРедактирования = LegacyLayers(animation);
        EditorUtility.SetDirty(animation); AssetDatabase.SaveAssets();
        var shared = Animation(Folder + "/LegacyShared.asset", sprite);
        var id = Id(sprite); var textureId = Id(texture);
        var go = new GameObject("Legacy reference");
        go.AddComponent<SpriteRenderer>().sprite = sprite;
        PrefabUtility.SaveAsPrefabAsset(go, Folder + "/LegacyReference.prefab"); Object.DestroyImmediate(go);
        Call(window, "ЗагрузитьАссет", animation);
        window.GetType().GetProperty("изменено", Hidden).SetValue(window, true);
        Check((bool)Call(window, "СохранитьАссет", false), "перенос старых слоёв");
        Call(window, "ЗагрузитьАссет", animation);
        Stroke(window, Color.yellow);
        Check((bool)Call(window, "СохранитьАссет", false), "сохранение встроенных данных");
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var loaded = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(path);
        var reference = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/LegacyReference.prefab").GetComponent<SpriteRenderer>().sprite;
        Check(reference != null && Id(reference) == id && Id(reference.texture) == textureId, "ID встроенного спрайта и текстуры");
        Check(loaded.кадры.Count == 2 && loaded.кадры[1].длительность == .25f, "длительность встроенного кадра");
        Check(loaded.кадры.All(f => f.спрайт == reference), "общий встроенный спрайт сохранён");
        Check(shared.кадры[0].спрайт == reference && reference.texture.GetPixels32()[0].r > 200 &&
            reference.texture.GetPixels32()[0].g > 200, "другая анимация видит правку встроенного спрайта");
        Check(loaded.данныеРедактирования == null || loaded.данныеРедактирования.Length == 0, "старые данные перенесены");
    }

    // Формат 4 редактора 1.15.0, включая два кадра одного спрайта.
    static byte[] LegacyLayers(КадроваяАнимация animation)
    {
        using var output = new MemoryStream();
        using (var zip = new DeflateStream(output, System.IO.Compression.CompressionLevel.Optimal, true))
        using (var w = new BinaryWriter(zip, Encoding.UTF8, true))
        {
            void Text(string s) { var bytes = Encoding.UTF8.GetBytes(s); w.Write(bytes.Length); w.Write(bytes); }
            w.Write(0x52554e49); w.Write(4); w.Write(1);
            w.Write(0); w.Write(0); w.Write(4); w.Write(4); w.Write(false);
            w.Write(4); w.Write(4); w.Write(0); w.Write(12f); Text("");
            w.Write(animation.кадры.Count);
            foreach (var f in animation.кадры) { w.Write(f.длительность); Text(f.идентификатор); }
            w.Write(1); Text("Слой 1"); w.Write(true); w.Write(1f);
            foreach (var f in animation.кадры)
                for (int i = 0; i < 16; i++) { w.Write((byte)80); w.Write((byte)90); w.Write((byte)100); w.Write((byte)255); }
        }
        return output.ToArray();
    }
}
#endif
