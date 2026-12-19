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
        public string имя;
        public bool виден = true;
        public float прозрачность = 1;
        public List<Color32[]> кадры = new();
        public Слой Копия() => new Слой { имя = имя, виден = виден, прозрачность = прозрачность,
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
        public List<ОписаниеСлоя> слои = new();
        public List<float> длительности = new();
    }

    sealed class Снимок
    {
        public List<Слой> слои;
        public List<float> длительности;
        public int слой, кадр, ширина, высота;
        public bool[] маска;
        public long ревизия;
    }

    List<Слой> слои = new();
    List<float> длительности = new();
    int слой, кадр, кадрПросмотра;
    string путьПроекта;
    bool панельОткрыта = true, соседниеКадры, играет;
    double следующийКадр;
    Vector2 прокруткаСлоёв, прокруткаКадров;
    const long пределПикселейПроекта = 16777216;
    int КадрДляПросмотра => играет ? кадрПросмотра : кадр;

    void СброситьПроект()
    {
        играет = false;
        путьПроекта = null;
        слой = кадр = 0;
        длительности = new List<float> { .1f };
        слои = new List<Слой> { new Слой { имя = "Слой 1", кадры = new List<Color32[]> { пиксели } } };
        нужноОбновитьХолст = true;
    }

    void СинхронизироватьБуфер()
    {
        if (слои.Count > 0) слои[слой].кадры[кадр] = пиксели;
    }

    void ВыбратьКадрИСлой(int новыйКадр, int новыйСлой)
    {
        СинхронизироватьБуфер();
        кадр = Mathf.Clamp(новыйКадр, 0, длительности.Count - 1);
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
        return new Снимок { слои = слои.Select(с => с.Копия()).ToList(), длительности = new List<float>(длительности),
            слой = слой, кадр = кадр, ширина = ш, высота = в,
            маска = выделение == null ? null : (bool[])выделение.Clone(), ревизия = ревизия };
    }

    void ВосстановитьСнимок(Снимок снимок)
    {
        играет = false;
        слои = снимок.слои; длительности = снимок.длительности;
        слой = снимок.слой; кадр = снимок.кадр; ревизия = снимок.ревизия;
        Установить(снимок.ширина, снимок.высота, слои[слой].кадры[кадр]);
        выделение = снимок.маска;
        hasUnsavedChanges = ревизия != сохранённаяРевизия;
        Repaint();
    }

    void ПреобразоватьДругие(Func<Color32[], Color32[]> преобразование)
    {
        СинхронизироватьБуфер();
        for (int s = 0; s < слои.Count; s++) for (int k = 0; k < длительности.Count; k++)
            if (s != слой || k != кадр) слои[s].кадры[k] = преобразование(слои[s].кадры[k]);
    }

    static bool РазмерПроектаДопустим(int ширина, int высота, int слоёв, int кадров) =>
        ширина > 0 && высота > 0 && слоёв > 0 && слоёв <= 32 && кадров > 0 && кадров <= 128 &&
        (long)ширина * кадров <= 8192 && (long)высота * слоёв <= 8192 &&
        (long)ширина * кадров * высота * слоёв <= пределПикселейПроекта;

    bool МожноДобавить(int слоёв, int кадров) => РазмерПроектаДопустим(ш, в, слоёв, кадров);

    void ИзменитьСтруктуру(Action действие)
    {
        ОстановитьПросмотр();
        Запомнить();
        СинхронизироватьБуфер();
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
        if (!МожноДобавить(слои.Count + 1, длительности.Count)) return;
        ИзменитьСтруктуру(() =>
        {
            Слой новый = копия ? слои[слой].Копия() : new Слой();
            новый.имя = копия ? слои[слой].имя + " копия" : "Слой " + (слои.Count + 1);
            if (!копия) for (int i = 0; i < длительности.Count; i++) новый.кадры.Add(new Color32[ш * в]);
            слои.Insert(слой + 1, новый); слой++;
        });
    }

    void ДобавитьКадр()
    {
        if (!МожноДобавить(слои.Count, длительности.Count + 1)) return;
        ИзменитьСтруктуру(() =>
        {
            foreach (Слой с in слои) с.кадры.Insert(кадр + 1, (Color32[])с.кадры[кадр].Clone());
            длительности.Insert(кадр + 1, длительности[кадр]); кадр++;
        });
    }

    void УдалитьКадр()
    {
        if (длительности.Count <= 1) return;
        ИзменитьСтруктуру(() =>
        {
            foreach (Слой с in слои) с.кадры.RemoveAt(кадр);
            длительности.RemoveAt(кадр); кадр = Mathf.Min(кадр, длительности.Count - 1);
        });
    }

    void ПереместитьКадр(int шаг)
    {
        int другой = кадр + шаг;
        if (другой < 0 || другой >= длительности.Count) return;
        ИзменитьСтруктуру(() =>
        {
            foreach (Слой с in слои) (с.кадры[кадр], с.кадры[другой]) = (с.кадры[другой], с.кадры[кадр]);
            (длительности[кадр], длительности[другой]) = (длительности[другой], длительности[кадр]);
            кадр = другой;
        });
    }

    void ПанельПроекта()
    {
        if (слои.Count == 0) return;
        панельОткрыта = EditorGUILayout.Foldout(панельОткрыта, "Слои и кадры", true);
        if (!панельОткрыта) return;
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(играет ? "Стоп" : "▶", GUILayout.Width(38)))
            {
                if (играет) ОстановитьПросмотр();
                else
                {
                    играет = true; кадрПросмотра = кадр;
                    следующийКадр = EditorApplication.timeSinceStartup + длительности[кадр];
                }
                нужноОбновитьХолст = true;
            }
            if (GUILayout.Button("+ кадр", GUILayout.Width(64))) ДобавитьКадр();
            using (new EditorGUI.DisabledScope(длительности.Count <= 1))
                if (GUILayout.Button("−", GUILayout.Width(24))) УдалитьКадр();
            if (GUILayout.Button("‹", GUILayout.Width(24))) ПереместитьКадр(-1);
            if (GUILayout.Button("›", GUILayout.Width(24))) ПереместитьКадр(1);
            соседниеКадры = GUILayout.Toggle(соседниеКадры, "Соседние кадры", GUILayout.Width(125));
            if (GUI.changed) нужноОбновитьХолст = true;
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Экспорт атласа")) ЭкспортКадров();
        }
        using (var прокрутка = new EditorGUILayout.ScrollViewScope(прокруткаКадров, true, false, GUILayout.Height(38)))
        {
            прокруткаКадров = прокрутка.scrollPosition;
            using (new EditorGUILayout.HorizontalScope())
                for (int i = 0; i < длительности.Count; i++)
                    if (GUILayout.Toggle(кадр == i, (i + 1).ToString(), EditorStyles.miniButton, GUILayout.Width(34)) && кадр != i)
                    { играет = false; ВыбратьКадрИСлой(i, слой); }
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUI.BeginChangeCheck();
            float длительность = EditorGUILayout.FloatField("Длительность (с)", длительности[кадр]);
            if (EditorGUI.EndChangeCheck())
                ИзменитьСтруктуру(() => длительности[кадр] = Mathf.Clamp(длительность, .01f, 60));
            if (GUILayout.Button("+ слой", GUILayout.Width(65))) ДобавитьСлой(false);
            if (GUILayout.Button("Копия", GUILayout.Width(55))) ДобавитьСлой(true);
            using (new EditorGUI.DisabledScope(слои.Count <= 1))
                if (GUILayout.Button("−", GUILayout.Width(24)))
                    ИзменитьСтруктуру(() => { слои.RemoveAt(слой); слой = Mathf.Min(слой, слои.Count - 1); });
            using (new EditorGUI.DisabledScope(слой == слои.Count - 1))
                if (GUILayout.Button("↑", GUILayout.Width(24)))
                    ИзменитьСтруктуру(() => { (слои[слой], слои[слой + 1]) = (слои[слой + 1], слои[слой]); слой++; });
            using (new EditorGUI.DisabledScope(слой == 0))
                if (GUILayout.Button("↓", GUILayout.Width(24)))
                    ИзменитьСтруктуру(() => { (слои[слой], слои[слой - 1]) = (слои[слой - 1], слои[слой]); слой--; });
        }
        using (var прокрутка = new EditorGUILayout.ScrollViewScope(прокруткаСлоёв, GUILayout.Height(Mathf.Min(85, 22 * слои.Count + 4))))
        {
            прокруткаСлоёв = прокрутка.scrollPosition;
            for (int i = слои.Count - 1; i >= 0; i--)
            {
                Слой с = слои[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Toggle(слой == i, "●", EditorStyles.miniButton, GUILayout.Width(24)) && слой != i)
                    { играет = false; ВыбратьКадрИСлой(кадр, i); }
                    bool виден = EditorGUILayout.Toggle(с.виден, GUILayout.Width(18));
                    string имя = EditorGUILayout.TextField(с.имя);
                    float альфа = EditorGUILayout.Slider(с.прозрачность, 0, 1, GUILayout.MinWidth(95));
                    if (виден != с.виден || имя != с.имя || !Mathf.Approximately(альфа, с.прозрачность))
                        ИзменитьСтруктуру(() => { с.виден = виден; с.имя = имя; с.прозрачность = альфа; });
                }
            }
        }
    }

    void ОбновитьПроигрывание()
    {
        if (!играет || длительности.Count == 0) return;
        double сейчас = EditorApplication.timeSinceStartup;
        if (сейчас < следующийКадр) return;
        кадрПросмотра = (кадрПросмотра + 1) % длительности.Count;
        следующийКадр = сейчас + длительности[кадрПросмотра];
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

    Color32[] СобратьКадр(int номер, bool показатьСоседние = true)
    {
        СинхронизироватьБуфер();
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
            if (номер > 0) Добавить(номер - 1, .2f);
            if (номер + 1 < длительности.Count) Добавить(номер + 1, .2f);
        }
        Добавить(номер, 1);
        return результат;
    }

    Color32 ЦветКадра(int номер, int индекс)
    {
        СинхронизироватьБуфер();
        Color32 цвет = default;
        void Добавить(int k, float доля)
        {
            foreach (Слой с in слои)
                if (с.виден && с.прозрачность > 0)
                    цвет = Наложить(цвет, с.кадры[k][индекс], с.прозрачность * доля);
        }
        if (соседниеКадры && !играет)
        {
            if (номер > 0) Добавить(номер - 1, .2f);
            if (номер + 1 < длительности.Count) Добавить(номер + 1, .2f);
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
        Texture2D текстура = new Texture2D(ширина, высота, TextureFormat.RGBA32, false);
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

    bool СохранитьПроект(bool как)
    {
        if (пиксели == null || слои.Count == 0) return false;
        string json = путьПроекта;
        if (как || string.IsNullOrEmpty(json))
        {
            string имя = string.IsNullOrEmpty(путь) ? "Новая картинка" : Path.GetFileNameWithoutExtension(путь);
            json = EditorUtility.SaveFilePanelInProject("Сохранить проект картинки", имя + ".runityimage", "json", "Выберите новое имя проекта.");
            if (string.IsNullOrEmpty(json)) return false;
            if (!json.EndsWith(".runityimage.json", StringComparison.OrdinalIgnoreCase))
                json = Path.ChangeExtension(json, null) + ".runityimage.json";
        }
        string png = ИмяАтласа(json);
        if (json != путьПроекта && (File.Exists(json) || File.Exists(png) || File.Exists(png + ".meta")))
        { EditorUtility.DisplayDialog("Проект картинки", "Выберите новое имя. Существующие файлы сохранены.", "Понятно"); return false; }
        try
        {
            ПроверитьРазмер(ш, в, слои.Count, длительности.Count);
            СинхронизироватьБуфер();
            int ширинаАтласа = ш * длительности.Count, высотаАтласа = в * слои.Count;
            Color32[] atlas = new Color32[ширинаАтласа * высотаАтласа];
            var описание = new ОписаниеПроекта { ширина = ш, высота = в, длительности = new List<float>(длительности) };
            for (int s = 0; s < слои.Count; s++)
            {
                Слой с = слои[s];
                описание.слои.Add(new ОписаниеСлоя { имя = с.имя, виден = с.виден, прозрачность = с.прозрачность });
                for (int k = 0; k < длительности.Count; k++)
                    Вставить(atlas, ширинаАтласа, с.кадры[k], ш, в, k * ш, s * в);
            }
            byte[] изображение = КодироватьPNG(ширинаАтласа, высотаАтласа, atlas);
            string метаданные = JsonUtility.ToJson(описание, true);
            // При ошибке записи восстанавливаем предыдущую пару файлов.
            byte[] старыйPNG = File.Exists(png) ? File.ReadAllBytes(png) : null;
            byte[] старыйJSON = File.Exists(json) ? File.ReadAllBytes(json) : null;
            try { File.WriteAllBytes(png, изображение); File.WriteAllText(json, метаданные); }
            catch
            {
                if (старыйPNG != null) File.WriteAllBytes(png, старыйPNG);
                else if (File.Exists(png)) File.Delete(png);
                if (старыйJSON != null) File.WriteAllBytes(json, старыйJSON);
                else if (File.Exists(json)) File.Delete(json);
                throw;
            }
            Импортировать(png);
            Импортировать(json);
            путьПроекта = json;
            изменено = false;
            if (!Application.isBatchMode) ShowNotification(new GUIContent("Проект сохранён"));
            return true;
        }
        catch (Exception e)
        { Debug.LogException(e); EditorUtility.DisplayDialog("Проект картинки", "Не удалось сохранить проект. " + e.Message, "Закрыть"); return false; }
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
                длительности = данные.длительности };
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
            текстура = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!текстура.LoadImage(File.ReadAllBytes(png)) ||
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
            слои = новыеСлои; длительности = описание.длительности.Select(d => Mathf.Clamp(d, .01f, 60)).ToList();
            слой = кадр = 0; играет = false; путьПроекта = экспорт ? null : json; путь = null; исходная = null;
            Установить(w, h, слои[0].кадры[0]); ОчиститьИсторию(); изменено = экспорт; ВписатьВОкно();
        }
        catch (Exception e)
        {
            if (!(e is InvalidDataException || e is IOException || e is ArgumentException)) Debug.LogException(e);
            EditorUtility.DisplayDialog("Проект картинки", "Не удалось открыть проект. " + e.Message, "Закрыть");
        }
        finally { if (текстура != null) DestroyImmediate(текстура); }
    }

    static void Импортировать(string путь)
    {
        if (путь.StartsWith("Assets/", StringComparison.Ordinal))
            AssetDatabase.ImportAsset(путь, ImportAssetOptions.ForceUpdate);
    }

    void ЗаписатьPNG(string куда) => ЗаписатьPNGДляКадра(куда, кадр);

    void ЗаписатьPNGДляКадра(string куда, int номер)
    {
        if (!МожноПерезаписать(куда) || куда.EndsWith(".runityimage.png", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Выберите PNG в Assets. Файл данных проекта нельзя перезаписывать.");
        СинхронизироватьБуфер();
        Color32[] цвета = слои.Count == 1 && слои[0].виден && слои[0].прозрачность == 1
            ? слои[0].кадры[номер] : СобратьКадр(номер, false);
        byte[] данные = КодироватьPNG(ш, в, цвета);
        if (данные == null || данные.Length == 0) throw new IOException("Не удалось создать PNG.");
        bool новый = !File.Exists(куда);
        File.WriteAllBytes(куда, данные);
        AssetDatabase.ImportAsset(куда, ImportAssetOptions.ForceSynchronousImport);
        if (новый && !string.IsNullOrEmpty(путь) && путь != куда) УдалениеФона.ПеренестиИмпорт(путь, куда);
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(куда) == null)
            throw new IOException("Unity не смогла импортировать изображение.");
    }

    bool СохранитьPNG(bool как)
    {
        if (пиксели == null) return false;
        string куда = путь;
        if (как || !МожноПерезаписать(куда) || куда.EndsWith(".runityimage.png", StringComparison.OrdinalIgnoreCase))
        {
            string папка = МожноПерезаписать(путь) ? Path.GetDirectoryName(путь).Replace('\\', '/') : "Assets";
            string имя = string.IsNullOrEmpty(путь) ? "Новая картинка" : Path.GetFileNameWithoutExtension(путь) + (как ? " копия" : "");
            куда = EditorUtility.SaveFilePanelInProject("Сохранить картинку", имя, "png", "Картинка сохранится в PNG.", папка);
            if (!МожноПерезаписать(куда)) return false;
            if (File.Exists(куда) && !EditorUtility.DisplayDialog("Сохранить PNG", "Перезаписать существующую картинку?", "Перезаписать", "Отмена")) return false;
        }
        try
        {
            ЗаписатьPNG(куда);
            путь = куда;
            исходная = AssetDatabase.LoadAssetAtPath<Texture2D>(куда);
            изменено = false;
            if (!Application.isBatchMode) ShowNotification(new GUIContent("Сохранено: " + Path.GetFileName(куда)));
            return true;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Редактор картинок", "Не удалось сохранить PNG. " + e.Message, "Закрыть");
            return false;
        }
    }

    void ЭкспортPNG()
    {
        string куда = EditorUtility.SaveFilePanelInProject("Экспорт текущего кадра", "Кадр", "png", "Выберите PNG для объединённого изображения.");
        if (!МожноПерезаписать(куда)) return;
        if (File.Exists(куда) && !EditorUtility.DisplayDialog("Экспорт PNG", "Перезаписать существующую картинку?", "Перезаписать", "Отмена")) return;
        try
        {
            int номер = КадрДляПросмотра;
            ЗаписатьPNGДляКадра(куда, номер);
            ShowNotification(new GUIContent("PNG экспортирован"));
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Экспорт PNG", e.Message, "Закрыть");
        }
    }

    [Serializable]
    sealed class ДанныеАтласа
    {
        public int ширинаКадра, высотаКадра;
        public List<float> длительности;
    }

    void ЭкспортКадров()
    {
        string png = EditorUtility.SaveFilePanelInProject("Экспорт кадров в атлас", "Атлас кадров", "png", "Выберите новое имя PNG.");
        if (string.IsNullOrEmpty(png)) return;
        try
        {
            ЗаписатьКадры(png);
            ShowNotification(new GUIContent("Атлас сохранён"));
        }
        catch (Exception e)
        { Debug.LogException(e); EditorUtility.DisplayDialog("Атлас", "Не удалось экспортировать кадры. " + e.Message, "Закрыть"); }
    }

    void ЗаписатьКадры(string png)
    {
        string json = Path.ChangeExtension(png, ".frames.json");
        if (!МожноПерезаписать(png) || File.Exists(png) || File.Exists(json) ||
            File.Exists(png + ".meta") || File.Exists(json + ".meta"))
            throw new IOException("Выберите новое имя атласа. Существующие файлы сохранены.");
        ПроверитьРазмер(ш, в, 1, длительности.Count);
        int ширина = ш * длительности.Count;
        Color32[] atlas = new Color32[ширина * в];
        var области = new List<(string имя, Rect область)>();
        for (int k = 0; k < длительности.Count; k++)
        {
            Вставить(atlas, ширина, СобратьКадр(k, false), ш, в, k * ш, 0);
            области.Add(($"Кадр_{k + 1:D3}", new Rect(k * ш, 0, ш, в)));
        }
        byte[] bytes = КодироватьPNG(ширина, в, atlas);
        string meta = JsonUtility.ToJson(new ДанныеАтласа { ширинаКадра = ш, высотаКадра = в, длительности = длительности }, true);
        File.WriteAllBytes(png, bytes);
        File.WriteAllText(json, meta);
        НарезкаАтласа.Импортировать(png, области, ширина, в);
        Импортировать(json);
    }
}
#endif
