using System;
using System.Collections.Generic;
using System.Linq;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Анимация из отдельных картинок, спрайтов из атласа или гифки. Проигрывается компонентом Проигрыватель кадров
/// </summary>
public class КадроваяАнимация : ScriptableObject, ISerializationCallbackReceiver
{
    // Старые поля читаются при первом открытии ассета.
    [SerializeField, HideInInspector, FormerlySerializedAs("frames")]
    List<Texture2D> _картинки = new List<Texture2D>();
    [SerializeField, HideInInspector] List<Sprite> _спрайты = new List<Sprite>();
    [SerializeField, HideInInspector] List<float> _длительности = new List<float>();
    [SerializeField, Min(0.01f), FormerlySerializedAs("framesPerSecond")]
    float _кадровВСекунду = 12f;
    [SerializeField] List<КадрАнимации> _кадры = new List<КадрАнимации>();
    [SerializeField, HideInInspector] bool _кадрыПеренесены;
    [SerializeField, HideInInspector] int _версияДлительностей;
    [SerializeField, HideInInspector] List<float> _ожидающиеДлительности = new List<float>();
    [NonSerialized] СовместимостьСписков совместимость;
#if UNITY_EDITOR
    [SerializeField, HideInInspector] byte[] _данныеРедактирования;
    public byte[] данныеРедактирования { get => _данныеРедактирования; set => _данныеРедактирования = value; }
#endif

    void ПодготовитьКадры()
    {
        _кадры ??= new List<КадрАнимации>();
        if (_кадрыПеренесены)
        {
            if (_версияДлительностей == 0)
            {
                foreach (var frame in _кадры) frame?.ПеренестиСтаруюДлительность();
                _версияДлительностей = 1;
#if UNITY_EDITOR
                if (AssetDatabase.Contains(this)) EditorUtility.SetDirty(this);
#endif
            }
            синхронизировать();
            return;
        }
        int count = _спрайты != null && _спрайты.Count > 0 ? _спрайты.Count : (_картинки?.Count ?? 0);
        var ids = new HashSet<string>();
        for (int i = 0; i < count; i++)
        {
            Sprite sprite = _спрайты != null && _спрайты.Count > 0 ? _спрайты[i] : null;
            Texture2D texture = (_спрайты == null || _спрайты.Count == 0) && _картинки != null && i < _картинки.Count ? _картинки[i] : null;
            string id = sprite != null && sprite.name.StartsWith("Runity_", StringComparison.Ordinal) ? sprite.name.Substring(7) : "";
            if (!КадрАнимации.ВерныйId(id) || !ids.Add(id)) { id = Guid.NewGuid().ToString("N"); ids.Add(id); }
            float duration = _длительности != null && i < _длительности.Count ? _длительности[i] : 0f;
            var frame = new КадрАнимации(id, duration, sprite, texture);
            frame.УказатьВидИсточника(_спрайты == null || _спрайты.Count == 0);
            _кадры.Add(frame);
        }
        if (_длительности != null && _длительности.Count > count)
            _ожидающиеДлительности = _длительности.Skip(count).ToList();
        _спрайты?.Clear(); _картинки?.Clear(); _длительности?.Clear();
        _кадрыПеренесены = true;
        _версияДлительностей = 1;
#if UNITY_EDITOR
        if (count > 0 && AssetDatabase.Contains(this)) EditorUtility.SetDirty(this);
#endif
    }

    void OnEnable() => ПодготовитьКадры();
    void синхронизировать() => совместимость?.Синхронизировать(_кадры, ref _ожидающиеДлительности);
    public void OnBeforeSerialize() => синхронизировать();
    public void OnAfterDeserialize() => совместимость = null;
    /// <summary>Кадры в порядке воспроизведения.</summary>
    public List<КадрАнимации> кадры { get { ПодготовитьКадры(); return _кадры; } }
    public float ДлительностьКадра(int номер)
    {
        var frames = кадры;
        return номер >= 0 && номер < frames.Count && frames[номер] != null
            ? frames[номер].ДлительностьИли(кадровВСекунду) : 1f / кадровВСекунду;
    }
    /// <summary>Полная длительность с учётом индивидуального времени каждого кадра.</summary>
    public float общаяДлительность => кадры.Sum(f => f != null ? f.ДлительностьИли(кадровВСекунду) : 1f / кадровВСекунду);

