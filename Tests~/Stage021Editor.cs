#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage021Editor
{
    const string Folder = "Assets/__Runity021";
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static object Call(object o, string name, params object[] args) =>
        o.GetType().GetMethod(name, Hidden).Invoke(o, args);
    static T Get<T>(object o, string name) => (T)o.GetType().GetField(name, Hidden).GetValue(o);
    static void Set(object o, string name, object value) => o.GetType().GetField(name, Hidden).SetValue(o, value);
    static void Clean(object o) => o.GetType().GetProperty("изменено", Hidden).SetValue(o, false);
    static (string, long) Id(Object o)
    {
        Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out string guid, out long id), "Нет ID ассета");
        return (guid, id);
    }

    static void Images()
    {
        var w = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            w.Новая(4, 4);
            Get<Color32[]>(w, "пиксели")[0] = new Color32(255, 0, 0, 255);
            Call(w, "ДобавитьСлой", false);
            Get<Color32[]>(w, "пиксели")[1] = new Color32(0, 255, 0, 128);
            Call(w, "ДобавитьКадр");
            Get<Color32[]>(w, "пиксели")[2] = new Color32(0, 0, 255, 255);
            string path = Folder + "/Frames.png";
            Call(w, "ЗаписатьИзображение", path, true);
            Check(File.Exists(path) && !File.Exists(Folder + "/Frames.frames.json"), "Один PNG");
            var png = File.ReadAllBytes(path);
            Check(ДанныеPNG.Прочитать(png) != null, "Блок слоёв");
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
            Check(sprites.Length == 2, "Два спрайта");
            var firstId = Id(sprites[0]);
            var go = new GameObject("Ссылка");
            go.AddComponent<SpriteRenderer>().sprite = sprites[0];
            string prefabPath = Folder + "/Reference.prefab";
            PrefabUtility.SaveAsPrefabAsset(go, prefabPath); Object.DestroyImmediate(go);

            Clean(w);
            Call(w, "ЗагрузитьАссет", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            Check(Get<IList>(w, "слои").Count == 2 && Get<IList>(w, "кадрыПроекта").Count == 2, "Повторное открытие");
            Call(w, "ВыбратьКадрИСлой", 0, 1);
            Check(Get<Color32[]>(w, "пиксели")[1].g == 255, "Пиксели слоя");
            Call(w, "Запомнить");
            Get<Color32[]>(w, "пиксели")[1] = new Color32(9, 8, 7, 255);
            Call(w, "Отменить");
            Check(Get<Color32[]>(w, "пиксели")[1].g == 255, "Отмена");
            Call(w, "Повторить");
            Check(Get<Color32[]>(w, "пиксели")[1].r == 9, "Повтор");
            Call(w, "ПереместитьКадр", 1);
            Check((bool)Call(w, "Сохранить", false), "Сохранение на месте");
            sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
            Check(Id(sprites[1]) == firstId, "ID следует за кадром");
            var reference = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<SpriteRenderer>().sprite;
            Check(reference != null && Id(reference) == firstId, "Ссылка префаба");
            Clean(w);
            Call(w, "ЗагрузитьАссет", sprites[1]);
            Check(Get<int>(w, "кадр") == 1, "Открыт выбранный кадр");
            Call(w, "ВыбратьКадрИСлой", 1, 1);
            Check(Get<Color32[]>(w, "пиксели")[1].r == 9, "Изменения после импорта");

            var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
            string animPath = Folder + "/Animation.asset";
            AssetDatabase.CreateAsset(animation, animPath);
            Call(w, "ЗаписатьАнимацию", animation);
            Check(animation.количествоКадров == 2 && !animation.кадры[0].индивидуальнаяДлительность, "Кадровая анимация");
            var animId = Id(animation.спрайты[0]);
            Clean(w); Call(w, "ЗагрузитьАссет", animation);
            Call(w, "Запомнить");
            Get<Color32[]>(w, "пиксели")[0] = new Color32(13, 14, 15, 255);
            Call(w, "ЗаписатьАнимацию", animation);
            Check(Id(animation.спрайты[0]) == animId, "ID вложенного спрайта");
            Clean(w); Call(w, "ЗагрузитьАссет", animation);
            Check(Get<Color32[]>(w, "пиксели")[0].r == 13, "Слои внутри анимации");
            animation.длительности.Add(.37f);
            Check(Mathf.Approximately(animation.ДлительностьКадра(0), .37f), "Длительность кадра");
            animation.длительности.Clear();
            Check(Mathf.Approximately(animation.ДлительностьКадра(0), 1 / animation.кадровВСекунду), "Старый FPS");
        }
        finally { Object.DestroyImmediate(w); }
    }

    static void TilesAndModes()
    {
        var w = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            w.Новая(4, 3);
            Set(w, "повторКартинки", ПовторКартинки.ПоX);
            Set(w, "непрозрачность", 1f);
            Set(w, "допуск", 0f);
            var p = Get<Color32[]>(w, "пиксели");
            for (int i = 0; i < p.Length; i++) p[i] = new Color32(255, 255, 255, 255);
            p[4] = p[7] = new Color32(0, 0, 0, 255);
            Call(w, "Залить", 0, 1, Color.red, false);
            Check(p[4].r == 255 && p[7].r == 255, "Заливка через край");
            Set(w, "режимКартинки", РежимРедактораИзображений.Нормали);
            Set(w, "силаНормали", 2f);
            var normals = (Color32[])Call(w, "НормалиИзВысот", p);
            Check(normals.Length == p.Length && normals.All(c => c.b >= 127 && c.a == 255), "Нормализованные нормали");
            Call(w, "ПреобразоватьРежим");
            Call(w, "Отменить");
            Check(Get<Color32[]>(w, "пиксели")[4].r == 255, "Отмена преобразования");
            string normal = Folder + "/Normal.png";
            Call(w, "ЗаписатьИзображение", normal, true);
            var importer = (TextureImporter)AssetImporter.GetAtPath(normal);
            Check(importer.textureType == TextureImporterType.NormalMap && !importer.sRGBTexture, "Линейный импорт нормалей");
        }
        finally { Object.DestroyImmediate(w); }
    }

    static void NativeTexture()
    {
        string path = Folder + "/Native.asset";
        var texture = new Texture2D(4, 2, TextureFormat.RGBA32, false);
        texture.SetPixels32(Enumerable.Repeat(new Color32(20, 40, 60, 255), 8).ToArray()); texture.Apply();
        AssetDatabase.CreateAsset(texture, path);
        var sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(.5f, .5f));
        sprite.name = "Левый"; AssetDatabase.AddObjectToAsset(sprite, texture);
        AssetDatabase.SaveAssetIfDirty(sprite);
        var textureId = Id(texture); var spriteId = Id(sprite);
        var go = new GameObject("Ссылка");
        go.AddComponent<SpriteRenderer>().sprite = sprite;
        string prefab = Folder + "/NativeReference.prefab";
        PrefabUtility.SaveAsPrefabAsset(go, prefab); Object.DestroyImmediate(go);
        var w = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            Call(w, "ЗагрузитьАссет", sprite);
            Call(w, "ДобавитьСлой", false);
            Get<Color32[]>(w, "пиксели")[0] = new Color32(200, 1, 2, 255);
            Check((bool)Call(w, "Сохранить", false), "Сохранение Unity-текстуры");
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single();
            Check(Id(texture) == textureId && Id(sprite) == spriteId, "ID Unity-текстуры и спрайта");
            Check(texture.GetPixels32()[0].r == 200 && texture.GetPixels32()[2].r == 20, "Пиксели и соседняя область");
            var reference = AssetDatabase.LoadAssetAtPath<GameObject>(prefab).GetComponent<SpriteRenderer>().sprite;
            Check(reference != null && Id(reference) == spriteId, "Ссылка на Unity-спрайт");
            Clean(w); Call(w, "ЗагрузитьАссет", sprite);
            Call(w, "ВыбратьКадрИСлой", 0, 1);
            Check(Get<IList>(w, "слои").Count == 2 && Get<Color32[]>(w, "пиксели")[0].r == 200, "Слои Unity-текстуры");
        }
        finally { Object.DestroyImmediate(w); }
    }

    static void AtlasSlices()
    {
        string path = Folder + "/Atlas.png";
        var texture = new Texture2D(4, 2, TextureFormat.RGBA32, false, true);
        texture.SetPixels32(Enumerable.Repeat(new Color32(30, 40, 50, 255), 8).ToArray()); texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG()); Object.DestroyImmediate(texture);
        НарезкаАтласа.Импортировать(path, new[] { ("Левый", new Rect(0, 0, 2, 2)), ("Правый", new Rect(2, 0, 2, 2)) }, 4, 2);
        var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
        var left = Id(sprites[0]); var right = Id(sprites[1]);
        var w = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            Call(w, "ЗагрузитьАссет", sprites[0]);
            Get<Color32[]>(w, "пиксели")[0] = new Color32(200, 1, 2, 255);
            Check((bool)Call(w, "Сохранить", false), "Первый спрайт");
            sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
            Call(w, "ЗагрузитьАссет", sprites[1]);
            Get<Color32[]>(w, "пиксели")[0] = new Color32(3, 210, 4, 255);
            Check((bool)Call(w, "Сохранить", false), "Второй спрайт");
            sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
            Check(Id(sprites[0]) == left && Id(sprites[1]) == right, "ID областей атласа");
            Call(w, "ЗагрузитьАссет", sprites[0]);
            Check(Get<Color32[]>(w, "пиксели")[0].r == 200, "Соседняя область сохранена");
            Call(w, "ЗагрузитьАссет", sprites[1]);
            Check(Get<Color32[]>(w, "пиксели")[0].g == 210, "Отдельные данные областей");
        }
        finally { Object.DestroyImmediate(w); }
    }

    static void Legacy()
    {
        string json = Folder + "/Old.runityimage.json", png = Folder + "/Old.runityimage.png";
        File.WriteAllText(json, "{\"версия\":1,\"ширина\":2,\"высота\":2,\"слои\":[{\"имя\":\"Слой\",\"виден\":true,\"прозрачность\":1}],\"длительности\":[0.1,0.4]}");
        var tex = new Texture2D(4, 2, TextureFormat.RGBA32, false, true);
        tex.SetPixels32(Enumerable.Repeat(new Color32(20, 40, 60, 255), 8).ToArray()); tex.Apply();
        File.WriteAllBytes(png, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        byte[] before = File.ReadAllBytes(png);
        var w = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            Call(w, "ПрочитатьПроект", json);
            Check(Get<IList>(w, "кадрыПроекта").Count == 2, "Старые кадры");
            Call(w, "ЗаписатьИзображение", Folder + "/Migrated.png", true);
            Check(File.ReadAllBytes(png).SequenceEqual(before) && File.Exists(json), "Оригиналы сохранены");
        }
        finally { Object.DestroyImmediate(w); }
    }

    static void GifFrames()
    {
        var type = typeof(ИмпортГифки).Assembly.GetType("ДекодерГифок").GetNestedType("Результат", BindingFlags.NonPublic);
        object result = Activator.CreateInstance(type, true);
        type.GetField("ширина").SetValue(result, 2); type.GetField("высота").SetValue(result, 2);
        var frames = (System.Collections.Generic.List<Color32[]>)type.GetField("кадры").GetValue(result);
        frames.Add(new Color32[4]); frames.Add(new Color32[4]);
        var delays = (System.Collections.Generic.List<int>)type.GetField("задержки").GetValue(result);
        delays.Add(100); delays.Add(370);
        var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
        string path = Folder + "/Gif.asset";
        AssetDatabase.CreateAsset(animation, path);
        typeof(ИмпортГифки).GetMethod("ЗаполнитьКадрами", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new[] { (object)animation, result });
        Check(animation.спрайты.Count == 2 && Mathf.Approximately(animation.ДлительностьКадра(1), .37f), "Импорт задержек GIF");
        Check(animation.спрайты.All(s => AssetDatabase.GetAssetPath(s) == path), "Кадры внутри ассета");
        var w = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            Call(w, "ЗагрузитьАссет", animation);
            var oldId = Id(animation.спрайты[0]);
            Call(w, "ЗаписатьАнимацию", animation);
            Check(Id(animation.спрайты[0]) == oldId, "ID импортированного кадра");
        }
        finally { Object.DestroyImmediate(w); }
    }

    public static void Run()
    {
        try
        {
            Check(Application.isBatchMode && Application.dataPath.Contains("Runity-1134-Verify"), "Нужен проверочный проект");
            Check(!AssetDatabase.IsValidFolder(Folder), "Проверочная папка уже существует");
            AssetDatabase.CreateFolder("Assets", "__Runity021");
            try { Images(); AtlasSlices(); NativeTexture(); TilesAndModes(); Legacy(); GifFrames(); }
            finally { AssetDatabase.DeleteAsset(Folder); }
            Check(!typeof(МанекенRunity).GetMethod("СоздатьМанекенИзProject", BindingFlags.Static | BindingFlags.NonPublic)?.IsDefined(typeof(MenuItem), false) ?? true, "Команда манекена удалена");
            Debug.Log("RUNITY_STAGE021_EDITOR_PASS"); EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    const string Persist = "Assets/__Runity021Persist";

    public static void CreatePersistent()
    {
        try
        {
            Check(Application.isBatchMode && Application.dataPath.Contains("Runity-1134-Verify"), "Нужен проверочный проект");
            Check(!AssetDatabase.IsValidFolder(Persist), "Проверочная папка уже есть");
            AssetDatabase.CreateFolder("Assets", "__Runity021Persist");
            var w = ScriptableObject.CreateInstance<РедакторКартинок>();
            try
            {
                w.Новая(4, 4);
                Get<Color32[]>(w, "пиксели")[0] = new Color32(200, 30, 40, 255);
                Call(w, "ДобавитьСлой", false);
                Get<Color32[]>(w, "пиксели")[1] = new Color32(10, 220, 30, 128);
                Call(w, "ДобавитьКадр");
                Get<System.Collections.Generic.List<КадрАнимации>>(w, "кадрыПроекта")[1].длительность = .37f;
                Call(w, "ЗаписатьИзображение", Persist + "/Image.png", true);
                var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
                AssetDatabase.CreateAsset(animation, Persist + "/Animation.asset");
                Call(w, "ЗаписатьАнимацию", animation);
                var go = new GameObject("Ссылки");
                go.AddComponent<SpriteRenderer>().sprite = AssetDatabase.LoadAllAssetsAtPath(Persist + "/Image.png").OfType<Sprite>().OrderBy(s => s.rect.x).First();
                go.AddComponent<ПроигрывательКадров>().анимация = animation;
                PrefabUtility.SaveAsPrefabAsset(go, Persist + "/Reference.prefab"); Object.DestroyImmediate(go);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                texture.SetPixels32(Enumerable.Repeat(new Color32(10, 20, 30, 255), 4).ToArray()); texture.Apply();
                AssetDatabase.CreateAsset(texture, Persist + "/Native.asset");
                var sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(.5f, .5f));
                sprite.name = "Спрайт"; AssetDatabase.AddObjectToAsset(sprite, texture);
                AssetDatabase.SaveAssetIfDirty(sprite);
                Clean(w); Call(w, "ЗагрузитьАссет", sprite); Call(w, "ДобавитьСлой", false);
                Get<Color32[]>(w, "пиксели")[0] = new Color32(80, 90, 100, 255);
                Check((bool)Call(w, "Сохранить", false), "Сохранение Unity-ассета");
                var nativeRef = new GameObject("Ссылка");
                nativeRef.AddComponent<SpriteRenderer>().sprite = sprite;
                PrefabUtility.SaveAsPrefabAsset(nativeRef, Persist + "/NativeReference.prefab"); Object.DestroyImmediate(nativeRef);
                AssetDatabase.SaveAssets();
            }
            finally { Object.DestroyImmediate(w); }
            Debug.Log("RUNITY_STAGE021_PERSIST_CREATED"); EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    public static void VerifyPersistent()
    {
        try
        {
            Check(Application.isBatchMode && Application.dataPath.Contains("Runity-1134-Verify"), "Нужен проверочный проект");
            var reference = AssetDatabase.LoadAssetAtPath<GameObject>(Persist + "/Reference.prefab");
            var animation = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(Persist + "/Animation.asset");
            Check(reference != null && animation != null, "Ассеты после перезапуска");
            Check(reference.GetComponent<ПроигрывательКадров>().анимация == animation, "Ссылка на анимацию");
            var sprite = AssetDatabase.LoadAllAssetsAtPath(Persist + "/Image.png").OfType<Sprite>().OrderBy(s => s.rect.x).First();
            Check(Id(reference.GetComponent<SpriteRenderer>().sprite) == Id(sprite), "Ссылка на спрайт");
            Check(Mathf.Approximately(animation.ДлительностьКадра(1), .37f), "Длительность после перезапуска");
            var w = ScriptableObject.CreateInstance<РедакторКартинок>();
            try
            {
                Call(w, "ЗагрузитьАссет", AssetDatabase.LoadAssetAtPath<Texture2D>(Persist + "/Image.png"));
                Check(Get<IList>(w, "слои").Count == 2 && Get<IList>(w, "кадрыПроекта").Count == 2, "Слои после перезапуска");
                Call(w, "ЗагрузитьАссет", animation);
                Call(w, "ВыбратьКадрИСлой", 1, 1);
                Check(Get<Color32[]>(w, "пиксели")[1].g == 220, "Пиксели анимации после перезапуска");
                var native = AssetDatabase.LoadAllAssetsAtPath(Persist + "/Native.asset").OfType<Sprite>().Single();
                var nativeRef = AssetDatabase.LoadAssetAtPath<GameObject>(Persist + "/NativeReference.prefab").GetComponent<SpriteRenderer>().sprite;
                Check(nativeRef != null && Id(nativeRef) == Id(native), "Ссылка на Unity-спрайт после перезапуска");
                Clean(w); Call(w, "ЗагрузитьАссет", native); Call(w, "ВыбратьКадрИСлой", 0, 1);
                Check(Get<IList>(w, "слои").Count == 2 && Get<Color32[]>(w, "пиксели")[0].r == 80, "Слои Unity после перезапуска");
            }
            finally { Object.DestroyImmediate(w); }
            AssetDatabase.DeleteAsset(Persist);
            Debug.Log("RUNITY_STAGE021_PERSIST_PASS"); EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
#endif
