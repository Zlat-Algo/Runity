#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEngine;

public static class Stage075EventTypes
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Use validation project.");
        var canBind = typeof(Событие).GetMethod("МожноПривязать", Flags);
        bool Accept(Type from, Type to) => (bool)canBind.Invoke(null, new object[] { from, to });
        Check(Accept(typeof(Sprite), typeof(UnityEngine.Object)), "Unity inheritance");
        Check(!Accept(typeof(Color), typeof(Sprite)), "Color is not a sprite");
        Check(Accept(typeof(Спрайт), typeof(Sprite)), "Runity sprite");
        Check(Accept(typeof(GameObject), typeof(Transform)), "Object component binding");
        Check(Accept(typeof(int), typeof(float)) && Accept(typeof(double), typeof(int)), "Numeric conversions");
        Check(!Accept(typeof(string), typeof(int)), "Text is not numeric");
        Check(Accept(typeof(UnityEngine.Object), typeof(Sprite)), "Dynamic base reference must be checked at invocation");
        var members = typeof(Событие).GetMethod("ЧитаемыеЧлены", Flags);
        var found = (System.Collections.Generic.IEnumerable<MemberInfo>)members.Invoke(null, new object[] { typeof(BoxCollider) });
        bool inherited = false;
        foreach (var member in found) if (member.Name == "enabled") inherited = true;
        Check(inherited, "Inherited readable property missing");
        var owner = new GameObject("Stage075");
        try
        {
            var body = owner.AddComponent<Rigidbody>();
            var source = new ИсточникЗначения();
            source.НазначитьДругой(body, typeof(Rigidbody).GetProperty("useGravity"));
            var binding = new ПривязкаАргументаСобытия { режим = РежимАргументаСобытия.ИзКомпонента, источник = source };
            var obtain = typeof(ПривязкаАргументаСобытия).GetMethod("Получить", BindingFlags.Instance | BindingFlags.NonPublic);
            Check((bool)obtain.Invoke(binding, new object[] { typeof(bool), owner }), "Dynamic participant read");
            bool rejected = false;
            try { obtain.Invoke(binding, new object[] { typeof(Sprite), owner }); }
            catch (TargetInvocationException e) when (e.InnerException is InvalidOperationException) { rejected = true; }
            Check(rejected, "Dynamic incompatible value must fail at invocation");
        }
        finally { UnityEngine.Object.DestroyImmediate(owner); }
        Debug.Log("RUNITY_075_EVENT_TYPES_PASS");
    }
}
#endif
