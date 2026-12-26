#if UNITY_EDITOR
using System;
using UnityEngine;

// Optional diagnostics. No subscribers or retained SerializedProperty instances in normal use.
internal static class EventGeometryAudit
{
    public static Action<string, Rect, Rect> Sample;
    public static Action<string, Rect, Rect> Neighbors;
    public static Action<string> Deferred;

    internal static void Record(string path, Rect allocated, float bottom)
    {
        Sample?.Invoke(path, allocated, new Rect(allocated.x, allocated.y, allocated.width, bottom - allocated.y));
    }

    internal static void Adjacent(string path, Rect previous, Rect next)
    {
        Neighbors?.Invoke(path, previous, next);
    }
}
#endif
