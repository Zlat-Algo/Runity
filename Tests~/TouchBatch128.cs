using System;
using System.Reflection;
using System.Diagnostics;
using UnityEngine;
public static class TouchBatch128
{
    static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Call(Касание t, string method, params object[] args) =>
        typeof(Касание).GetMethod(method, Flags).Invoke(t, args);
    static int Count(Касание t) =>
        ((System.Collections.ICollection)typeof(Касание).GetField("внутриОбъекты", Flags).GetValue(t)).Count;
    static void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
    static void Test(bool two)
    {
        var root = new GameObject("touch");
        var target = new GameObject("target");
        try
        {
            if (two) { var rb = root.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic; }
            else { var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; }
            var touch = root.AddComponent<Касание>();
            var a = new GameObject("actual"); a.transform.SetParent(root.transform, false);
            var b = new GameObject("bounds only"); b.transform.SetParent(root.transform, false);
            a.transform.localPosition = new Vector3(1.7f, 1.7f, 0);
            Collider c3 = null; Collider2D c2 = null;
            Component local;
            if (two)
            {
                var aa = a.AddComponent<CircleCollider2D>(); aa.radius = 1; aa.isTrigger = true; local = aa;
                var bb = b.AddComponent<CircleCollider2D>(); bb.radius = 1; bb.isTrigger = true;
                var target2 = target.AddComponent<CircleCollider2D>(); target2.radius = .5f; c2 = target2;
            }
            else
            {
                var aa = a.AddComponent<SphereCollider>(); aa.radius = 1; aa.isTrigger = true; local = aa;
                var bb = b.AddComponent<SphereCollider>(); bb.radius = 1; bb.isTrigger = true;
                var target3 = target.AddComponent<SphereCollider>(); target3.radius = .5f; c3 = target3;
            }
            target.transform.position = new Vector3(1.7f, 1.7f, 0);
            Physics.SyncTransforms(); Physics2D.SyncTransforms();
            var remote = (Component)c3 ?? c2;
            Call(touch, "НачалоКонтакта", remote, true, null);
            Assert(Count(touch) == 1, "initial contact");
            if (two) ((Collider2D)local).enabled = false; else ((Collider)local).enabled = false;
            Physics.SyncTransforms(); Physics2D.SyncTransforms();
            Assert(two ? ((Collider2D)local).bounds.size == Vector3.zero : ((Collider)local).bounds.size == Vector3.zero, "disabled bounds");
            Call(touch, "Update");
            Assert(Count(touch) == 0, "AABB false contact remains");
            UnityEngine.Debug.Log("TOUCH128_PASS compound " + (two ? "2D" : "3D"));
        }
        finally { UnityEngine.Object.DestroyImmediate(root); UnityEngine.Object.DestroyImmediate(target); }
    }
    static void Mode()
    {
        var root = new GameObject("mode");
        var other = new GameObject("other");
        try
        {
            var t = root.AddComponent<Касание>();
            var c = other.AddComponent<BoxCollider>();
            t.режимКонтакта = Касание.РежимКонтакта.ПересечениеЗоны;
            Call(t, "НачалоКонтакта", c, false, null);
            Assert(Count(t) == 0, "collision should be ignored");
            t.режимКонтакта = Касание.РежимКонтакта.ФизическоеСтолкновение;
            Assert(Count(t) == 1, "mode must adopt existing collision");
            t.режимКонтакта = Касание.РежимКонтакта.ПересечениеЗоны;
            Assert(Count(t) == 0, "mode must release collision");
            UnityEngine.Debug.Log("TOUCH128_PASS mode transition");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); UnityEngine.Object.DestroyImmediate(other); }
    }
    static void Cost()
    {
        var root = new GameObject("cost");
        var targets = new System.Collections.Generic.List<GameObject>();
        try
        {
            root.AddComponent<SphereCollider>().isTrigger = true;
            var t = root.AddComponent<Касание>();
            for (int i = 0; i < 100; i++)
            {
                var g = new GameObject("target");
                targets.Add(g);
                var c = g.AddComponent<SphereCollider>();
                Call(t, "НачалоКонтакта", c, true, null);
            }
            Physics.SyncTransforms();
            var update = (Action)Delegate.CreateDelegate(typeof(Action), t, typeof(Касание).GetMethod("Update", Flags));
            update();
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < 100; i++) update();
            watch.Stop();
            UnityEngine.Debug.Log("TOUCH128_COST 100 contacts, 100 updates ms=" + watch.Elapsed.TotalMilliseconds);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            foreach (var g in targets) UnityEngine.Object.DestroyImmediate(g);
        }
    }
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("RunityTemp")) throw new Exception("isolated batch only");
        Test(false); Test(true); Mode(); Cost();
        UnityEngine.Debug.Log("TOUCH128_SUMMARY PASS");
    }
}
