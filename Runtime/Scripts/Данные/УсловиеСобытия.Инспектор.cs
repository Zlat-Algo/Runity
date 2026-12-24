#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(УсловиеСобытия))]
internal sealed class УсловиеСобытияDrawer : PropertyDrawer
{
    static float Шаг => EditorGUIUtility.singleLineHeight + 2;
    static readonly GUIContent[] виды =
    {
        new GUIContent("Сравнить значения"), new GUIContent("Все условия (И)"),
        new GUIContent("Хотя бы одно (Или)"), new GUIContent("Обратное условие (Не)")
    };
    static readonly GUIContent[] операции =
    {
        new GUIContent("Равно"), new GUIContent("Не равно"), new GUIContent("Больше"),
        new GUIContent("Меньше"), new GUIContent("Больше или равно"), new GUIContent("Меньше или равно"),
        new GUIContent("Содержит"), new GUIContent("Начинается с"), new GUIContent("Заканчивается на")
    };
    static readonly GUIContent[] значения =
    {
        new GUIContent("Поле или свойство"), new GUIContent("Число"), new GUIContent("Текст"),
        new GUIContent("Флажок"), new GUIContent("Объект"), new GUIContent("Цвет"),
        new GUIContent("Направление 2D"), new GUIContent("Направление 3D"), new GUIContent("Участник события"),
        new GUIContent("Вариант перечисления")
    };

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => Высота(property, 0);

    // Сравнение редактируется прямо в строке. Настройки источника открываются отдельно.
    static bool Сравнение(SerializedProperty p) => p != null
        && !(p.propertyType == SerializedPropertyType.ManagedReference && p.managedReferenceValue == null)
        && p.FindPropertyRelative("вид")?.enumValueIndex == 0;
    static bool ДеталиИсточника(SerializedProperty p) =>
        p.FindPropertyRelative("вид").enumValueIndex == (int)ВидОперандаУсловия.Источник
        && SessionState.GetBool("Runity.Operand." + ПодписиЛогикиСобытия.Ключ(p), false);
    static float ВысотаКомпактного(SerializedProperty p) =>
        ВысотаКомпактногоПриШирине(p, EditorGUIUtility.currentViewWidth);

    static float ВысотаКомпактногоПриШирине(SerializedProperty p, float ширина)
    {
        float h = Шаг;
        if (ширина < 340) h += 2 * Шаг;
        foreach (string имя in new[] { "левый", "правый" })
        {
            var операнд = p.FindPropertyRelative(имя);
            if (ДеталиИсточника(операнд))
            {
                var источник = операнд.FindPropertyRelative("источник");
                h += EditorGUI.GetPropertyHeight(источник, new GUIContent("Источник"), true) + 2;
            }
        }
        string ошибка = ОшибкаСравнения(p);
        if (ошибка != null && ТипСообщения(ошибка) == MessageType.Warning) h += 2 * Шаг;
        return h;
    }

    static void РисоватьКомпактное(Rect position, SerializedProperty p, Action удалить)
    {
        position = EditorGUI.IndentedRect(position);
        int отступ = EditorGUI.indentLevel;
        try { EditorGUI.indentLevel = 0; РисоватьКомпактноеБезОтступа(position, p, удалить); }
        finally { EditorGUI.indentLevel = отступ; }
    }

