#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Запускает события при нажатии любой клавиши, кнопки мыши или сочетания клавиш (например, Ctrl+S). Код писать не нужно.
/// Прокрутка колёсика и движение мыши - в компоненте Реакция на мышь
/// </summary>
[AddComponentMenu("  Runity/Управление/Реакция на клавишу", 1201)]
public class РеакцияНаКлавишу : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    [SerializeField] Клавиша _клавиша = Клавиша.E;
    /// <summary>
    /// На какую клавишу или кнопку мыши реагирует объект
    /// </summary>
    public Клавиша клавиша { get => _клавиша; set => _клавиша = value; }

    [SerializeField] Флажок _сКонтролом;
    /// <summary>
    /// Если "да", срабатывает, только когда вместе с клавишей зажат Ctrl (любой)
    /// </summary>
    public Флажок сКонтролом { get => _сКонтролом; set => _сКонтролом = value; }

    [SerializeField] Флажок _сШифтом;
    /// <summary>
    /// Если "да", срабатывает, только когда вместе с клавишей зажат Shift (любой)
    /// </summary>
    public Флажок сШифтом { get => _сШифтом; set => _сШифтом = value; }

    [SerializeField] Флажок _сАльтом;
    /// <summary>
    /// Если "да", срабатывает, только когда вместе с клавишей зажат Alt (любой)
    /// </summary>
    public Флажок сАльтом { get => _сАльтом; set => _сАльтом = value; }

    [SerializeField] Клавиша[] _вместеС = new Клавиша[0];
    /// <summary>
    /// Другие клавиши, которые должны быть зажаты вместе с главной. Например, для «W+Пробел» главная - Пробел, а здесь - W
    /// </summary>
    public Клавиша[] вместеС { get => _вместеС; set => _вместеС = value ?? new Клавиша[0]; }

    [SerializeField] Флажок _точноеСочетание = да;
    /// <summary>
    /// Если "да", лишний Ctrl, Shift или Alt мешает: просто E не сработает, когда нажали Ctrl+E. Если "нет", они не важны
    /// </summary>
    public Флажок точноеСочетание { get => _точноеСочетание; set => _точноеСочетание = value; }

    [SerializeField] События _приНажатии;
    /// <summary>
    /// Срабатывает один раз, когда клавишу нажали
    /// </summary>
    public События приНажатии => _приНажатии;

    [SerializeField] События _покаУдерживается;
    /// <summary>
    /// Срабатывает каждый кадр, пока клавиша зажата
    /// </summary>
    public События покаУдерживается => _покаУдерживается;

    [SerializeField] События _приОтпускании;
    /// <summary>
    /// Срабатывает один раз, когда клавишу отпустили
    /// </summary>
    public События приОтпускании => _приОтпускании;

    /// <summary>
    /// Даёт "да", если сейчас зажаты все нужные дополнительные клавиши (Ctrl, Shift, Alt и «Вместе с»)
    /// </summary>
    public Флажок сочетаниеЗажато
    {
        get
        {
            if (!Подходит(сКонтролом, Клавиша.Контрол) || !Подходит(сШифтом, Клавиша.Шифт) || !Подходит(сАльтом, Клавиша.Альт)) return нет;
            foreach (Клавиша дополнительная in _вместеС)
                if (!Управление.КлавишаУдерживается(дополнительная)) return нет;
            return да;
        }
    }

    // Нужная клавиша-модификатор зажата, а ненужная при точном сочетании - нет. Главную клавишу не проверяем: Ctrl может быть и главной
    bool Подходит(bool нужна, Клавиша модификатор)
    {
        if (клавиша == модификатор || Главная(модификатор)) return true;
        bool зажата = Управление.КлавишаУдерживается(модификатор);
        return нужна ? зажата : !(точноеСочетание && зажата);
    }

    bool Главная(Клавиша модификатор) => модификатор switch
    {
        Клавиша.Контрол => клавиша == Клавиша.ЛевыйКонтрол || клавиша == Клавиша.ПравыйКонтрол,
        Клавиша.Шифт => клавиша == Клавиша.ЛевыйШифт || клавиша == Клавиша.ПравыйШифт,
        Клавиша.Альт => клавиша == Клавиша.ЛевыйАльт || клавиша == Клавиша.ПравыйАльт,
        _ => false
    };

    bool удерживалось;

    /// <summary>
    /// Сколько раз сработало «При нажатии» с начала игры
    /// </summary>
    public Число сколькоРазНажали { get; private set; }

    void Update()
    {
        bool сочетание = сочетаниеЗажато;
        if (Управление.КлавишаНажата(клавиша) && сочетание)
        {
            удерживалось = true;
            сколькоРазНажали = сколькоРазНажали + 1;
            _приНажатии.ВызватьИз(this, "приНажатии");
        }
        if (удерживалось && Управление.КлавишаУдерживается(клавиша)) _покаУдерживается.ВызватьИз(this, "покаУдерживается");
        if (удерживалось && (Управление.КлавишаОтжата(клавиша) || !Управление.КлавишаУдерживается(клавиша)))
        {
            удерживалось = false;
            _приОтпускании.ВызватьИз(this, "приОтпускании");
        }
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(РеакцияНаКлавишу))]
internal class РеакцияНаКлавишуEditor : RunityEditor<РеакцияНаКлавишу>
{
    // Во время игры выбранная клавиша загорается зелёным, когда её нажимают, поэтому инспектор перерисовывается постоянно
    public override bool RequiresConstantRepaint() => Application.isPlaying;

