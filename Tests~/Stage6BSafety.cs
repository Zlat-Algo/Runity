#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage6BSafety
{
    static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    static object Call(object instance, string name, params object[] args) =>
        instance.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(instance, args);

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Use an isolated validation project.");
        var zoneRoot = new GameObject("Zero zone");
        var victim = new GameObject("Victim");
        var blinkRoot = new GameObject("Blink");
        try
        {
            var zone = zoneRoot.AddComponent<ЗонаЗдоровья>();
            Call(zone, "Awake");
            var touch = zoneRoot.GetComponent<Касание>();
            var health = victim.AddComponent<Здоровье>();
            zone.изменение = 0;
            var inside = (List<GameObject>)typeof(Касание).GetField("внутриОбъекты",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(touch);
            inside.Add(victim);
            Call(zone, "Update");
            Check(zone.цель == null && (int)zone.сколькоЦелей == 0,
                "Zero health change must not affect a target or start a timer.");

            var renderer = blinkRoot.AddComponent<SpriteRenderer>();
            var hidden = new GameObject("Hidden");
            hidden.transform.SetParent(blinkRoot.transform);
            var hiddenRenderer = hidden.AddComponent<SpriteRenderer>();
            hiddenRenderer.enabled = false;
            var group = blinkRoot.AddComponent<CanvasGroup>();
            group.alpha = 0.35f;
            var protectedHealth = blinkRoot.AddComponent<Здоровье>();
            protectedHealth.бессмертие = false;
            var blink = blinkRoot.AddComponent<Мигание>();
            blink.бессмертиеВоВремяМигания = true;
            var routine = (IEnumerator)Call(blink, "Мигать", 10f);
            Check(routine.MoveNext(), "Blink should start.");
            Check(protectedHealth.бессмертие, "Blink should protect health.");
            Call(blink, "OnDisable");
            Check(renderer.enabled && !hiddenRenderer.enabled && Mathf.Approximately(group.alpha, 0.35f)
                && !protectedHealth.бессмертие && !blink.мигает, "Blink must restore original state on disable.");
            Call(blink, "OnDisable");
            Check(!protectedHealth.бессмертие, "Repeated disable must remain safe.");
            Debug.Log("RUNITY_STAGE6B_SAFETY_PASS");
        }
        finally
        {
            Object.DestroyImmediate(zoneRoot);
            Object.DestroyImmediate(victim);
            Object.DestroyImmediate(blinkRoot);
        }
    }
}
#endif
