using System;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Анимация из отдельных картинок, спрайтов из атласа или гифки. Проигрывается компонентом Проигрыватель кадров
/// </summary>
public class КадроваяАнимация : ScriptableObject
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
#if UNITY_EDITOR
    [SerializeField, HideInInspector] byte[] _данныеРедактирования;
    public byte[] данныеРедактирования { get => _данныеРедактирования; set => _данныеРедактирования = value; }
#endif

    void ПодготовитьКадры()
    {
        if (_кадрыПеренесены) return;
        _кадры ??= new List<КадрАнимации>();
        int count = _спрайты != null && _спрайты.Count > 0 ? _спрайты.Count : (_картинки?.Count ?? 0);
        var ids = new HashSet<string>();
        for (int i = 0; i < count; i++)
        {
            Sprite sprite = _спрайты != null && _спрайты.Count > 0 ? _спрайты[i] : null;
            Texture2D texture = (_спрайты == null || _спрайты.Count == 0) && _картинки != null && i < _картинки.Count ? _картинки[i] : null;
            string id = sprite != null && sprite.name.StartsWith("Runity_", StringComparison.Ordinal) ? sprite.name.Substring(7) : "";
            if (!КадрАнимации.ВерныйId(id) || !ids.Add(id)) { id = Guid.NewGuid().ToString("N"); ids.Add(id); }
            float duration = _длительности != null && i < _длительности.Count && КадрАнимации.ВернаяДлительность(_длительности[i])
                ? _длительности[i] : 1f / кадровВСекунду;
            _кадры.Add(new КадрАнимации(id, duration, sprite, texture));
        }
        _спрайты?.Clear(); _картинки?.Clear(); _длительности?.Clear();
        _кадрыПеренесены = true;
#if UNITY_EDITOR
        if (count > 0 && AssetDatabase.Contains(this)) EditorUtility.SetDirty(this);
#endif
    }

    void OnEnable() => ПодготовитьКадры();
    /// <summary>Кадры в порядке воспроизведения.</summary>
    public List<КадрАнимации> кадры { get { ПодготовитьКадры(); return _кадры; } }
    public float ДлительностьКадра(int номер) => номер >= 0 && номер < кадры.Count &&
        кадры[номер] != null && КадрАнимации.ВернаяДлительность(кадры[номер].длительность)
        ? кадры[номер].длительность : 1f / кадровВСекунду;

    [NonSerialized] СписокСвойствКадров<Sprite> списокСпрайтов;
    [NonSerialized] СписокСвойствКадров<Texture2D> списокКартинок;
    [NonSerialized] СписокСвойствКадров<float> списокДлительностей;
    public СписокСвойствКадров<Sprite> спрайты => списокСпрайтов ??= new СписокСвойствКадров<Sprite>(
        () => кадры, f => f.спрайт, (f, v) => { f.спрайт = v; f.картинка = null; },
        v => new КадрАнимации(Guid.NewGuid().ToString("N"), 1f / кадровВСекунду, v), false, f => f.спрайт != null);
    public СписокСвойствКадров<Texture2D> картинки => списокКартинок ??= new СписокСвойствКадров<Texture2D>(
        () => кадры, f => f.картинка, (f, v) => { f.картинка = v; f.спрайт = null; },
        v => new КадрАнимации(Guid.NewGuid().ToString("N"), 1f / кадровВСекунду, null, v), false, f => f.картинка != null);
    public СписокСвойствКадров<float> длительности => списокДлительностей ??= new СписокСвойствКадров<float>(
        () => кадры, f => f.длительность, (f, v) => f.длительность = v,
        v => new КадрАнимации(Guid.NewGuid().ToString("N"), v), true);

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
            float длительность = EditorGUILayout.FloatField("Длительность, с", анимация.ДлительностьКадра(i));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(анимация, "Изменить кадр");
                кадр.спрайт = спрайт; кадр.картинка = картинка;
                if (КадрАнимации.ВернаяДлительность(длительность)) кадр.длительность = длительность;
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
        List<Sprite> кадры = ИмпортГифки.СпрайтыАтласа(атлас);

        if (кадры.Count == 0)
        {
            EditorUtility.DisplayDialog("Runity", "В этом файле нет спрайтов. Выберите у него Sprite Mode: Multiple и разрежьте его в Sprite Editor", "Понятно");
            return;
        }

        Undo.RecordObject(анимация, "Взять кадры из атласа");
        анимация.кадры.Clear();
        foreach (Sprite спрайт in кадры) анимация.кадры.Add(new КадрАнимации(
            Guid.NewGuid().ToString("N"), 1f / анимация.кадровВСекунду, спрайт));
        анимация.данныеРедактирования = null;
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
