using System.Collections.Generic;
using System.Linq;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Выпадающий список вариантов в интерфейсе: сложность, разрешение экрана, язык
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Dropdown))]
[AddComponentMenu("  Runity/Интерфейс/Элементы/Выпадающий список", 1111)]
public class ВыпадающийСписок : RunityComponent
{
    void Awake() => оригинальныйКомпонент = GetComponent<Dropdown>();
    void OnValidate() => Awake();
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public Dropdown оригинал => (Dropdown)оригинальныйКомпонент;

    [SerializeField] События _приИзменении;
    /// <summary>
    /// Срабатывает, когда игрок выбрал другой вариант
    /// </summary>
    public События приИзменении => _приИзменении;

    void Start()
    {
        оригинал.onValueChanged.AddListener(_ => _приИзменении.ВызватьИз(this, "приИзменении"));
    }

    /// <summary>
    /// Все варианты по порядку
    /// </summary>
    public List<string> варианты
    {
        get => оригинал.options.Select(вариант => вариант.text).ToList();
        set
        {
            оригинал.ClearOptions();
            оригинал.AddOptions(value);
            оригинал.RefreshShownValue();
        }
    }

    /// <summary>
    /// Номер выбранного варианта, считая с нуля
    /// </summary>
    public Число выбранныйНомер
    {
        get => оригинал.value;
        set => оригинал.value = value;
    }

    /// <summary>Выбирает вариант без события изменения.</summary>
    public void УстановитьБезСобытия(Число номер) => оригинал.SetValueWithoutNotify(номер);

    /// <summary>
    /// Текст выбранного варианта
    /// </summary>
    public Строка выбранныйТекст => оригинал.value >= 0 && оригинал.value < оригинал.options.Count ? оригинал.options[оригинал.value].text : "";

    /// <summary>
    /// Если "нет", то список станет серым и перестанет открываться
    /// </summary>
    public Флажок активен
    {
        get => оригинал.interactable;
        set => оригинал.interactable = value;
    }

    /// <summary>
    /// Добавляет вариант в конец списка
    /// </summary>
    public void ДобавитьВариант(Строка текст)
    {
        оригинал.options.Add(new Dropdown.OptionData(текст));
        оригинал.RefreshShownValue();
    }

    /// <summary>
    /// Выбирает вариант с таким текстом. Если его нет, ничего не меняет
    /// </summary>
    public void Выбрать(Строка текст)
    {
        int номер = оригинал.options.FindIndex(вариант => вариант.text == текст);
        if (номер >= 0) оригинал.value = номер;
    }

    /// <summary>
    /// Убирает все варианты
    /// </summary>
    public void Очистить() => оригинал.ClearOptions();
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ВыпадающийСписок))]
internal class ВыпадающийСписокEditor : RunityEditor<ВыпадающийСписок>
{
    void ИзменитьВарианты(string название, System.Action<Dropdown, int> изменение, int индекс)
    {
        foreach (var список in components)
        {
            Dropdown оригинал = список.оригинал;
            if (оригинал == null) continue;
            Undo.RecordObject(оригинал, название);
            изменение(оригинал, индекс);
            оригинал.SetValueWithoutNotify(Mathf.Clamp(оригинал.value, 0, Mathf.Max(0, оригинал.options.Count - 1)));
            оригинал.RefreshShownValue();
            PrefabUtility.RecordPrefabInstancePropertyModifications(оригинал);
            EditorUtility.SetDirty(оригинал);
        }
    }

    protected override void Отрисовать()
    {
        if (components.Any(x => x.оригинал == null))
        {
            Текст("Для настройки нужен компонент Dropdown.", MessageType.Warning);
            return;
        }
        EditorGUILayout.LabelField(Подпись("Варианты", nameof(ВыпадающийСписок.варианты)), EditorStyles.boldLabel);
        int общих = components.Min(x => x.оригинал.options.Count);
        if (components.Any(x => x.оригинал.options.Count != общих))
            Текст("У выбранных списков разное число вариантов. Здесь показаны общие позиции.", MessageType.Info);
        for (int i = 0; i < общих; i++)
        {
            int индекс = i;
            НачатьГоризонтальнуюГруппу();
            EditorGUI.showMixedValue = components.Any(x => x.оригинал.options[индекс].text != компонент.оригинал.options[индекс].text);
            EditorGUI.BeginChangeCheck();
            string новый = EditorGUILayout.TextField((i + 1).ToString(), компонент.оригинал.options[i].text);
            if (EditorGUI.EndChangeCheck())
                ИзменитьВарианты("Изменить вариант", (список, n) => список.options[n].text = новый, i);
            EditorGUI.showMixedValue = false;
            bool удалить = МиниКнопка("-", "Убрать вариант");
            ЗакончитьГоризонтальнуюГруппу();
            if (удалить)
            {
                ИзменитьВарианты("Убрать вариант", (список, n) => список.options.RemoveAt(n), индекс);
                GUIUtility.ExitGUI();
            }
        }
        if (GUILayout.Button(Подпись("Добавить вариант", nameof(ВыпадающийСписок.ДобавитьВариант))))
        {
            ИзменитьВарианты("Добавить вариант", (список, n) =>
                список.options.Add(new Dropdown.OptionData($"Вариант {список.options.Count + 1}")), 0);
            GUIUtility.ExitGUI();
        }
        Пробел();
        var номера = Enumerable.Range(0, общих).Where(i =>
            components.All(x => x.оригинал.options[i].text == компонент.оригинал.options[i].text)).ToArray();
        if (номера.Length == 0)
            EditorGUILayout.LabelField("Выбор", общих == 0 ? "Нет вариантов" : "Нет общих вариантов");
        else
        {
            var имена = номера.Select(i => (i + 1) + ". " + компонент.оригинал.options[i].text).ToArray();
            int выбран = System.Array.IndexOf(номера, компонент.оригинал.value);
            EditorGUI.showMixedValue = components.Any(x => x.оригинал.value != компонент.оригинал.value);
            EditorGUI.BeginChangeCheck();
            int новый = EditorGUILayout.Popup("Выбранный вариант", выбран, имена);
            if (EditorGUI.EndChangeCheck() && новый >= 0 && новый < номера.Length)
            {
                foreach (var список in components)
                {
                    Undo.RecordObject(список.оригинал, "Выбрать вариант");
                    список.УстановитьБезСобытия(номера[новый]);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(список.оригинал);
                    EditorUtility.SetDirty(список.оригинал);
                }
            }
            EditorGUI.showMixedValue = false;
        }
        Синхрополе("Доступен для взаимодействия", x => x.активен,
            (title, value) => EditorGUILayout.Toggle(title, value));
        Пробел();
        НачатьСобытия();
        ОтобразитьСобытие("При изменении", "_приИзменении");
        ЗакончитьСобытия();
    }
}
#endif