    static void РисоватьКомпактноеБезОтступа(Rect position, SerializedProperty p, Action удалить)
    {
        float y = position.y;
        Rect Строка() { var r = new Rect(position.x, y, position.width, EditorGUIUtility.singleLineHeight); y += Шаг; return r; }
        Rect верх = Строка();
        if (удалить != null)
        {
            var кнопка = new Rect(верх.xMax - 22, верх.y, 22, верх.height);
            верх.width -= 24;
            if (GUI.Button(кнопка, new GUIContent("×", "Удалить условие"), EditorStyles.miniButton)) { удалить(); return; }
        }
        // Меню вида доступно без постоянной строки настройки.
        var вид = new Rect(верх.x, верх.y, 19, верх.height);
        if (GUI.Button(вид, new GUIContent("▾", "Вид условия"), EditorStyles.miniButton))
        {
            var меню = new GenericMenu();
            var цели = p.serializedObject.targetObjects;
            string путь = p.propertyPath;
            for (int i = 0; i < виды.Length; i++)
            {
                int выбор = i;
                меню.AddItem(виды[i], i == 0, () =>
                {
                    if (цели.Length == 0 || цели[0] == null) return;
                    using var data = new SerializedObject(цели);
                    data.Update();
                    var условие = data.FindProperty(путь);
                    if (условие == null) return;
                    условие.FindPropertyRelative("вид").enumValueIndex = выбор;
                    var дети = условие.FindPropertyRelative("условия");
                    if (выбор != 0 && дети.arraySize == 0) Добавить(дети);
                    ПодписиЛогикиСобытия.Раскрыть(условие, true);
                    data.ApplyModifiedProperties();
                });
            }
            меню.DropDown(вид);
        }
        верх.x += 21; верх.width -= 21;
        bool узко = EditorGUIUtility.currentViewWidth < 340;
        Rect лев, оп, прав;
        if (узко)
        {
            лев = верх;
            оп = Строка();
            прав = Строка();
        }
        else
        {
            float w = Mathf.Min(112, Mathf.Max(70, верх.width * .32f));
            лев = new Rect(верх.x, верх.y, Mathf.Max(30, (верх.width - w - 4) * .55f), верх.height);
            оп = new Rect(лев.xMax + 2, верх.y, w, верх.height);
            прав = new Rect(оп.xMax + 2, верх.y, Mathf.Max(20, верх.xMax - оп.xMax - 2), верх.height);
        }
        РисоватьКороткийОперанд(лев, p.FindPropertyRelative("левый"), ТипОперанда(p.FindPropertyRelative("правый")));
        var операция = p.FindPropertyRelative("сравнение");
        операция.enumValueIndex = EditorGUI.Popup(оп, GUIContent.none, операция.enumValueIndex, операции);
        РисоватьКороткийОперанд(прав, p.FindPropertyRelative("правый"), ТипОперанда(p.FindPropertyRelative("левый")));
        foreach (string имя in new[] { "левый", "правый" })
        {
            var операнд = p.FindPropertyRelative(имя);
            if (!ДеталиИсточника(операнд)) continue;
            var источник = операнд.FindPropertyRelative("источник");
            var подпись = new GUIContent("Источник");
            float h = EditorGUI.GetPropertyHeight(источник, подпись, true);
            EditorGUI.PropertyField(new Rect(position.x, y, position.width, h), источник, подпись, true);
            y += h + 2;
        }
        string ошибка = ОшибкаСравнения(p);
        if (ошибка != null && ТипСообщения(ошибка) == MessageType.Warning)
            EditorGUI.HelpBox(new Rect(position.x, y, position.width, 2 * Шаг - 2), ошибка, MessageType.Warning);
    }

