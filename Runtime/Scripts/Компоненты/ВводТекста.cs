#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Поле в интерфейсе, куда игрок может написать текст
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(InputField))]
[AddComponentMenu("  Runity/Интерфейс/Элементы/Ввод текста", 1108)]
public class ВводТекста : RunityComponent
{
    void Awake() => оригинальныйКомпонент = GetComponent<InputField>();
    void OnValidate() => Awake();
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public InputField оригинал => (InputField)оригинальныйКомпонент;

    [SerializeField] События _приИзменении;
    /// <summary>
    /// Срабатывает при каждом изменении текста
    /// </summary>
    public События приИзменении => _приИзменении;

    [SerializeField] События _приЗавершении;
    /// <summary>
    /// Срабатывает, когда игрок закончил ввод: нажал Enter или кликнул мимо
    /// </summary>
    public События приЗавершении => _приЗавершении;

    void Start()
    {
        оригинал.onValueChanged.AddListener(_ => _приИзменении.ВызватьИз(this, "приИзменении"));
        оригинал.onEndEdit.AddListener(_ => _приЗавершении.ВызватьИз(this, "приЗавершении"));
    }

    /// <summary>
    /// Что сейчас написано в поле
    /// </summary>
    public Строка содержимое
    {
        get => оригинал.text;
        set => оригинал.text = value;
    }

    /// <summary>
    /// Серая подсказка, которую видно, пока поле пустое
    /// </summary>
    public Строка подсказка
    {
        get => оригинал.placeholder is Text текст ? текст.text :
            оригинал.placeholder is TMPro.TMP_Text tmp ? tmp.text : "";
        set => ЗаписьТекста.Записать(оригинал.placeholder, value);
    }

    /// <summary>
    /// Сколько символов можно ввести. 0 означает без ограничений
    /// </summary>
    public Число максимумСимволов
    {
        get => оригинал.characterLimit;
        set => оригинал.characterLimit = value;
    }

    /// <summary>
    /// Если "да", то вместо букв будут видны звёздочки
    /// </summary>
    public Флажок пароль
    {
        get => оригинал.inputType == InputField.InputType.Password;
        set => оригинал.inputType = value ? InputField.InputType.Password : InputField.InputType.Standard;
    }

    /// <summary>
    /// Если "да", то в поле можно вводить только целые числа
    /// </summary>
    public Флажок толькоЧисла
    {
        get => оригинал.contentType == InputField.ContentType.IntegerNumber;
        set => оригинал.contentType = value ? InputField.ContentType.IntegerNumber : InputField.ContentType.Standard;
    }

    /// <summary>
    /// Стирает всё, что написано
    /// </summary>
    public void Очистить() => содержимое = "";

    /// <summary>Меняет текст без события изменения, например при связи с другим полем.</summary>
    public void УстановитьБезСобытия(Строка значение) => оригинал.SetTextWithoutNotify(значение);

    /// <summary>
    /// Ставит курсор в поле, чтобы можно было сразу печатать
    /// </summary>
    public void Выбрать() => оригинал.ActivateInputField();
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ВводТекста))]
internal class ВводТекстаEditor : RunityEditor<ВводТекста>
{
    protected override void Отрисовать()
    {

        Синхрополе("Содержимое", x => x.содержимое,
            (title, value) => EditorGUILayout.TextField(title, value));

        Graphic Найти(ВводТекста x) => x.оригинал != null && ЗаписьТекста.Подходит(x.оригинал.placeholder) ? x.оригинал.placeholder : null;
        EditorGUI.showMixedValue = IsChanged(x => (string)x.подсказка);
        EditorGUI.BeginChangeCheck();
        string подсказка = EditorGUILayout.TextField(Подпись("Подсказка", nameof(ВводТекста.подсказка)), компонент.подсказка);
        if (EditorGUI.EndChangeCheck())
            ChangeOriginals("Подсказка", x => Найти(x), x =>
            {
                x.подсказка = подсказка;
                PrefabUtility.RecordPrefabInstancePropertyModifications(Найти(x));
            });
        EditorGUI.showMixedValue = false;
        if (ЕстьВыбранный(x => x.оригинал != null && !ЗаписьТекста.Подходит(x.оригинал.placeholder)))
            Текст("Для подсказки назначьте текстовый объект в поле Placeholder компонента Input Field.", MessageType.Info);

        // Unity хранит режим в InputField. Не изменяем нестандартные режимы до явного выбора.
        int Режим(InputField поле) => поле.inputType == InputField.InputType.Password ? 2 :
            поле.contentType == InputField.ContentType.IntegerNumber ? 1 :
            поле.contentType == InputField.ContentType.Standard ? 0 : 3;
        Отметить(nameof(ВводТекста.пароль), nameof(ВводТекста.толькоЧисла));
        EditorGUI.showMixedValue = IsChanged(x => Режим(x.оригинал));
        EditorGUI.BeginChangeCheck();
        int режим = EditorGUILayout.Popup(new GUIContent("Режим ввода", "Числа принимают целые значения. Пароль скрывает символы."),
            Режим(компонент.оригинал), new[] { "Текст", "Целое число", "Пароль", "Другой режим Unity" });
        if (EditorGUI.EndChangeCheck() && режим < 3)
        {
            foreach (var ввод in components)
            {
                if (ввод.оригинал == null) continue;
                Undo.RecordObject(ввод.оригинал, "Режим ввода");
                ввод.оригинал.contentType = режим == 1 ? InputField.ContentType.IntegerNumber :
                    режим == 2 ? InputField.ContentType.Password : InputField.ContentType.Standard;
                PrefabUtility.RecordPrefabInstancePropertyModifications(ввод.оригинал);
                EditorUtility.SetDirty(ввод.оригинал);
            }
        }
        EditorGUI.showMixedValue = false;
        Синхрополе("Максимум символов", x => x.максимумСимволов,
            (title, value) => Mathf.Max(0, EditorGUILayout.IntField(title, value)));

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При изменении", "_приИзменении");
        ОтобразитьСобытие("При завершении", "_приЗавершении");
        ЗакончитьСобытия();
    }
}
#endif
