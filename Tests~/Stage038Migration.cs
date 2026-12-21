#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Реальный импорт PNG и перенос формата 4. Запускать в проверочном проекте RunityTemp.
public static class Stage038Migration
{
    const string Folder = "Assets/__RunityStage038Migration";
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool value, string message)
    { checks++; if (!value) throw new Exception("Stage038: " + message); }
    static object Call(РедакторКартинок window, string name, params object[] args) =>
        (typeof(РедакторКартинок).GetMethod(name, Instance) ?? throw new MissingMethodException(name)).Invoke(window, args);
    static void Fails<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (TargetInvocationException e) when (e.InnerException is T) { checks++; return; }
        catch (Exception e) when (e is T) { checks++; return; }
        throw new Exception("Stage038: " + message);
    }
    static byte[] Png(Color32 color)
    {
        var image = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        try { image.SetPixels32(Enumerable.Repeat(color, 16).ToArray()); image.Apply(); return image.EncodeToPNG(); }
        finally { Object.DestroyImmediate(image); }
    }
    static void Import(string path, byte[] png)
    {
        File.WriteAllBytes(path, png);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
    }
    static (string, long) Id(Object asset)
    {
        Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long id), "нет ID");
        return (guid, id);
    }
    static byte[] Legacy(КадроваяАнимация animation, Color32 hidden)
    {
        using var output = new MemoryStream();
        using (var zip = new DeflateStream(output, System.IO.Compression.CompressionLevel.Optimal, true))
        using (var w = new BinaryWriter(zip, Encoding.UTF8, true))
        {
            void Text(string s) { var bytes = Encoding.UTF8.GetBytes(s); w.Write(bytes.Length); w.Write(bytes); }
            void Pixel(Color32 c) { w.Write(c.r); w.Write(c.g); w.Write(c.b); w.Write(c.a); }
            w.Write(0x52554e49); w.Write(4); w.Write(1);
            w.Write(0); w.Write(0); w.Write(4); w.Write(4); w.Write(false);
            w.Write(4); w.Write(4); w.Write(0); w.Write(12f); Text("");
            w.Write(animation.кадры.Count);
            foreach (var frame in animation.кадры) { w.Write(frame.длительность); Text(frame.идентификатор); }
            w.Write(2);
            Text("Видимый"); w.Write(true); w.Write(1f);
            foreach (var frame in animation.кадры)
                for (int i = 0; i < 16; i++) Pixel(new Color32(220, 30, 20, 255));
            Text("Скрытый"); w.Write(false); w.Write(1f);
            foreach (var frame in animation.кадры)
                for (int i = 0; i < 16; i++) Pixel(hidden);
        }
        return output.ToArray();
    }
    static Color32 HiddenPixel(РедакторКартинок window)
    {
        var layers = (IList)typeof(РедакторКартинок).GetField("слои", Instance).GetValue(window);
        Check(layers.Count == 2, "два слоя");
        object layer = layers[1]; var type = layer.GetType();
        Check(!(bool)type.GetField("виден").GetValue(layer), "скрытый слой");
        return ((System.Collections.Generic.List<Color32[]>)type.GetField("кадры").GetValue(layer))[0][0];
    }
    static void CheckBatchConflict(РедакторКартинок window, КадроваяАнимация animation, string pngPath)
    {
        byte[] original = File.ReadAllBytes(pngPath);
        byte[] layers = ДанныеPNG.Прочитать(original);
        Check(layers != null && layers.Length > 0, "слои PNG после переноса");
        byte[] changed = ДанныеPNG.Записать(Png(new Color32(0, 200, 50, 255)), layers, original);
        Import(pngPath, changed);
        Call(window, "ЗагрузитьАссет", AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath));
        Check((Object)typeof(РедакторКартинок).GetField("целевойАссет", Instance).GetValue(window) == animation,
            "отмена открытия PNG сохранила окно");
        Check(File.ReadAllBytes(pngPath).SequenceEqual(changed) && ДанныеPNG.Прочитать(changed).SequenceEqual(layers),
            "PNG и старые слои остались на диске");

        string path = Folder + "/Native.asset";
        var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        texture.SetPixels32(Enumerable.Repeat(new Color32(0, 200, 50, 255), 16).ToArray()); texture.Apply();
        AssetDatabase.CreateAsset(texture, path);
        var data = ScriptableObject.CreateInstance<ДанныеИзображенияRunity>();
        data.текстура = texture; data.данные = layers; AssetDatabase.AddObjectToAsset(data, texture);
        EditorUtility.SetDirty(data); AssetDatabase.SaveAssets();
        byte[] native = File.ReadAllBytes(path);
        Call(window, "ЗагрузитьАссет", texture);
        Check((Object)typeof(РедакторКартинок).GetField("целевойАссет", Instance).GetValue(window) == animation,
            "отмена открытия нативной текстуры сохранила окно");
        Check(File.ReadAllBytes(path).SequenceEqual(native) && data.данные.SequenceEqual(layers),
            "нативная текстура и слои остались на диске");
    }
    public static void Run()
    {
        checks = 0;
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"), "нужен проверочный проект");
        Check(!Directory.Exists(Folder) && AssetDatabase.LoadMainAssetAtPath(Folder) == null, "папка занята");
        bool created = false;
        РедакторКартинок window = null, other = null;
        try
        {
            AssetDatabase.CreateFolder("Assets", "__RunityStage038Migration"); created = true;
            string pngPath = Folder + "/Source.png", animationPath = Folder + "/Animation.asset";
            byte[] originalPng = Png(new Color32(220, 30, 20, 255));
            Import(pngPath, originalPng);
            var importer = (TextureImporter)AssetImporter.GetAtPath(pngPath);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(pngPath); var spriteId = Id(sprite);
            var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
            animation.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), 0, sprite));
            animation.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), .25f, sprite));
            animation.данныеРедактирования = Legacy(animation, new Color32(0, 0, 200, 255));
            AssetDatabase.CreateAsset(animation, animationPath); AssetDatabase.SaveAssetIfDirty(animation);
            byte[] originalLegacy = (byte[])animation.данныеРедактирования.Clone();
            byte[] originalAsset = File.ReadAllBytes(animationPath);
            window = ScriptableObject.CreateInstance<РедакторКартинок>();
            Call(window, "ЗагрузитьАссет", animation);
            Check(HiddenPixel(window).Equals(new Color32(0, 0, 200, 255)), "старый скрытый слой открыт");

            byte[] changedPng = Png(new Color32(0, 200, 50, 255));
            Import(pngPath, changedPng);
            Fails<IOException>(() => Call(window, "ПроверитьСтаруюАнимациюПередПереносом", animation), "изменение PNG не обнаружено");
            Check(!(bool)Call(window, "СохранитьАссет", false), "конфликт не должен сохраниться");
            Check(File.ReadAllBytes(pngPath).SequenceEqual(changedPng) &&
                File.ReadAllBytes(animationPath).SequenceEqual(originalAsset) &&
                animation.данныеРедактирования.SequenceEqual(originalLegacy), "конфликт уничтожил одну из версий");
            other = ScriptableObject.CreateInstance<РедакторКартинок>();
            Fails<InvalidDataException>(() => Call(other, "ЗагрузитьСтаруюАнимацию", animation), "несовпадающие слои открыты");
            Check(File.ReadAllBytes(pngPath).SequenceEqual(changedPng) && animation.данныеРедактирования.SequenceEqual(originalLegacy),
                "открытие изменило данные");

            Import(pngPath, originalPng);
            Call(window, "ЗагрузитьАссет", animation);
            byte[] hiddenChanged = Legacy(animation, new Color32(200, 0, 200, 255));
            animation.данныеРедактирования = hiddenChanged; EditorUtility.SetDirty(animation); AssetDatabase.SaveAssetIfDirty(animation);
            Fails<IOException>(() => Call(window, "ПроверитьСтаруюАнимациюПередПереносом", animation), "изменение скрытого слоя не обнаружено");
            Check(!(bool)Call(window, "СохранитьАссет", false), "изменённые старые слои перезаписаны");
            Check(animation.данныеРедактирования.SequenceEqual(hiddenChanged) &&
                File.ReadAllBytes(pngPath).SequenceEqual(originalPng), "скрытые данные потеряны");

            Call(window, "ЗагрузитьАссет", animation);
            Check(HiddenPixel(window).Equals(new Color32(200, 0, 200, 255)), "новый скрытый слой открыт");
            Call(window, "ДобавитьПустойЧерновик");
            Check((bool)Call(window, "СохранитьПодготовленные", Folder + "/NewFrames.png", null, false), "перенос слоёв с новым кадром");
            AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(animationPath, ImportAssetOptions.ForceSynchronousImport);
            var reopened = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(animationPath);
            Check(reopened.данныеРедактирования == null || reopened.данныеРедактирования.Length == 0, "старые данные перенесены");
            Check(reopened.кадры.Count == 3 && reopened.кадры[1].спрайт != null, "новый кадр сохранён вместе с переносом");
            Check(Id(reopened.кадры[0].спрайт) == spriteId && reopened.кадры[0].спрайт == reopened.кадры[2].спрайт, "ссылки спрайтов сохранены");
            Call(window, "ЗагрузитьАссет", reopened);
            Check(HiddenPixel(window).Equals(new Color32(200, 0, 200, 255)), "скрытый слой после повторного открытия");
            CheckBatchConflict(window, reopened, pngPath);
            Debug.Log("RUNITY_STAGE038_MIGRATION_PASSED " + checks);
        }
        finally
        {
            if (window != null) Object.DestroyImmediate(window);
            if (other != null) Object.DestroyImmediate(other);
            if (created) AssetDatabase.DeleteAsset(Folder);
        }
    }
}
#endif
