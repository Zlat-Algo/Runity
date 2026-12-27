#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class Stage127PlayMode
{
    const string Key = "Runity127PlayModeTest";
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static Stage127PlayMode() => EditorApplication.playModeStateChanged += Changed;

    public static void Begin()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new Exception("Use an isolated validation project.");
        SessionState.SetInt(Key, 1);
        EditorApplication.EnterPlaymode();
    }

    static void Check(bool value, string message) { if (!value) throw new Exception(message); }

    static void Changed(PlayModeStateChange state)
    {
        if (SessionState.GetInt(Key, 0) == 0) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            try { Scenario(); SessionState.SetInt(Key, 2); Debug.Log("PASS Stage127PlayMode"); }
            catch (Exception e) { SessionState.SetInt(Key, 3); Debug.LogException(e); }
            EditorApplication.ExitPlaymode();
        }
        else if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetInt(Key, 0) >= 2)
        {
            int result = SessionState.GetInt(Key, 0);
            SessionState.EraseInt(Key);
            EditorApplication.Exit(result == 2 ? 0 : 1);
        }
    }

    static void Scenario()
    {
        var actor = new GameObject("Actor");
        var ui = new GameObject("Health slider", typeof(RectTransform), typeof(CanvasRenderer));
        try
        {
            var movement = actor.AddComponent<Персонаж>();
            var run = actor.AddComponent<Бег>();
            movement.скорость = 5;
            // Inject the held input for this test without requiring a physical keyboard.
            _ = Управление.ускорениеУдерживается;
            typeof(Управление).GetField("_ускорениеУдерживается", Flags).SetValue(null, (Флажок)true);
            typeof(Бег).GetMethod("Update", Flags).Invoke(run, null);
            Check(Mathf.Approximately(movement.целеваяСкорость, 7), "Run starts.");
            movement.скорость = 9;
            Check(Mathf.Approximately(movement.целеваяСкорость, 11), "Base speed changes during run.");
            run.enabled = false;
            Check(Mathf.Approximately(movement.целеваяСкорость, 9), "Run removes only its addition.");

            var health = actor.AddComponent<Здоровье>();
            health.действиеПриПотереЗдоровья = ДействиеПриПотереЗдоровья.УказанноеДействие;
            health.максимальное = 100;
            health.текущее = 80;
            var counter = actor.AddComponent<Счётчик>();
            var t = typeof(Событие);
            var variantType = t.GetNestedType("Вариант", Flags);
            var variants = (IEnumerable)t.GetMethod("Варианты", Flags).Invoke(null, new object[] { actor });
            bool bound = false;
            foreach (object v in variants)
            {
                var member = (MemberInfo)variantType.GetField("член", Flags).GetValue(v);
                var owner = (Component)variantType.GetField("владелец", Flags).GetValue(v);
                if (owner != counter || member is not MethodInfo m || m.Name != "Прибавить" || m.GetParameters().Length != 0) continue;
                var signature = (string)t.GetMethod("Подпись", Flags, null, new[] { variantType }, null).Invoke(null, new[] { v });
                var name = (string)t.GetMethod("ИмяТипа", Flags, null, new[] { typeof(Type) }, null).Invoke(null, new object[] { typeof(Счётчик) });
                var action = new Событие { объект = actor, компонентЦели = counter, сигнатура = signature, типЦели = name };
                typeof(Здоровье).GetField("_приИзмененииЗдоровья", Flags).SetValue(health,
                    new События { события = new List<Событие> { action } });
                bound = true;
                break;
            }
            Check(bound, "Health event binding.");
            counter.значение = 0;
            var slider = ui.AddComponent<Slider>();
            var wrapper = ui.AddComponent<Слайдер>();
            wrapper.УстановитьБезСобытия(80);
            slider.maxValue = 100;
            wrapper.УстановитьБезСобытия(80);
            slider.onValueChanged.AddListener(v => health.текущее = Mathf.RoundToInt(v));
            slider.value = 50;
            Check(health.текущее == 50 && (int)counter.значение == 1, "UI changes health once.");
            health.текущее = 50;
            wrapper.УстановитьБезСобытия(50);
            Check((int)counter.значение == 1, "Unchanged value and silent UI do not notify.");
            health.максимальное = 40;
            Check(health.текущее == 40 && (int)counter.значение == 2, "Clamp emits one change.");
        }
        finally { UnityEngine.Object.Destroy(actor); UnityEngine.Object.Destroy(ui); }
    }
}
#endif