    bool записываем;

    static bool НайтиКлавишу(KeyCode код, out Клавиша клавиша)
    {
        клавиша = код switch
        {
            KeyCode.Escape => Клавиша.Эскейп,
            KeyCode.Space => Клавиша.Пробел,
            KeyCode.Return => Клавиша.Энтер,
            KeyCode.Tab => Клавиша.Таб,
            KeyCode.Backspace => Клавиша.Бэкспейс,
            KeyCode.UpArrow => Клавиша.СтрелкаВверх,
            KeyCode.DownArrow => Клавиша.СтрелкаВниз,
            KeyCode.LeftArrow => Клавиша.СтрелкаВлево,
            KeyCode.RightArrow => Клавиша.СтрелкаВправо,
            KeyCode.Delete => Клавиша.Делит,
            KeyCode.Insert => Клавиша.Инсерт,
            KeyCode.Home => Клавиша.Хоум,
            KeyCode.End => Клавиша.Энд,
            KeyCode.PageUp => Клавиша.ПейджАп,
            KeyCode.PageDown => Клавиша.ПейджДаун,
            _ => default
        };
        if (код == KeyCode.Escape || код == KeyCode.Space || код == KeyCode.Return || код == KeyCode.Tab || код == KeyCode.Backspace ||
            код == KeyCode.UpArrow || код == KeyCode.DownArrow || код == KeyCode.LeftArrow || код == KeyCode.RightArrow ||
            код == KeyCode.Delete || код == KeyCode.Insert || код == KeyCode.Home || код == KeyCode.End || код == KeyCode.PageUp || код == KeyCode.PageDown)
            return true;
        string имя = код.ToString();
        if (имя.StartsWith("Alpha") && имя.Length == 6) имя = "Цифра" + имя[5];
        return System.Enum.TryParse(имя, true, out клавиша) && System.Enum.IsDefined(typeof(Клавиша), клавиша);
    }

    protected override void Отрисовать()
    {
        if (!IsChanged(x => x.клавиша) && !IsChanged(x => x.сКонтролом) &&
            !IsChanged(x => x.сШифтом) && !IsChanged(x => x.сАльтом))
        {
            string сочетание = (компонент.сКонтролом ? "Ctrl + " : "") +
                (компонент.сШифтом ? "Shift + " : "") + (компонент.сАльтом ? "Alt + " : "") + компонент.клавиша;
            Текст("Основное сочетание: " + сочетание);
        }
        if (GUILayout.Button(записываем ? "Отмена записи" : "Записать сочетание"))
            записываем = !записываем;
        if (записываем)
        {
            Текст("Нажмите клавишу с Ctrl, Shift или Alt. Esc отменяет запись. Запись заменит список дополнительных клавиш.", MessageType.Info);
            Event e = Event.current;
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Escape) записываем = false;
                else if (e.keyCode != KeyCode.LeftControl && e.keyCode != KeyCode.RightControl &&
                    e.keyCode != KeyCode.LeftShift && e.keyCode != KeyCode.RightShift &&
                    e.keyCode != KeyCode.LeftAlt && e.keyCode != KeyCode.RightAlt &&
                    НайтиКлавишу(e.keyCode, out Клавиша клавиша))
                {
                    bool ctrl = e.control, shift = e.shift, alt = e.alt;
                    Undo.RecordObjects(targets, "Записать сочетание");
                    foreach (var x in components)
                    {
                        x.клавиша = клавиша;
                        x.сКонтролом = ctrl;
                        x.сШифтом = shift;
                        x.сАльтом = alt;
                        x.вместеС = System.Array.Empty<Клавиша>();
                        PrefabUtility.RecordPrefabInstancePropertyModifications(x);
                        EditorUtility.SetDirty(x);
                    }
                    записываем = false;
                }
                e.Use();
                Repaint();
            }
        }
        Поле("Клавиша", x => x.клавиша, (title, value) =>
            ВыборКлавиши.Поле(title, value, "РеакцияНаКлавишу." + target.GetHashCode()));

        Пробел();

        Поле("С Ctrl", x => x.сКонтролом, (title, value) => EditorGUILayout.Toggle(title, value));
        Поле("С Shift", x => x.сШифтом, (title, value) => EditorGUILayout.Toggle(title, value));
        Поле("С Alt", x => x.сАльтом, (title, value) => EditorGUILayout.Toggle(title, value));
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_вместеС"), Подпись("Вместе с клавишами", "вместеС"), true);
        serializedObject.ApplyModifiedProperties();
        Поле("Точное сочетание", x => x.точноеСочетание, (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При нажатии", "_приНажатии");
        ОтобразитьСобытие("Пока удерживается", "_покаУдерживается");
        ОтобразитьСобытие("При отпускании", "_приОтпускании");
        ЗакончитьСобытия();
    }
}
#endif
