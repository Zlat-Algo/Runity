#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Запускается только в отдельном проверочном проекте с копиями клипов.
public static class Stage027Migrate
{
    [Serializable] sealed class Entry { public string @from, to, old, name, guid; }
    [Serializable] sealed class Plan { public Entry[] entries; }
    static ulong Add(ulong h, int n) => unchecked((h ^ (uint)n) * 1099511628211UL);
    static ulong Add(ulong h, string s)
    {
        if (s != null) foreach (char c in s) h = Add(h, c);
        return Add(h, -1);
    }

    // Проверяем привязки, ключи, события и ссылки объектов. Имя клипа намеренно исключено.
    static ulong Fingerprint(AnimationClip clip)
    {
        ulong h = 14695981039346656037UL;
        h = Add(h, clip.frameRate.GetHashCode());
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
        {
            h = Add(Add(Add(h, b.path), b.type.FullName), b.propertyName);
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, b);
            h = Add(h, (int)curve.preWrapMode); h = Add(h, (int)curve.postWrapMode);
            foreach (Keyframe k in curve.keys)
            {
                h = Add(h, k.time.GetHashCode()); h = Add(h, k.value.GetHashCode());
                h = Add(h, k.inTangent.GetHashCode()); h = Add(h, k.outTangent.GetHashCode());
                h = Add(h, k.inWeight.GetHashCode()); h = Add(h, k.outWeight.GetHashCode()); h = Add(h, (int)k.weightedMode);
            }
        }
        foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
        {
            h = Add(Add(Add(h, b.path), b.type.FullName), b.propertyName);
            foreach (var k in AnimationUtility.GetObjectReferenceCurve(clip, b))
            {
                h = Add(h, k.time.GetHashCode());
                if (k.value != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(k.value, out string guid, out long id))
                { h = Add(h, guid); h = Add(h, id.GetHashCode()); }
            }
        }
        foreach (var e in AnimationUtility.GetAnimationEvents(clip))
        {
            h = Add(h, e.time.GetHashCode()); h = Add(h, e.functionName); h = Add(h, e.stringParameter);
            h = Add(h, e.floatParameter.GetHashCode()); h = Add(h, e.intParameter);
        }
        h = Add(h, AnimationUtility.GetAnimationClipSettings(clip).loopTime.GetHashCode());
        return h;
    }

    public static void Run()
    {
        SerializationMode oldMode = EditorSettings.serializationMode;
        try
        {
            string planPath = Environment.GetEnvironmentVariable("RUNITY_STAGE027_PLAN");
            if (string.IsNullOrEmpty(planPath)) throw new Exception("Set RUNITY_STAGE027_PLAN");
            Entry[] entries = JsonUtility.FromJson<Plan>(File.ReadAllText(planPath)).entries;
            if (entries == null || entries.Length == 0) throw new Exception("Empty plan");
            EditorSettings.serializationMode = SerializationMode.ForceBinary;
            var clips = new AnimationClip[entries.Length];
            var hashes = new ulong[entries.Length];
            var ids = new long[entries.Length];
            var controller = AnimatorController.CreateAnimatorControllerAtPath("Assets/Stage027References.controller");
            for (int i = 0; i < entries.Length; i++)
            {
                string path = "Assets/" + entries[i].@from;
                clips[i] = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clips[i] == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(clips[i], out string guid, out ids[i]) || guid != entries[i].guid)
                    throw new Exception("Missing original " + path);
                hashes[i] = Fingerprint(clips[i]);
                controller.layers[0].stateMachine.AddState("Ключ " + i).motion = clips[i];
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (Entry e in entries)
                {
                    string error = AssetDatabase.MoveAsset("Assets/" + e.@from, "Assets/" + e.to);
                    if (!string.IsNullOrEmpty(error)) throw new Exception(error);
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            for (int i = 0; i < entries.Length; i++)
            {
                Entry e = entries[i];
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/" + e.to);
                if (clip == null) throw new Exception("Missing renamed " + e.to);
                if (clip.name != e.name) { clip.name = e.name; EditorUtility.SetDirty(clip); }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            var states = controller.layers[0].stateMachine.states;
            if (states.Length != entries.Length) throw new Exception("Controller state count changed");
            var motions = new Dictionary<string, Motion>();
            foreach (var state in states) motions.Add(state.state.name, state.state.motion);
            for (int i = 0; i < entries.Length; i++)
            {
                Entry e = entries[i];
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/" + e.to);
                if (clip == null || clip.name != e.name ||
                    !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(clip, out string guid, out long id) ||
                    guid != e.guid || id != ids[i] || !motions.TryGetValue("Ключ " + i, out Motion motion) ||
                    motion != clip || Fingerprint(clip) != hashes[i])
                    throw new Exception("Validation failed: " + e.to);
            }
            Debug.Log("RUNITY_STAGE027_MIGRATION_PASS " + entries.Length);
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        finally { EditorSettings.serializationMode = oldMode; }
    }
}
#endif
