#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Кнопка в интерфейсе, на которую игрок может нажать мышкой
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
[AddComponentMenu("  Runity/Интерфейс/Элементы/Кнопка интерфейса", 1107)]
public class КнопкаИнтерфейса : RunityComponent
{
    void Awake() => оригинальныйКомпонент = GetComponent<Button>();
    void OnValidate() => Awake();
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public Button оригинал => (Button)оригинальныйКомпонент;

    [SerializeField] События _приНажатии;
    /// <summary>
    /// Срабатывает, когда игрок нажал на кнопку
    /// </summary>
    public События приНажатии => _приНажатии;

    void Start()
    {
        оригинал.onClick.AddListener(() => _приНажатии.ВызватьИз(this, "приНажатии"));
    }

    /// <summary>
    /// Надпись на кнопке
    /// </summary>
    public Строка надпись
    {
        get
        {
            Text текст = GetComponentInChildren<Text>();
            if (текст != null) return текст.text;
            TMPro.TMP_Text tmp = GetComponentInChildren<TMPro.TMP_Text>();
            return tmp != null ? tmp.text : "";
        }
        set
        {
            Graphic текст = (Graphic)GetComponentInChildren<Text>() ?? GetComponentInChildren<TMPro.TMP_Text>();
            ЗаписьТекста.Записать(текст, value);
        }
    }

    /// <summary>
    /// Если "нет", то кнопка станет серой и перестанет нажиматься
    /// </summary>
    public Флажок активна
    {
        get => оригинал.interactable;
        set => оригинал.interactable = value;
    }

    /// <summary>
    /// Нажимает на кнопку из кода
    /// </summary>
    public void Нажать() => оригинал.onClick.Invoke();
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(КнопкаИнтерфейса))]
internal class КнопкаИнтерфейсаEditor : RunityEditor<КнопкаИнтерфейса>
{
    protected override void Отрисовать()
    {

        Graphic Найти(КнопкаИнтерфейса x) => (Graphic)x.GetComponentInChildren<Text>() ?? x.GetComponentInChildren<TMPro.TMP_Text>();
        EditorGUI.showMixedValue = IsChanged(x => (string)x.надпись);
        EditorGUI.BeginChangeCheck();
        string надпись = EditorGUILayout.TextField(Подпись("Надпись", nameof(КнопкаИнтерфейса.надпись)), компонент.надпись);
        if (EditorGUI.EndChangeCheck())
            ChangeOriginals("Надпись", x => Найти(x), x =>
            {
                x.надпись = надпись;
                PrefabUtility.RecordPrefabInstancePropertyModifications(Найти(x));
            });
        EditorGUI.showMixedValue = false;
        if (ЕстьВыбранный(x => Найти(x) == null))
        {
            Текст("Надпись необязательна. Поддерживаются Text и TextMeshPro.", MessageType.Info);
            if (GUILayout.Button("Создать недостающие надписи"))
            {
                var родители = new System.Collections.Generic.List<Transform>();
                foreach (var выбранный in components) родители.Add(выбранный.transform);
                СозданиеПодписиИнспектора.СоздатьДляВыбранных(родители, "Кнопка");
                GUIUtility.ExitGUI();
            }
        }

        Синхрополе("Доступна для взаимодействия", x => x.активна,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При нажатии", "_приНажатии");
        ЗакончитьСобытия();
    }
}
#endif
