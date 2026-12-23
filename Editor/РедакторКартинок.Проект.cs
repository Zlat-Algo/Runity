#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public partial class РедакторКартинок
{
    [Serializable]
    sealed class Слой
    {
        [NonSerialized] public string ключРедактора = Guid.NewGuid().ToString("N");
        public string имя;
        public bool виден = true;
        public float прозрачность = 1;
        public List<Color32[]> кадры = new();
        public Слой Копия(bool снимок = false) => new Слой { ключРедактора = снимок ? ключРедактора : Guid.NewGuid().ToString("N"), имя = имя, виден = виден, прозрачность = прозрачность,
            кадры = кадры.Select(к => (Color32[])к.Clone()).ToList() };
    }

    [Serializable]
    sealed class ОписаниеСлоя
    {
        public string имя;
        public bool виден;
        public float прозрачность;
    }

    [Serializable]
    sealed class ОписаниеПроекта
    {
        public int версия = 1, ширина, высота;
        public float частота = 12f;
        public List<ОписаниеСлоя> слои = new();
        public List<float> длительности = new();
    }

    sealed class Снимок
    {
        public List<Слой> слои;
        public List<КадрАнимации> кадры;
        public РежимРедактораИзображений режим;
        public bool просмотрНормалейИзВысот, повторять;
        public int слой, кадр, ширина, высота;
        public float частота;
        public bool[] маска;
        public long ревизия;
        public Dictionary<string, string> черновики;
        public Dictionary<string, ГеометрияЧерновика> геометрия;
        public Texture2D атласЧерновиков;
        public string отпечатокАтласаЧерновиков;
        public float ppuЧерновиков;
        public bool черноваяАнимация;
    }

    List<Слой> слои = new();
    List<КадрАнимации> кадрыПроекта = new();
    float частотаПроекта = 12f;
    bool повторятьКадры = true;
    float ВремяКадраПроекта(int index) => кадрыПроекта[index].ДлительностьИли(частотаПроекта);
    int слой, кадр, кадрПросмотра;
    string путьПроекта;
    bool панельОткрыта, соседниеКадры, играет;
    double следующийКадр;
    Vector2 прокруткаСлоёв, прокруткаКадров;
    const long пределПикселейПроекта = 16777216;
    int КадрДляПросмотра => играет ? кадрПросмотра : кадр;

    void СброситьПроект()
    {
        СброситьЧерновики();
        играет = false;
        панельОткрыта = рабочие.шкала;
        путьПроекта = null;
        частотаПроекта = 12f;
        повторятьКадры = true;
        слой = кадр = 0;
        кадрыПроекта = new List<КадрАнимации> { new КадрАнимации() };
        слои = new List<Слой> { new Слой { имя = "Слой 1", кадры = new List<Color32[]> { пиксели } } };
        нужноОбновитьХолст = true;
    }

    void СинхронизироватьБуфер()
    {
        if (слои.Count == 0) return;
        слои[слой].кадры[кадр] = пиксели;
        // Повторные ссылки обозначают один спрайт. Порядок и длительность кадров независимы.
        if (кадр >= кадрыПроекта.Count) return;
        var source = кадрыПроекта[кадр];
        if (!ЭтоЧерновик(source) && целевойАссет is КадроваяАнимация старая &&
            старая.данныеРедактирования != null && старая.данныеРедактирования.Length > 0) return;
        for (int i = 0; i < кадрыПроекта.Count; i++)
            if (i != кадр && ОдинаковоеИзображение(source, кадрыПроекта[i]))
                foreach (var layer in слои) layer.кадры[i] = layer.кадры[кадр];
    }

    static bool ОдинаковыйИсточник(КадрАнимации a, КадрАнимации b)
    {
        var source = ИсточникКадра(a);
        return source.texture != null && source == ИсточникКадра(b);
    }

    void РаспространитьСлойКадра(int layer, int frame)
    {
        if (layer < 0 || layer >= слои.Count || frame < 0 || frame >= кадрыПроекта.Count) return;
        var source = кадрыПроекта[frame];
        for (int i = 0; i < кадрыПроекта.Count; i++)
            if (i != frame && ОдинаковоеИзображение(source, кадрыПроекта[i]))
                слои[layer].кадры[i] = слои[layer].кадры[frame];
    }

    void ВыбратьКадрИСлой(int новыйКадр, int новыйСлой)
    {
        СинхронизироватьБуфер();
        кадр = Mathf.Clamp(новыйКадр, 0, кадрыПроекта.Count - 1);
        слой = Mathf.Clamp(новыйСлой, 0, слои.Count - 1);
        пиксели = слои[слой].кадры[кадр];
        выделение = null;
        нужноОбновитьВыделение = нужноОбновитьХолст = true;
        Repaint();
    }

    void ОстановитьПросмотр()
    {
        if (!играет) return;
        int показанный = кадрПросмотра;
        играет = false;
        ВыбратьКадрИСлой(показанный, слой);
    }

    Снимок СнятьСнимок()
    {
        СинхронизироватьБуфер();
        return new Снимок { слои = слои.Select(с => с.Копия(true)).ToList(), кадры = кадрыПроекта.Select(к => к.Копия()).ToList(), режим = режимКартинки,
            просмотрНормалейИзВысот = просмотрНормалейИзВысот, повторять = повторятьКадры,
            слой = слой, кадр = кадр, ширина = ш, высота = в, частота = частотаПроекта,
            маска = выделение == null ? null : (bool[])выделение.Clone(), ревизия = ревизия,
            черновики = new Dictionary<string, string>(черновикиКадров),
            геометрия = new Dictionary<string, ГеометрияЧерновика>(геометрияЧерновиков), атласЧерновиков = целевойЧерновойАтлас,
            отпечатокАтласаЧерновиков = отпечатокЧерновогоАтласа, ppuЧерновиков = пикселейНаЕдиницуЧерновика,
            черноваяАнимация = черноваяАнимация };
    }

    void ВосстановитьСнимок(Снимок снимок)
    {
        играет = false;
        слои = снимок.слои; кадрыПроекта = снимок.кадры; режимКартинки = снимок.режим;
        частотаПроекта = снимок.частота;
        повторятьКадры = снимок.повторять;
        просмотрНормалейИзВысот = снимок.просмотрНормалейИзВысот;
        слой = снимок.слой; кадр = снимок.кадр; ревизия = снимок.ревизия;
        черновикиКадров.Clear();
        if (снимок.черновики != null)
            foreach (var pair in снимок.черновики) черновикиКадров[pair.Key] = pair.Value;
        геометрияЧерновиков.Clear();
        if (снимок.геометрия != null)
            foreach (var pair in снимок.геометрия) геометрияЧерновиков[pair.Key] = pair.Value;
        целевойЧерновойАтлас = снимок.атласЧерновиков;
        отпечатокЧерновогоАтласа = снимок.отпечатокАтласаЧерновиков;
        пикселейНаЕдиницуЧерновика = снимок.ppuЧерновиков;
        черноваяАнимация = снимок.черноваяАнимация;
        Установить(снимок.ширина, снимок.высота, слои[слой].кадры[кадр]);
        выделение = снимок.маска;
        hasUnsavedChanges = ревизия != сохранённаяРевизия;
        Repaint();
    }

    void ПреобразоватьДругие(Func<Color32[], Color32[]> преобразование)
    {
        СинхронизироватьБуфер();
        for (int s = 0; s < слои.Count; s++) for (int k = 0; k < кадрыПроекта.Count; k++)
            if (s != слой || k != кадр) слои[s].кадры[k] = преобразование(слои[s].кадры[k]);
    }

    static bool РазмерПроектаДопустим(int ширина, int высота, int слоёв, int кадров) =>
        ширина > 0 && высота > 0 && слоёв > 0 && слоёв <= 32 && кадров > 0 && кадров <= 128 &&
        ширина <= 8192 && высота <= 8192 &&
        (long)ширина * кадров * высота * слоёв <= пределПикселейПроекта;

    bool МожноДобавить(int слоёв, int кадров) => РазмерПроектаДопустим(ш, в, слоёв, кадров);

    void ИзменитьСтруктуру(Action действие)
    {
        ОстановитьПросмотр();
        Запомнить();
        СинхронизироватьБуфер();
        ОчиститьВыборШкалы();
        действие();
        пиксели = слои[слой].кадры[кадр];
        выделение = null;
        нужноОбновитьВыделение = нужноОбновитьХолст = true;
        изменено = true;
        Repaint();
        if (Event.current != null) GUIUtility.ExitGUI();
    }

    void ДобавитьСлой(bool копия)
    {
        if (!МожноДобавить(слои.Count + 1, кадрыПроекта.Count)) return;
        ИзменитьСтруктуру(() =>
        {
            Слой новый = копия ? слои[слой].Копия() : new Слой();
            новый.имя = копия ? слои[слой].имя + " копия" : "Слой " + (слои.Count + 1);
            if (!копия) for (int i = 0; i < кадрыПроекта.Count; i++) новый.кадры.Add(new Color32[ш * в]);
            слои.Insert(слой + 1, новый); слой++; панельОткрыта = true;
            ЗапомнитьНовыйСлой(новый, кадр);
        });
    }

    void ДобавитьКадр()
    {
        if (!МожноРедактироватьКадры) return;
        if (!МожноДобавить(слои.Count, кадрыПроекта.Count + 1)) return;
        ИзменитьСтруктуру(() =>
        {
            if (целевойАссет == null && !черноваяАнимация) ПодготовитьЦельЧерновика();
            var source = кадрыПроекта[кадр];
            var copy = new КадрАнимации(НовыйId(), source.длительность, source.спрайт, source.картинка);
            СвязатьПовторЧерновика(source, copy);
            foreach (Слой с in слои) с.кадры.Insert(кадр + 1, с.кадры[кадр]);
            кадрыПроекта.Insert(кадр + 1, copy); кадр++; панельОткрыта = true;
        });
    }

    void УдалитьКадр()
    {
        if (кадрыПроекта.Count <= 1) return;
        ИзменитьСтруктуру(() =>
        {
            foreach (Слой с in слои) с.кадры.RemoveAt(кадр);
            черновикиКадров.Remove(кадрыПроекта[кадр].идентификатор);
            кадрыПроекта.RemoveAt(кадр); кадр = Mathf.Min(кадр, кадрыПроекта.Count - 1);
        });
    }

    void ПереместитьКадр(int шаг)
    {
        int другой = кадр + шаг;
        if (другой < 0 || другой >= кадрыПроекта.Count) return;
        ИзменитьСтруктуру(() =>
        {
            foreach (Слой с in слои) (с.кадры[кадр], с.кадры[другой]) = (с.кадры[другой], с.кадры[кадр]);
            (кадрыПроекта[кадр], кадрыПроекта[другой]) = (кадрыПроекта[другой], кадрыПроекта[кадр]);
            кадр = другой;
        });
    }

    void ОбновитьПроигрывание()
    {
        if (!играет || кадрыПроекта.Count == 0) return;
        double сейчас = EditorApplication.timeSinceStartup;
        if (сейчас < следующийКадр) return;
        if (!повторятьКадры && кадрПросмотра >= кадрыПроекта.Count - 1)
        {
            ОстановитьПросмотр(); нужноОбновитьХолст = true; Repaint(); return;
        }
        кадрПросмотра = (кадрПросмотра + 1) % кадрыПроекта.Count;
        следующийКадр = сейчас + ВремяКадраПроекта(кадрПросмотра);
        нужноОбновитьХолст = true;
        Repaint();
    }

    static Color32 Наложить(Color32 фон, Color32 верх, float прозрачность)
    {
        float a = верх.a / 255f * прозрачность, b = фон.a / 255f * (1 - a), итог = a + b;
        if (итог < .00001f) return new Color32(0, 0, 0, 0);
        return new Color32((byte)Mathf.Clamp(Mathf.RoundToInt((верх.r * a + фон.r * b) / итог), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt((верх.g * a + фон.g * b) / итог), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt((верх.b * a + фон.b * b) / итог), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(итог * 255), 0, 255));
    }

    static Color32[] СобратьСлои(List<Слой> layers, int frame, int count)
    {
        if (layers.Count == 1 && layers[0].виден && layers[0].прозрачность == 1)
            return (Color32[])layers[0].кадры[frame].Clone();
        var result = new Color32[count];
        foreach (var layer in layers)
        {
            if (!layer.виден || layer.прозрачность <= 0) continue;
            var pixels = layer.кадры[frame];
            for (int i = 0; i < count; i++) result[i] = Наложить(result[i], pixels[i], layer.прозрачность);
        }
        return result;
    }

    Color32[] СобратьКадр(int номер, bool показатьСоседние = true)
    {
        СинхронизироватьБуфер();
        if (!показатьСоседние || !соседниеКадры || играет) return СобратьСлои(слои, номер, ш * в);
        Color32[] результат = new Color32[ш * в];
        void Добавить(int k, float доля)
        {
            foreach (Слой с in слои)
            {
                if (!с.виден || с.прозрачность <= 0) continue;
                Color32[] пик = с.кадры[k];
                for (int i = 0; i < результат.Length; i++)
                    результат[i] = Наложить(результат[i], пик[i], с.прозрачность * доля);
            }
        }
        if (показатьСоседние && соседниеКадры && !играет)
        {
            for (int n = соседейДо; n >= 1; n--) if (номер - n >= 0) Добавить(номер - n, прозрачностьСоседей);
            for (int n = соседейПосле; n >= 1; n--) if (номер + n < кадрыПроекта.Count) Добавить(номер + n, прозрачностьСоседей);
        }
        Добавить(номер, 1);
        return результат;
    }

    Color32 ЦветКадра(int номер, int индекс)
    {
        СинхронизироватьБуфер();
        if (слои.Count == 1 && слои[0].виден && слои[0].прозрачность == 1 && (!соседниеКадры || играет))
            return слои[0].кадры[номер][индекс];
        Color32 цвет = default;
        void Добавить(int k, float доля)
        {
            foreach (Слой с in слои)
                if (с.виден && с.прозрачность > 0)
                    цвет = Наложить(цвет, с.кадры[k][индекс], с.прозрачность * доля);
        }
        if (соседниеКадры && !играет)
        {
            for (int n = соседейДо; n >= 1; n--) if (номер - n >= 0) Добавить(номер - n, прозрачностьСоседей);
            for (int n = соседейПосле; n >= 1; n--) if (номер + n < кадрыПроекта.Count) Добавить(номер + n, прозрачностьСоседей);
        }
        Добавить(номер, 1);
        return цвет;
    }

    RectInt ГраницыСодержимого()
    {
        СинхронизироватьБуфер();
        int minX = ш, minY = в, maxX = -1, maxY = -1;
        foreach (Слой с in слои)
            foreach (Color32[] изображение in с.кадры)
                for (int i = 0; i < изображение.Length; i++)
                {
                    if (изображение[i].a == 0) continue;
                    int x = i % ш, y = i / ш;
                    minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                }
        return maxX < minX ? new RectInt(0, 0, 0, 0) : new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    static byte[] КодироватьPNG(int ширина, int высота, Color32[] данные)
    {
        Texture2D текстура = new Texture2D(ширина, высота, TextureFormat.RGBA32, false, true);
        try { текстура.SetPixels32(данные); текстура.Apply(); return текстура.EncodeToPNG(); }
        finally { DestroyImmediate(текстура); }
    }

    static string ИмяАтласа(string json) => Path.ChangeExtension(json, ".png");

    static void ПроверитьРазмер(int ширина, int высота, int слоёв, int кадров)
    {
        if (ширина < 1 || высота < 1 || слоёв < 1 || кадров < 1)
            throw new InvalidDataException("В данных отсутствует размер картинки, слои или кадры.");
        if (!РазмерПроектаДопустим(ширина, высота, слоёв, кадров))
            throw new InvalidDataException($"Холст {ширина}×{высота}, слоёв: {слоёв}, кадров: {кадров}. " +
                "Предел: 32 слоя, 128 кадров, 16 777 216 пикселей на весь проект и 8192 пикселя на сторону атласа.");
    }

    static void Вставить(Color32[] atlas, int atlasWidth, Color32[] data, int width, int height, int x, int y)
    {
        for (int row = 0; row < height; row++)
            Array.Copy(data, row * width, atlas, (y + row) * atlasWidth + x, width);
    }

    void ОткрытьПроект()
    {
        if (изменено && !EditorUtility.DisplayDialog("Проект картинки", "Закрыть текущие несохранённые изменения?", "Открыть", "Отмена")) return;
        string json = EditorUtility.OpenFilePanel("Открыть проект (.runityimage.json) или экспорт кадров (.frames.json)", "Assets", "json");
        if (string.IsNullOrEmpty(json)) return;
        ПрочитатьПроект(json);
    }

    // Экспорт кадров не содержит слоёв, но его можно открыть как однослойную анимацию.
    static ОписаниеПроекта ПрочитатьОписание(string json, out string png, out bool экспорт)
    {
        string текст = File.ReadAllText(json);
        экспорт = json.EndsWith(".frames.json", StringComparison.OrdinalIgnoreCase);
        ОписаниеПроекта описание;
        if (экспорт)
        {
            var данные = JsonUtility.FromJson<ДанныеАтласа>(текст);
            if (данные == null || данные.ширинаКадра < 1 || данные.высотаКадра < 1 ||
                данные.длительности == null || данные.длительности.Count == 0)
                throw new InvalidDataException("Неверные метаданные атласа кадров.");
            описание = new ОписаниеПроекта { ширина = данные.ширинаКадра, высота = данные.высотаКадра,
                длительности = данные.длительности, частота = КадрАнимации.ВернаяДлительность(данные.частота) ? данные.частота : 12f };
            описание.слои.Add(new ОписаниеСлоя { имя = "Слой 1", виден = true, прозрачность = 1 });
            png = json.Substring(0, json.Length - ".frames.json".Length) + ".png";
        }
        else
        {
            описание = JsonUtility.FromJson<ОписаниеПроекта>(текст);
            if (описание == null || описание.версия != 1 || описание.ширина < 1 || описание.высота < 1 ||
                описание.слои == null || описание.слои.Count == 0 || описание.длительности == null ||
                описание.длительности.Count == 0)
                throw new InvalidDataException("Это не проект картинки Runity. Выберите .runityimage.json или .frames.json рядом с PNG.");
            png = ИмяАтласа(json);
        }
        ПроверитьРазмер(описание.ширина, описание.высота, описание.слои.Count, описание.длительности.Count);
        if (описание.слои.Any(с => с == null) || описание.длительности.Any(d => float.IsNaN(d) || float.IsInfinity(d)))
            throw new InvalidDataException("Метаданные содержат повреждённый слой или длительность кадра.");
        if (!File.Exists(png))
            throw new InvalidDataException($"Не найден соседний файл изображения: {Path.GetFileName(png)}. Положите его рядом с JSON.");
        return описание;
    }

    void ПрочитатьПроект(string json)
    {
        string полный = Path.GetFullPath(json).Replace('\\', '/');
        string assets = Path.GetFullPath(Application.dataPath).Replace('\\', '/') + "/";
        if (полный.StartsWith(assets, StringComparison.OrdinalIgnoreCase)) json = "Assets/" + полный.Substring(assets.Length);
        else json = полный;
        Texture2D текстура = null;
        try
        {
            var описание = ПрочитатьОписание(json, out string png, out bool экспорт);
            byte[] bytes = ПрочитатьФайлPNG(png);
            var size = РазмерPNG(bytes, int.MaxValue, пределПикселейПроекта);
            if (size.x != (long)описание.ширина * описание.длительности.Count ||
                size.y != (long)описание.высота * описание.слои.Count)
                throw new InvalidDataException("Размер PNG не соответствует метаданным.");
            текстура = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!текстура.LoadImage(bytes) ||
                текстура.width != описание.ширина * описание.длительности.Count ||
                текстура.height != описание.высота * описание.слои.Count)
                throw new InvalidDataException("Размер PNG не соответствует метаданным.");
            int w = описание.ширина, h = описание.высота;
            Color32[] atlas = текстура.GetPixels32();
            List<Слой> новыеСлои = new();
            for (int s = 0; s < описание.слои.Count; s++)
            {
                ОписаниеСлоя о = описание.слои[s];
                Слой с = new Слой { имя = о.имя, виден = о.виден, прозрачность = Mathf.Clamp01(о.прозрачность) };
                for (int k = 0; k < описание.длительности.Count; k++)
                {
                    Color32[] data = new Color32[w * h];
                    for (int y = 0; y < h; y++)
                        Array.Copy(atlas, (s * h + y) * текстура.width + k * w, data, y * w, w);
                    с.кадры.Add(data);
                }
                новыеСлои.Add(с);
            }
            СброситьЦель();
            слои = новыеСлои; частотаПроекта = КадрАнимации.ВернаяДлительность(описание.частота) ? описание.частота : 12f;
            кадрыПроекта = описание.длительности.Select(d => new КадрАнимации(НовыйId(), d)).ToList();
            слой = кадр = 0; играет = false; путьПроекта = json; путь = null; исходная = null;
            Установить(w, h, слои[0].кадры[0]); панельОткрыта = слои.Count > 1 || кадрыПроекта.Count > 1;
            ОчиститьИсторию(); изменено = true; ВписатьВОкно();
        }
        catch (Exception e)
        {
            if (!(e is InvalidDataException || e is IOException || e is ArgumentException)) Debug.LogException(e);
            EditorUtility.DisplayDialog("Проект картинки", "Не удалось открыть проект. " + e.Message, "Закрыть");
        }
        finally { if (текстура != null) DestroyImmediate(текстура); }
    }

    void ЭкспортPNG()
    {
        string куда = EditorUtility.SaveFilePanelInProject("Экспорт кадра", "Кадр", "png", "Выберите новое имя PNG.");
        if (!МожноПерезаписать(куда)) return;
        if (File.Exists(куда) || File.Exists(куда + ".meta"))
        { EditorUtility.DisplayDialog("Экспорт", "Выберите новое имя.", "Закрыть"); return; }
        try
        {
            byte[] png = КодироватьPNG(ш, в, ПикселиДляЭкспорта(КадрДляПросмотра));
            ТранзакцияАссетов(Array.Empty<string>(), new[] { куда }, () =>
            {
                ЗаписатьФайлТранзакции(куда, png);
                ВыполнитьЗаписьТранзакции(куда, () => AssetDatabase.ImportAsset(куда, ImportAssetOptions.ForceSynchronousImport));
                if (режимКартинки != РежимРедактораИзображений.Цвет && AssetImporter.GetAtPath(куда) is TextureImporter importer)
                {
                    if (режимКартинки == РежимРедактораИзображений.Нормали) importer.textureType = TextureImporterType.NormalMap;
                    importer.sRGBTexture = false;
                    ВыполнитьЗаписьТранзакции(куда, () => importer.SaveAndReimport());
                }
            });
        }
        catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("Экспорт", e.Message, "Закрыть"); }
    }

    [Serializable]
    sealed class ДанныеАтласа
    {
        public int ширинаКадра, высотаКадра;
        public float частота;
        public List<float> длительности;
    }

}
#endif