    static void РисоватьКороткийОперанд(Rect r, SerializedProperty p, Type другойТип)
    {
        var вид = p.FindPropertyRelative("вид");
        var менюRect = new Rect(r.x, r.y, 18, r.height);
        r.x += 20; r.width = Mathf.Max(15, r.width - 20);
        if (GUI.Button(менюRect, new GUIContent("▾", "Выбрать вид значения"), EditorStyles.miniButton))
        {
            var меню = new GenericMenu();
            var цели = p.serializedObject.targetObjects;
            string путь = p.propertyPath;
            for (int i = 0; i < значения.Length; i++)
            {
                int выбор = i;
                меню.AddItem(значения[i], вид.enumValueIndex == i, () =>
                {
                    if (цели.Length == 0 || цели[0] == null) return;
                    using var data = new SerializedObject(цели);
                    data.Update();
                    var операнд = data.FindProperty(путь);
                    if (операнд == null) return;
                    операнд.FindPropertyRelative("вид").enumValueIndex = выбор;
                    if (выбор == 0) SessionState.SetBool("Runity.Operand." + ПодписиЛогикиСобытия.Ключ(операнд), true);
                    data.ApplyModifiedProperties();
                });
            }
            меню.DropDown(менюRect);
        }
        switch ((ВидОперандаУсловия)вид.enumValueIndex)
        {
            case ВидОперандаУсловия.Источник:
                var источник = p.FindPropertyRelative("источник");
                string подпись = ПодписиЛогикиСобытия.Источник(источник);
                string ключ = "Runity.Operand." + ПодписиЛогикиСобытия.Ключ(p);
                bool открыто = SessionState.GetBool(ключ, false);
                if (GUI.Button(r, new GUIContent(ПодписиЛогикиСобытия.КороткийИсточник(источник),
                    подпись + " · Настроить источник"), EditorStyles.miniButton))
                    SessionState.SetBool(ключ, !открыто);
                break;
            case ВидОперандаУсловия.УчастникСобытия: EditorGUI.LabelField(r, "Участник события"); break;
            case ВидОперандаУсловия.Перечисление:
                var имяВарианта = p.FindPropertyRelative("имяВарианта");
                if (другойТип != null && другойТип.IsEnum)
                {
                    string[] имена = Enum.GetNames(другойТип);
                    int выбран = EditorGUI.Popup(r, Array.IndexOf(имена, имяВарианта.stringValue), имена);
                    if (выбран >= 0 && выбран < имена.Length) имяВарианта.stringValue = имена[выбран];
                }
                else EditorGUI.PropertyField(r, имяВарианта, GUIContent.none);
                break;
            default:
                string имя = ((ВидОперандаУсловия)вид.enumValueIndex) switch
                {
                    ВидОперандаУсловия.Число => "число", ВидОперандаУсловия.Текст => "текст",
                    ВидОперандаУсловия.Флажок => "флажок", ВидОперандаУсловия.Объект => "объект",
                    ВидОперандаУсловия.Цвет => "цвет", ВидОперандаУсловия.Направление2D => "направление2D",
                    ВидОперандаУсловия.Направление3D => "направление3D", _ => "имяВарианта"
                };
                EditorGUI.PropertyField(r, p.FindPropertyRelative(имя), GUIContent.none);
                break;
        }
    }

    static float Высота(SerializedProperty property, int глубина)
    {
        if (property == null || глубина >= 16 || property.propertyType == SerializedPropertyType.ManagedReference
            && property.managedReferenceValue == null) return Шаг;
        if (Сравнение(property)) return ВысотаКомпактного(property);
        bool открыто = ПодписиЛогикиСобытия.Раскрыто(property, ТребуетНастройки(property));
        if (открыто) return Шаг + ВысотаДеталей(property, глубина);
        return Шаг + ВысотаСводки(property, глубина) + 2;
    }

    static bool ТребуетНастройки(SerializedProperty property)
    {
        if (property.propertyType == SerializedPropertyType.ManagedReference && property.managedReferenceValue == null) return true;
        int вид = property.FindPropertyRelative("вид").enumValueIndex;
        return вид == 0 ? ОшибкаСравнения(property) != null : ОшибкаГруппы(вид, property.FindPropertyRelative("условия")) != null;
    }

    static float ВысотаСводки(SerializedProperty property, int глубина)
    {
        float ширина = Mathf.Max(70, EditorGUIUtility.currentViewWidth - 110 - EditorGUI.indentLevel * 15 - property.depth * 2 - глубина * 12);
        return Mathf.Max(EditorGUIUtility.singleLineHeight,
            EditorStyles.wordWrappedLabel.CalcHeight(new GUIContent(ТекстСводки(property)), ширина));
    }

    static MessageType ТипСообщения(string сообщение) => сообщение.StartsWith("Выберите", StringComparison.Ordinal)
        || сообщение.StartsWith("Добавьте", StringComparison.Ordinal) ? MessageType.Info : MessageType.Warning;

    internal static string ТекстСводки(SerializedProperty property)
    {
        string текст = ПодписиЛогикиСобытия.Условие(property);
        string ошибка = ОшибкаВложений(property, 0, new System.Collections.Generic.HashSet<long>());
        return ошибка == null ? текст : текст + " · " + ошибка;
    }

