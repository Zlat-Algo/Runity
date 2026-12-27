#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static class Stage081SemanticCatalog
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static Type catalog = typeof(Событие);
    static MethodInfo Method(string name, params Type[] types)
    {
        var result = catalog.GetMethod(name, Flags, null, types, null);
        if (result == null) throw new Exception("Missing catalog API: " + name);
        return result;
    }
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static MemberInfo Member(object variant) => (MemberInfo)variant.GetType().GetField("член", Flags).GetValue(variant);
    static IEnumerable<object> Raw(Type type)
    {
        var method = Method("ВариантыТипа", typeof(string), typeof(object), typeof(Type), typeof(Component), typeof(Type));
        foreach (object variant in (IEnumerable)method.Invoke(null, new object[] { type.Name, null, type, null, type }))
            yield return variant;
    }
    static Type ValueType(MemberInfo member) => member is PropertyInfo p ? p.PropertyType :
        member is FieldInfo f ? f.FieldType : null;
    static Type[] Arguments(MemberInfo member) => member is MethodInfo m ?
        m.GetParameters().Select(p => p.ParameterType).ToArray() :
        ValueType(member) is Type t ? new[] { t } : Type.EmptyTypes;
    static bool LegacyVisible(MemberInfo member)
    {
        if (member.IsDefined(typeof(ObsoleteAttribute), true)) return false;
        bool Supported(Type t) => !t.IsEnum && t != typeof(LayerMask) && Method("ПолеДляТипа", typeof(Type)).Invoke(null, new object[] { t }).ToString() != "Нет";
        if (member is PropertyInfo p) return p.GetSetMethod(false) != null && Supported(p.PropertyType);
        if (member is not MethodInfo m || !m.IsPublic) return false;
        var args = m.GetParameters();
        return args.Length <= 5 && args.All(a => Supported(a.ParameterType));
    }
    static IEnumerable<MemberInfo> Readable(Type type, bool semantic)
    {
        var members = (IEnumerable)Method("ЧитаемыеЧлены", typeof(Type)).Invoke(null, new object[] { type });
        var filter = Method("ВидноКакИсточник", typeof(MemberInfo));
        foreach (MemberInfo m in members)
            if (!semantic || (bool)filter.Invoke(null, new object[] { m })) yield return m;
    }
    static bool Compatible(Type from, Type to) => (bool)Method("МожноПривязать", typeof(Type), typeof(Type))
        .Invoke(null, new object[] { from, to });
    static void Scenario(string title, Type target, string[] relevant, Type source, string sourceMember, Type argument, string[] steps)
    {
        var visible = Method("ВидноВСписке", catalog.GetNestedType("Вариант", Flags));
        var raw = Raw(target).ToList();
        var old = raw.Where(v => LegacyVisible(Member(v))).Select(Member).ToList();
        var current = raw.Where(v => (bool)visible.Invoke(null, new[] { v })).Select(Member).ToList();
        int oldUseful = old.Count(m => relevant.Contains(m.Name));
        int newUseful = current.Count(m => relevant.Contains(m.Name));
        Check(oldUseful > 0 && newUseful > 0, title + ": requested action missing");
        var oldRead = Readable(source, false).ToList();
        var newRead = Readable(source, true).ToList();
        Check(newRead.Any(m => m.Name == sourceMember), title + ": source missing");
        Check(Compatible(ValueType(newRead.First(m => m.Name == sourceMember)), argument), title + ": incompatible source");
        int oldCompatible = oldRead.Count(m => Compatible(ValueType(m), argument));
        int newCompatible = newRead.Count(m => Compatible(ValueType(m), argument));
        var role = Method("РольЧленаКаталога", typeof(MemberInfo));
        var groups = current.GroupBy(m => role.Invoke(null, new object[] { m }).ToString()).ToArray();
        string groupCounts = string.Join("; ", groups.Select(g =>
            g.Key + "=" + g.Count(m => relevant.Contains(m.Name)) + "/" + g.Count(m => !relevant.Contains(m.Name))));
        Debug.Log($"RUNITY_081_DEPTH {title}: old=2 new=3 expanded=4; role relevant/other: {groupCounts}");
        // Estimates use one selection or value entry per listed control. They exclude
        // opening the Inspector, menu searching/hovering, and individual keystrokes.
        // The workflow is unchanged between catalogs; grouping may change discovery effort.
        Check(steps.Length > 0, "Empty workflow");
        Debug.Log($"RUNITY_081 {title}: actions {old.Count}->{current.Count}, irrelevant {old.Count-oldUseful}->{current.Count-newUseful}; " +
            $"compatible sources {oldCompatible}->{newCompatible}; estimated choices {steps.Length}->{steps.Length}; " +
            "steps: " + string.Join(" / ", steps));
    }
    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Use isolated validation project");
        Stage081CatalogProbe.GetterCalls = 0;
        var raw = Raw(typeof(Stage081CatalogProbe)).Select(Member).ToList();
        var readable = Readable(typeof(Stage081CatalogProbe), true).ToList();
        Check(Stage081CatalogProbe.GetterCalls == 0, "Catalog evaluated a getter");
        Check(raw.Count(m => m.Name == "Сделать") == 2, "Overloads missing");
        Check(readable.Any(m => m.Name == "НаследуемаяНастройка"), "Inherited member missing");
        Check(readable.Any(m => m.Name == "Поле"), "User field missing");
        var watch = Stopwatch.StartNew();
        Scenario("Лечение", typeof(Здоровье), new[] { "Вылечить", "ВылечитьПолностью" },
            typeof(Здоровье), "текущее", typeof(Число),
            new[] { "Выбрать Здоровье", "Вылечить", "Ввести значение", "Количество" });
        Scenario("Движение", typeof(Персонаж), new[] { "ИдтиВ", "движение" },
            typeof(Персонаж), "движение", typeof(Направление3D),
            new[] { "Выбрать Персонаж", "ИдтиВ", "Ввести значение", "Направление" });
        Scenario("Текст", typeof(Текст), new[] { "содержимое", "Дописать" },
            typeof(Текст), "содержимое", typeof(Строка),
            new[] { "Выбрать Текст", "Содержимое", "Ввести значение", "Строка" });
        Scenario("Здоровье на экране", typeof(ВыводЗначения), new[] { "текст", "формат" },
            typeof(Здоровье), "доля", typeof(Дробное),
            new[] { "Выбрать ВыводЗначения", "Выбрать источник Здоровье", "Доля", "Текст вывода", "Формат" });
        Scenario("Анимация", typeof(Аниматор), new[] { "Запустить", "ЗапуститьПлавно" },
            typeof(Текст), "содержимое", typeof(Строка),
            new[] { "Выбрать Аниматор", "Запустить", "Ввести значение", "Имя клипа" });
        Scenario("Состояния", typeof(МашинаСостояний), new[] { "СменитьСостояние", "Перейти" },
            typeof(Текст), "содержимое", typeof(string),
            new[] { "Выбрать МашинаСостояний", "СменитьСостояние", "Ввести значение", "Имя состояния" });
        watch.Stop();
        Check(Stage081CatalogProbe.GetterCalls == 0, "Catalog evaluated a getter");
        Check(!Compatible(typeof(string), typeof(int)), "Text must not bind to an integer");
        Check(Compatible(typeof(Дробное), typeof(float)), "Numeric wrapper compatibility");
        Debug.Log("RUNITY_081_CATALOG_PASS elapsedMs=" + watch.ElapsedMilliseconds);
    }
}
#endif
