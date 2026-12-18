#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Виртуальная мышь проходит через Input System, GraphicRaycaster и EventSystem.
// Физический ввод и масштабирование интерфейса проверяются отдельно.
[InitializeOnLoad]
public static class Stage014Input
{
    const string Ключ = "Runity014Input";
    static int шаг, нажатий, опусканий, отпусканий;
    static Mouse мышь;
    static Vector2 точка;
    static double крайнийСрок;
    static Camera камера;
    static RenderTexture цель;
    static Счётчик счётчик;
    static Button кнопка;
    static InputSystemUIInputModule модуль;
    static EventSystem события;
    static bool завершено;
    static int сигналовТочки, сигналовКнопки;
    static Vector2 точкаДействия;
    static float кнопкаДействия;

    static void Привязать(КнопкаИнтерфейса кнопка)
    {
        const BindingFlags флаги = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var варианты = (IEnumerable)typeof(Событие).GetMethod("Варианты", флаги).Invoke(null, new object[] { счётчик.gameObject });
        object выбор = null;
        foreach (object вариант in варианты)
        {
            Type тип = вариант.GetType();
            var владелец = (Component)тип.GetField("владелец").GetValue(вариант);
            var метод = тип.GetField("член").GetValue(вариант) as MethodInfo;
            if (владелец == счётчик && метод?.Name == "Прибавить" &&
                метод.GetParameters().Select(п => п.ParameterType).SequenceEqual(new[] { typeof(Число) }))
            { выбор = вариант; break; }
        }
        if (выбор == null) throw new Exception("Не найдено действие счётчика");
        var данные = new SerializedObject(кнопка);
        var события = данные.FindProperty("_приНажатии").FindPropertyRelative("события");
        события.arraySize = 1;
        var событие = события.GetArrayElementAtIndex(0);
        typeof(Событие).Assembly.GetType("СобытиеDrawer", true).GetMethod("ВыбратьДействие", флаги)
            .Invoke(null, new[] { (object)событие, выбор, false });
        событие.FindPropertyRelative("объект").objectReferenceValue = счётчик.gameObject;
        событие.FindPropertyRelative("_int").intValue = 1;
        данные.ApplyModifiedProperties();
    }

    static Stage014Input()
    {
        EditorApplication.playModeStateChanged += ПриСменеРежима;
        EditorApplication.update += Шаг;
    }

