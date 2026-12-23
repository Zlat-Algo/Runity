#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Runity.PlayModeChanges.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Реальный цикл Play Mode. Запускать через -executeMethod без -quit в проверочном проекте.</summary>
[InitializeOnLoad]
public static class Stage043PlayModeLifecycle
{
    const string Key = "Runity.Stage043.Lifecycle";
    const int ExitingEdit = 1, EnteredPlay = 2, ExitingPlay = 4, EnteredEdit = 8;

    [Serializable]
    sealed class State
    {
        public string Folder, FolderGuid, ScenePath, ObjectName, SpawnName, ComponentId, TransformId, FileHash, Error;
        public int Stage, Events, OriginalOptions;
        public bool OriginalEnabled;
        public double Deadline;
    }

    static Stage043PlayModeLifecycle()
    {
        if (Load() != null) Hook();
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static State Load()
    {
        string json = SessionState.GetString(Key, "");
        return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<State>(json);
    }

    static void Save(State state) => SessionState.SetString(Key, JsonUtility.ToJson(state));

    static void Hook()
    {
        EditorApplication.playModeStateChanged -= OnPlayMode;
        EditorApplication.playModeStateChanged += OnPlayMode;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    static string Hash(string scenePath)
    {
        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", scenePath));
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));
    }

    public static void Run() => Start(false, false);
    public static void RunNoReload() => Start(true, false);
    public static void RunNoSceneReload() => Start(true, true);