    internal static bool ЕстьПредупреждение(SerializedProperty property) =>
        ОшибкаВложений(property, 0, new System.Collections.Generic.HashSet<long>()) != null;

    static string ОшибкаВложений(SerializedProperty property, int глубина, System.Collections.Generic.HashSet<long> путь)
    {
        if (property == null || property.propertyType == SerializedPropertyType.ManagedReference && property.managedReferenceValue == null) return null;
        if (глубина >= 16) return "Слишком глубокое условие";
        long id = property.propertyType == SerializedPropertyType.ManagedReference ? property.managedReferenceId : -1;
        if (id >= 0 && !путь.Add(id)) return "Цикл условий";
        try
        {
            int вид = property.FindPropertyRelative("вид").enumValueIndex;
            string ошибка = вид == 0 ? ОшибкаСравнения(property) : ОшибкаГруппы(вид, property.FindPropertyRelative("условия"));
            if (ошибка != null && ТипСообщения(ошибка) == MessageType.Warning) return ошибка;
            if (вид == 0) return null;
            var дети = property.FindPropertyRelative("условия");
            for (int i = 0; i < дети.arraySize; i++)
            {
                string вложенная = ОшибкаВложений(дети.GetArrayElementAtIndex(i), глубина + 1, путь);
                if (вложенная != null) return "Условие " + (i + 1) + " · " + вложенная;
            }
            return null;
        }
        finally { if (id >= 0) путь.Remove(id); }
    }

    static float ВысотаДеталей(SerializedProperty property, int глубина)
    {
        if (property == null || глубина >= 16 || property.propertyType == SerializedPropertyType.ManagedReference
            && property.managedReferenceValue == null) return Шаг;
        int вид = property.FindPropertyRelative("вид").enumValueIndex;
        if (вид == 0)
        {
            float высота = 2 * Шаг;
            высота += ВысотаОперанда(property.FindPropertyRelative("левый"));
            высота += ВысотаОперанда(property.FindPropertyRelative("правый"));
            if (ОшибкаСравнения(property) != null) высота += 2 * Шаг;
            return высота;
        }
        SerializedProperty дети = property.FindPropertyRelative("условия");
        float итог = 2 * Шаг;
        for (int i = 0; i < дети.arraySize; i++)
            итог += Высота(дети.GetArrayElementAtIndex(i), глубина + 1);
        if (ОшибкаГруппы(вид, дети) != null) итог += 2 * Шаг;
        return итог;
    }

    static float ВысотаОперанда(SerializedProperty операнд)
    {
        int вид = операнд.FindPropertyRelative("вид").enumValueIndex;
        if (вид == (int)ВидОперандаУсловия.УчастникСобытия) return Шаг;
        if (вид == (int)ВидОперандаУсловия.Источник)
        {
            SerializedProperty источник = операнд.FindPropertyRelative("источник");
            return Шаг + EditorGUI.GetPropertyHeight(источник, new GUIContent("Источник"), true) + 2;
        }
        return 2 * Шаг;
    }

    static string ОшибкаГруппы(int вид, SerializedProperty дети)
    {
        if (дети.arraySize == 0) return "Добавьте вложенное условие.";
        if (вид == (int)ВидУсловияСобытия.Не && дети.arraySize != 1) return "Для «Не» требуется одно условие.";
        return null;
    }

    // Проверяем привязки и типы без вызова свойств компонентов в редакторе.
    static Type ТипОперанда(SerializedProperty операнд)
    {
        var вид = (ВидОперандаУсловия)операнд.FindPropertyRelative("вид").enumValueIndex;
        switch (вид)
        {
            case ВидОперандаУсловия.Источник:
                SerializedProperty источник = операнд.FindPropertyRelative("источник");
                if (!источник.FindPropertyRelative("_сДругим").boolValue
                    && (источник.FindPropertyRelative("_объект").objectReferenceValue == null
                        || источник.FindPropertyRelative("_компонент").objectReferenceValue == null)) return null;
                return ИсточникЗначения.ТипИзПодписи(источник.FindPropertyRelative("_сигнатура").stringValue);
            case ВидОперандаУсловия.Число: return typeof(double);
            case ВидОперандаУсловия.Текст: return typeof(string);
            case ВидОперандаУсловия.Флажок: return typeof(bool);
            case ВидОперандаУсловия.Объект: return typeof(UnityEngine.Object);
            case ВидОперандаУсловия.Цвет: return typeof(Color);
            case ВидОперандаУсловия.Направление2D: return typeof(Vector2);
            case ВидОперандаУсловия.Направление3D: return typeof(Vector3);
            case ВидОперандаУсловия.УчастникСобытия: return typeof(GameObject);
            case ВидОперандаУсловия.Перечисление: return null;
            default: return null;
        }
    }

