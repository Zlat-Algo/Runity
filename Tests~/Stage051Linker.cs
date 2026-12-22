#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;

public static class Stage051Linker
{
    const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Stage051: " + message);
    }

    public static void Run()
    {
        Type nested = typeof(Stage051Outer.NestedComponent);
        Check(nested.Assembly.GetName().Name == "UnityGameplay", "fixture assembly");
        var system = typeof(Событие).GetMethod("СистемнаяСборка", Static);
        Check(system != null && !(bool)system.Invoke(null, new object[] { nested.Assembly }), "user assembly");
        Check((bool)system.Invoke(null, new object[] { typeof(MonoBehaviour).Assembly }), "Unity assembly");

        var catalog = typeof(Событие).GetMethod("ВариантыПоТипам", Static);
        Check(catalog != null, "catalog");
        bool found = false, inheritedAction = false, inheritedProperty = false;
        foreach (object option in (IEnumerable)catalog.Invoke(null, null))
        {
            var target = (Type)option.GetType().GetField("типЦели").GetValue(option);
            if (target != nested) continue;
            found = true;
            var member = (MemberInfo)option.GetType().GetField("член").GetValue(option);
            if (member.DeclaringType != typeof(Stage051Outer.NestedBase)) continue;
            inheritedAction |= member.Name == "InheritedAction";
            inheritedProperty |= member.Name == "InheritedValue";
        }
        Check(found, "nested component in event catalog");
        Check(inheritedAction && inheritedProperty, "inherited user actions and properties");

        Type collector = typeof(Событие).Assembly.GetType("СохранениеИсточниковПередСборкой", true);
        var create = collector.GetMethod("СоздатьLinkXml", Static);
        Check(create != null, "XML generator");
        var selected = nested.GetMethod("Act", new[] { typeof(int) });
        var nestedArgument = nested.GetMethod("Act", new[] { typeof(Stage051Outer.NestedValue) });
        var members = new MemberInfo[] { selected, selected, nestedArgument,
            nested.GetField("value"), nested.GetProperty("Value") };
        var xml = (System.Xml.Linq.XElement)create.Invoke(null, new object[] { members });
        var assembly = xml.Elements("assembly").Single(e => (string)e.Attribute("fullname") == "UnityGameplay");
        var type = assembly.Elements("type").Single(e => (string)e.Attribute("fullname") == "Stage051Outer/NestedComponent");
        var signatures = type.Elements("method").Select(e => (string)e.Attribute("signature")).ToArray();
        Check(signatures.Length == 2 && signatures.Contains("System.Void Act(System.Int32)")
            && signatures.Contains("System.Void Act(Stage051Outer/NestedValue)")
            && !signatures.Contains("System.Void Act(System.String)"), "exact overloads and nested parameter");
        Check(type.Elements("field").Any(e => (string)e.Attribute("name") == "value")
            && type.Elements("property").Any(e => (string)e.Attribute("name") == "Value"), "field and property");
        Debug.Log("RUNITY_STAGE051_LINKER_PASS");
    }
}
#endif