    static void Start(bool disableDomainReload, bool disableSceneReload)
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Запускайте только в проверочном проекте RunityTemp.");
        Check(Load() == null && !EditorApplication.isPlayingOrWillChangePlaymode, "Проверка уже запущена.");
        string token = Guid.NewGuid().ToString("N");
        string folder = "Assets/Stage043Lifecycle-" + token;
        string guid = AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
        Check(!string.IsNullOrEmpty(guid), "Не удалось создать тестовую папку.");
        var state = new State
        {
            Folder = folder, FolderGuid = guid, ScenePath = folder + "/Lifecycle.unity",
            ObjectName = "Stage043-" + token, SpawnName = "Stage043-Spawn-" + token,
            OriginalEnabled = EditorSettings.enterPlayModeOptionsEnabled,
            OriginalOptions = (int)EditorSettings.enterPlayModeOptions,
            Deadline = EditorApplication.timeSinceStartup + 180
        };
        Save(state);
        Hook();
        try
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject(state.ObjectName);
            if (go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
            var fixture = go.AddComponent<Stage043Fixture>();
            Check(EditorSceneManager.SaveScene(scene, state.ScenePath), "Не удалось сохранить тестовую сцену.");
            state.ComponentId = GlobalObjectId.GetGlobalObjectIdSlow(fixture).ToString();
            state.TransformId = GlobalObjectId.GetGlobalObjectIdSlow(go.transform).ToString();
            state.FileHash = Hash(state.ScenePath);
            // Инициализируем обработчик Runity до подписки на переходы.
            PlayModeChanges.Clear();
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = disableDomainReload
                ? EnterPlayModeOptions.DisableDomainReload : EnterPlayModeOptions.None;
            if (disableSceneReload) EditorSettings.enterPlayModeOptions |= EnterPlayModeOptions.DisableSceneReload;
            Save(state);
        }
        catch (Exception e) { Fail(e); }
    }

    static void OnPlayMode(PlayModeStateChange change)
    {
        var state = Load();
        if (state == null) return;
        switch (change)
        {
            case PlayModeStateChange.ExitingEditMode: state.Events |= ExitingEdit; break;
            case PlayModeStateChange.EnteredPlayMode: state.Events |= EnteredPlay; if (state.Stage >= 0) state.Stage = 2; break;
            case PlayModeStateChange.ExitingPlayMode: state.Events |= ExitingPlay; break;
            case PlayModeStateChange.EnteredEditMode: state.Events |= EnteredEdit; if (state.Stage >= 0) state.Stage = 4; break;
        }
        Save(state);
    }

    static void Fail(Exception error)
    {
        var state = Load();
        if (state == null) return;
        if (string.IsNullOrEmpty(state.Error)) state.Error = error.ToString();
        state.Stage = -1;
        state.Deadline = Math.Min(state.Deadline, EditorApplication.timeSinceStartup + 30);
        Save(state);
    }

    static void Tick()
    {
        var state = Load();
        if (state == null) return;
        if (EditorApplication.timeSinceStartup > state.Deadline)
        {
            if (state.Stage == -1) { Finish(state, false); return; }
            Fail(new TimeoutException("Истёк срок проверки переходов Play Mode."));
            return;
        }
        try
        {
            if (state.Stage == -1)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.isPlaying = false;
                else if (!EditorApplication.isCompiling) Finish(state, false);
                return;
            }
            if (EditorApplication.isCompiling) return;
            if (state.Stage == 0)
            {
                state.Stage = 1; Save(state);
                EditorApplication.isPlaying = true;
            }
            else if (state.Stage == 2 && EditorApplication.isPlaying)
            {
                var go = GameObject.Find(state.ObjectName);
                Check(go != null, "Объект не найден после входа в Play Mode.");
                var fixture = go.GetComponent<Stage043Fixture>();
                Check(fixture != null && fixture.speed == 3 && fixture.health == 100, "Исходный компонент не найден.");
                fixture.speed = 23; fixture.health = 0;
                go.transform.localPosition = new Vector3(3, 5, 7);
                var spawned = new GameObject(state.SpawnName);
                if (spawned.scene != go.scene) SceneManager.MoveGameObjectToScene(spawned, go.scene);
                spawned.AddComponent<Stage043Fixture>().speed = 99;
                PlayModeChanges.Refresh();
                var changes = PlayModeChanges.Changes;
                Check(changes.Any(c => c.ComponentId == state.ComponentId && c.PropertyPath == "speed" && string.IsNullOrEmpty(c.Problem)) &&
                    changes.Any(c => c.ComponentId == state.ComponentId && c.PropertyPath == "health") &&
                    changes.Any(c => c.ComponentId == state.TransformId && c.PropertyPath == "m_LocalPosition"),
                    "Снимок не сопоставил объекты или поля после входа в Play Mode.");
                Check(changes.Any(c => c.ObjectName == state.SpawnName && c.PropertyPath == "@structure.new" &&
                    !string.IsNullOrEmpty(c.Problem)), "Созданный объект не показан как недоступный.");
                state.Stage = 3; Save(state);
            }
            else if (state.Stage == 3 && EditorApplication.isPlaying)
            {
                state.Stage = 5; Save(state);
                EditorApplication.isPlaying = false;
            }
            else if (state.Stage == 4 && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Check(state.Events == (ExitingEdit | EnteredPlay | ExitingPlay | EnteredEdit), "Не все переходы зарегистрированы.");
                var go = GameObject.Find(state.ObjectName);
                Check(go != null && GameObject.Find(state.SpawnName) == null, "Состав сцены после остановки неверен.");
                var fixture = go.GetComponent<Stage043Fixture>();
                Check(fixture.speed == 3 && fixture.health == 100 && go.transform.localPosition == Vector3.zero &&
                    Hash(state.ScenePath) == state.FileHash, "Изменения применились или записались автоматически.");
                var chosen = PlayModeChanges.Changes.Where(c =>
                    c.ComponentId == state.ComponentId && c.PropertyPath == "speed" ||
                    c.ComponentId == state.TransformId && c.PropertyPath == "m_LocalPosition").ToArray();
                Check(chosen.Length == 2 && chosen.All(c => string.IsNullOrEmpty(c.Problem)), "Выбранные изменения недоступны после остановки.");
                PlayModeChanges.Apply(chosen);
                Check(fixture.speed == 23 && fixture.health == 100 && go.transform.localPosition == new Vector3(3, 5, 7) &&
                    Hash(state.ScenePath) == state.FileHash, "Выборочное применение изменило лишнее или записало файл сцены.");
                Finish(state, true);
            }
        }
        catch (Exception e) { Fail(e); }
    }

    static void Finish(State state, bool success)
    {
        EditorApplication.update -= Tick;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        try
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSettings.enterPlayModeOptions = (EnterPlayModeOptions)state.OriginalOptions;
                EditorSettings.enterPlayModeOptionsEnabled = state.OriginalEnabled;
                PlayModeChanges.Clear();
                if (AssetDatabase.GUIDToAssetPath(state.FolderGuid) == state.Folder) AssetDatabase.DeleteAsset(state.Folder);
            }
        }
        catch (Exception e) { success = false; state.Error = e.ToString(); }
        SessionState.EraseString(Key);
        if (success) Debug.Log("STAGE043 LIFECYCLE PASS");
        else Debug.LogError("STAGE043 LIFECYCLE FAIL: " + state.Error);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
#endif
