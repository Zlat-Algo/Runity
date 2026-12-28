using System;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Одна ячейка инвентаря: какая вещь в ней лежит и сколько
/// </summary>
[Serializable]
public class ЗаписьИнвентаря
{
    /// <summary>
    /// Какая вещь лежит в ячейке
    /// </summary>
    public Вещь вещь;
    /// <summary>
    /// Название предмета, если он задан без файла Вещи
    /// </summary>
    public string название;
    /// <summary>
    /// Сколько таких предметов лежит в ячейке
    /// </summary>
    public int количество = 1;

    // Если ассет отсутствует, номер нужен для следующей записи и восстановления после его возвращения.
    [NonSerialized] internal string номерОтсутствующейВещи;

    /// <summary>
    /// Название предмета: из Вещи или из поля Название
    /// </summary>
    public string имя => вещь != null ? вещь.name : название;

    /// <summary>
    /// Даёт "да", если в ячейке ничего нет
    /// </summary>
    public bool пуста => количество <= 0 || string.IsNullOrEmpty(имя);

    /// <summary>
    /// Сколько предметов помещается в эту ячейку
    /// </summary>
    public int максимум => вещь != null ? вещь.максимумВЯчейке : int.MaxValue;

    internal void Опустошить()
    {
        вещь = null;
        название = "";
        номерОтсутствующейВещи = null;
        количество = 0;
    }
}

