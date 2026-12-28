#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.Video;
using Object = UnityEngine.Object;

public static class Stage6BDependencies
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    static object Call(object instance, string method, params object[] args)
    {
        var info = instance.GetType().GetMethod(method, Private);
        Check(info != null, "Missing method " + method);
        return info.Invoke(instance, args);
    }

    static void ColliderSelection()
    {
        var root = new GameObject("Collider selection");
        var root2D = new GameObject("Collider selection 2D");
        Editor inspector = null;
        try
        {
            var solid = root.AddComponent<BoxCollider>();
            var otherSolid = root.AddComponent<SphereCollider>();
            var solid2D = root2D.AddComponent<BoxCollider2D>();
            solid.isTrigger = false;
            solid2D.isTrigger = false;
            var touch = root.AddComponent<Касание>();
            root.AddComponent<Лестница>();
            root.AddComponent<Аптечка>();
            root2D.AddComponent<Касание>();
            Check(!solid.isTrigger && !otherSolid.isTrigger && !solid2D.isTrigger, "Adding zone components changed unrelated colliders.");
            inspector = Editor.CreateEditor(touch);
            Check(!solid.isTrigger && !solid2D.isTrigger, "Creating the Inspector changed unrelated colliders.");
        }
        finally
        {
            if (inspector != null) Object.DestroyImmediate(inspector);
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(root2D);
        }
    }

    static void GridTransform()
    {
        var parent = new GameObject("Rotated parent");
        var tile = new GameObject("Tilemap", typeof(Tilemap), typeof(TilemapRenderer));
        Editor inspector = null;
        try
        {
            parent.transform.position = new Vector3(3, -2, 7);
            parent.transform.rotation = Quaternion.Euler(12, 35, 18);
            parent.transform.localScale = new Vector3(2, 3, 1);
            tile.transform.SetParent(parent.transform, false);
            tile.transform.localPosition = new Vector3(2, 4, 1);
            tile.transform.localRotation = Quaternion.Euler(0, 0, 25);
            var wrapper = tile.AddComponent<Тайлер>();
            var before = tile.transform.localToWorldMatrix;
            inspector = Editor.CreateEditor(wrapper);
            Call(inspector, "Привязать", null, true);
            Check(tile.transform.parent != null && tile.transform.parent.GetComponent<Grid>() != null,
                "Grid was not created.");
            var after = tile.transform.localToWorldMatrix;
            for (int i = 0; i < 16; i++)
                Check(Mathf.Abs(before[i] - after[i]) <= 0.0001f, "Grid changed the world transform.");
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Check(tile.transform.parent == parent.transform, "Grid parenting Undo failed.");
        }
        finally
        {
            if (inspector != null) Object.DestroyImmediate(inspector);
            if (tile != null) Object.DestroyImmediate(tile);
            Object.DestroyImmediate(parent);
        }
    }

    static void VideoSubscriptions()
    {
        var root = new GameObject("Video subscriptions");
        try
        {
            var video = root.AddComponent<Видео>();
            Call(video, "Awake");
            Call(video, "Start");
            var player = root.GetComponent<VideoPlayer>();
            Check(player != null, "VideoPlayer missing.");
            Call(video, "OnDestroy");
            // Unity versions differ in whether native events expose managed backing fields.
            foreach (string name in new[] { "loopPointReached", "started", "seekCompleted", "errorReceived" })
            {
                var field = typeof(VideoPlayer).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                if (field == null || !typeof(Delegate).IsAssignableFrom(field.FieldType)) continue;
                var handlers = field.GetValue(player) as Delegate;
                if (handlers == null) continue;
                foreach (var handler in handlers.GetInvocationList())
                    Check(!ReferenceEquals(handler.Target, video), "Video retained a subscription to " + name);
            }
        }
        finally { Object.DestroyImmediate(root); }
    }

    static void ParticleUndo()
    {
        var root = new GameObject("Particle preset");
        try
        {
            var wrapper = root.AddComponent<Частицы>();
            Call(wrapper, "Awake");
            var particles = root.GetComponent<ParticleSystem>();
            var renderer = root.GetComponent<ParticleSystemRenderer>();
            var main = particles.main;
            main.startLifetime = 7;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.RecordObjects(new Object[] { particles, renderer }, "Particle preset");
            wrapper.ПрименитьПресет(ПресетЧастиц.Огонь);
            Undo.CollapseUndoOperations(group);
            Undo.FlushUndoRecordObjects();
            Check(!Mathf.Approximately(particles.main.startLifetime.constant, 7), "Preset did not change lifetime.");
            Undo.PerformUndo();
            Check(Mathf.Approximately(particles.main.startLifetime.constant, 7), "Particle preset Undo lost lifetime.");
            Undo.PerformRedo();
            Check(!Mathf.Approximately(particles.main.startLifetime.constant, 7), "Particle preset Redo failed.");
        }
        finally { Object.DestroyImmediate(root); }
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Use an isolated validation project.");
        ColliderSelection();
        GridTransform();
        VideoSubscriptions();
        ParticleUndo();
        Debug.Log("RUNITY_STAGE6B_DEPENDENCIES_PASS");
    }
}
#endif
