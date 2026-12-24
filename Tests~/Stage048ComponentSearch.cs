// Copy to Assets/Editor in a verification project under RunityTemp.
// Run with -executeMethod Stage048ComponentSearch.Run.
using System;
using System.Linq;
using Runity.ComponentSearch;
using UnityEditor;
using UnityEngine;

public static class Stage048ComponentSearch
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static void First(string query, Type type)
    {
        var found = ComponentSearch.Find(ComponentCatalog.Entries, query);
        Check(found.Count > 0 && found[0].Type == type, query + ": expected " + type.Name +
            ", got " + string.Join(", ", found.Select(e => e.Type.Name)));
    }

    public static void Run()
    {
        if (!Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new Exception("Use a separate verification project in RunityTemp.");

        var entries = ComponentCatalog.Entries;
        Check(entries.Count >= 100, "Incomplete catalog: " + entries.Count);
        Check(entries.Select(e => e.Type).Distinct().Count() == entries.Count, "Duplicate types");
        Check(entries.All(e => !e.Type.IsAbstract && !e.Type.ContainsGenericParameters &&
            !string.IsNullOrEmpty(e.Description) && !string.IsNullOrEmpty(e.Name)), "Invalid entry");
        Check(entries.All(e => !string.IsNullOrEmpty(((AddComponentMenu)Attribute.GetCustomAttribute(
            e.Type, typeof(AddComponentMenu), false))?.componentMenu?.Trim())), "Hidden component");
        Check(entries.Any(e => e.Type.Name == "СетевойЧат"), "Network component missing");

        First("персонаж не падает", typeof(Персонаж));
        First("как сделать чтобы персонаж не падал", typeof(Персонаж));
        First("открыть дверь", typeof(ПлавноеДвижение));
        First("показать здоровье", typeof(ОтображениеЗначения));
        First("показать здоровье игрока", typeof(ОтображениеЗначения));
        First("  ЗДОРОВЬЕ  ", typeof(Здоровье));
        First("ПлавноеДвижение", typeof(ПлавноеДвижение));
        First("плавное движение", typeof(ПлавноеДвижение));
        First("показать здор", typeof(ОтображениеЗначения));
        Check(ComponentSearch.Find(entries, "показать здоровье").Count == 1, "Extra results for exact task");
        Check(ComponentSearch.Find(entries, "открыть дверь").Count == 1, "Extra results for exact task");
        Check(ComponentSearch.Find(entries, "несуществующий механизм 12345").Count == 0, "Unrelated results");
        Check(ComponentSearch.Find(entries, "персонаж не телепортируется").Count == 0, "Negation ignored");
        Check(ComponentSearch.Find(entries, "дверь").Any(e => e.Type == typeof(Шарнир)), "Hinge hidden for broad query");
        Check(ComponentSearch.Find(entries, "писать в сетевой чат").Any(e => e.Type.Name == "СетевойЧат"), "Network search");

        var sample = new[] {
            new ComponentEntry(typeof(Персонаж), "Персонаж", "Движение", "Ходит по земле", "", new[] { "игрок" }),
            new ComponentEntry(typeof(Здоровье), "Здоровье", "Бой", "Хранит здоровье", "", new[] { "очки жизни" })
        };
        Check(ComponentSearch.Find(sample, "ходит по земле").Single().Type == typeof(Персонаж), "Description search");
        Check(ComponentSearch.Find(sample, "очки жизни").Single().Type == typeof(Здоровье), "Alias search");
        Check(ComponentSearch.Find(sample, "движение").Single().Type == typeof(Персонаж), "Category search");
        Check(ComponentSearch.Find(sample, "п").First().Type == typeof(Персонаж), "One-letter prefix");
        Check(ComponentSearch.Find(sample, "ЗД").First().Type == typeof(Здоровье), "Case-insensitive short prefix");
        Check(ComponentSearch.Find(sample, "ро").Any(e => e.Type == typeof(Здоровье)), "Short internal match");
        Check(ComponentSearch.Find(sample, "и").Count > 0, "One-letter stopword still searches");
        Check(ComponentSearch.Find(sample, " ").Count == sample.Length, "Empty query lists catalog");

        var firstKey = ComponentSearchWindow.KeyboardResult(KeyCode.Return, 1, 3, false, true);
        Check(firstKey.add && firstKey.index == 0, "Enter adds first result");
        var down = ComponentSearchWindow.KeyboardResult(KeyCode.DownArrow, 0, 3, false, true);
        var enter = ComponentSearchWindow.KeyboardResult(KeyCode.KeypadEnter, down.index, 3, down.moved, true);
        Check(down.moved && enter.add && enter.index == 1, "Arrow selection and Enter");
        Check(!ComponentSearchWindow.KeyboardResult(KeyCode.Return, 0, 0, false, true).add, "Empty results");
        Check(!ComponentSearchWindow.KeyboardResult(KeyCode.Return, 0, 3, false, false).add, "Empty query");
        Check(ComponentSearchWindow.KeyboardResult(KeyCode.UpArrow, 0, 3, true, true).index == 0, "Arrow bounds");
        var selection = new ComponentResultSelection();
        selection.Reset(3, true);
        Check(selection.Index == 0 && selection.HandleKey(KeyCode.Return, 3).add, "Search then Enter");
        selection.Select(2, 3);
        Check(selection.HandleKey(KeyCode.Return, 3).add && selection.Index == 2, "Click then Enter");
        Check(selection.HandleKey(KeyCode.UpArrow, 3).moved && selection.Index == 1, "Arrow after click");
        Check(selection.HandleKey(KeyCode.KeypadEnter, 3).add && selection.Index == 1, "Arrow then Enter");
        selection.Reset(2, true);
        Check(selection.Index == 0 && selection.HandleKey(KeyCode.Return, 2).add, "New query resets selection");
        selection.Reset(3, false);
        Check(!selection.HandleKey(KeyCode.Return, 3).add, "No selection");
        selection.Select(1, 3);
        Check(selection.HandleKey(KeyCode.Return, 3).add && selection.Index == 1, "Click without query");

        GameObject a = new GameObject("Проверка поиска A"), b = new GameObject("Проверка поиска B");
        var previous = Selection.objects;
        try
        {
            Selection.objects = new UnityEngine.Object[] { a, b };
            Check(ComponentSearchWindow.SceneSelection().Length == 2, "Multi-selection");
            var first = ComponentSearchWindow.Add(typeof(ПлавноеДвижение), new[] { a, b, a });
            Check(first.added == 2 && first.failed == 0, "Add to multiple objects");
            Check(a.GetComponent<ПлавноеДвижение>() != null && b.GetComponent<ПлавноеДвижение>() != null, "Components absent");
            var second = ComponentSearchWindow.Add(typeof(ПлавноеДвижение), new[] { a, b });
            Check(second.added == 0 && second.skipped == 2, "Duplicate restriction");
            Undo.PerformUndo();
            Check(a.GetComponent<ПлавноеДвижение>() == null && b.GetComponent<ПлавноеДвижение>() == null, "Grouped Undo");
            Undo.PerformRedo();
            Check(a.GetComponent<ПлавноеДвижение>() != null && b.GetComponent<ПлавноеДвижение>() != null, "Redo");
        }
        finally
        {
            Selection.objects = previous;
            UnityEngine.Object.DestroyImmediate(a);
            UnityEngine.Object.DestroyImmediate(b);
        }
        Debug.Log("STAGE048 PASS, entries=" + entries.Count);
    }
}