/// <summary>
/// Хранит вещи по ячейкам. Одинаковые вещи складываются в одну ячейку, пока она не заполнится
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Инвентарь/Инвентарь", 1700)]
public class Инвентарь : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    [SerializeField] List<ЗаписьИнвентаря> _предметы = new List<ЗаписьИнвентаря>();
    /// <summary>
    /// Все ячейки инвентаря по порядку. Пустые ячейки есть, только если количество ячеек ограничено
    /// </summary>
    public IReadOnlyList<ЗаписьИнвентаря> предметы => _предметы;

    [SerializeField] Число _количествоЯчеек = 0;
    /// <summary>
    /// Сколько ячеек в инвентаре. 0 означает, что ячеек сколько угодно
    /// </summary>
    public Число количествоЯчеек
    {
        get => _количествоЯчеек;
        set
        {
            int новое = Mathf.Max(0, value);
            if ((int)_количествоЯчеек == новое) return;
            _количествоЯчеек = новое;
            ПодогнатьЯчейки();
            Сообщить();
        }
    }

    [SerializeField] События _приИзменении;
    /// <summary>
    /// Срабатывает, когда вещи добавились, убрались или переместились
    /// </summary>
    public События приИзменении => _приИзменении;

    [SerializeField] События _приДобавлении;
    /// <summary>
    /// Срабатывает, когда в инвентарь что-то положили
    /// </summary>
    public События приДобавлении => _приДобавлении;

    [SerializeField] События _приНехваткеМеста;
    /// <summary>
    /// Срабатывает, когда вещь не поместилась целиком
    /// </summary>
    public События приНехваткеМеста => _приНехваткеМеста;

    /// <summary>
    /// Для кода: вызывается при любом изменении инвентаря. На него подписываются ячейки
    /// </summary>
    public event Action Изменился;

    /// <summary>
    /// Название предмета, который добавили или убрали последним
    /// </summary>
    public Строка последнийПредмет { get; private set; }

    /// <summary>
    /// Вещь, которую добавили или убрали последней
    /// </summary>
    public Вещь последняяВещь { get; private set; }

    /// <summary>
    /// Даёт "да", если все ячейки заняты и полностью заполнены
    /// </summary>
    public Флажок заполнен => количествоЯчеек > 0 && _предметы.TrueForAll(запись => !запись.пуста && запись.количество >= запись.максимум);

    void Awake() => ПодогнатьЯчейки();

    void ПодогнатьЯчейки()
    {
        if (количествоЯчеек <= 0)
        {
            _предметы.RemoveAll(запись => запись == null || запись.пуста);
            return;
        }
        while (_предметы.Count < количествоЯчеек) _предметы.Add(new ЗаписьИнвентаря { количество = 0 });
    }

    internal void ВосстановитьЯчейки(List<string> имена, List<int> количества, List<string> номера)
    {
        _предметы.Clear();
        int ячеек = Math.Min(имена?.Count ?? 0, количества?.Count ?? 0);
        for (int i = 0; i < ячеек; i++)
        {
            string имя = имена[i];
            int количество = количества[i];
            if (string.IsNullOrEmpty(имя) || количество <= 0)
            {
                _предметы.Add(new ЗаписьИнвентаря { количество = 0 });
                continue;
            }

            string номер = номера != null && i < номера.Count ? номера[i] : null;
            // Старые сохранения содержат только имя. При совпадении имён оставляем
            // запись текстовой, чтобы не присвоить ей произвольный ассет.
            Вещь вещь = string.IsNullOrEmpty(номер) ? Вещь.Найти(имя) : КаталогВещей.ПоНомеру(номер);
            _предметы.Add(new ЗаписьИнвентаря
            {
                вещь = вещь,
                название = вещь == null ? имя : "",
                номерОтсутствующейВещи = вещь == null ? номер : null,
                количество = количество
            });
        }

        ПодогнатьЯчейки();
        // Перерисовываем ячейки без игровых событий подбора и изменения.
        Изменился?.Invoke();
    }

    void Сообщить()
    {
        _приИзменении.ВызватьИз(this, "приИзменении");
        Изменился?.Invoke();
    }

    /// <summary>
    /// Даёт содержимое ячейки по номеру, считая с нуля. Если такой ячейки нет, будет пусто
    /// </summary>
    public ЗаписьИнвентаря Ячейка(Число номер) => номер >= 0 && номер < _предметы.Count ? _предметы[номер] : null;

    /// <summary>
    /// Сколько всего таких предметов в инвентаре
    /// </summary>
    public Число Количество(Строка название)
    {
        string имя = название;
        if (!ПопробоватьПоИмени(имя, out Вещь вещь)) return 0;
        return КоличествоПо(Сравнение(вещь, имя));
    }

    /// <summary>
    /// Сколько всего таких вещей в инвентаре
    /// </summary>
    public Число Количество(Вещь вещь)
        => вещь != null ? КоличествоПо(Сравнение(вещь, вещь.name)) : 0;

    static bool ПопробоватьПоИмени(string имя, out Вещь вещь)
    {
        вещь = КаталогВещей.ПоИмени(имя, out bool неоднозначно);
        if (неоднозначно) Debug.LogWarning($"Несколько вещей называются «{имя}». Укажите файл Вещи.");
        return !string.IsNullOrEmpty(имя) && !неоднозначно;
    }

    Predicate<ЗаписьИнвентаря> Сравнение(Вещь вещь, string имя)
    {
        // Текстовую старую запись можно сопоставить с ассетом только при
        // однозначном имени. Два разных ассета никогда не считаются одной вещью.
        bool староеИмя = вещь != null && _предметы.Exists(з => з != null && з.вещь == null && з.название == имя && !з.пуста)
            && КаталогВещей.ПоИмени(имя, out bool неоднозначно) == вещь && !неоднозначно;
        return запись => запись != null && !запись.пуста &&
            (запись.вещь != null ? запись.вещь == вещь : string.IsNullOrEmpty(запись.номерОтсутствующейВещи) && запись.название == имя && (вещь == null || староеИмя));
    }

    int КоличествоПо(Predicate<ЗаписьИнвентаря> подходит)
    {
        long всего = 0;
        foreach (ЗаписьИнвентаря запись in _предметы)
            if (подходит(запись)) всего += запись.количество;
        return (int)Math.Min(всего, int.MaxValue);
    }

    /// <summary>
    /// Даёт "да", если предметов хватает
    /// </summary>
    public Флажок Есть(Строка название, Число сколько) => (int)сколько > 0 && (int)Количество(название) >= (int)сколько;

    /// <summary>
    /// Даёт "да", если вещей хватает
    /// </summary>
    public Флажок Есть(Вещь вещь, Число сколько) => (int)сколько > 0 && (int)Количество(вещь) >= (int)сколько;

    /// <summary>
    /// Кладёт предметы по названию. Если есть файл Вещи с таким названием, то берутся его настройки
    /// </summary>
    public Число Добавить(Строка название, Число сколько)
    {
        if ((int)сколько <= 0) return 0;
        string имя = название;
        if (!ПопробоватьПоИмени(имя, out Вещь вещь)) return сколько;
        return Положить(вещь, имя, сколько);
    }

    /// <summary>
    /// Кладёт вещи в инвентарь и даёт, сколько из них не поместилось
    /// </summary>
    public Число Добавить(Вещь вещь, Число сколько)
    {
        if ((int)сколько <= 0) return 0;
        if (вещь == null || !вещь.учитывается) return сколько;
        return Положить(вещь, вещь.name, сколько);
    }

    Число Положить(Вещь вещь, string имя, int сколько)
    {
        if (string.IsNullOrEmpty(имя) || сколько <= 0) return Mathf.Max(0, сколько);

        int осталось = сколько;
        int максимум = вещь != null ? вещь.максимумВЯчейке : int.MaxValue;
        Predicate<ЗаписьИнвентаря> подходит = Сравнение(вещь, имя);

        // Сначала дополняем ячейки, где такие вещи уже лежат
        foreach (ЗаписьИнвентаря запись in _предметы)
        {
            if (осталось == 0) break;
            if (!подходит(запись)) continue;

            int влезет = Mathf.Min(осталось, максимум - запись.количество);
            if (влезет <= 0) continue;
            if (вещь != null && запись.вещь == null)
            {
                запись.вещь = вещь;
                запись.название = "";
                запись.номерОтсутствующейВещи = null;
            }
            запись.количество += влезет;
            осталось -= влезет;
        }

        // Потом занимаем свободные ячейки
        while (осталось > 0)
        {
            int индекс = _предметы.FindIndex(запись => запись == null || запись.пуста);
            ЗаписьИнвентаря свободная = индекс >= 0 ? _предметы[индекс] : null;
            if (свободная == null)
            {
                свободная = new ЗаписьИнвентаря();
                if (индекс >= 0) _предметы[индекс] = свободная;
                else
                {
                    if ((int)количествоЯчеек > 0) break;
                    _предметы.Add(свободная);
                }
            }

            int влезет = Mathf.Min(осталось, максимум);
            свободная.вещь = вещь;
            свободная.название = вещь != null ? "" : имя;
            свободная.номерОтсутствующейВещи = null;
            свободная.количество = влезет;
            осталось -= влезет;
        }

        if (осталось < сколько)
        {
            последнийПредмет = имя;
            последняяВещь = вещь;
            _приДобавлении.ВызватьИз(this, "приДобавлении");
            Сообщить();
        }
        if (осталось > 0) _приНехваткеМеста.ВызватьИз(this, "приНехваткеМеста");

        return осталось;
    }

    /// <summary>
    /// Забирает предметы и даёт "да". Если предметов не хватает, ничего не забирает и даёт "нет"
    /// </summary>
    public Флажок Убрать(Строка название, Число сколько)
    {
        if ((int)сколько <= 0) return нет;
        string имя = название;
        if (!ПопробоватьПоИмени(имя, out Вещь вещь)) return нет;
        return Убрать(вещь, имя, сколько);
    }

    Флажок Убрать(Вещь вещь, string имя, int сколько)
    {
        Predicate<ЗаписьИнвентаря> подходит = Сравнение(вещь, имя);
        if (сколько <= 0 || КоличествоПо(подходит) < сколько) return нет;

        int осталось = сколько;
        // Забираем с конца, чтобы первые ячейки оставались заполненными
        for (int i = _предметы.Count - 1; i >= 0 && осталось > 0; i--)
        {
            ЗаписьИнвентаря запись = _предметы[i];
            if (!подходит(запись)) continue;

            int забрать = Mathf.Min(осталось, запись.количество);
            запись.количество -= забрать;
            осталось -= забрать;

            if (запись.количество <= 0)
            {
                if (количествоЯчеек > 0) запись.Опустошить();
                else _предметы.RemoveAt(i);
            }
        }

        последнийПредмет = имя;
        последняяВещь = вещь;
        Сообщить();
        return да;
    }

    /// <summary>
    /// Забирает вещи и даёт "да". Если вещей не хватает, ничего не забирает и даёт "нет"
    /// </summary>
    public Флажок Убрать(Вещь вещь, Число сколько)
        => вещь != null && (int)сколько > 0 && (bool)Убрать(вещь, вещь.name, сколько);

    /// <summary>
    /// Указывает ассет для старой ячейки, в которой было только название.
    /// Если стопка не помещается в лимит вещи, ячейка остаётся без изменений.
    /// </summary>
    public Флажок УточнитьВещь(Число номерЯчейки, Вещь вещь)
    {
        ЗаписьИнвентаря запись = Ячейка(номерЯчейки);
        if (вещь == null || !вещь.учитывается || запись == null || запись.пуста ||
            запись.вещь != null || запись.количество > вещь.максимумВЯчейке) return нет;
        запись.вещь = вещь;
        запись.название = "";
        запись.номерОтсутствующейВещи = null;
        последнийПредмет = вещь.name;
        последняяВещь = вещь;
        Сообщить();
        return да;
    }

    /// <summary>
    /// Меняет местами содержимое двух ячеек
    /// </summary>
    public void Поменять(Число первая, Число вторая)
    {
        if ((int)первая == (int)вторая || Ячейка(первая) == null || Ячейка(вторая) == null) return;
        ЗаписьИнвентаря а = Ячейка(первая), б = Ячейка(вторая);
        if (а.пуста && б.пуста || !а.пуста && !б.пуста && а.вещь == б.вещь &&
            (а.вещь != null || а.название == б.название && а.номерОтсутствующейВещи == б.номерОтсутствующейВещи) && а.количество == б.количество) return;

        (_предметы[первая], _предметы[вторая]) = (_предметы[вторая], _предметы[первая]);
        Сообщить();
    }

    /// <summary>
    /// Выбрасывает все предметы
    /// </summary>
    public void Очистить()
    {
        if (!_предметы.Exists(запись => запись != null && !запись.пуста)) return;
        _предметы.Clear();
        ПодогнатьЯчейки();
        Сообщить();
    }
}

