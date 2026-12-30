using System;
using System.Collections;
using System.IO;
using UnityEngine;
public class TouchPlay128 : MonoBehaviour
{
    const string Result = "D:/UnityProject/RunityTemp/Touch128PlayResult.txt";
    static int Count(Касание t) => (int)t.сколькоВнутри;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    IEnumerator Start()
    {
        IEnumerator run = Cases();
        while (true)
        {
            bool more = false;
            string error = null;
            try { more = run.MoveNext(); }
            catch (Exception e) { error = e.ToString(); }
            if (error != null) { File.WriteAllText(Result, "FAIL " + error); yield break; }
            if (!more) break;
            yield return run.Current;
        }
        File.WriteAllText(Result, "PASS native 3D/2D enter, mode transition, disable with overlapping bounds");
    }
    IEnumerator Cases()
    {
        for (int i = 0; i < 2; i++)
        {
            bool two = i == 1;
            var root = new GameObject("touch");
            var target = new GameObject("target");
            root.transform.position = new Vector3(i * 20, 0, 0);
            target.transform.position = root.transform.position + new Vector3(1.7f, 1.7f, 0);
            var a = new GameObject("actual"); a.transform.SetParent(root.transform, false);
            var b = new GameObject("bounds only"); b.transform.SetParent(root.transform, false);
            a.transform.localPosition = new Vector3(1.7f, 1.7f, 0);
            Component local;
            if (two)
            {
                root.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
                var rb = target.AddComponent<Rigidbody2D>(); rb.gravityScale = 0;
                var aa = a.AddComponent<CircleCollider2D>(); aa.radius = 1; aa.isTrigger = true; local = aa;
                var bb = b.AddComponent<CircleCollider2D>(); bb.radius = 1; bb.isTrigger = true;
                target.AddComponent<CircleCollider2D>().radius = .5f;
            }
            else
            {
                root.AddComponent<Rigidbody>().isKinematic = true;
                target.AddComponent<Rigidbody>().useGravity = false;
                var aa = a.AddComponent<SphereCollider>(); aa.radius = 1; aa.isTrigger = true; local = aa;
                var bb = b.AddComponent<SphereCollider>(); bb.radius = 1; bb.isTrigger = true;
                target.AddComponent<SphereCollider>().radius = .5f;
            }
            var touch = root.AddComponent<Касание>();
            touch.режимКонтакта = Касание.РежимКонтакта.ЛюбойКонтакт;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Check(Count(touch) == 1, "native enter " + two);
            touch.режимКонтакта = Касание.РежимКонтакта.ФизическоеСтолкновение;
            Check(Count(touch) == 0, "mode release " + two);
            touch.режимКонтакта = Касание.РежимКонтакта.ПересечениеЗоны;
            Check(Count(touch) == 1, "mode adopt " + two);
            if (two) ((Collider2D)local).enabled = false; else ((Collider)local).enabled = false;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return null;
            Check(Count(touch) == 0, "native disable " + two);
            Destroy(root); Destroy(target);
        }
    }
}
