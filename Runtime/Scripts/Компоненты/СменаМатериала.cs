using System;
using System.Collections.Generic;
using System.Linq;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditorInternal;
#endif
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Один вариант внешности: название и материал. Подходит и обычный материал Unity, и Материал Runity
/// </summary>
[Serializable]
public class ВариантМатериала
{
    /// <summary>
    /// Как называется вариант, например «Красный скин» или «Сломан»
    /// </summary>
    public string название = "";

    /// <summary>
    /// Материал этого варианта: Material Unity или Материал Runity
    /// </summary>
    public Object материал;

    /// <summary>
    /// Настоящий материал Unity этого варианта
    /// </summary>
    public Material Получить() => материал is Материал русский ? (Material)русский : материал as Material;
}

/// <summary>
/// Меняет материал объекта на один из заранее заданных вариантов. Подходит для скинов, а ещё чтобы показывать состояния: эмоции, поломку, подсветку, команду
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Графика/Смена материала", 605)]
public class СменаМатериала : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    [SerializeField] List<ВариантМатериала> _варианты = new List<ВариантМатериала>();
    /// <summary>
    /// Варианты внешности по порядку. Номера считаются с нуля
    /// </summary>
    public List<ВариантМатериала> варианты => _варианты;

    [SerializeField] int _номер;
    /// <summary>
    /// Номер варианта, который показывается сейчас. Если записать другой номер, внешность сменится
    /// </summary>
    [ТекущееСостояние]
    public Число номер { get => _номер; set => Выбрать(value); }

    [SerializeField] Флажок _вместеСДетьми = да;
    /// <summary>
    /// Если "да", материал меняется и у всех частей внутри объекта, например у всей модели персонажа
    /// </summary>
    public Флажок вместеСДетьми { get => _вместеСДетьми; set => _вместеСДетьми = value; }

    [SerializeField] int _слот = -1;
    /// <summary>
    /// Какой по счёту материал менять, если у части их несколько. -1 - все
    /// </summary>
    public Число слот { get => _слот; set => _слот = value; }

    [SerializeField] Строка _сохранятьПодИменем = "";
    /// <summary>
    /// Если указать имя, выбранный вариант запоминается между запусками игры. Так работают скины. Пусто - не запоминать
    /// </summary>
    public Строка сохранятьПодИменем { get => _сохранятьПодИменем; set => _сохранятьПодИменем = value; }

    [SerializeField] События _приСмене;
    /// <summary>
    /// Срабатывает, когда внешность сменилась
    /// </summary>
    public События приСмене => _приСмене;

    /// <summary>
    /// Сколько всего вариантов
    /// </summary>
    public Число количество => варианты.Count;

    /// <summary>
    /// Название варианта, который показывается сейчас
    /// </summary>
    public Строка название => _номер >= 0 && _номер < варианты.Count ? варианты[_номер].название : "";

    void Start()
    {
        if (!string.IsNullOrEmpty(сохранятьПодИменем) && Сохранения.Есть(сохранятьПодИменем))
        {
            int сохранённый = варианты.FindIndex(в => в.название == (string)Сохранения.ЗагрузитьСтроку(сохранятьПодИменем));
            if (сохранённый >= 0) _номер = сохранённый;
        }
        Применить();
    }

    /// <summary>
    /// Показывает вариант с указанным номером
    /// </summary>
    public void Выбрать(Число номерВарианта)
    {
        if (варианты.Count == 0) return;
        _номер = Mathf.Clamp(номерВарианта, 0, варианты.Count - 1);
        Применить();
        if (!string.IsNullOrEmpty(сохранятьПодИменем) && Application.isPlaying) Сохранения.СохранитьСтроку(сохранятьПодИменем, название);
        if (Application.isPlaying) _приСмене.ВызватьИз(this, "приСмене");
    }

    /// <summary>
    /// Показывает вариант с указанным названием
    /// </summary>
    public void Выбрать(Строка названиеВарианта)
    {
        int найденный = варианты.FindIndex(в => в.название == (string)названиеВарианта);
        if (найденный >= 0) Выбрать((Число)найденный);
        else Консоль.НапечататьПредупреждение($"У Смены материала нет варианта «{названиеВарианта}»", this);
    }

    /// <summary>
    /// Показывает следующий вариант, а после последнего - снова первый
    /// </summary>
    public void Следующий() { if (варианты.Count > 0) Выбрать((Число)((_номер + 1) % варианты.Count)); }

    /// <summary>
    /// Показывает предыдущий вариант, а перед первым - последний
    /// </summary>
    public void Предыдущий() { if (варианты.Count > 0) Выбрать((Число)((_номер - 1 + варианты.Count) % варианты.Count)); }

    /// <summary>
    /// Показывает случайный вариант
    /// </summary>
    public void Случайный() { if (варианты.Count > 0) Выбрать((Число)UnityEngine.Random.Range(0, варианты.Count)); }

    // Материалы ставятся общими (shared): так не создаются лишние копии и в редакторе ничего не утекает
    void Применить()
    {
        if (_номер < 0 || _номер >= варианты.Count) return;
        Material материал = варианты[_номер].Получить();
        if (материал == null) return;

        foreach (Renderer отрисовщик in вместеСДетьми ? GetComponentsInChildren<Renderer>(true) : GetComponents<Renderer>())
        {
            // Текст рисуется своим материалом шрифта: чужой материал превратил бы буквы в прямоугольники
            if (отрисовщик is ParticleSystemRenderer || отрисовщик.TryGetComponent(out TMPro.TMP_Text _)) continue;
            Material[] набор = отрисовщик.sharedMaterials;
            for (int i = 0; i < набор.Length; i++)
                if (слот < 0 || i == слот) набор[i] = материал;
            отрисовщик.sharedMaterials = набор;
        }
        foreach (Graphic картинка in вместеСДетьми ? GetComponentsInChildren<Graphic>(true) : GetComponents<Graphic>())
        {
            if (картинка is TMPro.TMP_Text) continue;
            картинка.material = материал;
        }
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (!Application.isPlaying && варианты.Count > 0) EditorApplication.delayCall += () => { if (this != null) Применить(); };
    }
