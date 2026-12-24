#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage066ImageLifecycle
{
    const string Folder = "Assets/__RunityStage066";
    static void Check(bool value, string message) { if (!value) throw new Exception("Stage066: " + message); }

    public static void Run()
    {
        Stage037Workflow.Guard();
        Check(!Directory.Exists(Folder) && AssetDatabase.LoadMainAssetAtPath(Folder) == null, "папка занята");
        AssetDatabase.CreateFolder("Assets", "__RunityStage066");
        var window = ScriptableObject.CreateInstance<РедакторКартинок>();
        GameObject go = null;
        try
        {
            string path = Folder + "/Character.png";
            var image = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            image.SetPixels32(Enumerable.Repeat(new Color32(220, 30, 20, 255), 64).ToArray()); image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG()); Object.DestroyImmediate(image);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 48;
            importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single();
            var id = Stage037Workflow.Id(sprite);
            byte[] original = File.ReadAllBytes(path);
            go = new GameObject("Character"); go.AddComponent<SpriteRenderer>().sprite = sprite;
            string prefabPath = Folder + "/Character.prefab";
            PrefabUtility.SaveAsPrefabAsset(go, prefabPath); Object.DestroyImmediate(go); go = null;

            Stage037Workflow.Call(window, "НачатьАнимациюСИсточником", sprite, null);
            Stage037Workflow.Call(window, "ДобавитьКадр");
            var frames = Stage037Workflow.Field<System.Collections.Generic.List<КадрАнимации>>(window, "кадрыПроекта");
            Check(frames.Count == 2 && frames.All(f => f.спрайт == sprite), "общий первый кадр");
            Stage037Workflow.Call(window, "СоздатьНезависимыйЧерновикКадра");
            Stage037Workflow.Stroke(window, Color.blue);
            Check(Stage037Workflow.Save(window, Folder + "/Frames.png", Folder + "/Walk.asset"), "сохранение");
            var walk = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(Folder + "/Walk.asset");
            Check(Mathf.Approximately(walk.пикселейНаЕдиницу, sprite.pixelsPerUnit), "PPU первой анимации");
            Check(Stage037Workflow.Id(walk.кадры[0].спрайт) == id && Stage037Workflow.Id(walk.кадры[1].спрайт) != id, "независимый кадр");
            Stage037Workflow.Call(window, "НачатьАнимациюСИсточником", sprite, null);
            Check(Stage037Workflow.Save(window, null, Folder + "/Idle.asset"), "вторая анимация");
            var idle = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(Folder + "/Idle.asset");
            Check(Mathf.Approximately(idle.пикселейНаЕдиницу, sprite.pixelsPerUnit), "PPU второй анимации");
            Check(Stage037Workflow.Id(idle.кадры[0].спрайт) == id && original.SequenceEqual(File.ReadAllBytes(path)), "исходник сохранён");
            Check(Stage037Workflow.Id(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<SpriteRenderer>().sprite) == id, "ссылка префаба");
            var assign = typeof(РедакторКартинок).Assembly.GetType("НазначениеКадровойАнимации")
                .GetMethod("Назначить", BindingFlags.Static | BindingFlags.NonPublic);
            go = new GameObject("Animation target");
            assign.Invoke(null, new object[] { go, walk });
            var player = go.GetComponent<ПроигрывательКадров>();
            Check(player != null && player.анимация == walk, "добавление проигрывателя");
            Undo.FlushUndoRecordObjects();
            assign.Invoke(null, new object[] { go, idle });
            Undo.FlushUndoRecordObjects();
            Check(go.GetComponents<ПроигрывательКадров>().Length == 1 && player.анимация == idle, "повторное назначение");
            Undo.PerformUndo();
            Check(player != null && player.анимация == walk, "отмена назначения");
            Undo.PerformRedo();
            Check(player != null && player.анимация == idle, "повтор назначения");
            Stage037Workflow.Call(window, "НачатьАнимациюСИсточником", sprite, null);
            try
            {
                File.AppendAllText(path, "external change");
                bool rejected = false;
                try { Stage037Workflow.Call(window, "ПроверитьВерсииСохранения", new object[] { null }); }
                catch (TargetInvocationException error) when (error.InnerException is IOException) { rejected = true; }
                Check(rejected, "внешнее изменение должно остановить сохранение");
            }
            finally { File.WriteAllBytes(path, original); }
            Debug.Log("STAGE066 IMAGE LIFECYCLE PASS");
        }
        finally
        {
            if (go != null) Object.DestroyImmediate(go);
            Object.DestroyImmediate(window);
            AssetDatabase.DeleteAsset(Folder);
        }
    }
}
#endif
