#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class Stage6BPlayMode
{
    const string Key = "Runity.Stage6B.Play";
    static GameObject root;
    static Мигание blink;
    static SpriteRenderer visible, hidden;
    static CanvasGroup group;
    static Здоровье health;
    static int frame, lastUnityFrame;
    static string scenario;
    static bool failed;
    static Stage6BPlayMode() { EditorApplication.update += Tick; }

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new Exception("Use isolated validation project.");
        failed = false;
        frame = 0; lastUnityFrame = -1;
        SessionState.SetInt(Key, 1);
        EditorApplication.isPlaying = true;
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static void Tick()
    {
        if (SessionState.GetInt(Key, 0) != 1 || !EditorApplication.isPlaying) return;
        if (Time.frameCount == lastUnityFrame) return;
        lastUnityFrame = Time.frameCount;
        try
        {
            if (frame == 0)
            {
                scenario = "T05 subscriptions";
                Stage6Behavior.VideoSubscriptions();
                Debug.Log("RUNITY_REWORK_PASS T05 subscriptions Play Mode");
                scenario = "T05 textures";
                Stage6Behavior.VideoTextures();
                Debug.Log("RUNITY_REWORK_PASS T05 textures Play Mode");
                scenario = "T10 zone events";
                try
                {
                    Stage6Behavior.ZoneEvents();
                    Debug.Log("RUNITY_REWORK_PASS T10 zone events Play Mode");
                }
                catch (NotSupportedException e)
                {
                    failed = true; Debug.LogWarning("RUNITY_REWORK_SKIP T10 " + e.Message);
                }
                catch (Exception e)
                {
                    failed = true; Debug.LogException(e); Debug.LogError("RUNITY_REWORK_FAIL T10 zone events");
                }
                scenario = "T09 blink";
                root = new GameObject("Stage6B Play blink");
                visible = root.AddComponent<SpriteRenderer>();
                var child = new GameObject("Hidden");
                child.transform.SetParent(root.transform);
                hidden = child.AddComponent<SpriteRenderer>();
                hidden.enabled = false;
                group = root.AddComponent<CanvasGroup>();
                group.alpha = 0.35f;
                health = root.AddComponent<Здоровье>();
                health.бессмертие = false;
                blink = root.AddComponent<Мигание>();
                blink.бессмертиеВоВремяМигания = true;
                blink.Мигнуть(10f);
                Check(blink.мигает && health.бессмертие, "Public start must protect health.");
            }
            if (frame == 3)
            {
                blink.enabled = false;
                Check(!blink.мигает && !health.бессмертие, "Disable must restore health.");
                blink.enabled = true;
            }
            if (frame == 7)
            {
                Check(visible.enabled && !hidden.enabled && Mathf.Approximately(group.alpha, 0.35f)
                    && !health.бессмертие && !blink.мигает, "State must remain restored across frames.");
                blink.Мигнуть(10f);
                blink.Перестать();
                blink.Перестать();
            }
            if (frame == 11)
            {
                Check(visible.enabled && !hidden.enabled && Mathf.Approximately(group.alpha, 0.35f)
                    && !health.бессмертие && !blink.мигает, "Repeated cancellation must remain safe.");
                UnityEngine.Object.Destroy(root);
                Debug.Log("RUNITY_REWORK_PASS T09 blink Play Mode");
                Debug.Log(failed ? "RUNITY_STAGE6B_PLAY_FAIL" : "RUNITY_STAGE6B_PLAY_PASS");
                SessionState.SetInt(Key, 0);
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += () => EditorApplication.Exit(failed ? 1 : 0);
            }
            frame++;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Debug.LogError("RUNITY_REWORK_FAIL " + scenario);
            Debug.LogError("RUNITY_STAGE6B_PLAY_FAIL");
            SessionState.SetInt(Key, 0);
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () => EditorApplication.Exit(1);
        }
    }
}
#endif
