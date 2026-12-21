#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Проверка общих источников в двух настоящих Unity-ассетах.
public static class Stage036SharedSprite
{
    const string Folder = "Assets/__RunityStage036";
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception("Stage036: " + message);
    }
    static object Call(РедакторКартинок window, string name, params object[] args) =>
        (window.GetType().GetMethod(name, Hidden) ?? throw new MissingMethodException(name)).Invoke(window, args);
    static T Field<T>(РедакторКартинок window, string name) =>
        (T)window.GetType().GetField(name, Hidden).GetValue(window);
    static void Set(РедакторКартинок window, string name, object value) =>
        window.GetType().GetField(name, Hidden).SetValue(window, value);
    static (string, long) Id(Object asset)
    {
        Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long id), "нет ID");
        return (guid, id);
    }
    static Sprite Import(string path, Color32 color)
    {
        var image = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        image.SetPixels32(Enumerable.Repeat(color, 16).ToArray()); image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG()); Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    static КадроваяАнимация Animation(string path, params Sprite[] sprites)
    {
        var asset = ScriptableObject.CreateInstance<КадроваяАнимация>();
        foreach (var sprite in sprites)
            asset.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), 0, sprite));
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }
    static Color32 Pixel(string path)
    {
        var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            Check(image.LoadImage(File.ReadAllBytes(path)), "PNG не читается");
            return image.GetPixels32()[0];
        }
        finally { Object.DestroyImmediate(image); }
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
        checks = 0;
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"), "нужен проверочный проект");
        Check(!Directory.Exists(Folder) && AssetDatabase.LoadMainAssetAtPath(Folder) == null, "папка занята");
        bool created = false;
        РедакторКартинок window = null;
        try
        {
            AssetDatabase.CreateFolder("Assets", "__RunityStage036"); created = true;
            string sharedPath = Folder + "/Shared.png", otherPath = Folder + "/Other.png";
            var shared = Import(sharedPath, new Color32(220, 0, 0, 255));
            var other = Import(otherPath, new Color32(0, 0, 220, 255));
            Check(shared != null && other != null, "импорт");
            var sharedId = Id(shared); var otherId = Id(other);
            var a = Animation(Folder + "/Walk.asset", shared, shared, other);
            var b = Animation(Folder + "/Run.asset", shared);
            var c = Animation(Folder + "/Other.asset", other);
            window = ScriptableObject.CreateInstance<РедакторКартинок>();
            Call(window, "ЗагрузитьАссет", a);
            Call(window, "ДобавитьСлой", false);
            Stroke(window, Color.green);
            Call(window, "ВыбратьКадрИСлой", 1, 1);
            Check(Field<Color32[]>(window, "пиксели")[0].g > 200, "повторный кадр не видит правку");
            Check((bool)Call(window, "СохранитьАссет", false), "сохранение правки из анимации");
            AssetDatabase.ImportAsset(sharedPath, ImportAssetOptions.ForceSynchronousImport);
            var reloaded = AssetDatabase.LoadAssetAtPath<Sprite>(sharedPath);
            Check(Id(reloaded) == sharedId && Id(other) == otherId, "ID изменились");
            var color = Pixel(sharedPath);
            Check(color.g > 200 && color.r < 50 && color.a == 255, "изменение не записано в исходный PNG");
            Check(Pixel(otherPath).Equals(new Color32(0, 0, 220, 255)), "изменён другой PNG");
            Check(a.кадры.Count == 3 && a.кадры[0].спрайт == reloaded && a.кадры[1].спрайт == reloaded &&
                b.кадры[0].спрайт == reloaded && c.кадры[0].спрайт == other, "ссылки или порядок изменились");
            Call(window, "ЗагрузитьАссет", b);
            var composite = (Color32[])Call(window, "СобратьКадр", 0, false);
            Check(composite[0].g > 200, "другая анимация не видит правку");
            Check(Field<System.Collections.IList>(window, "слои").Count >= 2, "слои не восстановлены");
            Call(window, "ЗагрузитьАссет", a);
            string copyPath = Folder + "/Copy.png";
            Call(window, "СоздатьНезависимуюКопиюКадра");
            Call(window, "ВыбратьКадрИСлой", 0, 1);
            Stroke(window, Color.yellow);
            Check((bool)Call(window, "СохранитьПодготовленные", copyPath, null, false), "сохранение независимой копии");
            var copy = AssetDatabase.LoadAssetAtPath<Sprite>(copyPath);
            Check(copy != null && a.кадры[0].спрайт == copy && a.кадры[1].спрайт == reloaded &&
                b.кадры[0].спрайт == reloaded, "ссылки независимой копии");
            Check(Pixel(sharedPath).Equals(color), "копия изменила исходный PNG");
            var copied = Pixel(copyPath);
            Check(copied.r > 200 && copied.g > 200 && copied.b < 50, "правка копии не записана");
            Debug.Log("RUNITY_STAGE036_SHARED_PASSED " + checks);
        }
        finally
        {
            if (window != null) Object.DestroyImmediate(window);
            if (created) AssetDatabase.DeleteAsset(Folder);
        }
    }
}
#endif
