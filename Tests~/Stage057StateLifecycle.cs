#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Two real entries for each combination of domain and scene reload.
[InitializeOnLoad]
public static class Stage057StateLifecycle
{
    const string Key = "Runity.Stage057.StateLifecycle";
    [Serializable] sealed class State
    {
        public string folder, guid, scene, name, errors;
        public int mode, cycle, stage, originalOptions;
        public bool originalEnabled;
        public double deadline;
    }

    static Stage057StateLifecycle() { if (Load() != null) Hook(); }
    static State Load() => string.IsNullOrEmpty(SessionState.GetString(Key, "")) ? null :
        JsonUtility.FromJson<State>(SessionState.GetString(Key, ""));
    static void Save(State state) => SessionState.SetString(Key, JsonUtility.ToJson(state));
    static void Hook()
    {
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged -= Changed;
        EditorApplication.playModeStateChanged += Changed;
    }
    static void Changed(PlayModeStateChange change)
    {
        var s = Load();
        if (s == null) return;
        if (change == PlayModeStateChange.EnteredPlayMode) { s.stage = 2; Save(s); }
        if (change == PlayModeStateChange.EnteredEditMode) { s.stage = 4; Save(s); }
    }
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/") ||
            Load() != null || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Use an isolated RunityTemp project.");
        string token = Guid.NewGuid().ToString("N");
        string folder = "Assets/Stage057-" + token;
        var s = new State { folder = folder, guid = AssetDatabase.CreateFolder("Assets", folder.Substring(7)),
            scene = folder + "/Scene.unity", name = "Stage057-" + token, cycle = 1,
            originalEnabled = EditorSettings.enterPlayModeOptionsEnabled,
            originalOptions = (int)EditorSettings.enterPlayModeOptions,
            deadline = EditorApplication.timeSinceStartup + 900 };
        Save(s); Hook();
        try
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject(s.name);
            var machine = go.AddComponent<МашинаСостояний>();
            var fixture = go.AddComponent<Stage057StateFixture>();
            if (!machine.ДобавитьСостояние("А") || !machine.ДобавитьСостояние("Б"))
                throw new Exception("Cannot prepare state machine.");
            machine.Состояния[0].приВходе = new События { события = new List<Событие> {
                new Событие { объект = go, компонентЦели = fixture, компонент = "Stage057StateFixture/ Вошёл ()" }
            } };
            if (!EditorSceneManager.SaveScene(scene, s.scene)) throw new Exception("Cannot save state machine.");
        }
        catch (Exception e) { Fail(e); }
    }
    static void Fail(Exception e)
    {
        var s = Load();
        if (s == null) return;
        s.errors += e + "\n";
        s.stage = -1; Save(s);
    }
    static void Tick()
    {
        var s = Load();
        if (s == null) return;
        try
        {
            if (EditorApplication.timeSinceStartup > s.deadline && s.stage != -1)
            { Fail(new TimeoutException("State lifecycle timed out.")); return; }
            if (EditorApplication.isCompiling) return;
            if (s.stage == -1)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.isPlaying = false;
                else Finish(s);
            }
            else if (s.stage == 0)
            {
                EditorSettings.enterPlayModeOptionsEnabled = s.mode != 0;
                EditorSettings.enterPlayModeOptions = (EnterPlayModeOptions)s.mode;
                s.stage = 1; Save(s); EditorApplication.isPlaying = true;
            }
            else if (s.stage == 2 && EditorApplication.isPlaying)
            {
                var go = GameObject.Find(s.name);
                var machine = go == null ? null : go.GetComponent<МашинаСостояний>();
                if (machine == null) throw new Exception("State machine missing.");
                // Start runs before the first game frame.
                if (!machine.запущена) return;
                if (machine.текущееСостояние != "А")
                    s.errors += $"Mode {s.mode}, cycle {s.cycle}: starts in {machine.текущееСостояние}.\n";
                var fixture = go.GetComponent<Stage057StateFixture>();
                if (fixture == null || fixture.entries != 1)
                    s.errors += $"Mode {s.mode}, cycle {s.cycle}: initial entry not called once.\n";
                if (fixture != null) fixture.entries = 0;
                if (!machine.СменитьСостояние("Б")) throw new Exception("Transition failed.");
                machine.enabled = false; machine.enabled = true;
                if (machine.текущееСостояние != "Б") s.errors += $"Mode {s.mode}: disable reset state.\n";
                s.stage = 3; Save(s);
            }
            else if (s.stage == 3 && EditorApplication.isPlaying)
            { s.stage = 5; Save(s); EditorApplication.isPlaying = false; }
            else if (s.stage == 4 && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (s.cycle == 1) s.cycle = 2;
                else
                {
                    if (s.mode == (int)(EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload))
                    { Finish(s); return; }
                    s.mode = s.mode == 0 ? (int)EnterPlayModeOptions.DisableDomainReload :
                        s.mode == (int)EnterPlayModeOptions.DisableDomainReload ? (int)EnterPlayModeOptions.DisableSceneReload :
                        (int)(EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload);
                    s.cycle = 1;
                }
                s.stage = 0; Save(s);
            }
        }
        catch (Exception e) { Fail(e); }
    }
    static void Finish(State s)
    {
        EditorApplication.update -= Tick;
        EditorApplication.playModeStateChanged -= Changed;
        EditorSettings.enterPlayModeOptions = (EnterPlayModeOptions)s.originalOptions;
        EditorSettings.enterPlayModeOptionsEnabled = s.originalEnabled;
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.GUIDToAssetPath(s.guid) == s.folder) AssetDatabase.DeleteAsset(s.folder);
        }
        SessionState.EraseString(Key);
        bool passed = string.IsNullOrEmpty(s.errors);
        if (passed) Debug.Log("STAGE057 STATE LIFECYCLE PASS");
        else Debug.LogError("STAGE057 STATE LIFECYCLE FAIL " + s.errors);
        EditorApplication.Exit(passed ? 0 : 1);
    }
}
#endif