    static Type НормальныйТип(Type тип)
    {
        if (тип == typeof(Число) || тип == typeof(Дробное)) return typeof(double);
        if (тип == typeof(Флажок)) return typeof(bool);
        if (тип == typeof(Строка)) return typeof(string);
        if (тип == typeof(Цвет)) return typeof(Color);
        if (тип == typeof(Направление2D)) return typeof(Vector2);
        if (тип == typeof(Направление3D)) return typeof(Vector3);
        if (тип == typeof(Объект) || тип == typeof(Спрайт) || тип == typeof(Трансформация)
            || (тип != null && typeof(UnityEngine.Object).IsAssignableFrom(тип))) return typeof(UnityEngine.Object);
        if (тип != null && !тип.IsEnum && (тип == typeof(byte) || тип == typeof(sbyte) || тип == typeof(short)
            || тип == typeof(ushort) || тип == typeof(int) || тип == typeof(uint) || тип == typeof(long)
            || тип == typeof(ulong) || тип == typeof(float) || тип == typeof(double) || тип == typeof(decimal))) return typeof(double);
        return тип;
    }

    static string ОшибкаСравнения(SerializedProperty property)
    {
        SerializedProperty левый = property.FindPropertyRelative("левый");
        SerializedProperty правый = property.FindPropertyRelative("правый");
        if ((НуженУчастник(левый) || НуженУчастник(правый)) && !ИсточникЗначенияDrawer.ЕстьУчастник(property))
            return "Это событие может не передавать участника. Проверьте, как оно вызывается.";
        foreach (var операнд in new[] { левый, правый })
        {
            if (операнд.FindPropertyRelative("вид").enumValueIndex != (int)ВидОперандаУсловия.Источник) continue;
            string сообщение = ИсточникЗначенияDrawer.ПроверитьПривязку(операнд.FindPropertyRelative("источник"));
            if (сообщение != null) return сообщение;
        }
        Type а = НормальныйТип(ТипОперанда(левый));
        Type б = НормальныйТип(ТипОперанда(правый));
        bool левоеПеречисление = левый.FindPropertyRelative("вид").enumValueIndex == (int)ВидОперандаУсловия.Перечисление;
        bool правоеПеречисление = правый.FindPropertyRelative("вид").enumValueIndex == (int)ВидОперандаУсловия.Перечисление;
        if (левоеПеречисление && б != null && б.IsEnum) а = б;
        if (правоеПеречисление && а != null && а.IsEnum) б = а;
        if (а == null) return "Выберите источник значения слева.";
        if (б == null) return "Выберите источник значения справа.";
        if (а != б) return "Типы значений несовместимы. Выберите значения одного типа.";
        if ((левоеПеречисление || правоеПеречисление) && !а.IsEnum)
            return "Для варианта перечисления выберите поле с перечислением.";
        var операция = (СравнениеСобытия)property.FindPropertyRelative("сравнение").enumValueIndex;
        if (операция == СравнениеСобытия.Равно || операция == СравнениеСобытия.НеРавно) return null;
        if (а == typeof(double) && (int)операция <= (int)СравнениеСобытия.МеньшеИлиРавно) return null;
        if (а == typeof(string)) return null;
        return "Для этих значений доступны «Равно» и «Не равно».";
    }

    static bool НуженУчастник(SerializedProperty операнд)
    {
        var вид = (ВидОперандаУсловия)операнд.FindPropertyRelative("вид").enumValueIndex;
        return вид == ВидОперандаУсловия.УчастникСобытия || вид == ВидОперандаУсловия.Источник
            && операнд.FindPropertyRelative("источник").FindPropertyRelative("_сДругим").boolValue;
    }

