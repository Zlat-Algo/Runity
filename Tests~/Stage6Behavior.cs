#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using UnityEngine.Video;
using Object = UnityEngine.Object;

public static class Stage6Behavior
{
    static void Check(bool ok, string why) { if (!ok) throw new Exception(why); }
    static void Call(object obj, string name, params object[] args)
    {
        var method = obj.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Check(method != null, "Missing " + name);
        method.Invoke(obj, args);
    }
    static void EditorCommand(string type, string method, params object[] args)
    {
        var t = typeof(Частицы).Assembly.GetType(type);
        Check(t != null, "Missing editor type " + type);
        var m = t.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic);
        Check(m != null, "Missing editor command " + method);
        m.Invoke(null, args);
    }
    static void Trigger(Component c) => EditorCommand("ДиагностикаТриггераИнспектора", "ВключитьТриггер", c);
    static void Preset(Частицы wrapper) => EditorCommand("ЧастицыEditor", "ПрименитьВыбранным",
        new[] { wrapper }, ПресетЧастиц.Дождь);
    static void Matrix(Matrix4x4 a, Matrix4x4 b)
    {
        for (int i = 0; i < 16; i++) Check(Mathf.Abs(a[i] - b[i]) < 0.0001f, "Matrix mismatch at " + i);
    }
    public static void VideoSubscriptions()
    {
        if (!Application.isPlaying) throw new NotSupportedException("Requires Play Mode");
        var go = new GameObject("Video subscription test");
        try
        {
            var video = go.AddComponent<Видео>();
            Call(video, "Awake");
            Call(video, "Start");
            var player = go.GetComponent<VideoPlayer>();
            var fields = new List<FieldInfo>();
            foreach (string name in new[] { "loopPointReached", "started", "seekCompleted", "errorReceived" })
            {
                var field = typeof(VideoPlayer).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                if (field == null || !typeof(Delegate).IsAssignableFrom(field.FieldType))
                    throw new NotSupportedException("Unity does not expose VideoPlayer backing field " + name);
                fields.Add(field);
                var handlers = field.GetValue(player) as Delegate;
                Check(handlers != null && Array.Exists(handlers.GetInvocationList(), d => ReferenceEquals(d.Target, video)),
                    "Missing subscription " + name);
            }
            Object.DestroyImmediate(video);
            foreach (var field in fields)
            {
                var handlers = field.GetValue(player) as Delegate;
                Check(handlers == null || !Array.Exists(handlers.GetInvocationList(), d => ReferenceEquals(d.Target, video)),
                    "Leaked subscription " + field.Name);
            }
        }
        finally { Object.DestroyImmediate(go); }
    }
    public static void VideoTextures()
    {
        if (!Application.isPlaying) throw new NotSupportedException("Requires Play Mode");
        var go = new GameObject("Video texture test");
        var a = new GameObject("Image A", typeof(RectTransform), typeof(RawImage));
        var b = new GameObject("Image B", typeof(RectTransform), typeof(RawImage));
        var originalA = new Texture2D(2, 2);
        var originalB = new Texture2D(2, 2);
        try
        {
            var imageA = a.GetComponent<RawImage>(); imageA.texture = originalA;
            var imageB = b.GetComponent<RawImage>(); imageB.texture = originalB;
            var video = go.AddComponent<Видео>();
            video.картинка = imageA;
            video.куда = КудаВыводитьВидео.ВКартинкуИнтерфейса;
            Check(imageA.texture is RenderTexture && imageA.texture != originalA, "Missing owned texture");
            video.картинка = imageB;
            Check(imageA.texture == originalA && imageB.texture is RenderTexture, "Image switch failed");
            imageB.texture = originalA;
            video.куда = КудаВыводитьВидео.ПоверхЭкрана;
            Check(imageB.texture == originalA, "External texture overwritten");
            video.куда = КудаВыводитьВидео.ВКартинкуИнтерфейса;
            go.SetActive(false); go.SetActive(true);
            Object.DestroyImmediate(video);
            Check(imageB.texture == originalA, "Destroy did not restore owned image");
        }
        finally
        {
            Object.DestroyImmediate(go); Object.DestroyImmediate(a); Object.DestroyImmediate(b);
            Object.DestroyImmediate(originalA); Object.DestroyImmediate(originalB);
        }
    }
    public static void ColliderSelection()
    {
        var go = new GameObject("Collider 3D test");
        var flat = new GameObject("Collider 2D test");
        try
        {
            var a = go.AddComponent<BoxCollider>(); var b = go.AddComponent<SphereCollider>();
            var c = flat.AddComponent<BoxCollider2D>(); var d = flat.AddComponent<CircleCollider2D>();
            var touch = go.AddComponent<Касание>();
            var touch2 = flat.AddComponent<Касание>();
            var editor = UnityEditor.Editor.CreateEditor(new Object[] { touch, touch2 });
            Check(!a.isTrigger && !b.isTrigger && !c.isTrigger && !d.isTrigger, "Inspector modified colliders");
            Object.DestroyImmediate(editor);
            Undo.IncrementCurrentGroup();
            Trigger(b);
            Undo.FlushUndoRecordObjects();
            Check(!a.isTrigger && b.isTrigger && !c.isTrigger && !d.isTrigger, "Wrong 3D selection");
            Undo.PerformUndo(); Check(!b.isTrigger, "3D Undo failed");
            Undo.PerformRedo(); Check(b.isTrigger, "3D Redo failed");
            Undo.IncrementCurrentGroup();
            Trigger(d);
            Undo.FlushUndoRecordObjects();
            Check(!a.isTrigger && b.isTrigger && !c.isTrigger && d.isTrigger, "Wrong 2D selection");
            Undo.PerformUndo(); Check(!d.isTrigger && b.isTrigger, "2D Undo failed");
            Undo.PerformRedo(); Check(d.isTrigger, "2D Redo failed");
        }
        finally { Object.DestroyImmediate(go); Object.DestroyImmediate(flat); }
    }
    public static void GridTransform()
    {
        var parent = new GameObject("Parent");
        var tile = new GameObject("Tile", typeof(Tilemap), typeof(TilemapRenderer));
        UnityEditor.Editor editor = null;
        try
        {
            parent.transform.position = new Vector3(3,-2,7);
            parent.transform.rotation = Quaternion.Euler(12,35,18);
            parent.transform.localScale = new Vector3(2,3,1);
            tile.transform.SetParent(parent.transform, false);
            tile.transform.localPosition = new Vector3(2,4,1);
            tile.transform.localRotation = Quaternion.Euler(0,0,25);
            var wrapper = tile.AddComponent<Тайлер>();
            var matrix = tile.transform.localToWorldMatrix;
            var pos = tile.transform.localPosition; var rot = tile.transform.localRotation; var scale = tile.transform.localScale;
            editor = UnityEditor.Editor.CreateEditor(wrapper);
            Call(editor, "Привязать", null, true);
            Check(tile.transform.parent != null && tile.transform.parent.GetComponent<Grid>() != null, "Grid missing");
            var grid = tile.transform.parent;
            Matrix(matrix, tile.transform.localToWorldMatrix);
            Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
            Check(tile.transform.parent == parent.transform && tile.transform.localPosition == pos &&
                Quaternion.Angle(tile.transform.localRotation, rot) < 0.01f && tile.transform.localScale == scale, "Local TRS Undo failed");
            Matrix(matrix, tile.transform.localToWorldMatrix);
            Undo.PerformRedo();
            Check(tile.transform.parent != null && tile.transform.parent.GetComponent<Grid>() != null, "Grid Redo failed");
            Matrix(matrix, tile.transform.localToWorldMatrix);
            Object.DestroyImmediate(tile.transform.parent.gameObject);
        }
        finally
        {
            if (editor != null) Object.DestroyImmediate(editor);
            if (tile != null) Object.DestroyImmediate(tile);
            Object.DestroyImmediate(parent);
        }
    }
    public static void GridRefusal()
    {
        var tile = new GameObject("Tile", typeof(Tilemap), typeof(TilemapRenderer));
        var gridRoot = new GameObject("Nonuniform grid", typeof(Grid));
        UnityEditor.Editor editor = null;
        try
        {
            gridRoot.transform.rotation = Quaternion.Euler(0, 0, 45);
            gridRoot.transform.localScale = new Vector3(2, 1, 1);
            tile.transform.rotation = Quaternion.Euler(0, 0, 15);
            var wrapper = tile.AddComponent<Тайлер>();
            var matrix = tile.transform.localToWorldMatrix;
            var pos = tile.transform.localPosition; var rot = tile.transform.localRotation; var scale = tile.transform.localScale;
            editor = UnityEditor.Editor.CreateEditor(wrapper);
            Call(editor, "Привязать", gridRoot.GetComponent<Grid>(), false);
            Check(tile.transform.parent == null && tile.transform.localPosition == pos &&
                Quaternion.Angle(tile.transform.localRotation, rot) < 0.01f && tile.transform.localScale == scale,
                "Unrepresentable transform was not reverted");
            Matrix(matrix, tile.transform.localToWorldMatrix);
        }
        finally
        {
            if (editor != null) Object.DestroyImmediate(editor);
            Object.DestroyImmediate(tile); Object.DestroyImmediate(gridRoot);
        }
    }
    public static void ParticlePrefab()
    {
        string path = "Assets/Stage6Behavior_" + Guid.NewGuid().ToString("N") + ".prefab";
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
        var root = new GameObject("Particle prefab");
        GameObject instance = null;
        string scenePath = path.Replace(".prefab", ".unity");
        UnityEngine.SceneManagement.Scene scene = default;
        try
        {
            root.AddComponent<Частицы>();
            var asset = PrefabUtility.SaveAsPrefabAsset(root, path);
            Check(asset != null, "Prefab save failed");
            instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            var wrapper = instance.GetComponent<Частицы>();
            Preset(wrapper);
            Undo.FlushUndoRecordObjects();
            var particles = instance.GetComponent<ParticleSystem>();
            var renderer = instance.GetComponent<ParticleSystemRenderer>();
            var mods = PrefabUtility.GetPropertyModifications(instance);
            Check(mods != null && Array.Exists(mods, m => m.target is ParticleSystem) &&
                Array.Exists(mods, m => m.target is ParticleSystemRenderer), "Prefab overrides missing");
            scene = instance.scene;
            Check(UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, scenePath), "Scene save failed");
            scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            instance = Array.Find(scene.GetRootGameObjects(), x => PrefabUtility.IsPartOfPrefabInstance(x));
            Check(instance != null, "Reopened prefab instance missing");
            particles = instance.GetComponent<ParticleSystem>();
            renderer = instance.GetComponent<ParticleSystemRenderer>();
            Check(Mathf.Approximately(particles.main.startLifetime.constant, 1.5f) &&
                renderer.renderMode == ParticleSystemRenderMode.Stretch, "Prefab instance values lost");
        }
        finally
        {
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            AssetDatabase.DeleteAsset(scenePath);
            Object.DestroyImmediate(root);
            AssetDatabase.DeleteAsset(path);
        }
    }
    public static void ZoneZero()
    {
        var zoneRoot = new GameObject("Zone"); var victim = new GameObject("Victim");
        try
        {
            var zone = zoneRoot.AddComponent<ЗонаЗдоровья>(); Call(zone, "Awake");
            var touch = zoneRoot.GetComponent<Касание>();
            var health = victim.AddComponent<Здоровье>();
            var inside = (List<GameObject>)typeof(Касание).GetField("внутриОбъекты", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(touch);
            inside.Add(victim);
            zone.изменение = -1; Call(zone, "Update");
            Check((int)zone.сколькоЦелей == 1, "Expected timer");
            int before = health.текущее;
            typeof(Касание).GetField("ждётГотовности", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(touch, true);
            zone.изменение = 0; Call(zone, "Update");
            Check((int)zone.сколькоЦелей == 0 && health.текущее == before, "Zero must clear timers during pause");
        }
        finally { Object.DestroyImmediate(zoneRoot); Object.DestroyImmediate(victim); }
    }
    public static void ParticleUndo()
    {
        var go = new GameObject("Particle preset test");
        try
        {
            var wrapper = go.AddComponent<Частицы>(); Call(wrapper, "Awake");
            var p = go.GetComponent<ParticleSystem>(); var r = go.GetComponent<ParticleSystemRenderer>();
            var main = p.main; main.startLifetime = 7; main.startSpeed = 9;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            Preset(wrapper);
            Undo.FlushUndoRecordObjects();
            Check(Mathf.Approximately(p.main.startLifetime.constant, 1.5f) &&
                r.renderMode == ParticleSystemRenderMode.Stretch, "Preset failed");
            Undo.PerformUndo();
            Check(Mathf.Approximately(p.main.startLifetime.constant, 7) && Mathf.Approximately(p.main.startSpeed.constant, 9)
                && r.renderMode == ParticleSystemRenderMode.Billboard, "Preset Undo failed");
            Undo.PerformRedo();
            Check(Mathf.Approximately(p.main.startLifetime.constant, 1.5f) && r.renderMode == ParticleSystemRenderMode.Stretch, "Preset Redo failed");
        }
        finally { Object.DestroyImmediate(go); }
    }
}
#endif
