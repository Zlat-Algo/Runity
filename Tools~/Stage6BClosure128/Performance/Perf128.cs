#if UNITY_EDITOR
using System;
using System.IO;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
public static class Perf128
{
    [Serializable] public class Entry
    {
        public string type;
        public int series;
        public double[] createMs, destroyMs;
        public long[] createBytes, destroyBytes;
    }
    [Serializable] public class Report
    {
        public bool allocationSupported;
        public Entry[] entries;
    }
    public static void Run()
    {
        if (!Application.dataPath.Contains("/RunityTemp/Stage6BValidation")) throw new Exception("Isolated batch only");
        var path = Environment.GetEnvironmentVariable("RUNITY_PERF128_OUT");
        long probeStart = GC.GetAllocatedBytesForCurrentThread();
        var probe = new byte[4096];
        bool supported = GC.GetAllocatedBytesForCurrentThread() - probeStart >= 4096;
        GC.KeepAlive(probe);
        var entries = new System.Collections.Generic.List<Entry>();
        foreach (Type t in new[]{typeof(ВыводЗначения),typeof(АниматорИгрока),typeof(Шарнир2D),typeof(Вода)})
        {
            var root = new GameObject("Perf " + t.Name);
            try
            {
                var component = root.AddComponent(t);
                for(int i=0;i<50;i++) { var e=Editor.CreateEditor(component); Object.DestroyImmediate(e); }
                for(int s=0;s<3;s++)
                {
                    var r = new Entry { type=t.Name, series=s+1, createMs=new double[300], destroyMs=new double[300], createBytes=new long[300], destroyBytes=new long[300] };
                    for(int i=0;i<300;i++)
                    {
                        long a=GC.GetAllocatedBytesForCurrentThread(), start=Stopwatch.GetTimestamp();
                        var e=Editor.CreateEditor(component);
                        long end=Stopwatch.GetTimestamp(), b=GC.GetAllocatedBytesForCurrentThread();
                        Object.DestroyImmediate(e);
                        long end2=Stopwatch.GetTimestamp(), c=GC.GetAllocatedBytesForCurrentThread();
                        r.createMs[i]=(end-start)*1000.0/Stopwatch.Frequency;
                        r.destroyMs[i]=(end2-end)*1000.0/Stopwatch.Frequency;
                        r.createBytes[i]=supported?b-a:-1;
                        r.destroyBytes[i]=supported?c-b:-1;
                    }
                    entries.Add(r);
                }
            }
            finally { Object.DestroyImmediate(root); }
        }
        File.WriteAllText(path,JsonUtility.ToJson(new Report{allocationSupported=supported,entries=entries.ToArray()},true));
        UnityEngine.Debug.Log("RUNITY_PERF128_DONE");
    }
}
#endif