    СовместимостьСписков СтарыеСписки
    {
        get
        {
            ПодготовитьКадры();
            return совместимость ??= new СовместимостьСписков(_кадры, _ожидающиеДлительности);
        }
    }
    /// <summary>Старый API. Изменения применяются при следующем обращении к анимации или её сериализации.</summary>
    public List<Sprite> спрайты => СтарыеСписки.спрайты;
    public List<Texture2D> картинки => СтарыеСписки.картинки;
    /// <summary>Ноль задаёт автоматическую длительность. Список поддерживает прежние операции List.</summary>
    public List<float> длительности => СтарыеСписки.длительности;

    [SerializeField, FormerlySerializedAs("loop")]
    bool _повторять = true;

    [SerializeField, Min(0.01f), FormerlySerializedAs("pixelsPerUnit")]
    float _пикселейНаЕдиницу = 100f;

    [NonSerialized] Sprite[] спрайтыИзКартинок;
    [NonSerialized] Texture2D[] картинкиВКэше;

    /// <summary>
    /// Сколько всего кадров в анимации
    /// </summary>
    public int количествоКадров => кадры.Count;

    /// <summary>
    /// Сколько кадров показывается за секунду
    /// </summary>
    public float кадровВСекунду { get => КадрАнимации.ВернаяДлительность(_кадровВСекунду) ? Mathf.Max(0.01f, _кадровВСекунду) : 12f; set => _кадровВСекунду = value; }

    /// <summary>
    /// Начинается ли анимация заново, когда доиграла
    /// </summary>
    public bool повторять { get => _повторять; set => _повторять = value; }

    /// <summary>
    /// Сколько пикселей картинки занимает одну единицу в мире. Используется только для кадров из Картинок
    /// </summary>
    public float пикселейНаЕдиницу => Mathf.Max(0.01f, _пикселейНаЕдиницу);

    /// <summary>
    /// Даёт спрайт нужного кадра
    /// </summary>
    public Sprite ПолучитьСпрайт(int номер)
    {
        if (номер < 0 || номер >= кадры.Count || кадры[номер] == null) return null;
        if (кадры[номер].спрайт != null) return кадры[номер].спрайт;
        Texture2D картинка = кадры[номер].картинка;
        if (картинка == null) return null;

        ПодготовитьКэш();

        if (спрайтыИзКартинок[номер] != null && картинкиВКэше[номер] == картинка)
        {
            return спрайтыИзКартинок[номер];
        }

        УдалитьСпрайт(спрайтыИзКартинок[номер]);

        спрайтыИзКартинок[номер] = Sprite.Create(
            картинка,
            new Rect(0, 0, картинка.width, картинка.height),
            new Vector2(0.5f, 0.5f),
            пикселейНаЕдиницу
        );

        спрайтыИзКартинок[номер].name = $"{name}_Кадр_{номер}";
        картинкиВКэше[номер] = картинка;

        return спрайтыИзКартинок[номер];
    }

    void ПодготовитьКэш()
    {
        if (спрайтыИзКартинок != null && спрайтыИзКартинок.Length == кадры.Count)
        {
            return;
        }

        ОчиститьКэш();

        спрайтыИзКартинок = new Sprite[кадры.Count];
        картинкиВКэше = new Texture2D[кадры.Count];
    }

    void ОчиститьКэш()
    {
        if (спрайтыИзКартинок != null)
        {
            foreach (Sprite спрайт in спрайтыИзКартинок)
            {
                УдалитьСпрайт(спрайт);
            }
        }

        спрайтыИзКартинок = null;
        картинкиВКэше = null;
    }

    void OnDisable()
    {
        ОчиститьКэш();
    }

    static void УдалитьСпрайт(Sprite спрайт)
    {
        if (спрайт == null) return;

        if (Application.isPlaying) Destroy(спрайт);
        else DestroyImmediate(спрайт);
    }
}

// List<T> нельзя перехватить при изменении через сохранённую ссылку. Сверяем списки
// при обращении к ассету и перед сериализацией. Кадры остаются основным хранилищем.
internal sealed class СовместимостьСписков
{
    public readonly List<Sprite> спрайты = new();
    public readonly List<Texture2D> картинки = new();
    public readonly List<float> длительности = new();
    List<Sprite> старыеСпрайты;
    List<Texture2D> старыеКартинки;
    List<float> старыеДлительности;
    readonly List<(КадрАнимации кадр, Sprite спрайт, Texture2D картинка, float время)> состояние = new();

    public СовместимостьСписков(List<КадрАнимации> frames, List<float> pending) => Обновить(frames, pending);

    static bool ТеЖе<T>(List<T> a, List<T> b) where T : class =>
        a.Count == b.Count && !a.Where((v, i) => !ReferenceEquals(v, b[i])).Any();

