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

    static void CheckLegacyEvents()
    {
        var go = new GameObject("Legacy events");
        try
        {
            var actor = go.AddComponent<Stage040Derived>();
            foreach (string name in new[] { "LegacyOverride", "LegacyHidden", "Открыть", "LegacyOverload" })
            {
                var options = (IEnumerable)typeof(Событие).GetMethod("Варианты", Static | BindingFlags.Public)
                    .Invoke(null, new object[] { go });
                object option = options.Cast<object>().First(v =>
                    ((MemberInfo)v.GetType().GetField("член").GetValue(v)).Name == name);
                string label = (string)option.GetType().GetField("название").GetValue(option);
                var legacy = new Событие { объект = go, компонент = label, _int = 1, _string = "x" };
                var catalogCheck = typeof(Событие).GetMethod("ЕстьВДинамическомКаталоге", BindingFlags.Instance | BindingFlags.NonPublic);
                Check((bool)catalogCheck.Invoke(legacy, null), "legacy catalog " + name);
                int before = actor.вызовы;
                legacy.Вызвать();
                Check(actor.вызовы == before + 1, "legacy " + name);
            }
            go.AddComponent<Stage040Derived>();
            var options2 = (IEnumerable)typeof(Событие).GetMethod("Варианты", Static | BindingFlags.Public)
                .Invoke(null, new object[] { go });
            object first = options2.Cast<object>().First(v =>
                ((MemberInfo)v.GetType().GetField("член").GetValue(v)).Name == "LegacyOverride");
            var ambiguous = new Событие { объект = go, компонент = (string)first.GetType().GetField("название").GetValue(first) };
            object[] args = { go, false, null, null, null };
            bool resolved = (bool)typeof(Событие).GetMethod("ПопробоватьНайти", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(ambiguous, args);
            Check(!resolved && args[3] != null, "duplicate components remain ambiguous");
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    static void CheckUserData(Type collector)
    {
        var inspect = collector.GetMethod("ПроверитьОбъект", Static);
        var members = (System.Collections.Generic.HashSet<MemberInfo>)collector.GetField("члены", Static).GetValue(null);
        var go = new GameObject("Stage051 sources");
        var asset = ScriptableObject.CreateInstance<Systems.Gameplay.SourceAsset>();
        try
        {
            var actor = go.AddComponent<Stage052Actor>();
            var component = go.AddComponent<Systems.Gameplay.SourceComponent>();
            var fieldSource = new ИсточникЗначения();
            fieldSource.Назначить(actor, "seed");
            var propertySource = new ИсточникЗначения();
            propertySource.Назначить(actor, "Score");
            component.data = new Systems.Gameplay.SourceContainer {
                entries = new[] { new Systems.Gameplay.NestedSource { source = fieldSource } }
            };
            component.asset = asset;
            asset.data = new Systems.Gameplay.NestedSource { source = propertySource };
            members.Clear();
            inspect.Invoke(null, new object[] { component });
            Check(members.Contains(typeof(Stage052Actor).GetField("seed")), "nested Systems namespace structure");
            Check(members.Contains(typeof(Stage052Actor).GetProperty("Score")), "linked ScriptableObject");
            members.Clear();
            inspect.Invoke(null, new object[] { asset });
            Check(members.Contains(typeof(Stage052Actor).GetProperty("Score")), "standalone ScriptableObject");
        }
        finally
        {
            members.Clear();
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(asset);
        }
    }

    public static void Run()
    {
        CheckLegacyEvents();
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
        CheckUserData(collector);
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
