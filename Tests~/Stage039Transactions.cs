#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage039Transactions
{
    const string Folder = "Assets/__RunityStage039";
    static FieldInfo Fault => typeof(РедакторКартинок).GetField("ТочкаОтказаСохранения",
        BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
        ?? throw new MissingFieldException("ТочкаОтказаСохранения");
    static void Check(bool value, string message) => Stage037Workflow.Check(value, "транзакция, " + message);
    static bool Rejected(Action action)
    {
        try { action(); return false; }
        catch (TargetInvocationException e) when (e.InnerException is IOException || e.InnerException is InvalidOperationException)
        { return true; }
        catch (IOException) { return true; }
    }
    static byte[] Bytes(string path) => File.ReadAllBytes(path);
    static void Same(string path, byte[] bytes) => Check(File.Exists(path) && Bytes(path).SequenceEqual(bytes), "изменился " + path);
    static void FailureAt(РедакторКартинок window, string atlas, string animation, string point)
    {
        bool hit = false;
        Fault.SetValue(null, (Action<string>)(stage => { if (stage == point) { hit = true; throw new IOException("Stage039 fault"); } }));
        try
        {
            bool rejected = Rejected(() => Check(Stage037Workflow.Save(window, atlas, animation), "сохранение вернуло false"));
            Check(hit && rejected, "точка отказа " + point);
        }
        finally { Fault.SetValue(null, null); }
    }
    public static void Run()
    {
        Stage037Workflow.Guard();
        Check(!Directory.Exists(Folder) && AssetDatabase.LoadMainAssetAtPath(Folder) == null, "папка занята");
        bool created = false; РедакторКартинок window = null;
        try
        {
            AssetDatabase.CreateFolder("Assets", "__RunityStage039"); created = true;
            window = ScriptableObject.CreateInstance<РедакторКартинок>();
            string atlas = Folder + "/Actors.png", animation = Folder + "/Walk.asset";
            Stage037Workflow.Call(window, "НачатьЧерновуюАнимацию", 8, 8, null, 64f);
            Stage037Workflow.Stroke(window, Color.red);
            Stage037Workflow.Call(window, "ДобавитьПустойЧерновик"); Stage037Workflow.Stroke(window, Color.blue);
            FailureAt(window, atlas, animation, "после-атласа");
            Check(!File.Exists(atlas) && !File.Exists(atlas + ".meta") && !File.Exists(animation) &&
                !File.Exists(animation + ".meta"), "новые файлы после отказа");
            FailureAt(window, atlas, animation, "после-анимации");
            Check(!File.Exists(atlas) && !File.Exists(atlas + ".meta") && !File.Exists(animation) &&
                !File.Exists(animation + ".meta"), "новые файлы после второго отказа");
            foreach (string point in new[] { "журнал-готов", "перед-записью", "после-записи" })
            {
                FailureAt(window, atlas, animation, point);
                Check(!File.Exists(atlas) && !File.Exists(atlas + ".meta") && !File.Exists(animation) &&
                    !File.Exists(animation + ".meta"), "новые файлы после отказа " + point);
            }
            Check(Stage037Workflow.Save(window, atlas, animation), "повторное сохранение");
            var a = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(animation);
            var spriteId = Stage037Workflow.Id(a.кадры[0].спрайт);
            string clipPath = Folder + "/Reference.anim";
            var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
            var clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, clipPath);
            AnimationUtility.SetObjectReferenceCurve(clip, binding,
                new[] { new ObjectReferenceKeyframe { time = 0, value = a.кадры[0].спрайт } });
            EditorUtility.SetDirty(clip); AssetDatabase.SaveAssetIfDirty(clip);
            byte[] clipBytes = Bytes(clipPath), clipMeta = Bytes(clipPath + ".meta");
            byte[] png = Bytes(atlas), pngMeta = Bytes(atlas + ".meta"), asset = Bytes(animation), assetMeta = Bytes(animation + ".meta");
            Stage037Workflow.Call(window, "ДобавитьПустойЧерновик"); Stage037Workflow.Stroke(window, Color.green);
            FailureAt(window, atlas, null, "после-атласа");
            Same(atlas, png); Same(atlas + ".meta", pngMeta); Same(animation, asset); Same(animation + ".meta", assetMeta);
            AssetDatabase.ImportAsset(atlas, ImportAssetOptions.ForceSynchronousImport);
            a = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(animation);
            Check(Stage037Workflow.Id(a.кадры[0].спрайт) == spriteId && a.кадры.Count == 2, "ссылки после отката");
            Same(clipPath, clipBytes); Same(clipPath + ".meta", clipMeta);
            clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            var referenced = AnimationUtility.GetObjectReferenceCurve(clip, binding)[0].value as Sprite;
            Check(Stage037Workflow.Id(referenced) == spriteId, "ссылка AnimationClip после отката");
            ExternalAnimation(window, a, atlas, animation);
            Overlap(window, false); Overlap(window, true);
            NativeHiddenLayers(window, atlas);
            MultipleSources(window, AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(animation).кадры[0].спрайт, atlas, animation);
            PartialOtherSprite(window);
            NewSession(window, animation);
            UndoSource(window, atlas);
            ExternalDuringSave();
            Debug.Log("RUNITY_STAGE039_TRANSACTIONS_PASSED");
        }
        finally
        {
            Fault.SetValue(null, null);
            if (window != null) Object.DestroyImmediate(window);
            if (created) AssetDatabase.DeleteAsset(Folder);
        }
    }

    static void Recover()
    {
        var method = typeof(РедакторКартинок).GetMethod("ВосстановитьТранзакцииИзображений",
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            ?? throw new MissingMethodException("ВосстановитьТранзакцииИзображений");
        string problem = (string)method.Invoke(null, Array.Empty<object>());
        Check(string.IsNullOrEmpty(problem), "восстановление тестовой транзакции: " + problem);
    }

    // Проверяем реальные записи атласа и анимации. Все внешние версии создаются
    // только для файлов, которыми владеет эта проверка в изолированном проекте.
    static void ExternalDuringSave()
    {
        string atlas = Folder + "/Conflict.png", path = Folder + "/Conflict.asset";
        var window = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            Stage037Workflow.Call(window, "НачатьЧерновуюАнимацию", 8, 8, null, 64f);
            Stage037Workflow.Stroke(window, Color.red);
            Check(Stage037Workflow.Save(window, atlas, path), "исходный конфликтный набор");
            byte[] png = Bytes(atlas), pngMeta = Bytes(atlas + ".meta");
            byte[] asset = Bytes(path), assetMeta = Bytes(path + ".meta");
            Stage037Workflow.Call(window, "ДобавитьПустойЧерновик");
            Stage037Workflow.Stroke(window, Color.blue);
            byte[] external = asset.Concat(System.Text.Encoding.UTF8.GetBytes("\n# external edit before write\n")).ToArray();
            bool hit = false;
            Fault.SetValue(null, (Action<string>)(point =>
            {
                if (point != "после-атласа") return;
                hit = true; File.WriteAllBytes(path, external);
            }));
            try { Check(Rejected(() => Check(Stage037Workflow.Save(window, atlas, null), "ожидался конфликт")), "внешняя запись до записи анимации"); }
            finally { Fault.SetValue(null, null); }
            Check(hit, "точка внешней записи до записи анимации");
            Same(atlas, png); Same(atlas + ".meta", pngMeta); Same(path, external); Same(path + ".meta", assetMeta);
            // Считаем конфликт рассмотренным и возвращаем только собственную тестовую фикстуру.
            File.WriteAllBytes(path, asset);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            Recover();

            // После принудительного импорта ссылки прежнего окна могут устареть.
            // Для следующего сценария создаём отдельный набор и новое окно.
            Object.DestroyImmediate(window);
            window = ScriptableObject.CreateInstance<РедакторКартинок>();
            atlas = Folder + "/ConflictAfter.png"; path = Folder + "/ConflictAfter.asset";
            Stage037Workflow.Call(window, "НачатьЧерновуюАнимацию", 8, 8, null, 64f);
            Stage037Workflow.Stroke(window, Color.red);
            Check(Stage037Workflow.Save(window, atlas, path), "исходный набор после записи");
            png = Bytes(atlas); pngMeta = Bytes(atlas + ".meta");
            asset = Bytes(path); assetMeta = Bytes(path + ".meta");
            Stage037Workflow.Call(window, "ДобавитьПустойЧерновик"); Stage037Workflow.Stroke(window, Color.green);
            external = null; hit = false;
            Fault.SetValue(null, (Action<string>)(point =>
            {
                if (point != "после-анимации") return;
                hit = true;
                Check(!Bytes(path).SequenceEqual(asset), "собственная запись анимации состоялась");
                external = Bytes(path).Concat(System.Text.Encoding.UTF8.GetBytes("\n# external edit before rollback\n")).ToArray();
                File.WriteAllBytes(path, external);
                throw new IOException("Stage039 external edit");
            }));
            try { Check(Rejected(() => Check(Stage037Workflow.Save(window, atlas, null), "ожидался конфликт")), "внешняя запись перед откатом"); }
            finally { Fault.SetValue(null, null); }
            Check(hit && external != null, "точка внешней записи после собственной");
            Same(atlas, png); Same(atlas + ".meta", pngMeta); Same(path, external); Same(path + ".meta", assetMeta);
            File.WriteAllBytes(path, asset);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            Recover();
        }
        finally { Fault.SetValue(null, null); Object.DestroyImmediate(window); }
    }
    static void ExternalAnimation(РедакторКартинок window, КадроваяАнимация animation, string atlas, string path)
    {
        Stage037Workflow.Set(window, "целевойАссет", null);
        // Открываем заново после неудачной записи.
        window.GetType().GetProperty("изменено", Stage037Workflow.Hidden).SetValue(window, false);
        Stage037Workflow.Call(window, "ЗагрузитьАссет", animation);
        Stage037Workflow.Call(window, "ДобавитьПустойЧерновик");
        byte[] png = Bytes(atlas), original = Bytes(path);
        animation.повторять = !animation.повторять; EditorUtility.SetDirty(animation);
        Check(Rejected(() => Check(Stage037Workflow.Save(window, atlas, null), "ожидался конфликт в памяти")), "грязная анимация");
        Same(atlas, png); Same(path, original);
        AssetDatabase.SaveAssetIfDirty(animation);
        byte[] changed = Bytes(path);
        Check(Rejected(() => Check(Stage037Workflow.Save(window, atlas, null), "ожидался конфликт на диске")), "изменённая анимация");
        Same(atlas, png); Same(path, changed);
    }
    static void Overlap(РедакторКартинок window, bool reverse)
    {
        string suffix = reverse ? "BA" : "AB", path = Folder + "/Overlap" + suffix + ".png";
        var image = new Texture2D(12, 8, TextureFormat.RGBA32, false);
        image.SetPixels32(Enumerable.Repeat(new Color32(20, 20, 20, 255), 96).ToArray()); image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG()); Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.SaveAndReimport();
        var factory = new SpriteDataProviderFactories(); factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
        var cuts = new[] {
            new SpriteRect { name = "A", spriteID = GUID.Generate(), rect = new Rect(0, 0, 8, 8) },
            new SpriteRect { name = "B", spriteID = GUID.Generate(), rect = new Rect(4, 0, 8, 8) } };
        provider.SetSpriteRects(cuts);
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(cuts.Select(c => new SpriteNameFileIdPair(c.name, c.spriteID)).ToList());
        provider.Apply(); importer.SaveAndReimport();
        var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name).ToArray();
        Check(sprites.Length == 2, "два пересекающихся среза");
        string animPath = Folder + "/Overlap" + suffix + ".asset";
        var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
        foreach (var sprite in reverse ? sprites.Reverse() : sprites)
            animation.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), 0, sprite));
        AssetDatabase.CreateAsset(animation, animPath);
        window.GetType().GetProperty("изменено", Stage037Workflow.Hidden).SetValue(window, false);
        Stage037Workflow.Call(window, "ЗагрузитьАссет", animation);
        Stage037Workflow.Stroke(window, Color.red, reverse ? .5f : 4.5f, .5f);
        Stage037Workflow.Call(window, "ВыбратьКадрИСлой", 1, 0);
        Stage037Workflow.Stroke(window, Color.blue, reverse ? 4.5f : .5f, .5f);
        byte[] png = Bytes(path), meta = Bytes(path + ".meta"), asset = Bytes(animPath);
        Check(Rejected(() => Check(Stage037Workflow.Save(window, path, null), "ожидался конфликт областей")), "пересекающиеся правки");
        Same(path, png); Same(path + ".meta", meta); Same(animPath, asset);
    }

    static void MultipleSources(РедакторКартинок window, Sprite first, string firstPath, string firstAnimation)
    {
        string secondPath = Folder + "/Second.png", path = Folder + "/Multi.asset";
        var image = new Texture2D(8, 8, TextureFormat.RGBA32, false);
        image.SetPixels32(Enumerable.Repeat(new Color32(0, 0, 200, 255), 64).ToArray()); image.Apply();
        File.WriteAllBytes(secondPath, image.EncodeToPNG()); Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(secondPath, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(secondPath);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single; importer.SaveAndReimport();
        var second = AssetDatabase.LoadAssetAtPath<Sprite>(secondPath);
        var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
        animation.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), 0, first));
        animation.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), 0, second));
        AssetDatabase.CreateAsset(animation, path);
        window.GetType().GetProperty("изменено", Stage037Workflow.Hidden).SetValue(window, false);
        Stage037Workflow.Call(window, "ЗагрузитьАссет", animation);
        Stage037Workflow.Stroke(window, Color.green);
        Stage037Workflow.Call(window, "ВыбратьКадрИСлой", 1, 0); Stage037Workflow.Stroke(window, Color.yellow);
        var paths = new[] { firstPath, secondPath, path, firstAnimation };
        var before = paths.ToDictionary(p => p, Bytes);
        var metas = paths.ToDictionary(p => p, p => Bytes(p + ".meta"));
        FailureAt(window, null, null, "после-источника");
        foreach (string p in paths) { Same(p, before[p]); Same(p + ".meta", metas[p]); }
        AssetDatabase.ImportAsset(firstPath, ImportAssetOptions.ForceSynchronousImport);
        AssetDatabase.ImportAsset(secondPath, ImportAssetOptions.ForceSynchronousImport);
        var reopened = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(path);
        Check(reopened.кадры[0].спрайт != null && reopened.кадры[1].спрайт != null, "ссылки после отката нескольких источников");
    }

    static void UndoSource(РедакторКартинок window, string atlas)
    {
        string other = Folder + "/UndoSource.png", path = Folder + "/Undo.asset";
        var image = new Texture2D(8, 8, TextureFormat.RGBA32, false);
        image.SetPixels32(Enumerable.Repeat(new Color32(80, 90, 100, 255), 64).ToArray()); image.Apply();
        File.WriteAllBytes(other, image.EncodeToPNG()); Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(other, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(other);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single; importer.SaveAndReimport();
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(other);
        var first = AssetDatabase.LoadAllAssetsAtPath(atlas).OfType<Sprite>().First();
        var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
        animation.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), 0, first)); AssetDatabase.CreateAsset(animation, path);
        window.GetType().GetProperty("изменено", Stage037Workflow.Hidden).SetValue(window, false);
        Stage037Workflow.Call(window, "ЗагрузитьАссет", animation);
        Stage037Workflow.Call(window, "ДобавитьИсточникКадром", new КадрАнимации(Guid.NewGuid().ToString("N"), 0, sprite), true);
        Stage037Workflow.Call(window, "Отменить");
        Check(AssetDatabase.DeleteAsset(other), "удаление отменённого источника");
        Check(Stage037Workflow.Save(window, null, null), "отменённый источник не блокирует сохранение");
        Check(AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(path).кадры.Count == 1, "отменённый кадр не вернулся");
    }

    static void NewSession(РедакторКартинок window, string oldPath)
    {
        var old = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(oldPath);
        window.GetType().GetProperty("изменено", Stage037Workflow.Hidden).SetValue(window, false);
        Stage037Workflow.Call(window, "ЗагрузитьАссет", old);
        window.Новая(8, 8);
        Stage037Workflow.Stroke(window, Color.red);
        Stage037Workflow.Call(window, "ДобавитьПустойЧерновик");
        Stage037Workflow.Stroke(window, Color.blue);
        old.повторять = !old.повторять; EditorUtility.SetDirty(old); AssetDatabase.SaveAssetIfDirty(old);
        byte[] external = Bytes(oldPath);
        Check(Stage037Workflow.Save(window, Folder + "/NewSession.png", Folder + "/NewSession.asset"), "новая сессия независима");
        Same(oldPath, external);
    }

    static void PartialOtherSprite(РедакторКартинок window)
    {
        string path = Folder + "/Partial.png", animPath = Folder + "/Partial.asset";
        var image = new Texture2D(12, 8, TextureFormat.RGBA32, false);
        image.SetPixels32(Enumerable.Repeat(new Color32(200, 30, 20, 255), 96).ToArray()); image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG()); Object.DestroyImmediate(image);
        НарезкаАтласа.Импортировать(path, new[] { ("A", new Rect(0, 0, 8, 8)) }, 12, 8);
        var a = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single();
        window.GetType().GetProperty("изменено", Stage037Workflow.Hidden).SetValue(window, false);
        Stage037Workflow.Call(window, "ЗагрузитьАссет", a);
        Stage037Workflow.Stroke(window, Color.green);
        Check((bool)Stage037Workflow.Call(window, "СохранитьАссет", false), "сохранение слоёв A");
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        var factory = new SpriteDataProviderFactories(); factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
        var cuts = provider.GetSpriteRects().ToList();
        cuts.Add(new SpriteRect { name = "B", spriteID = GUID.Generate(), rect = new Rect(4, 0, 8, 8) });
        provider.SetSpriteRects(cuts.ToArray());
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(cuts.Select(c => new SpriteNameFileIdPair(c.name, c.spriteID)).ToList());
        provider.Apply(); importer.SaveAndReimport();
        var b = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(s => s.name == "B");
        var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
        animation.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), 0, b));
        AssetDatabase.CreateAsset(animation, animPath);
        Stage037Workflow.Call(window, "ЗагрузитьАссет", animation);
        Stage037Workflow.Stroke(window, Color.blue);
        byte[] before = Bytes(path), meta = Bytes(path + ".meta"), anim = Bytes(animPath);
        Check(Rejected(() => Check(Stage037Workflow.Save(window, null, null), "ожидался конфликт с A")), "пересечение с другим ассетом");
        Same(path, before); Same(path + ".meta", meta); Same(animPath, anim);
    }

    static void NativeHiddenLayers(РедакторКартинок window, string png)
    {
        string path = Folder + "/Native.asset", animPath = Folder + "/NativeAnimation.asset";
        byte[] source = Bytes(png), packed = ДанныеPNG.Прочитать(source);
        Check(packed != null, "слои PNG");
        var type = typeof(РедакторКартинок);
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var records = type.GetMethod("Распаковать", flags).Invoke(null, new object[] { packed });
        var first = ((IList)records)[0];
        var layers = (IList)first.GetType().GetField("слои").GetValue(first);
        var layer = layers[0];
        var frames = (IList)layer.GetType().GetField("кадры").GetValue(layer);
        var pixels = (Color32[])frames[0];
        int transparent = Array.FindIndex(pixels, p => p.a == 0);
        Check(transparent >= 0, "прозрачный пиксель для скрытых данных");
        pixels[transparent] = new Color32(17, 39, 81, 0);
        var changed = (byte[])type.GetMethod("Упаковать", flags).Invoke(null, new[] { records });
        Check(!changed.SequenceEqual(packed), "изменены только скрытые данные");

        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Check(texture.LoadImage(source), "текстура");
        AssetDatabase.CreateAsset(texture, path);
        var area = (RectInt)first.GetType().GetField("область").GetValue(first);
        var sprite = Sprite.Create(texture, new Rect(area.x, area.y, area.width, area.height), new Vector2(.5f, .5f), 64);
        sprite.name = "Native sprite"; AssetDatabase.AddObjectToAsset(sprite, texture);
        var data = ScriptableObject.CreateInstance<ДанныеИзображенияRunity>();
        data.текстура = texture; data.данные = packed;
        AssetDatabase.AddObjectToAsset(data, texture);
        EditorUtility.SetDirty(data); AssetDatabase.SaveAssets();
        var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
        animation.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), 0, sprite));
        AssetDatabase.CreateAsset(animation, animPath);
        window.GetType().GetProperty("изменено", Stage037Workflow.Hidden).SetValue(window, false);
        Stage037Workflow.Call(window, "ЗагрузитьАссет", animation);
        Stage037Workflow.Stroke(window, Color.green);
        byte[] original = Bytes(path), originalAnimation = Bytes(animPath);
        data.данные = changed; EditorUtility.SetDirty(data);
        Check(Rejected(() => Check(Stage037Workflow.Save(window, null, null), "ожидался конфликт скрытых слоёв")), "скрытые слои в памяти");
        Check(data.данные.SequenceEqual(changed), "грязные слои сохранены в памяти");
        Same(path, original); Same(animPath, originalAnimation);
        AssetDatabase.SaveAssetIfDirty(data);
        byte[] external = Bytes(path);
        Check(Rejected(() => Check(Stage037Workflow.Save(window, null, null), "ожидался конфликт файла")), "скрытые слои на диске");
        Same(path, external); Same(animPath, originalAnimation);
    }
}
#endif