    bool КадрыИзменены(List<КадрАнимации> frames)
    {
        if (frames.Count != состояние.Count) return true;
        for (int i = 0; i < frames.Count; i++)
        {
            var f = frames[i]; var old = состояние[i];
            if (!ReferenceEquals(f, old.кадр) || !ReferenceEquals(f?.спрайт, old.спрайт) ||
                !ReferenceEquals(f?.картинка, old.картинка) || (f?.длительность ?? 0) != old.время) return true;
        }
        return false;
    }

    void Обновить(List<КадрАнимации> frames, List<float> pending)
    {
        bool hasSprites = frames.Any(f => f != null && f.ВидИсточника == 1);
        bool hasTextures = frames.Any(f => f != null && f.ВидИсточника == 2);
        спрайты.Clear(); картинки.Clear(); длительности.Clear(); состояние.Clear();
        foreach (var f in frames)
        {
            if (hasSprites || !hasTextures) спрайты.Add(f?.спрайт);
            if (hasTextures) картинки.Add(f?.картинка);
            состояние.Add((f, f?.спрайт, f?.картинка, f?.длительность ?? 0));
        }
        int last = frames.FindLastIndex(f => f != null && f.индивидуальнаяДлительность);
        for (int i = 0; i <= last; i++) длительности.Add(frames[i]?.длительность ?? 0);
        if (pending != null && pending.Count > 0)
        {
            while (длительности.Count < frames.Count) длительности.Add(0);
            длительности.AddRange(pending);
        }
        старыеСпрайты = new List<Sprite>(спрайты);
        старыеКартинки = new List<Texture2D>(картинки);
        старыеДлительности = new List<float>(длительности);
    }

    static void ЗаменитьИсточники<T>(List<КадрАнимации> frames, List<T> values, bool textures) where T : class
    {
        // У двух старых списков не было способа описать смешанные кадры.
        // Отказываемся от неоднозначной записи, сохраняя исходные кадры.
        if (frames.Any(f => f != null && f.ВидИсточника == (textures ? 1 : 2)))
            throw new InvalidOperationException("Для смешанных кадров изменяйте список кадры.");
        var old = new List<КадрАнимации>(frames);
        var used = new bool[old.Count];
        var result = new КадрАнимации[values.Count];
        for (int i = 0; i < values.Count; i++)
            for (int j = 0; j < old.Count; j++)
            {
                object source = textures ? (object)old[j]?.картинка : old[j]?.спрайт;
                if (!used[j] && ReferenceEquals(source, values[i]))
                { result[i] = old[j]; used[j] = true; break; }
            }
        for (int i = 0; i < result.Length; i++)
        {
            if (result[i] == null)
            {
                if (i < old.Count && !used[i] && old[i] != null) { result[i] = old[i]; used[i] = true; }
                else result[i] = new КадрАнимации();
            }
            result[i].спрайт = textures ? null : values[i] as Sprite;
            result[i].картинка = textures ? values[i] as Texture2D : null;
            result[i].УказатьВидИсточника(textures);
        }
        frames.Clear(); frames.AddRange(result);
    }

    public void Синхронизировать(List<КадрАнимации> frames, ref List<float> pending)
    {
        if (frames == null) return;
        bool spritesChanged = !ТеЖе(спрайты, старыеСпрайты);
        bool texturesChanged = !ТеЖе(картинки, старыеКартинки);
        bool timesChanged = !длительности.SequenceEqual(старыеДлительности);
        bool framesChanged = КадрыИзменены(frames);
        if (framesChanged && (spritesChanged || texturesChanged || timesChanged) || spritesChanged && texturesChanged)
            throw new InvalidOperationException("Одновременно изменены кадры и старые списки. Изменяйте их последовательно.");
        if (!framesChanged && !spritesChanged && !texturesChanged && !timesChanged) return;
        if (spritesChanged || texturesChanged || timesChanged)
        {
            if (spritesChanged) ЗаменитьИсточники(frames, спрайты, false);
            if (texturesChanged) ЗаменитьИсточники(frames, картинки, true);
            for (int i = 0; i < frames.Count; i++)
                if (frames[i] != null) frames[i].длительность = i < длительности.Count ? длительности[i] : 0;
            pending = длительности.Skip(frames.Count).ToList();
        }
        Обновить(frames, pending);
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(КадроваяАнимация))]
internal class КадроваяАнимацияEditor : Editor
{
    // Картинка в окне Project: первый кадр анимации
    public override Texture2D RenderStaticPreview(string assetPath, UnityEngine.Object[] subAssets, int width, int height)
    {
        КадроваяАнимация анимация = (КадроваяАнимация)target;
        Sprite первый = анимация.количествоКадров > 0 ? анимация.ПолучитьСпрайт(0) : null;
        return ПревьюАссетов.ИзСпрайта(первый, width, height) ?? base.RenderStaticPreview(assetPath, subAssets, width, height);
    }