    static void Добавить(SerializedProperty дети)
    {
        int индекс = дети.arraySize;
        дети.arraySize = индекс + 1;
        дети.GetArrayElementAtIndex(индекс).managedReferenceValue = new УсловиеСобытия();
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        Рисовать(position, property, label, 0, null);
        EditorGUI.EndProperty();
    }

    static void Рисовать(Rect position, SerializedProperty property, GUIContent label, int глубина, Action удалить)
    {
        if (property == null || глубина >= 16 || property.propertyType == SerializedPropertyType.ManagedReference
            && property.managedReferenceValue == null)
        {
            РисоватьДетали(position, property, label, глубина, удалить);
            return;
        }
        if (Сравнение(property))
        {
            РисоватьКомпактное(position, property, удалить);
            return;
        }
        bool открыто = ПодписиЛогикиСобытия.Раскрыто(property, ТребуетНастройки(property));
        Rect строка = new(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        if (удалить != null)
        {
            Rect кнопка = new(строка.xMax - 23, строка.y, 23, строка.height);
            строка.width -= 25;
            if (GUI.Button(кнопка, new GUIContent("×", "Удалить условие"), EditorStyles.miniButton)) { удалить(); return; }
        }
        string имя = string.IsNullOrEmpty(label.text) ? "Условие" : label.text;
        bool новое = ПодписиЛогикиСобытия.Раскрытие(строка, открыто, new GUIContent(имя, "Раскрыть настройки условия"));
        if (новое != открыто) { ПодписиЛогикиСобытия.Раскрыть(property, новое); return; }
        if (открыто)
        {
            ПодписиЛогикиСобытия.Раскрыть(property, true);
            position.y += Шаг;
            position.height -= Шаг;
            РисоватьДетали(position, property, new GUIContent("Вид условия"), глубина, null);
        }
        else
        {
            string текст = ТекстСводки(property);
            строка = new Rect(position.x + 14, position.y + Шаг, position.width - 14, ВысотаСводки(property, глубина));
            if (ЕстьПредупреждение(property))
            {
                ПодписиЛогикиСобытия.ЗначокПредупреждения(строка);
                строка.x += 18;
                строка.width -= 18;
            }
            EditorGUI.LabelField(строка, new GUIContent(текст, текст), EditorStyles.wordWrappedLabel);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && строка.Contains(Event.current.mousePosition))
            { ПодписиЛогикиСобытия.Раскрыть(property, true); Event.current.Use(); }
        }
    }