    public static void Run()
    {
        if (!Application.isBatchMode || System.IO.Directory.GetParent(Application.dataPath)?.Name != "Runity-012-Verification-20261218")
            throw new Exception("Запускайте только в отдельном проверочном проекте этапа 012.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Ключ, true);
        SessionState.SetInt(Ключ + "Result", 1);
        EditorApplication.isPlaying = true;
    }

    static void ПриСменеРежима(PlayModeStateChange состояние)
    {
        if (!SessionState.GetBool(Ключ, false)) return;
        if (состояние == PlayModeStateChange.EnteredPlayMode)
        {
            try
            {
                // В пакетном запуске окно Game не получает фокус.
                SessionState.SetInt(Ключ + "Фон", (int)InputSystem.settings.backgroundBehavior);
                SessionState.SetInt(Ключ + "Редактор", (int)InputSystem.settings.editorInputBehaviorInPlayMode);
                SessionState.SetInt(Ключ + "Обновление", (int)InputSystem.settings.updateMode);
                SessionState.SetBool(Ключ + "ВФоне", Application.runInBackground);
                SessionState.SetBool(Ключ + "Настроен", true);
                Application.runInBackground = true;
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
                мышь = InputSystem.AddDevice<Mouse>();
                события = new GameObject("События").AddComponent<EventSystem>();
                модуль = события.gameObject.AddComponent<InputSystemUIInputModule>();
                модуль.AssignDefaultActions();
                модуль.actionsAsset.devices = new InputDevice[] { мышь };
                модуль.point.action.performed += ПолученаТочка;
                модуль.leftClick.action.performed += ПолученаКнопка;
                камера = new GameObject("Камера").AddComponent<Camera>();
                цель = new RenderTexture(640, 480, 24);
                цель.Create();
                камера.targetTexture = цель;
                var холст = new GameObject("Холст", typeof(Canvas), typeof(GraphicRaycaster));
                var canvas = холст.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = камера;
                var объект = new GameObject("Кнопка", typeof(RectTransform), typeof(Image), typeof(Button));
                объект.transform.SetParent(холст.transform, false);
                var прямоугольник = объект.GetComponent<RectTransform>();
                прямоугольник.anchorMin = прямоугольник.anchorMax = new Vector2(0.5f, 0.5f);
                прямоугольник.sizeDelta = new Vector2(160, 60);
                счётчик = new GameObject("Счётчик").AddComponent<Счётчик>();
                Привязать(объект.AddComponent<КнопкаИнтерфейса>());
                кнопка = объект.GetComponent<Button>();
                кнопка.onClick.AddListener(() => нажатий++);
                // Наблюдаем события на самой кнопке. Их доставляет InputSystemUIInputModule.
                var наблюдатель = объект.AddComponent<EventTrigger>();
                void Наблюдать(EventTriggerType тип, UnityEngine.Events.UnityAction<BaseEventData> действие)
                {
                    var запись = new EventTrigger.Entry { eventID = тип };
                    запись.callback.AddListener(действие);
                    наблюдатель.triggers.Add(запись);
                }
                Наблюдать(EventTriggerType.PointerDown, _ => опусканий++);
                Наблюдать(EventTriggerType.PointerUp, _ => отпусканий++);
                Canvas.ForceUpdateCanvases();
                точка = RectTransformUtility.WorldToScreenPoint(камера, прямоугольник.position);
                шаг = нажатий = опусканий = отпусканий = 0;
                сигналовТочки = сигналовКнопки = 0;
                точкаДействия = Vector2.zero;
                кнопкаДействия = 0;
                завершено = false;
                крайнийСрок = EditorApplication.timeSinceStartup + 30;
                InputSystem.onBeforeUpdate += ПередВводом;
            }
            catch (Exception ошибка) { Debug.LogException(ошибка); EditorApplication.isPlaying = false; }
        }
        else if (состояние == PlayModeStateChange.ExitingPlayMode)
        {
            ОчиститьВвод();
        }
        else if (состояние == PlayModeStateChange.EnteredEditMode)
        {
            ОчиститьВвод();
            if (SessionState.GetBool(Ключ + "Настроен", false))
            {
                InputSystem.settings.backgroundBehavior = (InputSettings.BackgroundBehavior)SessionState.GetInt(Ключ + "Фон", 0);
                InputSystem.settings.editorInputBehaviorInPlayMode = (InputSettings.EditorInputBehaviorInPlayMode)SessionState.GetInt(Ключ + "Редактор", 0);
                InputSystem.settings.updateMode = (InputSettings.UpdateMode)SessionState.GetInt(Ключ + "Обновление", 0);
                Application.runInBackground = SessionState.GetBool(Ключ + "ВФоне", false);
                SessionState.EraseBool(Ключ + "Настроен");
            }
            int результат = SessionState.GetInt(Ключ + "Result", 1);
            SessionState.EraseBool(Ключ);
            EditorApplication.Exit(результат);
        }
    }

    static void ОчиститьВвод()
    {
        InputSystem.onBeforeUpdate -= ПередВводом;
        if (модуль != null)
        {
            if (модуль.point?.action != null) модуль.point.action.performed -= ПолученаТочка;
            if (модуль.leftClick?.action != null) модуль.leftClick.action.performed -= ПолученаКнопка;
            if (модуль.actionsAsset != null) модуль.actionsAsset.devices = null;
        }
        if (мышь != null) InputSystem.RemoveDevice(мышь);
        мышь = null;
        if (цель != null) { цель.Release(); UnityEngine.Object.DestroyImmediate(цель); }
        цель = null;
    }

    static void ПолученаТочка(InputAction.CallbackContext контекст)
    {
        if (контекст.control.device != мышь) return;
        сигналовТочки++;
        точкаДействия = контекст.ReadValue<Vector2>();
    }

    static void ПолученаКнопка(InputAction.CallbackContext контекст)
    {
        if (контекст.control.device != мышь) return;
        сигналовКнопки++;
        кнопкаДействия = контекст.ReadValue<float>();
    }

    // EditorApplication.update читает отдельные буферы ввода. События ставятся
    // непосредственно перед динамическим обновлением игрока, затем EventSystem
    // обрабатывает их в обычном цикле сцены.
    static void ПередВводом()
    {
        if (InputState.currentUpdateType != InputUpdateType.Dynamic || мышь == null || завершено) return;
        try
        {
            if (шаг == 4 || шаг == 10 || шаг == 16)
            {
                Canvas.ForceUpdateCanvases();
                var запрос = new UniversalRenderPipeline.SingleCameraRequest { destination = цель };
                if (RenderPipeline.SupportsRenderRequest(камера, запрос)) RenderPipeline.SubmitRenderRequest(камера, запрос);
                var попадания = new List<RaycastResult>();
                события.RaycastAll(new PointerEventData(события) { position = точка }, попадания);
                var попаданиеМодуля = модуль.GetLastRaycastResult(мышь.deviceId);
                Debug.Log($"Runity 014 UI: шаг {шаг}, модуль {события.currentInputModule}, " +
                    $"действия {модуль.point?.action?.enabled}/{модуль.leftClick?.action?.enabled}, " +
                    $"сигналы {сигналовТочки}/{сигналовКнопки}, значения {точкаДействия}/{кнопкаДействия}, " +
                    $"луч {попаданиеМодуля.gameObject}, вниз/вверх/нажатия {опусканий}/{отпусканий}/{нажатий}");
                if (события.currentInputModule != модуль || !модуль.point.action.enabled || !модуль.leftClick.action.enabled)
                    throw new Exception("Модуль Input System не активен или его действия выключены. Нужен Active Input Handling = Input System или Both.");
                if (попадания.Count == 0 || попадания[0].gameObject.GetComponentInParent<Button>() != кнопка)
                    throw new Exception("Луч интерфейса не попадает в кнопку проверочной сцены.");
                if (шаг > 4 && (сигналовТочки == 0 || сигналовКнопки < (шаг == 10 ? 2 : 4) ||
                    Vector2.Distance(точкаДействия, точка) > 0.1f || кнопкаДействия != 0 ||
                    попаданиеМодуля.gameObject == null || попаданиеМодуля.gameObject.GetComponentInParent<Button>() != кнопка))
                    throw new Exception("Действия Input System или луч модуля не дошли до кнопки.");
            }

            if (шаг == 10)
            {
                if (опусканий != 1 || отпусканий != 1 || нажатий != 1)
                    throw new Exception($"Маршрут указателя не сработал: вниз/вверх/нажатия {опусканий}/{отпусканий}/{нажатий}.");
                if ((int)счётчик.значение != 1)
                    throw new Exception("Указатель нажал кнопку, но событие Runity не изменило счётчик.");
                кнопка.interactable = false;
            }
            if (шаг == 16)
            {
                if (опусканий != 2 || отпусканий != 2 || нажатий != 1 || (int)счётчик.значение != 1)
                    throw new Exception("Отключённая кнопка или маршрут указателя сработали неверно.");
                Debug.Log("PASS Runity 014 routed UI input");
                SessionState.SetInt(Ключ + "Result", 0);
                завершено = true;
                return;
            }
            var состояние = new MouseState { position = точка };
            if (шаг == 5 || шаг == 6 || шаг == 11 || шаг == 12) состояние = состояние.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(мышь, состояние);
            шаг++;
        }
        catch (Exception ошибка)
        {
            Debug.LogException(ошибка);
            завершено = true;
        }
    }

    static void Шаг()
    {
        if (!SessionState.GetBool(Ключ, false) || !EditorApplication.isPlaying) return;
        if (!завершено && EditorApplication.timeSinceStartup <= крайнийСрок) return;
        if (!завершено) Debug.LogError($"Истекло время проверки ввода на шаге {шаг}. Проверьте Active Input Handling и обновления Input System.");
        ОчиститьВвод();
        EditorApplication.isPlaying = false;
    }
}
#endif