    bool просмотрИдёт;
    int кадрПросмотра;
    double времяПрошлогоКадра;
    Texture2D атлас;

    КадроваяАнимация анимация => (КадроваяАнимация)target;

    void OnEnable() => EditorApplication.update += ОбновитьПросмотр;

    void OnDisable()
    {
        EditorApplication.update -= ОбновитьПросмотр;
        просмотрИдёт = false;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.HelpBox("Анимация из кадров. Кадрами могут быть спрайты, отдельные картинки, спрайты из атласа или кадры гифки. Проигрывает её компонент Проигрыватель кадров", MessageType.None);
        EditorGUILayout.Space();

        EditorGUILayout.PropertyField(serializedObject.FindProperty("_кадровВСекунду"), new GUIContent("Кадров в секунду", "Используется для кадров без заданной длительности"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_повторять"), new GUIContent("Повторять"));
        EditorGUILayout.Space();

        EditorGUILayout.LabelField("Откуда взять кадры", EditorStyles.boldLabel);

        if (GUILayout.Button("Импортировать из гифки..."))
        {
            ИмпортГифки.ВыбратьИИмпортировать(анимация);
            GUIUtility.ExitGUI();
        }

        EditorGUILayout.BeginHorizontal();
        атлас = (Texture2D)EditorGUILayout.ObjectField("Атлас", атлас, typeof(Texture2D), false);
        using (new EditorGUI.DisabledScope(атлас == null))
        {
            if (GUILayout.Button("Взять кадры", GUILayout.Width(100)))
            {
                ВзятьКадрыИзАтласа();
            }
        }
        EditorGUILayout.EndHorizontal();

        serializedObject.ApplyModifiedProperties();
        for (int i = 0; i < анимация.кадры.Count; i++)
        {
            var кадр = анимация.кадры[i];
            if (кадр == null) continue;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label($"Кадр {i + 1}", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(i == 0))
                if (GUILayout.Button("Вверх", GUILayout.Width(55))) { Переместить(i, i - 1); GUIUtility.ExitGUI(); }
            using (new EditorGUI.DisabledScope(i + 1 == анимация.кадры.Count))
                if (GUILayout.Button("Вниз", GUILayout.Width(50))) { Переместить(i, i + 1); GUIUtility.ExitGUI(); }
            if (GUILayout.Button("Копия", GUILayout.Width(55)))
            {
                Undo.RecordObject(анимация, "Копировать кадр");
                анимация.кадры.Insert(i + 1, new КадрАнимации(Guid.NewGuid().ToString("N"), кадр.длительность, кадр.спрайт, кадр.картинка));
                EditorUtility.SetDirty(анимация); GUIUtility.ExitGUI();
            }
            if (GUILayout.Button("Удалить", GUILayout.Width(60)))
            { Undo.RecordObject(анимация, "Удалить кадр"); анимация.кадры.RemoveAt(i); EditorUtility.SetDirty(анимация); GUIUtility.ExitGUI(); }
            EditorGUILayout.EndHorizontal();
            EditorGUI.BeginChangeCheck();
            Sprite спрайт = (Sprite)EditorGUILayout.ObjectField("Спрайт", кадр.спрайт, typeof(Sprite), false);
            Texture2D картинка = спрайт == null ? (Texture2D)EditorGUILayout.ObjectField("Текстура", кадр.картинка, typeof(Texture2D), false) : null;
            bool авто = EditorGUILayout.Toggle("По частоте кадров", !кадр.индивидуальнаяДлительность);
            float длительность;
            using (new EditorGUI.DisabledScope(авто))
                длительность = EditorGUILayout.FloatField(new GUIContent("Длительность", "Длительность кадра в секундах."), анимация.ДлительностьКадра(i));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(анимация, "Изменить кадр");
                кадр.спрайт = спрайт; кадр.картинка = картинка;
                кадр.длительность = авто ? 0f : КадрАнимации.ВернаяДлительность(длительность) ? длительность : анимация.ДлительностьКадра(i);
                EditorUtility.SetDirty(анимация);
            }
            EditorGUILayout.EndVertical();
        }
        if (GUILayout.Button("Добавить кадр"))
        { Undo.RecordObject(анимация, "Добавить кадр"); анимация.кадры.Add(new КадрАнимации()); EditorUtility.SetDirty(анимация); GUIUtility.ExitGUI(); }
        НарисоватьПросмотр();
    }

    void Переместить(int откуда, int куда)
    {
        Undo.RecordObject(анимация, "Переместить кадр");
        var кадр = анимация.кадры[откуда];
        анимация.кадры.RemoveAt(откуда); анимация.кадры.Insert(куда, кадр);
        EditorUtility.SetDirty(анимация);
    }

    void ВзятьКадрыИзАтласа()
    {
        if (анимация.данныеРедактирования != null && анимация.данныеРедактирования.Length > 0)
        {
            EditorUtility.DisplayDialog("Кадровая анимация",
                "Сначала перенесите сохранённые слои через редактор картинок.", "Закрыть");
            return;
        }
        List<Sprite> кадры = ИмпортГифки.СпрайтыАтласа(атлас);

        if (кадры.Count == 0)
        {
            EditorUtility.DisplayDialog("Runity", "В этом файле нет спрайтов. Выберите у него Sprite Mode: Multiple и разрежьте его в Sprite Editor", "Понятно");
            return;
        }

        Undo.RecordObject(анимация, "Взять кадры из атласа");
        var прежниеВремена = анимация.кадры.Select(f => f?.длительность ?? 0f).ToArray();
        анимация.кадры.Clear();
        for (int i = 0; i < кадры.Count; i++) анимация.кадры.Add(new КадрАнимации(
            Guid.NewGuid().ToString("N"), i < прежниеВремена.Length ? прежниеВремена[i] : 0f, кадры[i]));
        EditorUtility.SetDirty(анимация);
    }

    void НарисоватьПросмотр()
    {
        int количество = анимация.количествоКадров;

        if (количество == 0)
        {
            кадрПросмотра = 0;
            просмотрИдёт = false;
            EditorGUILayout.HelpBox("Добавьте кадры, и здесь появится просмотр анимации", MessageType.Info);
            return;
        }

        кадрПросмотра = Mathf.Clamp(кадрПросмотра, 0, количество - 1);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Просмотр", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(просмотрИдёт ? "Пауза" : "Играть"))
        {
            просмотрИдёт = !просмотрИдёт;
            времяПрошлогоКадра = EditorApplication.timeSinceStartup;
        }
        if (GUILayout.Button("Первый кадр"))
        {
            кадрПросмотра = 0;
        }
        if (GUILayout.Button("Следующий кадр"))
        {
            кадрПросмотра = (кадрПросмотра + 1) % количество;
        }
        EditorGUILayout.EndHorizontal();

        кадрПросмотра = EditorGUILayout.IntSlider("Кадр", кадрПросмотра, 0, количество - 1);

        Sprite спрайт = анимация.ПолучитьСпрайт(кадрПросмотра);

        if (спрайт != null)
        {
            Rect область = GUILayoutUtility.GetRect(100f, 220f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(область, new Color(0.15f, 0.15f, 0.15f));

            Rect кусочек = спрайт.textureRect;
            Texture2D текстура = спрайт.texture;
            Rect координаты = new Rect(кусочек.x / текстура.width, кусочек.y / текстура.height, кусочек.width / текстура.width, кусочек.height / текстура.height);

            float масштаб = Mathf.Min(область.width / кусочек.width, область.height / кусочек.height);
            Vector2 размер = кусочек.size * масштаб;
            Rect картинка = new Rect(область.center - размер / 2, размер);

            GUI.DrawTextureWithTexCoords(картинка, текстура, координаты, true);
        }

        EditorGUILayout.LabelField($"Кадр {кадрПросмотра + 1} из {количество}");
    }

    void ОбновитьПросмотр()
    {
        if (!просмотрИдёт || target == null) return;

        int количество = анимация.количествоКадров;

        if (количество == 0)
        {
            просмотрИдёт = false;
            return;
        }

        double сейчас = EditorApplication.timeSinceStartup;
        bool изменился = false;
        // Ограничиваем число шагов после паузы редактора.
        for (int шаг = 0; шаг < 10000 && сейчас - времяПрошлогоКадра >= анимация.ДлительностьКадра(кадрПросмотра); шаг++)
        {
            времяПрошлогоКадра += анимация.ДлительностьКадра(кадрПросмотра);
            изменился = true;
            if (кадрПросмотра + 1 < количество) кадрПросмотра++;
            else if (анимация.повторять) кадрПросмотра = 0;
            else { просмотрИдёт = false; break; }
        }
        if (!изменился) return;

        Repaint();
    }
}
#endif
