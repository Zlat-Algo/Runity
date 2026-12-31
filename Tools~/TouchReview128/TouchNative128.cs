using System;
using System.Collections;
using System.IO;
using UnityEngine;
public class TouchNative128 : MonoBehaviour
{
    const string Result = "D:/UnityProject/RunityTemp/TouchNative128Result.txt";
    static int Count(Касание t) => (int)t.сколькоВнутри;
    IEnumerator Start()
    {
        foreach (bool two in new[]{false,true})
        {
            IEnumerator test = Cases(two);
            while (true)
            {
                bool more = false;
                string error = null;
                try { more = test.MoveNext(); } catch(Exception e) { error = e.ToString(); }
                if(error != null) { File.AppendAllText(Result, "FAIL " + two + " " + error + "\n"); break; }
                if(!more) break;
                yield return test.Current;
            }
        }
        File.AppendAllText(Result, "DONE\n");
    }
    IEnumerator Cases(bool two)
    {
        var root = new GameObject("touch");
        var target = new GameObject("target");
        var a = new GameObject("active");
        var b = new GameObject("ignored");
        a.transform.SetParent(root.transform, false);
        b.transform.SetParent(root.transform, false);
        Component ca, cb, remote;
        if(two)
        {
            root.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            target.AddComponent<Rigidbody2D>().gravityScale = 0;
            var aa=a.AddComponent<CircleCollider2D>(); aa.isTrigger=true; ca=aa;
            var bb=b.AddComponent<CircleCollider2D>(); bb.isTrigger=true; cb=bb;
            var rr=target.AddComponent<CircleCollider2D>(); remote=rr;
            Physics2D.IgnoreCollision(bb,rr,true);
        }
        else
        {
            root.AddComponent<Rigidbody>().isKinematic=true;
            target.AddComponent<Rigidbody>().useGravity=false;
            var aa=a.AddComponent<SphereCollider>(); aa.isTrigger=true; ca=aa;
            var bb=b.AddComponent<SphereCollider>(); bb.isTrigger=true; cb=bb;
            var rr=target.AddComponent<SphereCollider>(); remote=rr;
            Physics.IgnoreCollision(bb,rr,true);
        }
        var touch=root.AddComponent<Касание>();
        touch.режимКонтакта=Касание.РежимКонтакта.ЛюбойКонтакт;
        for(int i=0;i<4;i++) yield return new WaitForFixedUpdate();
        yield return null;
        File.AppendAllText(Result, "initial " + two + " count=" + Count(touch) + "\n");
        if(two) ((Collider2D)ca).enabled=false; else ((Collider)ca).enabled=false;
        for(int i=0;i<4;i++) yield return new WaitForFixedUpdate();
        yield return null;
        File.AppendAllText(Result, "disable active while ignored overlaps " + two + " count=" + Count(touch) + "\n");
        if(two) ((Collider2D)ca).enabled=true; else ((Collider)ca).enabled=true;
        for(int i=0;i<4;i++) yield return new WaitForFixedUpdate();
        yield return null;
        File.AppendAllText(Result, "reentry " + two + " count=" + Count(touch) + "\n");
        target.transform.position=new Vector3(10,0,0);
        for(int i=0;i<4;i++) yield return new WaitForFixedUpdate();
        yield return null;
        File.AppendAllText(Result, "exit " + two + " count=" + Count(touch) + "\n");
        target.transform.position=Vector3.zero;
        for(int i=0;i<4;i++) yield return new WaitForFixedUpdate();
        yield return null;
        File.AppendAllText(Result, "return " + two + " count=" + Count(touch) + "\n");
        Destroy(root); Destroy(target);
    }
}
