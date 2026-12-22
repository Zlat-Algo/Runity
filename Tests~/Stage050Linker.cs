#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

[Serializable]
public sealed class Stage050LinkerEntry
{
    public ИсточникЗначения источник = new();
    public УсловиеСобытия условие = new();
}

public sealed class Stage050LinkerData : ScriptableObject
{
    public List<Stage050LinkerEntry> entries = new();
}

// Проверяет сбор выбранных членов без запуска линкера. Реальную сборку IL2CPP проверяют отдельно.
public static class Stage050Linker
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Stage050: " + message);
    }

    public static void Run()
    {
        Type collector = typeof(Событие).Assembly.GetType("СохранениеИсточниковПередСборкой", true);
        MethodInfo componentCheck = collector.GetMethod("Проверить", Flags, null, new[] { typeof(GameObject) }, null);
        MethodInfo dataCheck = collector.GetMethod("ПроверитьОбъект", Flags);
        FieldInfo members = collector.GetField("члены", Flags);
        Check(componentCheck != null && dataCheck != null && members != null, "доступ к сборщику");
        var set = (HashSet<MemberInfo>)members.GetValue(null);
        var go = new GameObject("Stage050Linker");
        Stage050LinkerData data = null;
        try
        {
            var fixture = go.AddComponent<Stage040Fixture>();
            Type type = typeof(Stage040Fixture);
            MethodInfo action = type.GetMethod(nameof(Stage040Fixture.Открыть));
            MethodInfo unused = type.GetMethod(nameof(Stage040Fixture.Получить));
            FieldInfo level = type.GetField(nameof(Stage040Fixture.уровень));
            FieldInfo key = type.GetField(nameof(Stage040Fixture.ключ));
            string typeName = type.Assembly.GetName().Name + ":" + type.FullName;
            fixture.события = new События
            {
                события = new List<Событие>
                {
                    new Событие { сДругим = true, типЦели = typeName, сигнатура = typeName + "|Открыть|M|" }
                }
            };
            set.Clear();
            componentCheck.Invoke(null, new object[] { go });
            Check(set.Contains(action), "действие в событии пользовательского компонента");
            Check(!set.Contains(unused), "лишний метод сохранён");

            fixture.события = new События { события = new List<Событие>
            {
                new Событие { сДругим = true, компонент = type.Name + "/ Открыть ()" }
            } };
            set.Clear();
            componentCheck.Invoke(null, new object[] { go });
            Check(set.Contains(action) && !set.Contains(unused), "старая динамическая привязка");

            data = ScriptableObject.CreateInstance<Stage050LinkerData>();
            var entry = new Stage050LinkerEntry();
            entry.источник.Назначить(fixture, level);
            entry.условие.левый.вид = ВидОперандаУсловия.Источник;
            entry.условие.левый.источник.Назначить(fixture, key);
            data.entries.Add(entry);
            set.Clear();
            dataCheck.Invoke(null, new object[] { data });
            Check(set.Contains(level) && set.Contains(key), "вложенные источники в ScriptableObject");
            Check(!set.Contains(action) && !set.Contains(unused), "лишние члены ScriptableObject");
            Debug.Log("RUNITY_STAGE050_LINKER_PASS");
        }
        finally
        {
            set.Clear();
            if (data != null) UnityEngine.Object.DestroyImmediate(data);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
#endif
