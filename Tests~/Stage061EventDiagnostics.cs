#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

public static class Stage061EventDiagnostics
{
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Use a validation project.");
        var owner = new GameObject("Stage061 Lake");
        var messages = new List<string>();
        void Capture(string message, string stack, LogType type)
        {
            if (type == LogType.Warning && message.Contains("Не удалось проверить условие события")) messages.Add(message);
        }
        Application.logMessageReceived += Capture;
        try
        {
            var condition = new УсловиеСобытия();
            var item = new Событие { логика = new ЛогикаСобытия { условие = condition } };
            var list = new События { события = new List<Событие> { item } };
            list.ВызватьИз(owner.transform, "При погружении");
            Check(messages.Count == 0, "An empty default action emitted a warning.");
            item.компонент = "Configured action";
            list.события[0] = item;
            list.ВызватьИз(owner.transform, "При погружении");
            list.ВызватьИз(owner.transform, "При погружении");
            Check(messages.Count == 1 && messages[0].Contains("Stage061 Lake") && messages[0].Contains("Transform")
                && messages[0].Contains("При погружении") && messages[0].Contains("Действие 1")
                && messages[0].Contains("Левое значение"), "Missing or repeated diagnostic context.");
            condition.левый = new ОперандУсловияСобытия { вид = ВидОперандаУсловия.Число, число = 1 };
            list.ВызватьИз(owner.transform, "При погружении"); // False comparison, no action is invoked.
            condition.левый = new ОперандУсловияСобытия();
            list.ВызватьИз(owner.transform, "При погружении");
            Check(messages.Count == 2, "A recurring failure after recovery was hidden.");
            var group = new УсловиеСобытия { вид = ВидУсловияСобытия.И, условия = new List<УсловиеСобытия> { condition } };
            Check(!group.Проверить(null, out _, out string error) && error.Contains("Условие 1")
                && error.Contains("Левое значение"), "Nested error location was lost.");
            Debug.Log("RUNITY_STAGE061_EVENT_DIAGNOSTICS_PASS");
        }
        finally { Application.logMessageReceived -= Capture; UnityEngine.Object.DestroyImmediate(owner); }
    }
}
#endif
