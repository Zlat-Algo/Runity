using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Одна цель задания, например «Собрать 5 яблок»
/// </summary>
[Serializable]
public class ЦельЗадания
{
    [SerializeField, HideInInspector] string _идентификатор;
    /// <summary>Постоянный номер цели. Сохраняется при перестановке целей.</summary>
    public string идентификатор => _идентификатор;

#if UNITY_EDITOR
    internal bool ПроверитьИдентификатор(System.Collections.Generic.HashSet<string> занятые)
    {
        if (!string.IsNullOrEmpty(_идентификатор) && занятые.Add(_идентификатор)) return false;
        _идентификатор = Guid.NewGuid().ToString("N");
        занятые.Add(_идентификатор);
        return true;
    }
#endif
    [Подсказка("Что нужно сделать. Так цель пишется в списке заданий")]
    public string описание = "Сделать что-нибудь";

    [Подсказка("Слово, по которому засчитывается цель. Его передают Журналу заданий через «Отметить» или Отметку задания")]
    public string метка = "";

    [Минимум(1), Подсказка("Сколько раз нужно отметить цель, чтобы она выполнилась")]
    public int сколько = 1;
}

/// <summary>
/// Задание для игрока: название, описание и цели. Выдаётся и отслеживается Журналом заданий
/// </summary>
public class Задание : ScriptableObject
{
    [SerializeField, HideInInspector] string _идентификатор;
    [SerializeField, HideInInspector] string _староеИмя;
    [SerializeField, HideInInspector] List<string> _старыйПорядокЦелей = new List<string>();
    [SerializeField, HideInInspector] bool _староеИмяНеоднозначно;

    /// <summary>Постоянный номер задания. Не меняется при переименовании ассета.</summary>
    public string идентификатор => _идентификатор;
    internal string староеИмя => _староеИмя;
    internal IReadOnlyList<string> старыйПорядокЦелей => _старыйПорядокЦелей;
    internal bool можноПеренестиСтарое => !_староеИмяНеоднозначно && !string.IsNullOrEmpty(_староеИмя);

#if UNITY_EDITOR
    void OnValidate() => ПодготовкаЗаданий.Запланировать();

    internal bool ПодготовитьИдентификаторы(string номер)
    {
        bool изменено = false;
        bool первое = string.IsNullOrEmpty(_идентификатор);
        if (_идентификатор != номер)
        {
            _идентификатор = номер;
            // Копия ассета получает собственный номер и не наследует старый прогресс.
            _староеИмя = первое ? name : "";
            _старыйПорядокЦелей = new List<string>();
            _староеИмяНеоднозначно = false;
            изменено = true;
        }

        var занятые = new HashSet<string>();
        foreach (ЦельЗадания цель in _цели)
            if (цель != null) изменено |= цель.ПроверитьИдентификатор(занятые);

        if (первое)
        {
            foreach (ЦельЗадания цель in _цели) _старыйПорядокЦелей.Add(цель?.идентификатор ?? "");
        }
        return изменено;
    }

    internal bool ОтметитьНеоднозначность()
    {
        if (_староеИмяНеоднозначно) return false;
        _староеИмяНеоднозначно = true;
        return true;
    }
#endif
    [SerializeField, МногострочныйТекст(3)] string _описание = "";
    /// <summary>
    /// Что рассказать игроку о задании
    /// </summary>
    public Строка описание { get => _описание; set => _описание = value; }

    [SerializeField] List<ЦельЗадания> _цели = new List<ЦельЗадания> { new ЦельЗадания() };
    /// <summary>
    /// Что нужно сделать. Задание выполнено, когда выполнены все цели
    /// </summary>
    public List<ЦельЗадания> цели => _цели;

    [SerializeField] Флажок _целиПоПорядку = false;
    /// <summary>
    /// Если "да", то цели засчитываются строго по очереди: следующая не считается, пока не выполнена предыдущая
    /// </summary>
    public Флажок целиПоПорядку { get => _целиПоПорядку; set => _целиПоПорядку = value; }

    /// <summary>
    /// Название задания. Это имя файла задания
    /// </summary>
    public Строка название => name;
}

#if UNITY_EDITOR
// Номера записываются в ассеты, поэтому работают и в собранной игре.
internal class ПодготовкаЗаданий : UnityEditor.AssetPostprocessor
{
    static bool запланировано;

    [UnityEditor.InitializeOnLoadMethod]
    static void ПриЗапуске() => Запланировать();

    internal static void Запланировать()
    {
        if (запланировано) return;
        запланировано = true;
        UnityEditor.EditorApplication.delayCall += Подготовить;
    }

    static void OnPostprocessAllAssets(string[] импортированы, string[] удалены, string[] перемещены, string[] старыеПути)
    {
        foreach (string путь in импортированы)
            if (путь.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)) { Запланировать(); return; }
        if (удалены.Length > 0 || перемещены.Length > 0) Запланировать();
    }

    [UnityEditor.MenuItem("Runity/Обслуживание/Подготовить идентификаторы заданий", false, 606)]
    static void ПодготовитьИзМеню()
    {
        if (!UnityEditor.EditorUtility.DisplayDialog(
            "Подготовить идентификаторы заданий",
            "Будут проверены все задания проекта. Доступные для записи ассеты с изменёнными идентификаторами будут сохранены. Неоднозначные старые имена будут отмечены для проверки.",
            "Подготовить", "Отмена")) return;
        Подготовить();
    }

    internal static void Подготовить()
    {
        запланировано = false;
        var задания = new List<Задание>();
        var изменённые = new HashSet<Задание>();
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Задание"))
        {
            string путь = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            Задание задание = UnityEditor.AssetDatabase.LoadAssetAtPath<Задание>(путь);
            if (задание == null) continue;
            задания.Add(задание);
            // Пакеты и файлы только для чтения участвуют в проверке имён без изменения.
            if (!ОбновлениеПроекта.МожноИзменять(путь)) continue;
            if (задание.ПодготовитьИдентификаторы(guid))
            {
                UnityEditor.EditorUtility.SetDirty(задание);
                изменённые.Add(задание);
            }
        }

        // Старый ключ содержал только имя. При совпадении имён переносить его нельзя.
        foreach (Задание задание in задания)
        {
            if (!ОбновлениеПроекта.МожноИзменять(UnityEditor.AssetDatabase.GetAssetPath(задание))) continue;
            if (string.IsNullOrEmpty(задание.староеИмя)) continue;
            foreach (Задание другое in задания)
            {
                if (другое == задание) continue;
                if (другое.староеИмя == задание.староеИмя || другое.name == задание.староеИмя)
                {
                    if (задание.ОтметитьНеоднозначность())
                    {
                        UnityEditor.EditorUtility.SetDirty(задание);
                        изменённые.Add(задание);
                    }
                    break;
                }
            }
        }
        foreach (Задание задание in изменённые) UnityEditor.AssetDatabase.SaveAssetIfDirty(задание);
    }
}
#endif