    static void РисоватьДетали(Rect position, SerializedProperty property, GUIContent label, int глубина, Action удалить)
    {
        float y = position.y;
        Rect Строка(float высота = 0)
        {
            float h = высота > 0 ? высота : EditorGUIUtility.singleLineHeight;
            Rect строка = new(position.x, y, position.width, h);
            y += h + 2;
            return строка;
        }
        if (property == null || глубина >= 16 || property.propertyType == SerializedPropertyType.ManagedReference
            && property.managedReferenceValue == null)
        {
            Rect строка = Строка();
            EditorGUI.LabelField(строка, "Условие недоступно");
            if (удалить != null && GUI.Button(new Rect(строка.xMax - 23, строка.y, 23, строка.height), "×")) удалить();
            return;
        }
        SerializedProperty вид = property.FindPropertyRelative("вид");
        SerializedProperty дети = property.FindPropertyRelative("условия");
        Rect заголовок = Строка();
        if (удалить != null)
        {
            Rect кнопка = new(заголовок.xMax - 23, заголовок.y, 23, заголовок.height);
            заголовок.width -= 25;
            if (GUI.Button(кнопка, new GUIContent("×", "Удалить условие"))) { удалить(); return; }
        }
        EditorGUI.BeginChangeCheck();
        int новый = EditorGUI.Popup(заголовок, label, вид.enumValueIndex, виды);
        if (EditorGUI.EndChangeCheck())
        {
            вид.enumValueIndex = новый;
                if (новый != 0 && дети.arraySize == 0) Добавить(дети);
        }
        if (вид.enumValueIndex == 0)
        {
            РисоватьОперанд(Строка(), Строка, property.FindPropertyRelative("левый"), "Что проверяем", ТипОперанда(property.FindPropertyRelative("правый")));
            SerializedProperty операция = property.FindPropertyRelative("сравнение");
            операция.enumValueIndex = EditorGUI.Popup(Строка(), new GUIContent("Условие"), операция.enumValueIndex, операции);
            РисоватьОперанд(Строка(), Строка, property.FindPropertyRelative("правый"), "С чем сравниваем", ТипОперанда(property.FindPropertyRelative("левый")));
            string ошибка = ОшибкаСравнения(property);
            if (ошибка != null) EditorGUI.HelpBox(Строка(2 * Шаг - 2), ошибка, ТипСообщения(ошибка));
            return;
        }
        for (int i = 0; i < дети.arraySize; i++)
        {
            int индекс = i;
            SerializedProperty ребёнок = дети.GetArrayElementAtIndex(i);
            float h = Высота(ребёнок, глубина + 1);
            Rect область = Строка(h - 2);
            область.x += 12;
            область.width -= 12;
            Рисовать(область, ребёнок, new GUIContent("Условие " + (i + 1)), глубина + 1,
                () => дети.DeleteArrayElementAtIndex(индекс));
        }
        using (new EditorGUI.DisabledScope(вид.enumValueIndex == (int)ВидУсловияСобытия.Не && дети.arraySize >= 1))
            if (GUI.Button(Строка(), "Добавить условие")) Добавить(дети);
        string ошибкаГруппы = ОшибкаГруппы(вид.enumValueIndex, дети);
        if (ошибкаГруппы != null) EditorGUI.HelpBox(Строка(2 * Шаг - 2), ошибкаГруппы, ТипСообщения(ошибкаГруппы));
    }

    static void РисоватьОперанд(Rect первая, Func<float, Rect> строка, SerializedProperty операнд, string сторона, Type другойТип)
    {
        SerializedProperty вид = операнд.FindPropertyRelative("вид");
        EditorGUI.BeginChangeCheck();
        int выбор = EditorGUI.Popup(первая, new GUIContent(сторона), вид.enumValueIndex, значения);
        if (EditorGUI.EndChangeCheck()) вид.enumValueIndex = выбор;
        switch ((ВидОперандаУсловия)вид.enumValueIndex)
        {
            case ВидОперандаУсловия.Источник:
                SerializedProperty источник = операнд.FindPropertyRelative("источник");
                float h = EditorGUI.GetPropertyHeight(источник, new GUIContent("Источник"), true);
                EditorGUI.PropertyField(строка(h), источник, new GUIContent("Источник"), true);
                break;
            case ВидОперандаУсловия.Число: Поле("число"); break;
            case ВидОперандаУсловия.Текст: Поле("текст"); break;
            case ВидОперандаУсловия.Флажок: Поле("флажок"); break;
            case ВидОперандаУсловия.Объект: Поле("объект"); break;
            case ВидОперандаУсловия.Цвет: Поле("цвет"); break;
            case ВидОперандаУсловия.Направление2D: Поле("направление2D"); break;
            case ВидОперандаУсловия.Направление3D: Поле("направление3D"); break;
            case ВидОперандаУсловия.Перечисление:
                SerializedProperty имя = операнд.FindPropertyRelative("имяВарианта");
                if (другойТип != null && другойТип.IsEnum)
                {
                    string[] имена = Enum.GetNames(другойТип);
                    int индекс = Array.IndexOf(имена, имя.stringValue);
                    int выбран = EditorGUI.Popup(строка(0), "Вариант", индекс, имена);
                    if (выбран >= 0 && выбран < имена.Length) имя.stringValue = имена[выбран];
                }
                else EditorGUI.PropertyField(строка(0), имя, new GUIContent("Имя варианта"));
                break;
        }
        void Поле(string имя) => EditorGUI.PropertyField(строка(0), операнд.FindPropertyRelative(имя), new GUIContent("Значение"));
    }
}
#endif
