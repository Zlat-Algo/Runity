#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Runity.ComponentSearch;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage058EventSearch
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }

    public static void Run()
    {
        var catalogMethod = typeof(Событие).GetMethod("ВариантыПоТипам", Flags);
        object catalog = catalogMethod.Invoke(null, null);
        object Find(Type target)
        {
            foreach (object v in (IEnumerable)catalog)
            {
                var t = v.GetType();
                if ((Type)t.GetField("типЦели").GetValue(v) == target &&
                    ((MemberInfo)t.GetField("член").GetValue(v)).Name == "Действие")
                    return v;
            }
            throw new Exception("Action missing from catalog.");
        }
        object baseAction = Find(typeof(Stage058EventBase)), derived = Find(typeof(Stage058EventDerived));
        string Label(object v) => (string)v.GetType().GetField("название").GetValue(v);
        var signed = new Событие
        {
            сДругим = true, компонент = Label(baseAction),
            сигнатура = (string)typeof(Событие).GetMethod("Подпись", Flags).Invoke(null, new[] { baseAction }),
            типЦели = (string)typeof(Событие).GetMethod("ИмяТипа", Flags).Invoke(null, new object[] { typeof(Stage058EventBase) })
        };
        var drawer = typeof(Событие).Assembly.GetType("СобытиеDrawer");
        var select = drawer.GetMethod("НайтиВыбор", Flags);
        bool Selected(Событие e)
        {
            object[] args = { e, catalog, null };
            return (bool)select.Invoke(null, args);
        }
        Check(Selected(signed), "Signed base action became ambiguous in catalog.");
        var legacy = new Событие { сДругим = true, компонент = Label(derived) };
        Check(Selected(legacy), "Legacy override became ambiguous in inspector.");
        var go = new GameObject("Stage058");
        try
        {
            var f = go.AddComponent<Stage058EventDerived>();
            f.события = new События { события = new List<Событие> { legacy } };
            Check(!ДиагностикаRunity.Проверить(f).Any(p => p.причина.Contains("Старое динамическое")),
                "Valid legacy action was diagnosed as missing.");
            legacy.компонент = Label(derived).Replace("Действие", "Отсутствует");
            f.события = new События { события = new List<Событие> { legacy } };
            Check(ДиагностикаRunity.Проверить(f).Any(p => p.причина.Contains("Старое динамическое")),
                "Missing legacy action was not diagnosed.");
        }
        finally { Object.DestroyImmediate(go); }

        var hit = typeof(ComponentSearchWindow).GetMethod("RowHit", Flags);
        bool Hit(EventType type, int button, Rect rect, Vector2 p) =>
            (bool)hit.Invoke(null, new object[] { type, button, rect, p });
        var row = new Rect(0, 40, 200, 55);
        Check(Hit(EventType.MouseDown, 0, row, new Vector2(150, 85)) &&
            !Hit(EventType.MouseDown, 1, row, new Vector2(150, 85)) &&
            !Hit(EventType.MouseDown, 0, row, new Vector2(150, 105)) &&
            !Hit(EventType.Repaint, 0, row, new Vector2(150, 85)), "Row hit testing.");
        var selection = new ComponentResultSelection();
        selection.Reset(3, true); selection.Select(2, 3);
        Check(selection.HandleKey(KeyCode.Return, 3).add && selection.Index == 2, "Click then Enter.");

        var evict = typeof(Событие).GetMethod("ОсвободитьЧастьКэша", Flags).MakeGenericMethod(typeof(int), typeof(int));
        var cache = Enumerable.Range(0, 512).ToDictionary(i => i);
        evict.Invoke(null, new object[] { cache });
        Check(cache.Count > 0 && cache.Count < 512, "Cache eviction cleared all entries or retained all.");
    }
}
#endif