#endif
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(СменаМатериала))]
internal class СменаМатериалаEditor : RunityEditor<СменаМатериала>
{
    ReorderableList список;

    void ИзменитьВнешность(System.Action<СменаМатериала> действие)
    {
        var объекты = new HashSet<Object>();
        foreach (СменаМатериала смена in components)
        {
            объекты.Add(смена);
            foreach (Renderer r in смена.вместеСДетьми ? смена.GetComponentsInChildren<Renderer>(true) : смена.GetComponents<Renderer>()) объекты.Add(r);
            foreach (Graphic g in смена.вместеСДетьми ? смена.GetComponentsInChildren<Graphic>(true) : смена.GetComponents<Graphic>()) объекты.Add(g);
        }
        Object[] списокОбъектов = объекты.ToArray();
        Undo.RecordObjects(списокОбъектов, "Сменить материал");
        foreach (СменаМатериала смена in components) действие(смена);
        foreach (Object объект in списокОбъектов)
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(объект);
            EditorUtility.SetDirty(объект);
        }
    }

    protected override void Отрисовать()
    {

        Отметить(nameof(СменаМатериала.варианты));
        if (targets.Length > 1)
        {
            Текст("Для изменения списка вариантов выберите один компонент. Номер варианта можно менять сразу у нескольких.", MessageType.Info);
        }
        else
        {
        serializedObject.Update();
        if (список == null)
        {
            список = new ReorderableList(serializedObject, serializedObject.FindProperty("_варианты"), true, true, true, true);
            список.drawHeaderCallback = место => EditorGUI.LabelField(место, Подпись("Варианты", nameof(СменаМатериала.варианты)));
            список.elementHeightCallback = _ => (EditorGUIUtility.singleLineHeight + 2) *
                (EditorGUIUtility.currentViewWidth < 360 ? 2 : 1) + 2;
            список.drawElementCallback = (место, номер, активный, фокус) =>
            {
                SerializedProperty вариант = список.serializedProperty.GetArrayElementAtIndex(номер);
                место.y += 2;
                место.height = EditorGUIUtility.singleLineHeight;
                if (EditorGUIUtility.currentViewWidth < 360)
                {
                    float ширина = Mathf.Max(0, место.width - 26);
                    EditorGUI.LabelField(new Rect(место.x, место.y, 24, место.height), номер.ToString());
                    EditorGUI.PropertyField(new Rect(место.x + 26, место.y, ширина, место.height), вариант.FindPropertyRelative("название"), GUIContent.none);
                    SerializedProperty узкийМатериал = вариант.FindPropertyRelative("материал");
                    Object выбранныйУзкий = EditorGUI.ObjectField(new Rect(место.x + 26, место.y + EditorGUIUtility.singleLineHeight + 2, ширина, место.height), узкийМатериал.objectReferenceValue, typeof(Object), false);
                    if (выбранныйУзкий == null || выбранныйУзкий is Material || выбранныйУзкий is Материал) узкийМатериал.objectReferenceValue = выбранныйУзкий;
                    return;
                }
                Rect имя = new Rect(место.x, место.y, 24, место.height);
                Rect название = new Rect(место.x + 26, место.y, место.width * 0.4f - 26, место.height);
                Rect материал = new Rect(место.x + место.width * 0.4f + 4, место.y, место.width * 0.6f - 4, место.height);
                EditorGUI.LabelField(имя, номер.ToString());
                EditorGUI.PropertyField(название, вариант.FindPropertyRelative("название"), GUIContent.none);
                SerializedProperty поле = вариант.FindPropertyRelative("материал");
                Object выбранный = EditorGUI.ObjectField(материал, поле.objectReferenceValue, typeof(Object), false);
                // Подходят только материалы: Unity и Runity
                if (выбранный == null || выбранный is Material || выбранный is Материал) поле.objectReferenceValue = выбранный;
            };
        }
        список.DoLayoutList();
        serializedObject.ApplyModifiedProperties();
        }

        int минимумВариантов = System.Linq.Enumerable.Min(components, x => x.варианты.Count);
        if (минимумВариантов > 0)
        {
            string[] имена = компонент.варианты.Select((в, i) => string.IsNullOrEmpty(в?.название) ? "Вариант " + i : в.название).ToArray();
            bool одинаковые = System.Linq.Enumerable.All(components, x => x.варианты.Count == имена.Length &&
                x.варианты.Select((в, i) => string.IsNullOrEmpty(в?.название) ? "Вариант " + i : в.название).SequenceEqual(имена));
            EditorGUI.showMixedValue = IsChanged(x => (int)x.номер);
            EditorGUI.BeginChangeCheck();
            int номер = одинаковые
                ? EditorGUILayout.Popup("Вариант", Mathf.Clamp(компонент.номер, 0, имена.Length - 1), имена)
                : EditorGUILayout.IntSlider("Номер варианта", компонент.номер, 0, минимумВариантов - 1);
            if (EditorGUI.EndChangeCheck()) ИзменитьВнешность(x => x.Выбрать(номер));
            EditorGUI.showMixedValue = false;
            if (targets.Length == 1 && (int)компонент.номер >= 0 && (int)компонент.номер < компонент.варианты.Count)
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.ObjectField("Материал варианта", компонент.варианты[(int)компонент.номер]?.материал, typeof(Object), false);
            }
        }
        else
        {
            Отметить(nameof(СменаМатериала.номер));
            Текст("Добавьте варианты: название и материал. Можно перетащить и Материал Runity", MessageType.Info);
        }

        ОсновноеЕсли(true, nameof(СменаМатериала.вместеСДетьми));
        ОсновноеЕсли(ЕстьВыбранный(x => (int)x.слот >= 0), nameof(СменаМатериала.слот));
        Поле("Вместе с детьми", x => x.вместеСДетьми, (title, value) => EditorGUILayout.Toggle(title, value));
        Поле("Слот", x => x.слот, (title, value) => EditorGUILayout.IntField(title, value));
        Поле("Сохранять под именем", x => x.сохранятьПодИменем, (title, value) => EditorGUILayout.TextField(title, value));

        Пробел();

        НачатьГоризонтальнуюГруппу();
        if (GUILayout.Button("Предыдущий")) ИзменитьВнешность(x => x.Предыдущий());
        if (GUILayout.Button("Следующий")) ИзменитьВнешность(x => x.Следующий());
        ЗакончитьГоризонтальнуюГруппу();

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При смене", "_приСмене");
        ЗакончитьСобытия();
    }
}
#endif
