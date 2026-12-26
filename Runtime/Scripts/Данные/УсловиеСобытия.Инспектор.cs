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
    internal static float ВысотаПриШирине(SerializedProperty property, float width) =>
        ВысотаСШириной(property, 0, width);

    // Сравнение редактируется прямо в строке. Настройки источника открываются отдельно.
    static bool Сравнение(SerializedProperty p) => p != null
        && !(p.propertyType == SerializedPropertyType.ManagedReference && p.managedReferenceValue == null)
        && p.FindPropertyRelative("вид")?.enumValueIndex == 0;
    static void РаскрытьИсточник(string ключ, bool открыто)
    {
        SessionState.SetBool(ключ, открыто);
        ПодписиЛогикиСобытия.ОбновитьРаскладку();
    }
    static bool ДеталиИсточника(SerializedProperty p) =>
        p.FindPropertyRelative("вид").enumValueIndex == (int)ВидОперандаУсловия.Источник
        && SessionState.GetBool("Runity.Operand." + ПодписиЛогикиСобытия.Ключ(p), false);
    // One plan supplies both the height and the rectangles used for drawing.
    readonly struct ПланСравнения
    {
        internal readonly bool Столбцом;
        internal readonly float Ширина, ШиринаОперации, Высота;
        internal readonly float ЛевыйИсточник, ПравыйИсточник;
        internal readonly string Ошибка;
        internal ПланСравнения(SerializedProperty p, float width, bool removable)
        {
            Ширина = Mathf.Max(40, Mathf.Min(640, width) - (removable ? 24 : 0));
            ШиринаОперации = УсловиеСобытияDrawer.ШиринаОперации(p);
            Столбцом = Ширина < 246 + ШиринаОперации;
            float ИсточникВысота(string name)
            {
                var operand = p.FindPropertyRelative(name);
                return ДеталиИсточника(operand)
                    ? EditorGUI.GetPropertyHeight(operand.FindPropertyRelative("источник"), new GUIContent("Источник"), true) + 2 : 0;
            }
            ЛевыйИсточник = ИсточникВысота("левый");
            ПравыйИсточник = ИсточникВысота("правый");
            string message = ОшибкаСравнения(p);
            Ошибка = message != null && ТипСообщения(message) == MessageType.Warning ? message : null;
            Высота = Шаг * (Столбцом ? 3 : 1) + ЛевыйИсточник + ПравыйИсточник + (Ошибка == null ? 0 : 2 * Шаг);
        }
        internal void Поля(Rect top, out Rect left, out Rect op, out Rect right)
        {
            if (Столбцом)
            {
                left = top;
                op = new Rect(top.x, top.y + Шаг, top.width, top.height);
                right = new Rect(top.x, top.y + 2 * Шаг, top.width, top.height);
                return;
            }
            left = new Rect(top.x, top.y, Mathf.Min(240, (top.width - ШиринаОперации - 4) * .5f), top.height);
            op = new Rect(left.xMax + 2, top.y, ШиринаОперации, top.height);
            right = new Rect(op.xMax + 2, top.y, Mathf.Min(240, top.xMax - op.xMax - 2), top.height);
        }
    }

    static float ВысотаКомпактногоПриШирине(SerializedProperty p, float width, bool removable = false) =>
        new ПланСравнения(p, width, removable).Высота;

    static float ШиринаОперации(SerializedProperty p)
    {
        int индекс = Mathf.Clamp(p.FindPropertyRelative("сравнение").enumValueIndex, 0, операции.Length - 1);
        float ширина = Event.current == null ? операции[индекс].text.Length * 8 + 30
            : EditorStyles.popup.CalcSize(операции[индекс]).x + 14;
        return Mathf.Clamp(ширина, 70, 180);
    }


    static void РисоватьКомпактное(Rect position, SerializedProperty p, Action удалить)
    {
        position = EditorGUI.IndentedRect(position);
        ПодписиЛогикиСобытия.ЗапомнитьШирину(p, position.width - (удалить != null ? 24 : 0));
        position.width = Mathf.Min(position.width, 640);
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
        ПодобратьПервоеЗначение(p);
        var план = new ПланСравнения(p, position.width, удалить != null);
        план.Поля(верх, out Rect лев, out Rect оп, out Rect прав);
        if (EventGeometryAudit.Neighbors != null)
        {
            EventGeometryAudit.Adjacent(p.propertyPath, лев, оп);
            EventGeometryAudit.Adjacent(p.propertyPath, оп, прав);
        }
        y = position.y + Шаг * (план.Столбцом ? 3 : 1);
        РисоватьКороткийОперанд(лев, p.FindPropertyRelative("левый"), ТипОперанда(p.FindPropertyRelative("правый")));
        var операция = p.FindPropertyRelative("сравнение");
        РисоватьОперацию(оп, p, операция);
        РисоватьКороткийОперанд(прав, p.FindPropertyRelative("правый"), ТипОперанда(p.FindPropertyRelative("левый")), true);
        foreach (string имя in new[] { "левый", "правый" })
        {
            float reserved = имя == "левый" ? план.ЛевыйИсточник : план.ПравыйИсточник;
            if (reserved <= 0) continue;
            var операнд = p.FindPropertyRelative(имя);
            var источник = операнд.FindPropertyRelative("источник");
            var подпись = new GUIContent("Источник");
            using (new ИсточникЗначенияDrawer.КонтекстТипа(
                имя == "правый" ? НормальныйТип(ТипОперанда(p.FindPropertyRelative("левый"))) : null, false))
                EditorGUI.PropertyField(new Rect(position.x, y, position.width, reserved - 2), источник, подпись, true);
            y += reserved;
        }
        if (план.Ошибка != null)
        {
            EditorGUI.HelpBox(new Rect(position.x, y, position.width, 2 * Шаг - 2), план.Ошибка, MessageType.Warning);
            y += 2 * Шаг;
        }
        if (EventGeometryAudit.Sample != null) EventGeometryAudit.Record(p.propertyPath, position, y - 2);
    }

    // Маркер существует только у сравнений, созданных редактором в этой сессии.
    // Сохранённые условия не распознаются по нулю, поскольку он может быть намеренным.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<УсловиеСобытия, object> новые = new();
    internal static УсловиеСобытия СоздатьСравнение()
    {
        var условие = new УсловиеСобытия();
        новые.Add(условие, new object());
        return условие;
    }

    internal static ЛогикаСобытия СоздатьЛогику(bool ветвление = false) =>
        new ЛогикаСобытия { ветвление = ветвление, условие = СоздатьСравнение() };

    static void НастроенПравый(SerializedProperty операнд)
    {
        const string суффикс = ".правый";
        string путь = операнд.propertyPath;
        if (!путь.EndsWith(суффикс, StringComparison.Ordinal)) return;
        var условие = операнд.serializedObject.FindProperty(путь.Substring(0, путь.Length - суффикс.Length));
        if (условие != null && ЗначениеУсловия(условие) is УсловиеСобытия значение) новые.Remove(значение);
    }

    static object ЗначениеУсловия(SerializedProperty p)
    {
        if (p.propertyType == SerializedPropertyType.ManagedReference) return p.managedReferenceValue;
        // Inline serialized classes are copied by boxedValue. The owning managed
        // reference gives us the live condition created by the editor factory.
        string path = p.propertyPath;
        int split = path.LastIndexOf('.');
        if (split > 0 && path.Substring(split + 1) == "условие")
        {
            var owner = p.serializedObject.FindProperty(path.Substring(0, split));
            if (owner != null && owner.propertyType == SerializedPropertyType.ManagedReference
                && owner.managedReferenceValue is ЛогикаСобытия logic) return logic.условие;
        }
        return null;
    }

    // Выбор выполняется один раз, когда тип левой стороны стал известен.
    internal static void ПодобратьПервоеЗначение(SerializedProperty p)
    {
        if (!(ЗначениеУсловия(p) is УсловиеСобытия условие) || !новые.TryGetValue(условие, out _)) return;
        var левый = p.FindPropertyRelative("левый");
        var правый = p.FindPropertyRelative("правый");
        bool исходныйПравый = правый.FindPropertyRelative("вид").enumValueIndex == (int)ВидОперандаУсловия.Число
            && правый.FindPropertyRelative("число").doubleValue == 0;
        if (!исходныйПравый) { новые.Remove(условие); return; }
        var вид = ВидКонстанты(ТипОперанда(левый));
        if (!вид.HasValue) return;
        правый.FindPropertyRelative("вид").enumValueIndex = (int)вид.Value;
        новые.Remove(условие);
    }

    static ВидОперандаУсловия? ВидКонстанты(Type тип)
    {
        тип = НормальныйТип(тип);
        if (тип == null) return null;
        if (тип.IsEnum) return ВидОперандаУсловия.Перечисление;
        if (тип == typeof(double)) return ВидОперандаУсловия.Число;
        if (тип == typeof(string)) return ВидОперандаУсловия.Текст;
        if (тип == typeof(bool)) return ВидОперандаУсловия.Флажок;
        if (тип == typeof(UnityEngine.Object)) return ВидОперандаУсловия.Объект;
        if (тип == typeof(Color)) return ВидОперандаУсловия.Цвет;
        if (тип == typeof(Vector2)) return ВидОперандаУсловия.Направление2D;
        if (тип == typeof(Vector3)) return ВидОперандаУсловия.Направление3D;
        return null;
    }

    static Type ТипДляСравнения(SerializedProperty операнд, Type другойТип)
    {
        Type тип = НормальныйТип(ТипОперанда(операнд));
        if (тип == null && операнд.FindPropertyRelative("вид").enumValueIndex == (int)ВидОперандаУсловия.Перечисление
            && другойТип != null && другойТип.IsEnum) return другойТип;
        return тип;
    }

    // Сравнение допускает разные числовые типы и любые ссылки Unity.
    // Неизвестный тип оставляет каталог открытым для ручного выбора.
    internal static bool ПодходитИсточник(Событие.Вариант вариант, Type ожидаемый)
    {
        if (ожидаемый == null) return true;
        Type тип = вариант.член is System.Reflection.PropertyInfo свойство ? свойство.PropertyType
            : (вариант.член as System.Reflection.FieldInfo)?.FieldType;
        if (тип == typeof(object)) return true;
        тип = НормальныйТип(тип);
        ожидаемый = НормальныйТип(ожидаемый);
        return тип == null || тип == ожидаемый;
    }

    static void РисоватьОперацию(Rect r, SerializedProperty условие, SerializedProperty операция)
    {
        var левый = условие.FindPropertyRelative("левый");
        var правый = условие.FindPropertyRelative("правый");
        Type а = ТипДляСравнения(левый, НормальныйТип(ТипОперанда(правый)));
        Type б = ТипДляСравнения(правый, НормальныйТип(ТипОперанда(левый)));
        // Строки поддерживают также порядковое сравнение. Для неизвестного
        // источника учитываем ограничения известной стороны.
        bool совместимы = а == null || б == null || а == б;
        int предел = !совместимы ? 2 : (а == null && б == null) || а == typeof(string) || б == typeof(string)
            ? операции.Length : а == typeof(double) || б == typeof(double) ? 6 : 2;
        int текущее = Mathf.Clamp(операция.enumValueIndex, 0, операции.Length - 1);
        if (!EditorGUI.DropdownButton(r, операции[текущее], FocusType.Keyboard, EditorStyles.popup)) return;
        var меню = new GenericMenu();
        var цели = условие.serializedObject.targetObjects;
        string путь = условие.propertyPath;
        for (int i = 0; i < операции.Length; i++)
        {
            if (i >= предел && i != текущее) continue;
            int выбор = i;
            меню.AddItem(операции[i], i == текущее, () =>
            {
                if (цели.Length == 0 || цели[0] == null) return;
                using var data = new SerializedObject(цели);
                data.Update();
                var поле = data.FindProperty(путь)?.FindPropertyRelative("сравнение");
                if (поле == null) return;
                поле.enumValueIndex = выбор;
                data.ApplyModifiedProperties();
            });
        }
        меню.AddSeparator("");
        меню.AddItem(new GUIContent("Добавить условие через И"), false, () => Обернуть(цели, путь, ВидУсловияСобытия.И));
        меню.AddItem(new GUIContent("Добавить альтернативу через ИЛИ"), false, () => Обернуть(цели, путь, ВидУсловияСобытия.Или));
        меню.AddItem(new GUIContent("Инвертировать условие"), false, () => Обернуть(цели, путь, ВидУсловияСобытия.Не));
        меню.DropDown(r);
    }

    static void РисоватьКороткийОперанд(Rect r, SerializedProperty p, Type другойТип, bool правый = false)
    {
        var вид = p.FindPropertyRelative("вид");
        var видЗначения = (ВидОперандаУсловия)вид.enumValueIndex;
        bool источникЗначения = видЗначения == ВидОперандаУсловия.Источник;
        // Источник сам служит кнопкой выбора. Константа редактируется сразу,
        // а подписанный список рядом позволяет сменить её вид.
        var менюRect = источникЗначения ? r : new Rect(r.x, r.y,
            Mathf.Min(120, Mathf.Max(48, r.width * .48f)), r.height);
        string название = источникЗначения
            ? ПодписиЛогикиСобытия.КороткийИсточник(p.FindPropertyRelative("источник"))
            : значения[Mathf.Clamp(вид.enumValueIndex, 0, значения.Length - 1)].text;
        if (правый && !источникЗначения && ВидКонстанты(другойТип) == видЗначения)
            название = "Значение";
        if (источникЗначения && название == "источник не выбран") название = "Выбрать источник";
        if (источникЗначения && string.IsNullOrEmpty(название)) название = "Выбрать источник";
        if (GUI.Button(менюRect, new GUIContent(название + " ▾", "Выбрать значение или источник"), EditorStyles.miniButton))
        {
            var меню = new GenericMenu();
            var цели = p.serializedObject.targetObjects;
            string путь = p.propertyPath;
            if (источникЗначения)
            {
                string ключ = "Runity.Operand." + ПодписиЛогикиСобытия.Ключ(p);
                bool открыто = SessionState.GetBool(ключ, false);
                меню.AddItem(new GUIContent(открыто ? "Скрыть настройку источника" : "Настроить источник…"), false,
                    () => РаскрытьИсточник(ключ, !открыто));
                меню.AddSeparator("");
            }
            var допустимый = правый ? ВидКонстанты(другойТип) : null;
            for (int i = 0; i < значения.Length; i++)
            {
                if (допустимый.HasValue && i != (int)ВидОперандаУсловия.Источник
                    && i != (int)допустимый.Value && i != вид.enumValueIndex
                    && !(i == (int)ВидОперандаУсловия.УчастникСобытия && допустимый == ВидОперандаУсловия.Объект)) continue;
                int выбор = i;
                меню.AddItem(значения[i], вид.enumValueIndex == i, () =>
                {
                    if (цели.Length == 0 || цели[0] == null) return;
                    using var data = new SerializedObject(цели);
                    data.Update();
                    var операнд = data.FindProperty(путь);
                    if (операнд == null) return;
                    if (правый) НастроенПравый(операнд);
                    операнд.FindPropertyRelative("вид").enumValueIndex = выбор;
                    if (выбор == 0) РаскрытьИсточник("Runity.Operand." + ПодписиЛогикиСобытия.Ключ(операнд), true);
                    data.ApplyModifiedProperties();
                });
            }
            меню.DropDown(менюRect);
        }
        if (источникЗначения) return;
        float правыйКрай = r.xMax;
        r.x = менюRect.xMax + 2;
        r.width = Mathf.Max(15, правыйКрай - r.x);
        switch ((ВидОперандаУсловия)вид.enumValueIndex)
        {
            case ВидОперандаУсловия.Источник:
                var источник = p.FindPropertyRelative("источник");
                string подпись = ПодписиЛогикиСобытия.Источник(источник);
                string ключ = "Runity.Operand." + ПодписиЛогикиСобытия.Ключ(p);
                bool открыто = SessionState.GetBool(ключ, false);
                if (GUI.Button(r, new GUIContent(ПодписиЛогикиСобытия.КороткийИсточник(источник),
                    подпись + " · Настроить источник"), EditorStyles.miniButton))
                    РаскрытьИсточник(ключ, !открыто);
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
                EditorGUI.BeginChangeCheck();
                EditorGUI.PropertyField(r, p.FindPropertyRelative(имя), GUIContent.none);
                if (EditorGUI.EndChangeCheck() && правый) НастроенПравый(p);
                break;
        }
    }

    static float Высота(SerializedProperty property, int глубина) =>
        ВысотаСШириной(property, глубина, property == null ? 40 : ПодписиЛогикиСобытия.ДоступнаяШирина(property));

    static float ВысотаСШириной(SerializedProperty property, int глубина, float ширина)
    {
        if (property == null || глубина >= 16 || property.propertyType == SerializedPropertyType.ManagedReference
            && property.managedReferenceValue == null) return Шаг;
        if (Сравнение(property)) return ВысотаКомпактногоПриШирине(property,
            ширина, глубина > 0);
        bool открыто = ПодписиЛогикиСобытия.Раскрыто(property, ТребуетНастройки(property));
        return открыто ? Шаг + ВысотаДеталей( property, глубина, ширина) : Шаг;
    }

    static bool ТребуетНастройки(SerializedProperty property)
    {
        if (property.propertyType == SerializedPropertyType.ManagedReference && property.managedReferenceValue == null) return true;
        int вид = property.FindPropertyRelative("вид").enumValueIndex;
        return вид == 0 ? ОшибкаСравнения(property) != null : ОшибкаГруппы(вид, property.FindPropertyRelative("условия")) != null;
    }

    static float ВысотаСводки(SerializedProperty property, int глубина)
    {
        float ширина = Mathf.Max(40, ПодписиЛогикиСобытия.ДоступнаяШирина(property) - 14);
        return Mathf.Max(EditorGUIUtility.singleLineHeight,
            EditorStyles.wordWrappedLabel.CalcHeight(new GUIContent(ТекстСводки(property)), ширина));
    }

    internal static MessageType ТипСообщения(string сообщение) => сообщение.StartsWith("Выберите", StringComparison.Ordinal)
        || сообщение.StartsWith("Добавьте", StringComparison.Ordinal) ? MessageType.Info : MessageType.Warning;

    internal static string ТекстСводки(SerializedProperty property)
    {
        string текст = ПодписиЛогикиСобытия.Условие(property);
        int узлов = 0;
        string ошибка = ОшибкаВложений(property, 0, new System.Collections.Generic.HashSet<long>(), ref узлов);
        return ошибка == null ? текст : текст + " · " + ошибка;
    }

    static readonly System.Collections.Generic.Dictionary<string, (uint hash, int dirty, string ошибка)> ошибкиГрупп = new();
    internal static void ОчиститьКэш() => ошибкиГрупп.Clear();
    internal static bool ЕстьПредупреждение(SerializedProperty property)
    {
        if (property == null) return false;
        string ключ = ПодписиЛогикиСобытия.Ключ(property);
        uint hash = property.contentHash;
        int dirty = EditorUtility.GetDirtyCount(property.serializedObject.targetObject);
        if (ошибкиГрупп.TryGetValue(ключ, out var запись) && запись.hash == hash && запись.dirty == dirty)
            return запись.ошибка != null;
        int узлов = 0;
        string ошибка = ОшибкаВложений(property, 0, new System.Collections.Generic.HashSet<long>(), ref узлов);
        if (ошибкиГрупп.Count >= 256) ошибкиГрупп.Clear();
        ошибкиГрупп[ключ] = (hash, dirty, ошибка);
        return ошибка != null;
    }

    static string ОшибкаВложений(SerializedProperty property, int глубина, System.Collections.Generic.HashSet<long> путь, ref int узлов)
    {
        if (property == null || property.propertyType == SerializedPropertyType.ManagedReference && property.managedReferenceValue == null) return null;
        if (++узлов > 4096) return "Слишком много условий";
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
                string вложенная = ОшибкаВложений(дети.GetArrayElementAtIndex(i), глубина + 1, путь, ref узлов);
                if (вложенная != null) return "Условие " + (i + 1) + " · " + вложенная;
            }
            return null;
        }
        finally { if (id >= 0) путь.Remove(id); }
    }

    static float ВысотаДеталей(SerializedProperty property, int глубина, float ширина)
    {
        SerializedProperty дети = property.FindPropertyRelative("условия");
        float итог = Шаг;
        for (int i = 0; i < дети.arraySize; i++)
            итог += ВысотаСШириной(дети.GetArrayElementAtIndex(i), глубина + 1, Mathf.Max(40, ширина - 12));
        if (ОшибкаГруппы(property.FindPropertyRelative("вид").enumValueIndex, дети) != null) итог += 2 * Шаг;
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
        if (тип == typeof(object)) return null;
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

    internal static string ОшибкаСравнения(SerializedProperty property)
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
        if (а == null && ТипОперанда(левый) != typeof(object)) return "Выберите источник значения слева.";
        if (б == null && ТипОперанда(правый) != typeof(object)) return "Выберите источник значения справа.";
        if (а == null || б == null) return null; // Тип динамического источника проверяется при выполнении.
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
        дети.GetArrayElementAtIndex(индекс).managedReferenceValue = СоздатьСравнение();
    }

    // Сохраняем исходное условие целиком при оборачивании в группу.
    static void Обернуть(UnityEngine.Object[] цели, string путь, ВидУсловияСобытия вид, bool добавить = true)
    {
        if (цели.Length == 0 || цели[0] == null) return;
        using var данные = new SerializedObject(цели);
        данные.Update();
        var поле = данные.FindProperty(путь);
        if (поле == null || поле.propertyType == SerializedPropertyType.ManagedReference && поле.managedReferenceValue == null) return;
        var дети = поле.FindPropertyRelative("условия");
        var снимок = new УсловиеСобытия
        {
            вид = (ВидУсловияСобытия)поле.FindPropertyRelative("вид").enumValueIndex,
            сравнение = (СравнениеСобытия)поле.FindPropertyRelative("сравнение").enumValueIndex,
            левый = (ОперандУсловияСобытия)поле.FindPropertyRelative("левый").boxedValue,
            правый = (ОперандУсловияСобытия)поле.FindPropertyRelative("правый").boxedValue
        };
        for (int i = 0; i < дети.arraySize; i++)
            снимок.условия.Add(дети.GetArrayElementAtIndex(i).managedReferenceValue as УсловиеСобытия);
        поле.FindPropertyRelative("вид").enumValueIndex = (int)вид;
        дети.arraySize = вид == ВидУсловияСобытия.Не || !добавить ? 1 : 2;
        дети.GetArrayElementAtIndex(0).managedReferenceValue = снимок;
        if (дети.arraySize > 1) дети.GetArrayElementAtIndex(1).managedReferenceValue = СоздатьСравнение();
        ПодписиЛогикиСобытия.Раскрыть(поле, true);
        данные.ApplyModifiedProperties();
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
        ПодписиЛогикиСобытия.ЗапомнитьШирину(property,
            EditorGUI.IndentedRect(position).width - (удалить != null ? 24 : 0));
        bool открыто = ПодписиЛогикиСобытия.Раскрыто(property, ТребуетНастройки(property));
        int видГруппы = property.FindPropertyRelative("вид").enumValueIndex;
        Rect строка = new(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        if (удалить != null)
        {
            Rect кнопка = new(строка.xMax - 23, строка.y, 23, строка.height);
            строка.width -= 25;
            if (GUI.Button(кнопка, new GUIContent("×", "Удалить условие"), EditorStyles.miniButton)) { удалить(); return; }
        }
        if (открыто)
        {
            Rect выборВида = new(строка.x + Mathf.Min(170, Mathf.Max(40, строка.width - 58)), строка.y, 54, строка.height);
            строка.width = выборВида.x - строка.x - 3;
            if (EditorGUI.DropdownButton(выборВида, new GUIContent("Вид"), FocusType.Keyboard, EditorStyles.miniButton))
            {
                var меню = new GenericMenu();
                var цели = property.serializedObject.targetObjects;
                string путь = property.propertyPath;
                for (int i = 0; i < виды.Length; i++)
                {
                    int выбор = i;
                    меню.AddItem(виды[i], i == видГруппы, () =>
                    {
                        if (выбор == видГруппы || цели.Length == 0 || цели[0] == null) return;
                        if (выбор == (int)ВидУсловияСобытия.Не)
                        { Обернуть(цели, путь, ВидУсловияСобытия.Не, false); return; }
                        using var data = new SerializedObject(цели);
                        data.Update();
                        var p = data.FindProperty(путь);
                        if (p == null) return;
                        p.FindPropertyRelative("вид").enumValueIndex = выбор;
                        data.ApplyModifiedProperties();
                    });
                }
                меню.DropDown(выборВида);
            }
        }
        int количество = property.FindPropertyRelative("условия").arraySize;
        string имя = видГруппы == (int)ВидУсловияСобытия.И ? "Все условия" :
            видГруппы == (int)ВидУсловияСобытия.Или ? "Хотя бы одно условие" :
            видГруппы == (int)ВидУсловияСобытия.Не ? "Условие не выполнено" : "Группа условий";
        if (!открыто)
        {
            float ширина = ПодписиЛогикиСобытия.ДоступнаяШирина(property);
            имя = ПодписиЛогикиСобытия.ПримерУсловия(property, ширина < 300 ? 36 : 80);
            if (видГруппы != (int)ВидУсловияСобытия.Не) имя += " (" + количество + ")";
        }
        if (ЕстьПредупреждение(property))
        {
            ПодписиЛогикиСобытия.ЗначокПредупреждения(строка);
            строка.x += 18;
            строка.width -= 18;
        }
        bool новое = ПодписиЛогикиСобытия.Раскрытие(строка, открыто, new GUIContent(имя, "Раскрыть настройки условия"));
        if (новое != открыто) { ПодписиЛогикиСобытия.Раскрыть(property, новое); return; }
        if (открыто)
        {
            ПодписиЛогикиСобытия.Раскрыть(property, true);
            position.y += Шаг;
            position.height -= Шаг;
            РисоватьДетали(position, property, GUIContent.none, глубина, null);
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
        try
        {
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
        Rect previous = default;
        for (int i = 0; i < дети.arraySize; i++)
        {
            int индекс = i;
            SerializedProperty ребёнок = дети.GetArrayElementAtIndex(i);
            float h = ВысотаСШириной(ребёнок, глубина + 1, position.width - 12);
            Rect область = Строка(h - 2);
            область.x += 12;
            область.width -= 12;
            if (i > 0 && EventGeometryAudit.Neighbors != null) EventGeometryAudit.Adjacent(property.propertyPath, previous, область);
            previous = область;
            using (new ПодписиЛогикиСобытия.ШиринаПоля(область.width))
                Рисовать(область, ребёнок, new GUIContent("Условие " + (i + 1)), глубина + 1,
                    () =>
                    {
                        дети.DeleteArrayElementAtIndex(индекс);
                        ЗавершитьИзменение(property);
                    });
        }
        using (new EditorGUI.DisabledScope(вид.enumValueIndex == (int)ВидУсловияСобытия.Не && дети.arraySize >= 1))
        {
            Rect команда = Строка();
            float край = команда.xMax;
            команда.width = Mathf.Min(100, команда.width * .55f);
            if (GUI.Button(команда, "+ Условие", EditorStyles.miniButton))
            {
                Добавить(дети);
                ЗавершитьИзменение(property);
            }
            Rect группа = new(команда.xMax + 3, команда.y, Mathf.Min(85, край - команда.xMax - 3), команда.height);
            if (EditorGUI.DropdownButton(группа, new GUIContent("+ Группа"), FocusType.Keyboard, EditorStyles.miniButton))
            {
                var меню = new GenericMenu();
                var цели = property.serializedObject.targetObjects;
                string путь = дети.propertyPath;
                foreach (var видГруппы in new[] { ВидУсловияСобытия.И, ВидУсловияСобытия.Или, ВидУсловияСобытия.Не })
                {
                    var выбор = видГруппы;
                    string имя = выбор == ВидУсловияСобытия.И ? "Все условия (И)" :
                        выбор == ВидУсловияСобытия.Или ? "Хотя бы одно (ИЛИ)" : "Обратное условие (НЕ)";
                    меню.AddItem(new GUIContent(имя), false, () =>
                    {
                        if (цели.Length == 0 || цели[0] == null) return;
                        using var данные = new SerializedObject(цели);
                        данные.Update();
                        var список = данные.FindProperty(путь);
                        if (список == null) return;
                        int индекс = список.arraySize++;
                        var новый = new УсловиеСобытия { вид = выбор };
                        новый.условия.Add(СоздатьСравнение());
                        список.GetArrayElementAtIndex(индекс).managedReferenceValue = новый;
                        данные.ApplyModifiedProperties();
                    });
                }
                меню.DropDown(группа);
            }
        }
        string ошибкаГруппы = ОшибкаГруппы(вид.enumValueIndex, дети);
        if (ошибкаГруппы != null) EditorGUI.HelpBox(Строка(2 * Шаг - 2), ошибкаГруппы, ТипСообщения(ошибкаГруппы));
        }
        finally
        {
            if (property != null && EventGeometryAudit.Sample != null) EventGeometryAudit.Record(property.propertyPath, position, y - 2);
        }
    }

    static void ЗавершитьИзменение(SerializedProperty property)
    {
        property.serializedObject.ApplyModifiedProperties();
        ПодписиЛогикиСобытия.ОчиститьКэш();
        ОчиститьКэш();
        ПодписиЛогикиСобытия.ОбновитьРаскладку();
        GUIUtility.ExitGUI();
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
                using (new ИсточникЗначенияDrawer.КонтекстТипа(
                    сторона == "С чем сравниваем" ? НормальныйТип(другойТип) : null, false))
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
