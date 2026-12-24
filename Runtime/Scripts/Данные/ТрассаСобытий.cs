using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Одна запись журнала выполнения событий.</summary>
public readonly struct ЗаписьТрассыСобытия
{
    public readonly int кадр;
    public readonly Object владелец;
    public readonly string событие;
    public readonly string этап;
    public readonly string сообщение;

    internal ЗаписьТрассыСобытия(Object владелец, string событие, string этап, string сообщение)
    {
        кадр = Time.frameCount;
        this.владелец = владелец;
        this.событие = событие;
        this.этап = этап;
        this.сообщение = сообщение;
    }
}

/// <summary>Журнал включается явно. В обычной сборке записи не создаются.</summary>
public static class ТрассаСобытий
{
    const int Вместимость = 256;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    static readonly Queue<ЗаписьТрассыСобытия> записи = new();
    public static bool Включена { get; set; }
#else
    public static bool Включена { get => false; set { } }
#endif

    /// <summary>Возвращает копию последних записей в порядке выполнения.</summary>
    public static ЗаписьТрассыСобытия[] Снимок()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        return записи.ToArray();
#else
        return Array.Empty<ЗаписьТрассыСобытия>();
#endif
    }

    public static void Очистить()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        записи.Clear();
#endif
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Сбросить() { Включена = false; Очистить(); }

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    internal static void Записать(Object владелец, string событие, string этап, string сообщение)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!Включена) return;
        if (записи.Count == Вместимость) записи.Dequeue();
        записи.Enqueue(new ЗаписьТрассыСобытия(владелец, событие, этап, сообщение));
#endif
    }
}

internal readonly struct КонтекстТрассыСобытия
{
    internal readonly Object владелец;
    internal readonly string имя;
    readonly int действие;
    internal КонтекстТрассыСобытия(Object владелец, string имя) : this(владелец, имя, 0) { }
    КонтекстТрассыСобытия(Object владелец, string имя, int действие)
    { this.владелец = владелец; this.имя = имя; this.действие = действие; }
    internal string ПолноеИмя => действие == 0 ? имя :
        (string.IsNullOrEmpty(имя) ? "" : имя + "/") + "Действие " + действие;
    internal КонтекстТрассыСобытия Действие(int номер) =>
        new КонтекстТрассыСобытия(владелец, действие == 0 ? имя : ПолноеИмя, номер);
    internal КонтекстТрассыСобытия Вложенный(string часть) =>
        new КонтекстТрассыСобытия(владелец, string.IsNullOrEmpty(ПолноеИмя) ? часть : ПолноеИмя + "/" + часть);
    internal void Записать(string этап, string сообщение)
    {
        if (ТрассаСобытий.Включена) ТрассаСобытий.Записать(владелец, ПолноеИмя, этап, сообщение);
    }
}
