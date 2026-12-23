#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Проверка реального Start/Update. Запускать в RunityTemp без -quit.</summary>
[InitializeOnLoad]
public static class Stage044PlayMode
{
    const string Key = "Runity.Stage044.PlayMode";

    [Serializable]
    sealed class State
    {
        public string folder, guid, scene, objectName, error;
        public int step, frame;
        public double deadline;
    }

    static Stage044PlayMode()
    {
        if (Load() != null) Hook();
    }

    static State Load()
    {
        string json = SessionState.GetString(Key, "");
        return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<State>(json);
    }

    static void Save(State state) => SessionState.SetString(Key, JsonUtility.ToJson(state));

    static void Hook()
    {
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static string TypeName(Type type) => type.Assembly.GetName().Name + ":" + type.FullName;

    static События Record(Stage044Fixture fixture, string label)
    {
        string type = TypeName(typeof(Stage044Fixture));
        var action = new Событие
        {
            объект = fixture.gameObject,
            компонентЦели = fixture,
            компонент = nameof(Stage044Fixture.Записать),
            типЦели = type,
            сигнатура = type + "|Записать|M|" + TypeName(typeof(string)),
            _string = label
        };
        return new События { события = new List<Событие> { action } };
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Запускайте только в проверочном проекте RunityTemp.");
        Check(Load() == null && !EditorApplication.isPlayingOrWillChangePlaymode, "Проверка уже запущена.");
        string token = Guid.NewGuid().ToString("N");
        string folder = "Assets/Stage044PlayMode-" + token;
        string guid = AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
        Check(!string.IsNullOrEmpty(guid), "Не удалось создать папку проверки.");
        var state = new State
        {
            folder = folder, guid = guid, scene = folder + "/PlayMode.unity",
            objectName = "Stage044-" + token, deadline = EditorApplication.timeSinceStartup + 180
        };
        Save(state);
        Hook();
        try
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject(state.objectName);
            var fixture = go.AddComponent<Stage044Fixture>();
            var machine = go.AddComponent<МашинаСостояний>();
            fixture.машина = machine;
            Check(machine.ДобавитьСостояние("Ожидание") && machine.ДобавитьСостояние("Готово"),
                "Не удалось добавить состояния.");
            var waiting = machine.НайтиСостояние("Ожидание");
            var ready = machine.НайтиСостояние("Готово");
            waiting.приВходе = Record(fixture, "вход");
            waiting.приВыходе = Record(fixture, "выход");
            ready.приВходе = Record(fixture, "вход");
            var condition = new УсловиеСобытия();
            condition.левый.источник.Назначить(fixture, nameof(fixture.флаг));
            condition.правый.вид = ВидОперандаУсловия.Флажок;
            condition.правый.флажок = true;
            Check(machine.ДобавитьПереход("Ожидание", "Готово", null, condition), "Не добавлен автопереход.");
            Check(EditorSceneManager.SaveScene(scene, state.scene), "Не удалось сохранить сцену.");
            state.step = 1;
            Save(state);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception e) { Fail(e); }
    }

    static void Fail(Exception error)
    {
        var state = Load();
        if (state == null) return;
        if (string.IsNullOrEmpty(state.error)) state.error = error.ToString();
        state.step = -1;
        state.deadline = Math.Min(state.deadline, EditorApplication.timeSinceStartup + 30);
        Save(state);
    }

    static void Tick()
    {
        var state = Load();
        if (state == null) return;
        if (EditorApplication.timeSinceStartup > state.deadline)
        {
            if (state.step == -1) { Finish(state, false); return; }
            Fail(new TimeoutException("Истёк срок проверки Play Mode."));
            return;
        }
        try
        {
            if (state.step == -1)
            {
                if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
                else if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling)
                    Finish(state, false);
                return;
            }
            if (state.step == 6)
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling)
                    Finish(state, true);
                return;
            }
            if (!EditorApplication.isPlaying || EditorApplication.isPaused || Time.frameCount < 2) return;
            var go = GameObject.Find(state.objectName);
            Check(go != null, "Объект проверки не найден в Play Mode.");
            var fixture = go.GetComponent<Stage044Fixture>();
            var machine = go.GetComponent<МашинаСостояний>();
            Check(fixture != null && machine != null, "Компоненты проверки не найдены.");

            if (state.step == 1)
            {
                if (!machine.запущена) return;
                Check(machine.текущееСостояние == "Ожидание" && fixture.журнал.Count == 1
                    && fixture.журнал[0] == "вход:Ожидание", "Start не выполнил один вход.");
                machine.enabled = false;
                fixture.флаг = true;
                state.frame = Time.frameCount;
                state.step = 2;
                Save(state);
            }
            else if (state.step == 2 && Time.frameCount >= state.frame + 3)
            {
                Check(!machine.enabled && machine.текущееСостояние == "Ожидание" && fixture.журнал.Count == 1,
                    "Отключённая машина выполнила переход.");
                machine.enabled = true;
                state.step = 3;
                Save(state);
            }
            else if (state.step == 3 && machine.текущееСостояние == "Готово")
            {
                Check(fixture.журнал.Count == 3 && fixture.журнал[1] == "выход:Ожидание"
                    && fixture.журнал[2] == "вход:Готово", "Update нарушил порядок событий.");
                machine.enabled = false;
                state.frame = Time.frameCount;
                state.step = 4;
                Save(state);
            }
            else if (state.step == 4 && Time.frameCount >= state.frame + 3)
            {
                machine.enabled = true;
                state.frame = Time.frameCount;
                state.step = 5;
                Save(state);
            }
            else if (state.step == 5 && Time.frameCount >= state.frame + 3)
            {
                Check(machine.текущееСостояние == "Готово" && fixture.журнал.Count == 3,
                    "Повторное включение вызвало повторный вход.");
                machine.НайтиСостояние("Готово").приВходе.Вызвать();
                Check(fixture.журнал.Count == 4 && fixture.журнал[3] == "вход:Готово",
                    "Первый отдельный вызов события не выполнен.");
                state.frame = Time.frameCount;
                state.step = 7;
                Save(state);
            }
            else if (state.step == 7 && Time.frameCount >= state.frame + 3)
            {
                machine.НайтиСостояние("Готово").приВходе.Вызвать();
                Check(fixture.журнал.Count == 5 && fixture.журнал[4] == "вход:Готово",
                    "Событие в следующем кадре не выполнено.");
                state.step = 6;
                Save(state);
                EditorApplication.ExitPlaymode();
            }
        }
        catch (Exception e) { Fail(e); }
    }

    static void Finish(State state, bool success)
    {
        EditorApplication.update -= Tick;
        try
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (AssetDatabase.GUIDToAssetPath(state.guid) == state.folder) AssetDatabase.DeleteAsset(state.folder);
            }
        }
        catch (Exception e) { success = false; state.error = e.ToString(); }
        SessionState.EraseString(Key);
        if (success) Debug.Log("STAGE044 PLAYMODE PASS");
        else Debug.LogError("STAGE044 PLAYMODE FAIL: " + state.error);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
#endif
