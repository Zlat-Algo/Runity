#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class Stage6BVideoPlay
{
    const string Key = "Runity.Stage6B.VideoPlay";
    const string Clip = "Assets/Stage6BLegacy/Примеры/Демо-игра/Видео/Кристаллы.mp4";
    static Видео video;
    static RawImage first, second;
    static Texture2D originalA, originalB;
    static GameObject root, a, b;
    static int phase;
    static double deadline;
    static Stage6BVideoPlay() { EditorApplication.update += Tick; }
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new Exception("Use isolated batch project");
        SessionState.SetInt(Key, 1);
        EditorApplication.isPlaying = true;
    }
    static void Check(bool ok, string why) { if (!ok) throw new Exception(why); }
    static void Tick()
    {
        if (SessionState.GetInt(Key, 0) != 1 || !EditorApplication.isPlaying) return;
        try
        {
            if (phase == 0)
            {
                deadline = EditorApplication.timeSinceStartup + 40;
                var clip = AssetDatabase.LoadAssetAtPath<VideoClip>(Clip);
                Check(clip != null, "Legacy video clip missing or unsupported");
                root = new GameObject("Video playback test");
                a = new GameObject("A", typeof(RectTransform), typeof(RawImage));
                b = new GameObject("B", typeof(RectTransform), typeof(RawImage));
                first = a.GetComponent<RawImage>(); second = b.GetComponent<RawImage>();
                originalA = new Texture2D(2, 2); originalB = new Texture2D(2, 2);
                first.texture = originalA; second.texture = originalB;
                video = root.AddComponent<Видео>();
                video.играетНаСтарте = false;
                video.ролик = clip; video.картинка = first;
                video.куда = КудаВыводитьВидео.ВКартинкуИнтерфейса;
                video.Играть(); phase = 1;
            }
            Check(EditorApplication.timeSinceStartup < deadline, "Video timeout phase " + phase);
            if (phase == 1 && video.оригинал.isPlaying && video.оригинал.frame > 0)
            {
                Check(first.texture is RenderTexture, "No clip output texture");
                video.картинка = second;
                Check(first.texture == originalA && second.texture is RenderTexture, "Image switch failed");
                root.SetActive(false); root.SetActive(true);
                video.Остановить();
                video.ссылка = Path.GetFullPath(Clip);
                video.Играть(); phase = 2;
                Debug.Log("RUNITY_VIDEO_CLIP_PASS frame playback and switch");
            }
            if (phase == 2 && video.оригинал.isPlaying && video.оригинал.frame > 0)
            {
                Object.DestroyImmediate(video);
                Check(second.texture == originalB, "Owned texture not restored");
                Object.DestroyImmediate(root); Object.DestroyImmediate(a); Object.DestroyImmediate(b);
                Object.DestroyImmediate(originalA); Object.DestroyImmediate(originalB);
                SessionState.SetInt(Key, 0);
                Debug.Log("RUNITY_VIDEO_LOCAL_URL_PASS frame playback and restoration");
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += () => EditorApplication.Exit(0);
            }
        }
        catch (Exception e)
        {
            Debug.LogException(e); Debug.LogError("RUNITY_VIDEO_FAIL phase " + phase);
            SessionState.SetInt(Key, 0); EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () => EditorApplication.Exit(1);
        }
    }
}
#endif