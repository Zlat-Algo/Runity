#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public enum РежимРедактораИзображений { Цвет, Серый, Высота, Маска, Нормали }
public enum ПовторКартинки { Нет, ПоX, ПоY, ПоXY }

public partial class РедакторКартинок
{
    sealed class Запись
    {
        public RectInt область;
        public bool полосой;
        public int ширина, высота;
        public List<Слой> слои = new();
        public List<float> длительности = new();
        public List<string> id = new();
        public РежимРедактораИзображений режим;
        public string отпечаток;
    }

    Object целевойАссет;
    Object открытыйОбъект;
    RectInt областьАссета;
    bool полосаАссета, выбранСпрайт, нативнаяТекстура;
    string отпечатокФайла;
    РежимРедактораИзображений режимКартинки;
    ПовторКартинки повторКартинки;
    bool освещение = true, инверсияY;
    float силаНормали = 2;
    Vector2 наклонНормали;
    static string НовыйId() => Guid.NewGuid().ToString("N");

    static string Отпечаток(byte[] bytes)
    {
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(bytes));
    }

    static byte[] БайтыПикселей(Color32[] pixels)
    {
        byte[] bytes = new byte[checked(pixels.Length * 4)];
        for (int i = 0, j = 0; i < pixels.Length; i++)
        {
            Color32 c = pixels[i];
            bytes[j++] = c.r; bytes[j++] = c.g; bytes[j++] = c.b; bytes[j++] = c.a;
        }
        return bytes;
    }

    static void Строка(BinaryWriter w, string text)
    {
        byte[] b = Encoding.UTF8.GetBytes(text ?? "");
        if (b.Length > 1024) throw new InvalidDataException("Слишком длинное имя.");
        w.Write(b.Length); w.Write(b);
    }

    static string Строка(BinaryReader r)
    {
        int n = r.ReadInt32();
        if (n < 0 || n > 1024) throw new InvalidDataException("Некорректная строка.");
        byte[] b = r.ReadBytes(n);
        if (b.Length != n) throw new EndOfStreamException();
        return Encoding.UTF8.GetString(b);
    }

    // Один сжатый поток содержит записи независимых областей одного PNG.
    static byte[] Упаковать(List<Запись> записи)
    {
        using var output = new MemoryStream();
        using (var zip = new DeflateStream(output, System.IO.Compression.CompressionLevel.Optimal, true))
        using (var w = new BinaryWriter(zip, Encoding.UTF8, true))
        {
            w.Write(0x52554e49); w.Write(2); w.Write(записи.Count);
            foreach (Запись з in записи)
            {
                ПроверитьРазмер(з.ширина, з.высота, з.слои.Count, з.длительности.Count);
                w.Write(з.область.x); w.Write(з.область.y); w.Write(з.область.width); w.Write(з.область.height);
                w.Write(з.полосой); w.Write(з.ширина); w.Write(з.высота); w.Write((int)з.режим);
                Строка(w, з.отпечаток);
                w.Write(з.длительности.Count);
                for (int i = 0; i < з.длительности.Count; i++) { w.Write(з.длительности[i]); Строка(w, з.id[i]); }
                w.Write(з.слои.Count);
                foreach (Слой с in з.слои)
                {
                    Строка(w, с.имя); w.Write(с.виден); w.Write(с.прозрачность);
                    foreach (Color32[] p in с.кадры) w.Write(БайтыПикселей(p));
                }
            }
        }
        return output.ToArray();
    }

    static List<Запись> Распаковать(byte[] bytes)
    {
        var result = new List<Запись>();
        if (bytes == null || bytes.Length == 0) return result;
        using var input = new MemoryStream(bytes, false);
        using var zip = new DeflateStream(input, CompressionMode.Decompress);
        using var r = new BinaryReader(zip, Encoding.UTF8);
        if (r.ReadInt32() != 0x52554e49 || r.ReadInt32() != 2) throw new InvalidDataException("Версия данных Runity не поддерживается.");
        int count = r.ReadInt32();
        if (count < 1 || count > 256) throw new InvalidDataException("Некорректное число областей.");
        long total = 0;
        for (int k = 0; k < count; k++)
        {
            var з = new Запись { область = new RectInt(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32()),
                полосой = r.ReadBoolean(), ширина = r.ReadInt32(), высота = r.ReadInt32(), режим = (РежимРедактораИзображений)r.ReadInt32() };
            з.отпечаток = Строка(r);
            int frames = r.ReadInt32();
            if (frames < 1 || frames > 128 || !Enum.IsDefined(typeof(РежимРедактораИзображений), з.режим))
                throw new InvalidDataException("Некорректные кадры.");
            for (int i = 0; i < frames; i++)
            {
                float d = r.ReadSingle();
                if (float.IsNaN(d) || float.IsInfinity(d) || d < .01f || d > 60) throw new InvalidDataException("Некорректная длительность.");
                з.длительности.Add(d); string id = Строка(r);
                if (!Guid.TryParseExact(id, "N", out _) || з.id.Contains(id)) throw new InvalidDataException("Некорректный кадр.");
                з.id.Add(id);
            }
            int layers = r.ReadInt32();
            ПроверитьРазмер(з.ширина, з.высота, layers, frames);
            total += (long)з.ширина * з.высота * layers * frames;
            if (total > пределПикселейПроекта * 4) throw new InvalidDataException("Слишком много данных слоёв.");
            int expectedWidth = checked(з.ширина * (з.полосой ? frames : 1));
            if (з.область.x < 0 || з.область.y < 0 || з.область.width != expectedWidth || з.область.height != з.высота)
                throw new InvalidDataException("Некорректная область изображения.");
            for (int s = 0; s < layers; s++)
            {
                var layer = new Слой { имя = Строка(r), виден = r.ReadBoolean(), прозрачность = r.ReadSingle() };
                if (float.IsNaN(layer.прозрачность) || layer.прозрачность < 0 || layer.прозрачность > 1)
                    throw new InvalidDataException("Некорректная прозрачность.");
                for (int f = 0; f < frames; f++)
                {
                    int n = checked(з.ширина * з.высота);
                    byte[] raw = r.ReadBytes(checked(n * 4));
                    if (raw.Length != n * 4) throw new EndOfStreamException();
                    var pixels = new Color32[n];
                    for (int i = 0, j = 0; i < n; i++) pixels[i] = new Color32(raw[j++], raw[j++], raw[j++], raw[j++]);
                    layer.кадры.Add(pixels);
                }
                з.слои.Add(layer);
            }
            result.Add(з);
        }
        if (zip.ReadByte() != -1) throw new InvalidDataException("Лишние данные изображения.");
        return result;
    }

    Запись ТекущаяЗапись(RectInt область, bool полосой)
    {
        СинхронизироватьБуфер();
        return new Запись { область = область, полосой = полосой, ширина = ш, высота = в,
            слои = слои, длительности = длительности, id = idКадров, режим = режимКартинки };
    }

    void ПрименитьЗапись(Запись з)
    {
        слои = з.слои; длительности = з.длительности; idКадров = з.id; режимКартинки = з.режим;
        панельОткрыта = слои.Count > 1 || длительности.Count > 1;
        слой = кадр = 0; играет = false;
        Установить(з.ширина, з.высота, слои[0].кадры[0]);
    }

    static Color32[] ВырезатьОбласть(Color32[] source, int width, RectInt rect)
    {
        if (rect.x < 0 || rect.y < 0 || rect.width <= 0 || rect.height <= 0 ||
            rect.xMax > width || (long)rect.yMax * width > source.Length) throw new InvalidDataException("Область вне изображения.");
        var result = new Color32[checked(rect.width * rect.height)];
        for (int y = 0; y < rect.height; y++) Array.Copy(source, (rect.y + y) * width + rect.x, result, y * rect.width, rect.width);
        return result;
    }

    static Color32[] ПрочитатьPNG(byte[] bytes, out int width, out int height)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        try
        {
            if (!texture.LoadImage(bytes)) throw new InvalidDataException("Unity не прочитала PNG.");
            width = texture.width; height = texture.height;
            if ((long)width * height > пределПикселейПроекта * 4) throw new InvalidDataException("Слишком большой PNG.");
            return texture.GetPixels32();
        }
        finally { DestroyImmediate(texture); }
    }

    public static void ОткрытьАссет(Object объект)
    {
        var окно = GetWindow<РедакторКартинок>("Редактор картинок");
        окно.minSize = new Vector2(620, 460);
        окно.ЗагрузитьАссет(объект);
    }

    void ЗагрузитьАссет(Object объект)
    {
        if (объект == null) return;
        if (изменено && !EditorUtility.DisplayDialog("Редактор картинок", "Закрыть несохранённые изменения?", "Открыть", "Отмена")) return;
        string path = AssetDatabase.GetAssetPath(объект);
        try
        {
            if (объект is КадроваяАнимация animation) { ЗагрузитьАнимацию(animation); return; }
            Sprite sprite = объект as Sprite;
            Texture2D texture = объект as Texture2D ?? sprite?.texture;
            if (texture == null) throw new InvalidDataException("Выберите текстуру, спрайт или кадровую анимацию.");
            if (path.StartsWith("Assets/", StringComparison.Ordinal) && path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)
                && AssetDatabase.GetAssetPath(texture) == path && AssetDatabase.IsNativeAsset(texture))
            {
                ЗагрузитьНативную(texture, sprite, объект, path);
                return;
            }
            bool png = path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && path.StartsWith("Assets/", StringComparison.Ordinal);
            if (png)
            {
                string legacy = Path.ChangeExtension(path, ".json");
                string frames = Path.ChangeExtension(path, ".frames.json");
                if ((path.EndsWith(".runityimage.png", StringComparison.OrdinalIgnoreCase) && File.Exists(legacy)) ||
                    File.Exists(frames))
                {
                    ПрочитатьПроект(File.Exists(frames) ? frames : legacy);
                    return;
                }
            }
            byte[] raw = png ? File.ReadAllBytes(path) : null;
            List<Запись> records = png ? Распаковать(ДанныеPNG.Прочитать(raw)) : new List<Запись>();
            Color32[] pixels;
            int width, height;
            if (png) pixels = ПрочитатьPNG(raw, out width, out height);
            else
            {
                Texture2D copy = УдалениеФона.Прочитать(texture);
                try { width = copy.width; height = copy.height; pixels = copy.GetPixels32(); }
                finally { DestroyImmediate(copy); }
            }
            RectInt area = sprite == null ? new RectInt(0, 0, width, height) :
                new RectInt(Mathf.RoundToInt(sprite.rect.x), Mathf.RoundToInt(sprite.rect.y),
                    Mathf.RoundToInt(sprite.rect.width), Mathf.RoundToInt(sprite.rect.height));
            Запись record = records.FirstOrDefault(z => z.область == area);
            int selectedFrame = 0;
            if (record == null && sprite != null)
            {
                record = records.FirstOrDefault(z => z.полосой && z.высота == area.height &&
                    z.ширина == area.width && z.область.y == area.y && area.x >= z.область.x &&
                    area.xMax <= z.область.xMax && (area.x - z.область.x) % z.ширина == 0);
                if (record != null) selectedFrame = (area.x - record.область.x) / record.ширина;
            }
            if (record != null)
            {
                string actual = Отпечаток(БайтыПикселей(ВырезатьОбласть(pixels, width, record.область)));
                if (actual != record.отпечаток)
                {
                    if (!EditorUtility.DisplayDialog("Изображение изменено извне",
                        "Пиксели PNG отличаются от сохранённых слоёв. Восстановить слои Runity? При выборе пикселей исходный PNG будет открыт одним слоем.",
                        "Восстановить слои", "Открыть пиксели")) record = null;
                }
            }
            СброситьЦель();
            if (record != null)
            {
                ПрименитьЗапись(record);
                областьАссета = record.область; полосаАссета = record.полосой;
                if (selectedFrame > 0) ВыбратьКадрИСлой(selectedFrame, 0);
            }
            else
            {
                Color32[] part = ВырезатьОбласть(pixels, width, area);
                Установить(area.width, area.height, part); СброситьПроект();
                режимКартинки = РежимРедактораИзображений.Цвет;
                областьАссета = area;
            }
            целевойАссет = png && !path.EndsWith(".runityimage.png", StringComparison.OrdinalIgnoreCase) ? (Object)texture : null;
            открытыйОбъект = объект;
            исходная = texture; путь = path; выбранСпрайт = sprite != null;
            отпечатокФайла = png ? Отпечаток(raw) : null;
            путьПроекта = null; ОчиститьИсторию(); изменено = false; ВписатьВОкно();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Редактор картинок", "Не удалось открыть ассет. " + e.Message, "Закрыть");
        }
    }

    void СброситьЦель()
    {
        целевойАссет = открытыйОбъект = null; областьАссета = default; полосаАссета = выбранСпрайт = нативнаяТекстура = false;
        отпечатокФайла = null; режимКартинки = РежимРедактораИзображений.Цвет;
    }

    void ЗагрузитьАнимацию(КадроваяАнимация animation)
    {
        if (animation.количествоКадров > 128) throw new InvalidDataException("Слишком много кадров.");
        Запись record = null;
        if (animation.данныеРедактирования != null && animation.данныеРедактирования.Length > 0)
        {
            record = Распаковать(animation.данныеРедактирования).Single();
            bool same = animation.спрайты.Count == record.id.Count;
            for (int i = 0; same && i < record.id.Count; i++)
                same = animation.спрайты[i] != null && animation.спрайты[i].name == "Runity_" + record.id[i];
            if (!same)
            {
                if (Application.isBatchMode || !EditorUtility.DisplayDialog("Кадры изменены извне",
                    "Восстановить слои Runity? Можно открыть текущие спрайты одним слоем.",
                    "Восстановить слои", "Открыть спрайты")) record = null;
            }
            else for (int i = 0; i < record.длительности.Count; i++)
                record.длительности[i] = Mathf.Clamp(animation.ДлительностьКадра(i), .01f, 60);
        }
        if (record == null)
        {
            int count = Mathf.Max(1, animation.количествоКадров), width = 1, height = 1;
            var frames = new List<(int w, int h, Color32[] pixels)>();
            for (int i = 0; i < count; i++)
            {
                Sprite sprite = animation.ПолучитьСпрайт(i);
                Texture2D texture = sprite != null ? sprite.texture : null;
                if (texture == null) { frames.Add((1, 1, new Color32[1])); continue; }
                if (texture.isReadable)
                {
                    Rect r = sprite.rect;
                    var rect = new RectInt(Mathf.RoundToInt(r.x), Mathf.RoundToInt(r.y), Mathf.RoundToInt(r.width), Mathf.RoundToInt(r.height));
                    frames.Add((rect.width, rect.height, ВырезатьОбласть(texture.GetPixels32(), texture.width, rect)));
                    width = Mathf.Max(width, rect.width); height = Mathf.Max(height, rect.height);
                    continue;
                }
                Texture2D copy = УдалениеФона.Прочитать(texture);
                try
                {
                    Rect r = sprite.rect;
                    var rect = new RectInt(Mathf.RoundToInt(r.x), Mathf.RoundToInt(r.y), Mathf.RoundToInt(r.width), Mathf.RoundToInt(r.height));
                    var p = ВырезатьОбласть(copy.GetPixels32(), copy.width, rect);
                    frames.Add((rect.width, rect.height, p)); width = Mathf.Max(width, rect.width); height = Mathf.Max(height, rect.height);
                }
                finally { DestroyImmediate(copy); }
            }
            ПроверитьРазмер(width, height, 1, count);
            var layer = new Слой { имя = "Слой 1" };
            record = new Запись { ширина = width, высота = height, слои = new List<Слой> { layer } };
            for (int i = 0; i < count; i++)
            {
                var f = frames[i]; var p = new Color32[width * height];
                int x = (width - f.w) / 2, y = (height - f.h) / 2;
                Вставить(p, width, f.pixels, f.w, f.h, x, y);
                layer.кадры.Add(p); record.длительности.Add(Mathf.Clamp(animation.ДлительностьКадра(i), .01f, 60));
                string name = animation.спрайты.Count > i && animation.спрайты[i] != null &&
                    AssetDatabase.GetAssetPath(animation.спрайты[i]) == AssetDatabase.GetAssetPath(animation)
                    ? animation.спрайты[i].name : "";
                string id = name.StartsWith("Runity_", StringComparison.Ordinal) ? name.Substring(7) : "";
                record.id.Add(Guid.TryParseExact(id, "N", out _) ? id : НовыйId());
            }
        }
        СброситьЦель(); ПрименитьЗапись(record);
        целевойАссет = открытыйОбъект = animation; путь = AssetDatabase.GetAssetPath(animation); исходная = null; путьПроекта = null;
        ОчиститьИсторию(); изменено = false; ВписатьВОкно();
    }
}
#endif
