#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Результат проверки ассета. Проверка не изменяет данные.</summary>
public sealed class ПроблемаИгровыхДанных
{
    public readonly ScriptableObject ассет;
    public readonly string поле, причина, последствия, исправление;
    public readonly MessageType важность;

    internal ПроблемаИгровыхДанных(ScriptableObject ассет, string поле, string причина,
        string последствия, string исправление, MessageType важность)
    {
        this.ассет = ассет; this.поле = поле; this.причина = причина;
        this.последствия = последствия; this.исправление = исправление; this.важность = важность;
    }
}

/// <summary>Контекст расширяемого правила для ScriptableObject.</summary>
public sealed class КонтекстДиагностикиДанных
{
    public readonly SerializedObject данные;
    readonly ScriptableObject ассет;
    readonly List<ПроблемаИгровыхДанных> проблемы;

    internal КонтекстДиагностикиДанных(ScriptableObject ассет, SerializedObject данные,
        List<ПроблемаИгровыхДанных> проблемы)
    { this.ассет = ассет; this.данные = данные; this.проблемы = проблемы; }

    public void Сообщить(string поле, string причина, string последствия, string исправление,
        MessageType важность = MessageType.Warning)
        => проблемы.Add(new ПроблемаИгровыхДанных(ассет, поле, причина, последствия, исправление, важность));
}

public static partial class ДиагностикаRunity
{
    static readonly List<(Type тип, Action<ScriptableObject, КонтекстДиагностикиДанных> правило)> правилаДанных =
        СоздатьПравилаДанных();

    static List<(Type, Action<ScriptableObject, КонтекстДиагностикиДанных>)> СоздатьПравилаДанных()
    {
        var список = new List<(Type, Action<ScriptableObject, КонтекстДиагностикиДанных>)>();
        список.Add((typeof(Вещь), (а, d) =>
        {
            var максимум = d.данные.FindProperty("_максимумВЯчейке");
            if (максимум != null && максимум.intValue < 1)
                d.Сообщить(максимум.propertyPath, "В ячейке должно помещаться хотя бы одно наименование.",
                    "Вместимость будет ограничена единицей.", "Укажите число от 1.", MessageType.Error);
        }));
        список.Add((typeof(Задание), (а, d) =>
        {
            var цели = d.данные.FindProperty("_цели");
            if (цели != null && цели.arraySize == 0)
                d.Сообщить(цели.propertyPath, "У задания нет целей.",
                    "Журналу будет нечего отслеживать.", "Добавьте цель, если задание должно отслеживаться.");
        }));
        список.Add((typeof(Диалог), (а, d) =>
        {
            var реплики = d.данные.FindProperty("_реплики");
            if (реплики == null) return;
            if (реплики.arraySize == 0)
                d.Сообщить(реплики.propertyPath, "В диалоге нет реплик.",
                    "Разговор сразу завершится.", "Добавьте первую реплику.");
            void ПроверитьПереход(SerializedProperty реплика)
            {
                var переход = реплика.FindPropertyRelative("переход");
                var номер = реплика.FindPropertyRelative("номерРеплики");
                if (переход == null || номер == null || переход.intValue != (int)ПереходДиалога.КРеплике) return;
                if (номер.intValue < 0 || номер.intValue >= реплики.arraySize)
                    d.Сообщить(номер.propertyPath, "Переход ведёт к отсутствующей реплике.",
                        "Разговор может завершиться раньше времени.", "Выберите существующий номер реплики.", MessageType.Error);
            }
            for (int i = 0; i < реплики.arraySize; i++)
            {
                var реплика = реплики.GetArrayElementAtIndex(i);
                var ответы = реплика.FindPropertyRelative("ответы");
                if (ответы == null || ответы.arraySize == 0) ПроверитьПереход(реплика);
                else for (int j = 0; j < ответы.arraySize; j++) ПроверитьПереход(ответы.GetArrayElementAtIndex(j));
            }
        }));
        return список;
    }

    /// <summary>Регистрирует проверку пользовательского типа и его наследников. Правило не должно менять ассет.</summary>
    public static void РегистрироватьДанные<T>(Action<T, КонтекстДиагностикиДанных> правило) where T : ScriptableObject
    {
        if (правило == null) throw new ArgumentNullException(nameof(правило));
        правилаДанных.Add((typeof(T), (а, d) => правило((T)а, d)));
    }

    /// <summary>Проверяет сериализованные поля ассета, атрибуты Runity и правила его типа.</summary>
    public static List<ПроблемаИгровыхДанных> ПроверитьДанные(ScriptableObject ассет)
    {
        var результат = new List<ПроблемаИгровыхДанных>();
        if (ассет == null) return результат;
        using var данные = new SerializedObject(ассет);
        var контекст = new КонтекстДиагностикиДанных(ассет, данные, результат);
        foreach (var правило in правилаДанных)
        {
            if (!правило.тип.IsInstanceOfType(ассет)) continue;
            try { правило.правило(ассет, контекст); }
            catch (Exception e)
            {
                Debug.LogException(e, ассет);
                контекст.Сообщить("", "Не удалось выполнить правило " + правило.тип.Name + ".",
                    "Часть данных осталась без проверки.", "Посмотрите исключение в Console.", MessageType.Error);
            }
        }
        var p = данные.GetIterator();
        bool внутрь = true;
        var ссылки = new HashSet<long>();
        while (p.NextVisible(внутрь))
        {
            внутрь = true;
            if (p.depth > 32 || p.propertyPath == "m_Script") { внутрь = false; continue; }
            if (p.propertyType == SerializedPropertyType.ManagedReference && !ссылки.Add(p.managedReferenceId))
            { внутрь = false; continue; }
            if (p.propertyType == SerializedPropertyType.ObjectReference &&
                p.objectReferenceValue == null && p.objectReferenceEntityIdValue != EntityId.None)
                контекст.Сообщить(p.propertyPath, "Ссылка указывает на отсутствующий объект.",
                    "Данные по этой ссылке недоступны.", "Выберите объект заново.", MessageType.Error);
            var поле = НайтиПоле(ассет, p.propertyPath, out _);
            if (поле != null) ПроверитьАтрибуты(ассет.GetType(), поле, p, контекст.Сообщить);
        }
        return результат;
    }
}
#endif
