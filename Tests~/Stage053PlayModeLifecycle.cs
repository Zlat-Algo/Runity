#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using Runity.PlayModeChanges.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Два настоящих цикла Play Mode, с перезагрузкой домена и без неё.</summary>
[InitializeOnLoad]
public static class Stage053PlayModeLifecycle
{
    const string Key = "Runity.Stage053.Lifecycle";

    [Serializable]
    sealed class State
    {
        public string folder, guid, scene, asset, fixtureName, targetName, componentId, targetId, error;
        public int cycle, stage, events, options;
        public bool optionsEnabled;
        public double deadline;
    }

    static Stage053PlayModeLifecycle()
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

    static T Resolve<T>(string id) where T : UnityEngine.Object
    {
        Check(GlobalObjectId.TryParse(id, out var global), "Неверный идентификатор.");
        return GlobalObjectId.GlobalObjectIdentifierToObjectSlow(global) as T;
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Запускайте только в проверочном проекте RunityTemp.");
        Check(Load() == null && !EditorApplication.isPlayingOrWillChangePlaymode, "Проверка уже запущена.");
        string token = Guid.NewGuid().ToString("N");
        string folder = "Assets/Stage053Lifecycle-" + token;
        string guid = AssetDatabase.CreateFolder("Assets", folder.Substring(7));
        Check(!string.IsNullOrEmpty(guid), "Не удалось создать папку проверки.");
        var state = new State
        {
            folder = folder, guid = guid, scene = folder + "/Scene.unity", asset = folder + "/Texture.asset",
            fixtureName = "Stage053-" + token, targetName = "Stage053-Target-" + token, cycle = 1,
            optionsEnabled = EditorSettings.enterPlayModeOptionsEnabled,
            options = (int)EditorSettings.enterPlayModeOptions, deadline = EditorApplication.timeSinceStartup + 360
        };
        Save(state);
        // Инициализируем обработчик Runity до подписки проверки.
        PlayModeChanges.Clear();
        Hook();
        try
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var target = new GameObject(state.targetName);
            var fixture = new GameObject(state.fixtureName).AddComponent<Stage053Fixture>();
            var asset = new Texture2D(1, 1);
            AssetDatabase.CreateAsset(asset, state.asset);
            fixture.SetRows(target, asset, false);
            Check(EditorSceneManager.SaveScene(scene, state.scene), "Не удалось сохранить сцену.");
            state.componentId = GlobalObjectId.GetGlobalObjectIdSlow(fixture).ToString();
            state.targetId = GlobalObjectId.GetGlobalObjectIdSlow(target).ToString();
            EditorSettings.enterPlayModeOptionsEnabled = false;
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
            case PlayModeStateChange.ExitingEditMode: state.events |= 1; break;
            case PlayModeStateChange.EnteredPlayMode: state.events |= 2; if (state.stage >= 0) state.stage = 2; break;
            case PlayModeStateChange.ExitingPlayMode: state.events |= 4; break;
            case PlayModeStateChange.EnteredEditMode: state.events |= 8; if (state.stage >= 0) state.stage = 4; break;
        }
        Save(state);
    }

    static void Fail(Exception error)
    {
        var state = Load();
        if (state == null) return;
        if (string.IsNullOrEmpty(state.error)) state.error = error.ToString();
        state.stage = -1;
        state.deadline = Math.Min(state.deadline, EditorApplication.timeSinceStartup + 30);
        Save(state);
    }

    static void CheckRows(Stage053Fixture f, UnityEngine.Object target, UnityEngine.Object asset, int count)
    {
        Check(f.rows.Count == count, "Неверный размер списка после перехода.");
        if (count == 2 && f.rows[0].name == "A")
        {
            Check(f.rows[0].hidden == 11 && f.rows[0].cells[0].hidden == 21 && f.rows[0].cells[0].reference == target &&
                f.rows[1].hidden == 12 && f.rows[1].cells[0].reference == asset, "Исходные вложенные данные повреждены.");
            return;
        }
        Check(f.rows[0].name == "B" && f.rows[0].hidden == 12 && f.rows[0].cells.Count == 2 &&
            f.rows[0].cells[0].reference == asset && f.rows[0].cells[1].hidden == 99 &&
            f.rows[0].cells[1].reference == target, "Вложенный список или ссылки потеряны.");
        if (count == 3)
            Check(f.rows[1].name == "A" && f.rows[1].hidden == 11 && f.rows[2].name == "C" &&
                f.rows[2].hidden == 99 && f.rows[2].cells[0].hidden == 98 &&
                f.rows[2].cells[0].reference == asset, "Новые элементы потеряны.");
        else Check(f.rows[1].name == "C" && f.rows[1].hidden == 99, "Удаление затронуло соседнюю строку.");
    }

    static void VerifyAndApply(State state)
    {
        Check(state.events == 15, "Не все переходы зарегистрированы.");
        var f = Resolve<Stage053Fixture>(state.componentId);
        var target = Resolve<GameObject>(state.targetId);
        var asset = AssetDatabase.LoadAssetAtPath<Texture2D>(state.asset);
        Check(f != null && target != null && asset != null, "Объекты сцены или ресурса не восстановлены.");
        CheckRows(f, target, asset, state.cycle == 1 ? 2 : 3);
        Check(f.visible == 3 && f.hidden == (state.cycle == 1 ? 7 : 70), "Игровые поля сохранились автоматически.");
        var selected = PlayModeChanges.Changes.Where(c => c.ComponentId == state.componentId &&
            (c.PropertyPath == "hidden" || c.PropertyPath == "sceneReference" || c.PropertyPath == "assetReference" ||
             c.PropertyPath == "rows" || c.PropertyPath.StartsWith("rows.", StringComparison.Ordinal))).ToList();
        selected = selected.Where(c => !selected.Any(p => p != c &&
            c.PropertyPath.StartsWith(p.PropertyPath + ".", StringComparison.Ordinal))).ToList();
        Check(selected.Count > 0 && selected.All(c => string.IsNullOrEmpty(c.Problem)), "Выбранные данные недоступны.");
        Undo.IncrementCurrentGroup();
        PlayModeChanges.Apply(selected);
        Check(f.visible == 3 && f.hidden == (state.cycle == 1 ? 70 : 71) && f.sceneReference == target &&
            f.assetReference == asset, "Выборочный перенос изменил лишнее или потерял ссылки.");
        CheckRows(f, target, asset, state.cycle == 1 ? 3 : 2);
        Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
        Check(f.hidden == (state.cycle == 1 ? 7 : 70), "Undo скрытого поля не сработал.");
        CheckRows(f, target, asset, state.cycle == 1 ? 2 : 3);
        Undo.PerformRedo();
        Check(f.hidden == (state.cycle == 1 ? 70 : 71), "Redo скрытого поля не сработал.");
        CheckRows(f, target, asset, state.cycle == 1 ? 3 : 2);
        Check(EditorSceneManager.SaveScene(f.gameObject.scene), "Не удалось сохранить результат.");
        EditorSceneManager.OpenScene(state.scene, UnityEditor.SceneManagement.OpenSceneMode.Single);
        f = Resolve<Stage053Fixture>(state.componentId);
        target = Resolve<GameObject>(state.targetId);
        Check(f != null && target != null && f.hidden == (state.cycle == 1 ? 70 : 71) && f.visible == 3 &&
            f.sceneReference == target && f.assetReference == asset, "После открытия сцены данные потеряны.");
        CheckRows(f, target, asset, state.cycle == 1 ? 3 : 2);
    }

    static void Tick()
    {
        var state = Load();
        if (state == null) return;
        if (EditorApplication.timeSinceStartup > state.deadline)
        {
            if (state.stage == -1) Finish(state, false);
            else Fail(new TimeoutException("Истёк срок проверки Play Mode."));
            return;
        }
        try
        {
            if (state.stage == -1)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.isPlaying = false;
                else if (!EditorApplication.isCompiling) Finish(state, false);
                return;
            }
            if (EditorApplication.isCompiling) return;
            if (state.stage == 0)
            {
                state.stage = 1; state.events = 0; Save(state);
                EditorApplication.isPlaying = true;
            }
            else if (state.stage == 2 && EditorApplication.isPlaying)
            {
                var go = GameObject.Find(state.fixtureName);
                var target = GameObject.Find(state.targetName);
                var asset = AssetDatabase.LoadAssetAtPath<Texture2D>(state.asset);
                Check(go != null && target != null && asset != null, "Объекты не найдены в Play Mode.");
                var f = go.GetComponent<Stage053Fixture>();
                if (state.cycle == 1)
                {
                    f.SetRows(target, asset, true);
                    f.hidden = 70; f.visible = 42; f.sceneReference = target; f.assetReference = asset;
                }
                else
                {
                    CheckRows(f, target, asset, 3);
                    f.rows.RemoveAt(1); f.hidden = 71; f.visible = 55;
                }
                PlayModeChanges.Refresh();
                Check(PlayModeChanges.Changes.Any(c => c.ComponentId == state.componentId && c.PropertyPath == "hidden"),
                    "Скрытое поле пропущено в реальном Play Mode.");
                state.stage = 3; Save(state);
            }
            else if (state.stage == 3 && EditorApplication.isPlaying)
            {
                state.stage = 5; Save(state); EditorApplication.isPlaying = false;
            }
            else if (state.stage == 4 && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                VerifyAndApply(state);
                if (state.cycle == 1)
                {
                    state.cycle = 2; state.stage = 0;
                    EditorSettings.enterPlayModeOptionsEnabled = true;
                    EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                    Save(state);
                }
                else Finish(state, true);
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
                EditorSettings.enterPlayModeOptions = (EnterPlayModeOptions)state.options;
                EditorSettings.enterPlayModeOptionsEnabled = state.optionsEnabled;
                PlayModeChanges.Clear();
                if (AssetDatabase.GUIDToAssetPath(state.guid) == state.folder) AssetDatabase.DeleteAsset(state.folder);
            }
        }
        catch (Exception e) { success = false; state.error = e.ToString(); }
        SessionState.EraseString(Key);
        if (success) Debug.Log("STAGE053 LIFECYCLE PASS");
        else Debug.LogError("STAGE053 LIFECYCLE FAIL: " + state.error);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
#endif