#if UNITY_EDITOR
[CustomPropertyDrawer(typeof(ЗаписьИнвентаря))]
internal class ЗаписьИнвентаряDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        SerializedProperty вещь = property.FindPropertyRelative("вещь");
        SerializedProperty название = property.FindPropertyRelative("название");
        SerializedProperty количество = property.FindPropertyRelative("количество");

        float высота = EditorGUIUtility.singleLineHeight;
        bool узко = Узко();
        Rect строка = new Rect(position.x, position.y, position.width - (узко ? 0 : 70), высота);
        Rect число = узко ? new Rect(position.x, position.y + высота + 2, position.width, высота) :
            new Rect(position.xMax - 65, position.y, 65, высота);
        EditorGUI.PropertyField(строка, вещь, label);
        EditorGUI.PropertyField(число, количество, узко ? new GUIContent("Количество") : GUIContent.none);

        if (вещь.objectReferenceValue == null)
        {
            Rect имя = new Rect(position.x, position.y + (узко ? 2 : 1) * (высота + 2), position.width, высота);
            EditorGUI.PropertyField(имя, название, new GUIContent("  Или название"));
        }
    }

    static bool Узко() => EditorGUIUtility.currentViewWidth - 40 - EditorGUI.indentLevel * 15 < 280;

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        bool безВещи = property.FindPropertyRelative("вещь").objectReferenceValue == null;
        // На узкой панели количество переносится на отдельную строку.
        int строк = 1 + (безВещи ? 1 : 0) + (Узко() ? 1 : 0);
        return EditorGUIUtility.singleLineHeight * строк + 2 * (строк - 1);
    }
}

