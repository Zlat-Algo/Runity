#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage056ImageAudit
{
    const string Folder = "Assets/__RunityStage056";
    static void Check(bool value, string message) { if (!value) throw new Exception("Stage056: " + message); }
    static byte[] Header(uint width, uint height)
    {
        byte[] b = new byte[33];
        new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82 }.CopyTo(b, 0);
        for (int i = 0; i < 4; i++) { b[16 + i] = (byte)(width >> (24 - i * 8)); b[20 + i] = (byte)(height >> (24 - i * 8)); }
        return b;
    }
    static void HeaderChecks()
    {
        var method = typeof(РедакторКартинок).GetMethod("РазмерPNG", BindingFlags.NonPublic | BindingFlags.Static);
        Vector2Int Read(byte[] data) => (Vector2Int)method.Invoke(null, new object[] { data, 8192, 67108864L });
        void Reject(byte[] data)
        {
            try { Read(data); } catch (TargetInvocationException e) when (e.InnerException is InvalidDataException) { return; }
            throw new Exception("Stage056: повреждённый или чрезмерный IHDR принят");
        }
        Check(Read(Header(4096, 4096)) == new Vector2Int(4096, 4096), "граничный IHDR");
        Reject(Header(8193, 1)); Reject(Header(uint.MaxValue, 1)); Reject(Header(0, 10)); Reject(new byte[8]);
        var canvas = typeof(РедакторКартинок).GetMethod("РазмерПроектаДопустим", BindingFlags.NonPublic | BindingFlags.Static);
        Check(!(bool)canvas.Invoke(null, new object[] { 4097, 4097, 1, 1 }), "лимит холста");
    }
    static void BackgroundChecks()
    {
        var window = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            window.Новая(12, 12);
            var pixels = Stage037Workflow.Field<Color32[]>(window, "пиксели");
            for (int y = 0; y < 12; y++)
                for (int x = 0; x < 12; x++)
                    pixels[y * 12 + x] = x >= 2 && x < 10 && y >= 2 && y < 10
                        ? new Color32(255, 0, 0, 255) : new Color32(255, 255, 255, 255);
            Stage037Workflow.Call(window, "ОткрытьПредпросмотрФона");
            Check(pixels[0].a == 255, "предпросмотр не меняет исходник");
            var preview = Stage037Workflow.Field<Texture2D>(window, "результатУдаления");
            Check(preview != null && preview.GetPixels32()[0].a == 0 && preview.GetPixels32()[39].a == 255,
                "прозрачный фон и сохранённая середина");
            Stage037Workflow.Call(window, "ПрименитьУдалениеФона");
            Check(Stage037Workflow.Field<Color32[]>(window, "пиксели")[0].a == 0, "применение");
            Stage037Workflow.Call(window, "Отменить");
            Check(Stage037Workflow.Field<Color32[]>(window, "пиксели")[0].a == 255, "отмена");
            Stage037Workflow.Call(window, "Повторить");
            Check(Stage037Workflow.Field<Color32[]>(window, "пиксели")[0].a == 0, "повтор");
            Stage037Workflow.Call(window, "ОткрытьПредпросмотрФона");
            Stage037Workflow.Call(window, "ЗакрытьПредпросмотрФона");
            Check(Stage037Workflow.Field<Color32[]>(window, "пиксели")[0].a == 0, "закрытие без применения");
        }
        finally { Object.DestroyImmediate(window); }
    }
    public static void Run()
    {
        Stage037Workflow.Guard();
        Check(!Directory.Exists(Folder) && AssetDatabase.LoadMainAssetAtPath(Folder) == null, "папка занята");
        bool created = false; РедакторКартинок window = null;
        try
        {
            HeaderChecks();
            BackgroundChecks();
            AssetDatabase.CreateFolder("Assets", "__RunityStage056"); created = true;
            string path = Folder + "/Source.png", atlas = Folder + "/Copy.png", animation = Folder + "/Copy.asset";
            var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            tex.SetPixels32(Enumerable.Repeat(new Color32(23, 45, 67, 255), 64).ToArray()); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 48; importer.SaveAndReimport();
            var factory = new SpriteDataProviderFactories(); factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
            var cut = new SpriteRect { name = "Source", spriteID = GUID.Generate(), rect = new Rect(0, 0, 8, 8),
                alignment = SpriteAlignment.Custom, pivot = new Vector2(.25f, .75f), border = new Vector4(1, 2, 3, 1) };
            provider.SetSpriteRects(new[] { cut });
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(new[] { new SpriteNameFileIdPair(cut.name, cut.spriteID) });
            var outline = new[] { new Vector2(-3, -2), new Vector2(3, -2), new Vector2(2, 3), new Vector2(-3, 2) };
            provider.GetDataProvider<ISpriteOutlineDataProvider>().SetOutlines(cut.spriteID, new() { outline });
            provider.GetDataProvider<ISpritePhysicsOutlineDataProvider>().SetOutlines(cut.spriteID, new() { outline });
            provider.Apply(); importer.SaveAndReimport();
            var source = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single();
            window = ScriptableObject.CreateInstance<РедакторКартинок>();
            Stage037Workflow.Call(window, "НачатьЧерновуюАнимацию", 9, 9, null, 100f);
            Stage037Workflow.Call(window, "ДобавитьИсточникКадром", new КадрАнимации(Guid.NewGuid().ToString("N"), 0, source), true);
            Stage037Workflow.Call(window, "СоздатьНезависимыйЧерновикКадра");
            // Снимок до перезагрузки должен сохранить скрытые слои и версии источников.
            Stage037Workflow.Call(window, "ДобавитьСлой", false);
            Stage037Workflow.Stroke(window, Color.magenta);
            Stage037Workflow.Call(window, "ПодготовитьПерезагрузку");
            Stage037Workflow.Set(window, "слои", null); Stage037Workflow.Set(window, "пиксели", null);
            Stage037Workflow.Call(window, "ВосстановитьПослеПерезагрузки");
            Check(Stage037Workflow.Field<Color32[]>(window, "пиксели").Any(p => p.r > 200 && p.b > 200), "пиксели после восстановления");
            Check(Stage037Workflow.Save(window, atlas, animation), "сохранение копии");
            var saved = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(animation);
            var copy = saved.кадры.Last().спрайт;
            Check(copy != null && Mathf.Approximately(copy.pixelsPerUnit, source.pixelsPerUnit), "PPU");
            Check(Mathf.Approximately(saved.пикселейНаЕдиницу, source.pixelsPerUnit), "PPU анимации");
            // Размер холста на один пиксель больше исходника по обеим осям.
            Check((copy.pivot - source.pivot).sqrMagnitude < .01f && copy.border == source.border + new Vector4(0, 0, 1, 1), "pivot и border");
            var targetImporter = (TextureImporter)AssetImporter.GetAtPath(atlas);
            var target = factory.GetSpriteEditorDataProviderFromObject(targetImporter); target.InitSpriteEditorDataProvider();
            var targetRect = target.GetSpriteRects().Single(r => r.name == copy.name);
            Check(target.GetDataProvider<ISpriteOutlineDataProvider>().GetOutlines(targetRect.spriteID).Count == 1 &&
                target.GetDataProvider<ISpritePhysicsOutlineDataProvider>().GetOutlines(targetRect.spriteID).Count == 1, "контуры");
            Debug.Log("STAGE056 IMAGE AUDIT PASS");
        }
        finally
        {
            if (window != null) Object.DestroyImmediate(window);
            if (created) AssetDatabase.DeleteAsset(Folder);
        }
    }
}
#endif
