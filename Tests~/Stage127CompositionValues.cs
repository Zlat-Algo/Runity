#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

public static class Stage127CompositionValues
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Stage127 composition: " + message);
    }

    // Run in an isolated Unity batch project.
    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"), "isolated project required");
        var go = new GameObject("Composition");
        var ui = new GameObject("UI", typeof(RectTransform), typeof(CanvasRenderer));
        var toggleObject = new GameObject("Toggle", typeof(RectTransform), typeof(CanvasRenderer));
        try
        {
            var scale = go.AddComponent<Масштабирование>();
            scale.Запустить();
            var elapsed = typeof(ПлавноеИзменение).GetField("время", BindingFlags.Instance | BindingFlags.NonPublic);
            elapsed.SetValue(scale, .5f);
            scale.Остановить();
            Check(!scale.идёт, "scale stopped");
            scale.Продолжить();
            Check(scale.идёт, "scale resumed");
            Check((float)elapsed.GetValue(scale) == .5f, "scale progress retained");
            scale.ВернутьВНачало();
            scale.Продолжить();
            Check(!scale.идёт, "reset clears resumable state");

            var patrol = go.AddComponent<Патрулирование>();
            patrol.точки = new System.Collections.Generic.List<Transform> { go.transform };
            patrol.НачатьМаршрутЗаново();
            Check(patrol.идёт, "patrol started");
            patrol.Остановить();
            patrol.пауза = false;
            Check(patrol.остановлен && !patrol.идёт, "stop retains route");
            patrol.Продолжить();
            Check(!patrol.остановлен && patrol.идёт && (int)patrol.номерТочки == 0, "patrol resumed");

            var timer = go.AddComponent<Таймер>();
            timer.Запустить();
            typeof(Таймер).GetProperty("прошло").SetValue(timer, new Дробное(3));
            timer.Остановить();
            Check(!timer.идёт && (float)timer.прошло == 3, "timer stopped without reset");
            timer.Продолжить();
            Check(timer.идёт && (float)timer.прошло == 3, "timer resumed");

            var watch = go.AddComponent<Секундомер>();
            watch.Запустить();
            typeof(Секундомер).GetProperty("прошло").SetValue(watch, new Дробное(2));
            watch.Круг();
            watch.Остановить();
            watch.Продолжить();
            Check(watch.идёт && (float)watch.прошло == 2, "stopwatch resumed");
            watch.Сбросить();
            Check(!watch.идёт && watch.круги.Count == 0 && (float)watch.прошло == 0, "stopwatch reset");

            var slider = ui.AddComponent<Slider>();
            var wrapper = ui.AddComponent<Слайдер>();
            var toggle = toggleObject.AddComponent<Toggle>();
            var toggleWrapper = toggleObject.AddComponent<Галочка>();
            int sliderEvents = 0, toggleEvents = 0;
            slider.onValueChanged.AddListener(_ => sliderEvents++);
            toggle.onValueChanged.AddListener(_ => toggleEvents++);
            wrapper.УстановитьБезСобытия(.5f);
            toggleWrapper.УстановитьБезСобытия(true);
            Check(Mathf.Approximately(slider.value, .5f) && toggle.isOn, "silent UI values");
            Check(sliderEvents == 0 && toggleEvents == 0, "silent UI notifications");
            wrapper.значение = .8f;
            toggleWrapper.включена = false;
            Check(sliderEvents == 1 && toggleEvents == 1, "normal UI notifications");
            Debug.Log("RUNITY_127_COMPOSITION_VALUES_PASS");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(ui);
            UnityEngine.Object.DestroyImmediate(toggleObject);
        }
    }
}
#endif
