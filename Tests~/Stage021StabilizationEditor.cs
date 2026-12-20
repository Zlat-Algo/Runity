#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage021StabilizationEditor
{
    const string Folder = "Assets/__Runity021Stable";
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
    static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static void Guard() => Check(Application.isBatchMode && Application.dataPath.Contains("Runity-1134-Verify"), "Нужен проверочный проект");
    static object Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Hidden).Invoke(o, args);
    static T Get<T>(object o, string name) => (T)o.GetType().GetField(name, Hidden).GetValue(o);
    static void Set(object o, string name, object value) => o.GetType().GetField(name, Hidden).SetValue(o, value);
    static void Clean(object o) => o.GetType().GetProperty("изменено", Hidden).SetValue(o, false);
    static (string, long) Id(Object o)
    {
        Check(o != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out string guid, out long id), "Нет ID");
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out string g, out long n);
        return (g, n);
    }
    static void Bad(Action action)
    {
        try { action(); }
        catch (TargetInvocationException e) when (e.InnerException is InvalidDataException || e.InnerException is IOException) { return; }
        throw new InvalidOperationException("Некорректные данные приняты");
    }
    static List<КадрАнимации> Frames(object w) => Get<List<КадрАнимации>>(w, "кадрыПроекта");

    static void Validation()
    {
        var w = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            w.Новая(2, 2);
            string path = Folder + "/Invalid.png";
            typeof(КадрАнимации).GetField("_длительность", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(Frames(w)[0], float.NaN);
            typeof(КадрАнимации).GetField("_индивидуальнаяДлительность", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(Frames(w)[0], true);
            Bad(() => Call(w, "ЗаписатьИзображение", path, true));
            Check(!File.Exists(path), "Некорректный PNG записан");
            Frames(w)[0].длительность = .2f;
            Call(w, "ДобавитьКадр");
            Frames(w)[1] = Frames(w)[0].Копия();
            Bad(() => Call(w, "ЗаписатьИзображение", path, true));
            Check(!File.Exists(path), "Повторный ID записан");
            Frames(w)[1] = new КадрАнимации();
            var layer = Get<System.Collections.IList>(w, "слои")[0];
            var field = layer.GetType().GetField("кадры");
            var pixels = (List<Color32[]>)field.GetValue(layer);
            pixels[0] = new Color32[1];
            Bad(() => Call(w, "ЗаписатьИзображение", path, true));
            Check(!File.Exists(path), "Некорректный слой записан");
        }
        finally { Object.DestroyImmediate(w); }
    }

    static void Modes()
    {
        var w = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            w.Новая(4, 3);
            var p = Get<Color32[]>(w, "пиксели");
            for (int i = 0; i < p.Length; i++) p[i] = new Color32((byte)(i * 19), 60, 110, 255);
            Call(w, "ДобавитьСлой", false);
            Get<Color32[]>(w, "пиксели")[4] = new Color32(80, 170, 20, 128);
            Set(w, "соседниеКадры", true);
            foreach (var mode in new[] { РежимРедактораИзображений.Серый, РежимРедактораИзображений.Высота, РежимРедактораИзображений.Маска })
            {
                Set(w, "режимКартинки", mode);
                var preview = (Color32[])Call(w, "ВидКадра", 0);
                Call(w, "ПреобразоватьРежим");
                Check(preview.SequenceEqual((Color32[])Call(w, "ВидКадра", 0)), "Серый предпросмотр и преобразование");
                Color picked = (Color)Call(w, "ЦветПипетки", 0, 4, true);
                Check(((Color32)picked).Equals(preview[4]), "Пипетка серого");
                Call(w, "Отменить");
            }
            Set(w, "режимКартинки", РежимРедактораИзображений.Нормали);
            Set(w, "просмотрНормалейИзВысот", true);
            Set(w, "освещение", false);
            var normal = (Color32[])Call(w, "ВидКадра", 0);
            Call(w, "ПреобразоватьРежим");
            Check(normal.SequenceEqual((Color32[])Call(w, "ВидКадра", 0)), "Нормали предпросмотра и преобразования");
            Check(((Color32)(Color)Call(w, "ЦветПипетки", 0, 4, true)).Equals(normal[4]), "Пипетка нормалей");
            Call(w, "Отменить");
            Check(Get<bool>(w, "просмотрНормалейИзВысот"), "Undo режима нормалей");
        }
        finally { Object.DestroyImmediate(w); }
    }

    static byte[] Inflate(byte[] bytes)
    {
        using var input = new MemoryStream(bytes);
        using var zip = new DeflateStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream(); zip.CopyTo(output); return output.ToArray();
    }
    static byte[] Deflate(byte[] bytes)
    {
        using var output = new MemoryStream();
        using (var zip = new DeflateStream(output, System.IO.Compression.CompressionLevel.Optimal, true)) zip.Write(bytes, 0, bytes.Length);
        return output.ToArray();
    }
    static void WireFormat()
    {
        var w = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            w.Новая(2, 2);
            Frames(w)[0].длительность = .1f;
            var type = typeof(РедакторКартинок);
            object record = Call(w, "ТекущаяЗапись", new RectInt(0, 0, 2, 2), false);
            var list = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(record.GetType()));
            list.Add(record);
            byte[] packed = (byte[])type.GetMethod("Упаковать", Static).Invoke(null, new object[] { list });
            byte[] raw = Inflate(packed);
            Check(BitConverter.ToInt32(raw, 4) == 4, "Версия записи");
            raw = raw.Take(41).Concat(raw.Skip(45)).ToArray();
            Array.Copy(BitConverter.GetBytes(2), 0, raw, 4, 4);
            var read = type.GetMethod("Распаковать", Static);
            var migrated = (System.Collections.IList)read.Invoke(null, new object[] { Deflate(raw) });
            Check(migrated.Count == 1, "Чтение версии 2");
            byte[] upgraded = (byte[])type.GetMethod("Упаковать", Static).Invoke(null, new object[] { migrated });
            Check(BitConverter.ToInt32(Inflate(upgraded), 4) == 4, "Миграция версии 2");
            using var stream = new MemoryStream(raw);
            using var reader = new BinaryReader(stream);
            stream.Position = 12 + 16 + 1 + 8 + 4;
            int textLength = reader.ReadInt32(); stream.Position += textLength;
            Check(reader.ReadInt32() == 1, "Число кадров");
            Array.Copy(BitConverter.GetBytes(float.NaN), 0, raw, (int)stream.Position, 4);
            Bad(() => read.Invoke(null, new object[] { Deflate(raw) }));
        }
        finally { Object.DestroyImmediate(w); }
    }

    static void ModeFiles()
    {
        foreach (var mode in new[] { РежимРедактораИзображений.Серый, РежимРедактораИзображений.Высота,
            РежимРедактораИзображений.Маска, РежимРедактораИзображений.Нормали })
        {
            var w = ScriptableObject.CreateInstance<РедакторКартинок>();
            try
            {
                w.Новая(4, 3);
                var p = Get<Color32[]>(w, "пиксели");
                for (int i = 0; i < p.Length; i++) p[i] = new Color32((byte)(i * 19), 80, 140, 255);
                Set(w, "режимКартинки", mode); Set(w, "освещение", false);
                Set(w, "просмотрНормалейИзВысот", mode == РежимРедактораИзображений.Нормали);
                var expected = (Color32[])Call(w, "ПикселиДляЭкспорта", 0);
                Check((bool)Call(w, "ПодготовитьРежимКСохранению"), "Подготовка режима");
                string path = Folder + "/" + mode + ".png";
                Call(w, "ЗаписатьИзображение", path, true);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Check(!importer.sRGBTexture, "Линейный импорт данных");
                Clean(w); Call(w, "ЗагрузитьАссет", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
                Check(expected.SequenceEqual((Color32[])Call(w, "ПикселиДляЭкспорта", 0)), "Повторное открытие режима " + mode);
            }
            finally { Object.DestroyImmediate(w); }
        }
    }

    static void Eyedropper()
    {
        var w = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            w.Новая(3, 2);
            Get<Color32[]>(w, "пиксели")[1] = new Color32(220, 40, 10, 255);
            Call(w, "ДобавитьСлой", false);
            Get<Color32[]>(w, "пиксели")[1] = new Color32(20, 180, 60, 128);
            Call(w, "ДобавитьКадр");
            Get<Color32[]>(w, "пиксели")[1] = new Color32(0, 0, 255, 255);
            Call(w, "ВыбратьКадрИСлой", 0, 1);
            Set(w, "соседниеКадры", true); Set(w, "братьСоВсехСлоёв", true);
            var composite = (Color32)Call(w, "ЦветКадраБезСоседей", 0, 1);
            Call(w, "Взять", new Vector2(1.2f, .2f), false);
            Check(((Color32)Get<Color>(w, "основной")).Equals(composite), "Пипетка без соседних кадров");
            Set(w, "братьСоВсехСлоёв", false);
            Call(w, "Взять", new Vector2(1.2f, .2f), true);
            Check(((Color32)Get<Color>(w, "второй")).Equals(new Color32(20, 180, 60, 128)), "Пипетка активного слоя");
            Set(w, "режимКартинки", РежимРедактораИзображений.Нормали);
            Set(w, "просмотрНормалейИзВысот", true);
            Call(w, "Взять", new Vector2(1.2f, .2f), false);
            Color gray = Get<Color>(w, "основной");
            Check(gray.r == gray.g && gray.g == gray.b, "Пипетка высот");
            Set(w, "наклонНормали", new Vector2(1, 2)); Set(w, "наклонВторойНормали", new Vector2(3, 4));
            Call(w, "ПоменятьЦвета");
            Check(Get<Vector2>(w, "наклонНормали") == new Vector2(3, 4), "Обмен наклонов");
        }
        finally { Object.DestroyImmediate(w); }
    }

    static void Strip()
    {
        var w = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            w.Новая(2, 2);
            Get<Color32[]>(w, "пиксели")[0] = new Color32(200, 0, 0, 255);
            Call(w, "ДобавитьКадр");
            Get<Color32[]>(w, "пиксели")[0] = new Color32(0, 200, 0, 255);
            string path = Folder + "/Strip.png";
            Call(w, "ЗаписатьИзображение", path, true);
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
            var first = Id(sprites[0]); var second = Id(sprites[1]);
            var go = new GameObject("Ссылка"); go.AddComponent<SpriteRenderer>().sprite = sprites[1];
            PrefabUtility.SaveAsPrefabAsset(go, Folder + "/StripRef.prefab"); Object.DestroyImmediate(go);
            Clean(w); Call(w, "ЗагрузитьАссет", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            Call(w, "ДобавитьКадр");
            Call(w, "ПереместитьКадр", -1);
            Call(w, "ВыбратьКадрИСлой", 2, 0);
            Call(w, "УдалитьКадр");
            Call(w, "ДобавитьКадр");
            Call(w, "ВыбратьКадрИСлой", 1, 0);
            Call(w, "ПереместитьКадр", -1);
            Check((bool)Call(w, "Сохранить", false), "Сохранение состава полосы");
            sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            Check(sprites.Any(s => Id(s) == first) && sprites.Any(s => Id(s) == second), "Срезы сохранены");
            var reference = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/StripRef.prefab").GetComponent<SpriteRenderer>().sprite;
            Check(Id(reference) == second, "Ссылка на удалённый из анимации срез");
            Clean(w); Call(w, "ЗагрузитьАссет", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            Check(Frames(w).Count == 3 && Frames(w).Select(f => f.идентификатор).Distinct().Count() == 3, "Полоса открыта");
        }
        finally { Object.DestroyImmediate(w); }
    }

    static void Reconcile()
    {
        var w = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            w.Новая(3, 3);
            Get<Color32[]>(w, "пиксели")[0] = new Color32(200, 0, 0, 255);
            Call(w, "ДобавитьСлой", false);
            Get<Color32[]>(w, "пиксели")[1] = new Color32(0, 200, 0, 255);
            Call(w, "ДобавитьКадр");
            var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
            AssetDatabase.CreateAsset(animation, Folder + "/Reconcile.asset");
            Call(w, "ЗаписатьАнимацию", animation);
            var retained = animation.кадры[1];
            animation.кадры.RemoveAt(0);
            animation.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), .37f, retained.спрайт));
            Clean(w); Call(w, "ЗагрузитьАссет", animation);
            Check(Get<System.Collections.IList>(w, "слои").Count == 2 && Frames(w).Count == 2 &&
                Frames(w)[0].идентификатор == retained.идентификатор && Frames(w)[1].длительность == .37f, "Согласование состава кадров");
            Call(w, "ВыбратьКадрИСлой", 0, 1);
            Check(Get<Color32[]>(w, "пиксели")[1].g == 200, "Слои сохранённого кадра");
            Call(w, "ЗаписатьАнимацию", animation);
            Clean(w); Call(w, "ЗагрузитьАссет", animation);
            Check(Get<System.Collections.IList>(w, "слои").Count == 2, "Слои после сохранения");
        }
        finally { Object.DestroyImmediate(w); }
    }

    public static void Run()
    {
        try
        {
            Guard(); Check(!AssetDatabase.IsValidFolder(Folder), "Папка уже существует");
            AssetDatabase.CreateFolder("Assets", "__Runity021Stable");
            try { Validation(); WireFormat(); Modes(); ModeFiles(); Eyedropper(); Strip(); Reconcile(); }
            finally { AssetDatabase.DeleteAsset(Folder); }
            Debug.Log("RUNITY_STAGE021_STABLE_PASS"); EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    public static void CreatePersistent()
    {
        try
        {
            Guard(); Check(!AssetDatabase.IsValidFolder(Folder), "Папка уже существует");
            AssetDatabase.CreateFolder("Assets", "__Runity021Stable");
            var texture = new Texture2D(8, 7, TextureFormat.RGBA32, false);
            texture.SetPixels32(Enumerable.Repeat(new Color32(40, 80, 120, 255), 56).ToArray()); texture.Apply();
            AssetDatabase.CreateAsset(texture, Folder + "/Source.asset");
            var small = Sprite.Create(texture, new Rect(2, 1, 4, 3), new Vector2(.25f, .75f), 37, 0, SpriteMeshType.FullRect, new Vector4(1, 1, 1, 1));
            small.name = "Runity_0123456789abcdef0123456789abcdef"; AssetDatabase.AddObjectToAsset(small, texture);
            var large = Sprite.Create(texture, new Rect(0, 0, 6, 5), new Vector2(.5f, .5f), 50);
            large.name = "Большой"; AssetDatabase.AddObjectToAsset(large, texture);
            var go = new GameObject("Ссылка"); go.AddComponent<SpriteRenderer>().sprite = small;
            PrefabUtility.SaveAsPrefabAsset(go, Folder + "/SourceRef.prefab"); Object.DestroyImmediate(go);
            var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
            AssetDatabase.CreateAsset(animation, Folder + "/Old.asset");
            var so = new SerializedObject(animation);
            var frames = so.FindProperty("_кадры"); frames.arraySize = 0;
            so.FindProperty("_кадрыПеренесены").boolValue = false;
            var sprites = so.FindProperty("_спрайты"); sprites.arraySize = 3;
            sprites.GetArrayElementAtIndex(0).objectReferenceValue = small;
            sprites.GetArrayElementAtIndex(1).objectReferenceValue = small;
            sprites.GetArrayElementAtIndex(2).objectReferenceValue = large;
            var durations = so.FindProperty("_длительности"); durations.arraySize = 3;
            durations.GetArrayElementAtIndex(0).floatValue = .25f;
            durations.GetArrayElementAtIndex(1).floatValue = .75f;
            durations.GetArrayElementAtIndex(2).floatValue = .5f;
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(animation); AssetDatabase.SaveAssets();
            Debug.Log("RUNITY_STAGE021_STABLE_CREATED"); EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    public static void VerifyPersistent()
    {
        try
        {
            Guard();
            var animation = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(Folder + "/Old.asset");
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/SourceRef.prefab").GetComponent<SpriteRenderer>().sprite;
            Check(animation != null && animation.кадры.Count == 3, "Миграция кадров");
            Check(animation.кадры[0].идентификатор == "0123456789abcdef0123456789abcdef" &&
                animation.кадры.Select(f => f.идентификатор).Distinct().Count() == 3, "ID миграции");
            Check(animation.кадры[0].спрайт == source && animation.кадры[1].спрайт == source &&
                Mathf.Approximately(animation.ДлительностьКадра(1), .75f), "Повторный спрайт и длительность");
            var w = ScriptableObject.CreateInstance<РедакторКартинок>();
            try
            {
                var id = Id(source); var rect = source.rect; var pivot = source.pivot; float ppu = source.pixelsPerUnit;
                Call(w, "ЗагрузитьАссет", animation);
                Call(w, "ЗаписатьАнимацию", animation);
                Check(Id(animation.кадры[0].спрайт) == id && animation.кадры[0].спрайт.rect == rect &&
                    animation.кадры[0].спрайт.pivot == pivot && animation.кадры[0].спрайт.pixelsPerUnit == ppu, "Сохранение без изменений");
                Call(w, "ПереместитьКадр", 1);
                Check(Frames(w)[0].длительность == .75f && Frames(w)[1].длительность == .25f, "Перестановка длительностей");
                Call(w, "ВыбратьКадрИСлой", 1, 0);
                int width = Get<int>(w, "ш"), height = Get<int>(w, "в");
                Get<Color32[]>(w, "пиксели")[(height - 3) / 2 * width + (width - 4) / 2] = new Color32(210, 10, 20, 255);
                Call(w, "ЗаписатьАнимацию", animation);
                var edited = animation.кадры[1].спрайт;
                Check(Id(animation.кадры[0].спрайт) == id && Id(edited) != id, "Копирование изменённого кадра");
                Check(edited.rect.size == rect.size && edited.pivot == pivot && edited.pixelsPerUnit == ppu &&
                    edited.border == source.border, "Геометрия изменённого кадра");
                File.WriteAllText(Folder + "/ids.txt", string.Join("\n", animation.кадры.Select(f => f.идентификатор)));
                AssetDatabase.SaveAssets();
            }
            finally { Object.DestroyImmediate(w); }
            Debug.Log("RUNITY_STAGE021_STABLE_REOPEN_PASS"); EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    public static void VerifyAgain()
    {
        try
        {
            Guard();
            var animation = AssetDatabase.LoadAssetAtPath<КадроваяАнимация>(Folder + "/Old.asset");
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/SourceRef.prefab").GetComponent<SpriteRenderer>().sprite;
            Check(animation.кадры.Select(f => f.идентификатор).SequenceEqual(File.ReadAllLines(Folder + "/ids.txt")), "ID после перезапуска");
            Check(animation.кадры[0].спрайт == source && animation.кадры[1].спрайт != source &&
                animation.кадры[1].спрайт.rect.size == source.rect.size && animation.кадры[1].спрайт.pivot == source.pivot &&
                animation.кадры[1].спрайт.pixelsPerUnit == source.pixelsPerUnit, "Ссылки и геометрия после перезапуска");
            var w = ScriptableObject.CreateInstance<РедакторКартинок>();
            try { Call(w, "ЗагрузитьАссет", animation); Check(Frames(w).Count == 3, "Повторное открытие"); }
            finally { Object.DestroyImmediate(w); }
            AssetDatabase.DeleteAsset(Folder);
            Debug.Log("RUNITY_STAGE021_STABLE_RESTART_PASS"); EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
#endif