[CanEditMultipleObjects]
[CustomEditor(typeof(Инвентарь))]
internal class ИнвентарьEditor : RunityEditor<Инвентарь>
{
    protected override void Отрисовать()
    {
        Поле("Количество ячеек (0 — без ограничения)", x => x.количествоЯчеек,
            (title, value) => Mathf.Max(0, EditorGUILayout.IntField(title, value)));
        if (ЕстьВыбранный(x => (int)x.количествоЯчеек > 0 && x.предметы.Count > (int)x.количествоЯчеек))
            Текст("В списке больше ячеек, чем задано в ограничении. Проверьте содержимое перед удалением лишних ячеек.", MessageType.Warning);

        Отметить("предметы");
        serializedObject.Update();
        SerializedProperty список = serializedObject.FindProperty("_предметы");
        if (targets.Length != 1)
            Текст("Для изменения списка предметов выберите один инвентарь.", MessageType.Info);
        else
        {
            список.isExpanded = EditorGUILayout.Foldout(список.isExpanded,
                new GUIContent("Начальные предметы (" + список.arraySize + ")", "Вещь задаёт стабильную ссылку. Без файла используется название."), true);
            if (список.isExpanded)
            {
                EditorGUI.indentLevel++;
                int удалить = -1;
                for (int i = 0; i < список.arraySize; i++)
                {
                    SerializedProperty запись = список.GetArrayElementAtIndex(i);
                    SerializedProperty вещь = запись.FindPropertyRelative("вещь");
                    SerializedProperty имя = запись.FindPropertyRelative("название");
                    SerializedProperty число = запись.FindPropertyRelative("количество");
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.PropertyField(вещь, new GUIContent("Вещь " + (i + 1)));
                    if (GUILayout.Button("−", GUILayout.Width(24))) удалить = i;
                    EditorGUILayout.EndHorizontal();
                    if (вещь.objectReferenceValue == null)
                        EditorGUILayout.PropertyField(имя, new GUIContent("Название без файла"));
                    EditorGUILayout.PropertyField(число, new GUIContent("Количество"));
                }
                if (удалить >= 0)
                {
                    список.DeleteArrayElementAtIndex(удалить);
                    serializedObject.ApplyModifiedProperties();
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button("Добавить предмет"))
                {
                    int индекс = список.arraySize;
                    список.InsertArrayElementAtIndex(индекс);
                    var запись = список.GetArrayElementAtIndex(индекс);
                    запись.FindPropertyRelative("вещь").objectReferenceValue = null;
                    запись.FindPropertyRelative("название").stringValue = "";
                    запись.FindPropertyRelative("количество").intValue = 1;
                    serializedObject.ApplyModifiedProperties();
                    GUIUtility.ExitGUI();
                }
                EditorGUI.indentLevel--;
            }
        }
        serializedObject.ApplyModifiedProperties();
        Пробел();
        НачатьСобытия();
        ОтобразитьСобытие("При изменении", "_приИзменении");
        ОтобразитьСобытие("При добавлении", "_приДобавлении");
        ОтобразитьСобытие("При нехватке места", "_приНехваткеМеста");
        ЗакончитьСобытия();
    }
}
#endif
