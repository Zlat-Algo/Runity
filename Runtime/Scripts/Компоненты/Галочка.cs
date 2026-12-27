#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Галочка в интерфейсе, которую можно включить и выключить. Подходит для настроек
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Toggle))]
[AddComponentMenu("  Runity/Интерфейс/Элементы/Галочка", 1109)]
public class Галочка : RunityComponent
{
    void Awake() => оригинальныйКомпонент = GetComponent<Toggle>();
    void OnValidate() => Awake();
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public Toggle оригинал => (Toggle)оригинальныйКомпонент;

    [SerializeField] События _приИзменении;
    /// <summary>
    /// Срабатывает при каждом нажатии на галочку
    /// </summary>
    public События приИзменении => _приИзменении;

    [SerializeField] События _приВключении;
    /// <summary>
    /// Срабатывает, когда галочку поставили
    /// </summary>
    public События приВключении => _приВключении;

    [SerializeField] События _приВыключении;
    /// <summary>
    /// Срабатывает, когда галочку сняли
    /// </summary>
    public События приВыключении => _приВыключении;

    void Start()
    {
        оригинал.onValueChanged.AddListener(включена =>
        {
            _приИзменении.ВызватьИз(this, "приИзменении");
            if (включена) _приВключении.ВызватьИз(this, "приВключении");
            else _приВыключении.ВызватьИз(this, "приВыключении");
        });
    }

    /// <summary>
    /// Стоит ли галочка
    /// </summary>
    public Флажок включена
    {
        get => оригинал.isOn;
        set => оригинал.isOn = value;
    }

    /// <summary>Меняет состояние без событий включения и выключения.</summary>
    public void УстановитьБезСобытия(Флажок значение) => оригинал.SetIsOnWithoutNotify(значение);

    /// <summary>
    /// Если "нет", то галочка станет серой и перестанет нажиматься
    /// </summary>
    public Флажок активна
    {
        get => оригинал.interactable;
        set => оригинал.interactable = value;
    }

    /// <summary>
    /// Надпись рядом с галочкой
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
    /// Ставит галочку, если её нет, и снимает, если она есть
    /// </summary>
    public void Переключить() => включена = !включена;
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Галочка))]
internal class ГалочкаEditor : RunityEditor<Галочка>
{
    protected override void Отрисовать()
    {

        Graphic Найти(Галочка x) => (Graphic)x.GetComponentInChildren<Text>() ?? x.GetComponentInChildren<TMPro.TMP_Text>();
        EditorGUI.showMixedValue = IsChanged(x => (string)x.надпись);
        EditorGUI.BeginChangeCheck();
        string надпись = EditorGUILayout.TextField(Подпись("Надпись", nameof(Галочка.надпись)), компонент.надпись);
        if (EditorGUI.EndChangeCheck())
            ChangeOriginals("Надпись", x => Найти(x), x =>
            {
                x.надпись = надпись;
                PrefabUtility.RecordPrefabInstancePropertyModifications(Найти(x));
            });
        EditorGUI.showMixedValue = false;
        if (ЕстьВыбранный(x => Найти(x) == null))
        {
            Текст("Надпись необязательна. Для неё нужен дочерний Text или TextMeshPro.", MessageType.Info);
            if (targets.Length == 1 && GUILayout.Button("Создать надпись"))
            {
                if (Найти(компонент) == null)
                {
                    var текст = СозданиеПодписиИнспектора.Создать(компонент.transform, "Надпись");
                    текст.text = "Галочка";
                    текст.color = Color.white;
                    GUIUtility.ExitGUI();
                }
            }
        }

        Синхрополе("Включена", x => x.включена,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Синхрополе("Доступна для взаимодействия", x => x.активна,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При изменении", "_приИзменении");
        ОтобразитьСобытие("При включении", "_приВключении");
        ОтобразитьСобытие("При выключении", "_приВыключении");
        ЗакончитьСобытия();
    }
}
#endif
