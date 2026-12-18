#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Скопируйте этот файл и RunityStage009Probe.cs в Runtime/Scripts пакета в пустом проекте.
// Запуск -batchmode -nographics -executeMethod Stage009Unity.Run без -quit.
public static class Stage009Unity
{
    const string Активна = "Runity.Stage009.Active";
    const string Папка = "Runity.Stage009.Folder";
    const string Проход = "Runity.Stage009.Pass";
    const string Настройки = "Runity.Stage009.Options";
    const string НастройкиВключены = "Runity.Stage009.OptionsEnabled";
    const BindingFlags Поля = BindingFlags.Instance | BindingFlags.NonPublic;
    static int проверок, завершение;
    static IEnumerator тест;
    static double крайнийСрок;
    static InputSettings.BackgroundBehavior фон;
    static InputSettings.EditorInputBehaviorInPlayMode фокус;

    static void Проверить(bool условие, string описание)
    {
        if (!условие) throw new InvalidOperationException(описание);
        проверок++;
    }

    static void Поле(object цель, string имя, object значение) =>
        цель.GetType().GetField(имя, Поля).SetValue(цель, значение);

    static void ШагСпавнера(Спавнер спавнер) =>
        typeof(Спавнер).GetMethod("FixedUpdate", Поля).Invoke(спавнер, null);

    static События Действие(RunityStage009Probe цель, string метод)
    {
        var вариант = Событие.Варианты(цель.gameObject).Single(в => в.владелец == цель && в.член.Name == метод);
        return new События { события = new List<Событие> { new Событие
        {
            объект = цель.gameObject, компонент = вариант.название, компонентЦели = цель,
            сигнатура = Событие.Подпись(вариант), типЦели = Событие.ИмяТипа(вариант.типЦели)
        } } };
    }

    [MenuItem("Runity/Проверки/Этап 009 (пустой проект)")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount != 1 ||
            SceneManager.GetActiveScene().rootCount != 0 || SceneManager.GetActiveScene().isDirty ||
            EditorBuildSettings.scenes.Length != 0 ||
            AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Length != 0)
            throw new InvalidOperationException("Запустите в отдельном пустом проекте без списка сцен.");

        string имя = "__RunityStage009_" + Guid.NewGuid().ToString("N");
        string папка = "Assets/" + имя;
        AssetDatabase.CreateFolder("Assets", имя);
        SessionState.SetString(Папка, папка);
        SessionState.SetInt(Настройки, (int)EditorSettings.enterPlayModeOptions);
        SessionState.SetBool(НастройкиВключены, EditorSettings.enterPlayModeOptionsEnabled);
        SessionState.SetInt(Проход, 1);
        SessionState.SetBool(Активна, true);
        foreach (string сцена in new[] { "A", "B", "Outside" })
        {
            var новая = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(новая, папка + "/" + сцена + ".unity");
        }
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(папка + "/A.unity", true),
            new EditorBuildSettingsScene(папка + "/B.unity", true)
        };
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        EditorSceneManager.OpenScene(папка + "/Outside.unity");
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Подключить()
    {
        EditorApplication.playModeStateChanged -= ПриСменеРежима;
        EditorApplication.playModeStateChanged += ПриСменеРежима;
    }

    static void ПриСменеРежима(PlayModeStateChange режим)
    {
        if (!SessionState.GetBool(Активна, false)) return;
        if (режим == PlayModeStateChange.EnteredPlayMode)
        {
            // В пакетном режиме окно игры не получает фокус.
            фон = InputSystem.settings.backgroundBehavior;
            фокус = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            проверок = 0;
            тест = Проверки();
            крайнийСрок = EditorApplication.timeSinceStartup + 180;
            EditorApplication.update += Шаг;
        }
        if (режим != PlayModeStateChange.EnteredEditMode) return;
        int проход = SessionState.GetInt(Проход, 1);
        if (завершение == 0 && проход == 1)
        {
            SessionState.SetInt(Проход, 2);
            EditorSceneManager.OpenScene(SessionState.GetString(Папка, "") + "/Outside.unity");
            EditorApplication.delayCall += EditorApplication.EnterPlaymode;
            return;
        }

        string папка = SessionState.GetString(Папка, "");
        SessionState.SetBool(Активна, false);
        EditorSettings.enterPlayModeOptions = (EnterPlayModeOptions)SessionState.GetInt(Настройки, 0);
        EditorSettings.enterPlayModeOptionsEnabled = SessionState.GetBool(НастройкиВключены, false);
        EditorBuildSettings.scenes = EditorBuildSettings.scenes
            .Where(сцена => !сцена.path.StartsWith(папка + "/", StringComparison.Ordinal)).ToArray();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        if (!string.IsNullOrEmpty(папка)) AssetDatabase.DeleteAsset(папка);
        if (Application.isBatchMode) EditorApplication.Exit(завершение);
    }

    static void Шаг()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > крайнийСрок) throw new TimeoutException("Время проверки истекло");
            if (тест.MoveNext()) return;
            Debug.Log($"PASS Runity 009, проход {SessionState.GetInt(Проход, 1)}: {проверок} проверок");
            завершение = 0;
        }
        catch (Exception ошибка)
        {
            Debug.LogException(ошибка);
            завершение = 1;
        }
        EditorApplication.update -= Шаг;
        InputSystem.settings.backgroundBehavior = фон;
        InputSystem.settings.editorInputBehaviorInPlayMode = фокус;
        EditorApplication.ExitPlaymode();
    }

    static Управление СоздатьВвод(string имя, InputActionAsset набор)
    {
        var объект = new GameObject(имя);
        объект.SetActive(false);
        var ввод = объект.AddComponent<PlayerInput>();
        ввод.actions = набор;
        ввод.defaultActionMap = "Проверка";
        ввод.defaultControlScheme = "Клавиатура";
        var управление = объект.AddComponent<Управление>();
        объект.SetActive(true);
        return управление;
    }

    static void Нажать(Keyboard клавиатура, params Key[] клавиши)
    {
        InputSystem.QueueStateEvent(клавиатура, new KeyboardState(клавиши));
        InputSystem.Update();
    }

    static IEnumerator Проверки()
    {
        int кадр = Time.frameCount + 2;
        while (Time.frameCount < кадр) yield return null;
        Проверить(Управление.main == null, "Нет старого поставщика при входе в Play Mode");
        Проверить(Mathf.Approximately(Time.timeScale, 1), "Нет старой паузы при входе в Play Mode");

        var клавиатура = InputSystem.AddDevice<Keyboard>();
        var набор = ScriptableObject.CreateInstance<InputActionAsset>();
        var другаяКарта = new InputActionMap("Другая");
        другаяКарта.AddAction("Вперёд", InputActionType.Button, "<Keyboard>/d");
        набор.AddActionMap(другаяКарта);
        var карта = new InputActionMap("Проверка");
        карта.AddAction("Вперёд", InputActionType.Button, "<Keyboard>/w");
        набор.AddActionMap(карта);
        набор.AddControlScheme("Клавиатура").WithRequiredDevice("<Keyboard>");
        var первый = СоздатьВвод("Первый ввод", набор);
        первый.оригинал.SwitchCurrentControlScheme("Клавиатура", клавиатура);
        var второй = СоздатьВвод("Второй ввод", набор);
        Проверить(Управление.main == первый && !второй.оригинал.enabled, "Второй поставщик ждёт");
        Нажать(клавиатура, Key.W);
        var обновитьВвод = typeof(Управление).GetMethod("Update", Поля);
        обновитьВвод.Invoke(первый, null);
        Проверить(Управление.вперёдНажато, "Нажатие видно в первом обновлении");
        обновитьВвод.Invoke(второй, null);
        Проверить(Управление.вперёдНажато, "Второй поставщик не стирает фронт нажатия");
        обновитьВвод.Invoke(первый, null);
        Проверить(!Управление.вперёдНажато && Управление.вперёдУдерживается, "Фронт длится одно обновление");
        кадр = Time.frameCount + 2;
        while (Time.frameCount < кадр) yield return null;
        Проверить(Управление.вперёдУдерживается,
            $"Клавиша удерживается, устройство {клавиатура.wKey.isPressed}, действие {первый.оригинал.actions.FindAction("Вперёд").IsPressed()}");
        Нажать(клавиатура);
        первый.оригинал.SwitchCurrentActionMap("Другая");
        Нажать(клавиатура, Key.D);
        обновитьВвод.Invoke(первый, null);
        Проверить(Управление.вперёдУдерживается, "При смене карты читается её действие");
        Нажать(клавиатура);
        первый.оригинал.SwitchCurrentActionMap("Проверка");
        Нажать(клавиатура, Key.W);
        обновитьВвод.Invoke(первый, null);
        первый.enabled = false;
        Проверить(!Управление.вперёдУдерживается && !Управление.вперёдНажато && !Управление.вперёдОтжато,
            "При смене поставщика очищены все флаги");
        Проверить(Управление.main == второй && второй.оригинал.enabled, "Второй поставщик стал активным");
        второй.оригинал.SwitchCurrentControlScheme("Клавиатура", клавиатура);
        Нажать(клавиатура);
        кадр = Time.frameCount + 2;
        while (Time.frameCount < кадр) yield return null;
        Проверить(!Управление.вперёдУдерживается, "Отпущенная клавиша не залипает");
        Нажать(клавиатура, Key.W);
        кадр = Time.frameCount + 2;
        while (Time.frameCount < кадр) yield return null;
        Проверить(Управление.вперёдУдерживается, "Новый поставщик читает ввод");
        второй.gameObject.SetActive(false);
        Проверить(!Управление.вперёдУдерживается && Управление.main == null, "Выключенный объект не создаёт замену");
        Нажать(клавиатура);
        Object.Destroy(первый.gameObject);
        Object.Destroy(второй.gameObject);
        Object.Destroy(набор);
        InputSystem.RemoveDevice(клавиатура);

        var касания = ПроверитьКасания();
        while (касания.MoveNext()) yield return null;

        ПроверитьПаузу();
        ПроверитьВидео();
        ПроверитьСпавн();

        // Переход из сцены вне списка не должен выбрать сцену с номером 0.
        Проверить(!EditorBuildSettings.scenes.Any(с => с.enabled && с.path == SceneManager.GetActiveScene().path) &&
            (int)Сцены.номерАктивнойСцены == -1, "Текущая сцена вне списка");
        var ошибки = new List<string>();
        void Записать(string текст, string стек, LogType тип) { if (тип == LogType.Error) ошибки.Add(текст); }
        Application.logMessageReceived += Записать;
        bool дальше = Сцены.ЗапуститьСледующую();
        bool назад = Сцены.ЗапуститьПредыдущую();
        Application.logMessageReceived -= Записать;
        Проверить(!дальше && !назад && ошибки.Count == 2 && ошибки.All(с => с.Contains("списке сборки")),
            "Переходы остановлены с понятной диагностикой");
        Проверить(Сцены.ПопробоватьЗапустить("A"), "Зарегистрированная сцена запускается");
        double срок = EditorApplication.timeSinceStartup + 30;
        while (SceneManager.GetActiveScene().name != "A" && EditorApplication.timeSinceStartup < срок) yield return null;
        Проверить(SceneManager.GetActiveScene().name == "A", "Загружена сцена A");
        Проверить(Сцены.ЗапуститьСледующую(), "Следующая сцена из списка");
        срок = EditorApplication.timeSinceStartup + 30;
        while (SceneManager.GetActiveScene().name != "B" && EditorApplication.timeSinceStartup < срок) yield return null;
        Проверить(SceneManager.GetActiveScene().name == "B", "Загружена сцена B");
    }

    static IEnumerator ПроверитьКасания()
    {
        var зона3 = new GameObject("Зона 3D");
        зона3.transform.position = new Vector3(1000, 0, 0);
        var тело3 = зона3.AddComponent<Rigidbody>();
        тело3.useGravity = false;
        тело3.constraints = RigidbodyConstraints.FreezeAll;
        зона3.AddComponent<BoxCollider>().isTrigger = true;
        var касание3 = зона3.AddComponent<Касание>();
        var проба3 = зона3.AddComponent<RunityStage009Probe>();
        Поле(касание3, "_приВходе", Действие(проба3, nameof(проба3.ПриКасании)));
        Поле(касание3, "_приВыходе", Действие(проба3, nameof(проба3.ПриВыходе)));
        var гость3 = new GameObject("Гость 3D");
        гость3.transform.position = new Vector3(1010, 0, 0);
        гость3.AddComponent<BoxCollider>();

        var зона2 = new GameObject("Зона 2D");
        зона2.transform.position = new Vector3(2000, 0, 0);
        var тело2 = зона2.AddComponent<Rigidbody2D>();
        тело2.gravityScale = 0;
        тело2.constraints = RigidbodyConstraints2D.FreezeAll;
        зона2.AddComponent<BoxCollider2D>().isTrigger = true;
        var касание2 = зона2.AddComponent<Касание>();
        var проба2 = зона2.AddComponent<RunityStage009Probe>();
        Поле(касание2, "_приВходе", Действие(проба2, nameof(проба2.ПриКасании)));
        Поле(касание2, "_приВыходе", Действие(проба2, nameof(проба2.ПриВыходе)));
        var гость2 = new GameObject("Гость 2D");
        гость2.transform.position = new Vector3(2010, 0, 0);
        гость2.AddComponent<BoxCollider2D>();

        гость3.transform.position = зона3.transform.position;
        гость2.transform.position = зона2.transform.position;
        Physics.SyncTransforms(); Physics2D.SyncTransforms();
        double срок = EditorApplication.timeSinceStartup + 15;
        while ((проба3.вызовы == 0 || проба2.вызовы == 0) && EditorApplication.timeSinceStartup < срок) yield return null;
        Проверить(проба3.вызовы == 1 && проба2.вызовы == 1 && касание3.внутри && касание2.внутри,
            "Касания 2D и 3D с телом у зоны");
        гость3.transform.position += Vector3.right * 10;
        гость2.transform.position += Vector3.right * 10;
        Physics.SyncTransforms(); Physics2D.SyncTransforms();
        срок = EditorApplication.timeSinceStartup + 15;
        while ((проба3.выходы == 0 || проба2.выходы == 0) && EditorApplication.timeSinceStartup < срок) yield return null;
        Проверить(проба3.выходы == 1 && проба2.выходы == 1 && !касание3.внутри && !касание2.внутри,
            "Выход из обеих зон");
        Object.Destroy(зона3); Object.Destroy(гость3); Object.Destroy(зона2); Object.Destroy(гость2);
    }

    static void ПроверитьПаузу()
    {
        Время.скоростьИгры = 0.35f;
        var меню = new GameObject("Меню").AddComponent<ИгровоеМеню>();
        var панель = new GameObject("Панель").AddComponent<ГруппаИнтерфейса>();
        панель.времяПерехода = 0;
        меню.пауза = панель;
        var окно = new GameObject("Диалог").AddComponent<ОкноДиалога>();
        окно.останавливатьИгру = true;
        var диалог = ScriptableObject.CreateInstance<Диалог>();
        var проба = new GameObject("События").AddComponent<RunityStage009Probe>();
        проба.меню = меню;
        Поле(окно, "_приНачале", Действие(проба, nameof(проба.ОткрытьПаузу)));

        // Меню открывается из события начала диалога.
        окно.Начать(диалог);
        Проверить(меню.остановлена && окно.идётРазговор && Time.timeScale == 0, "Обе паузы активны");
        Мышка.режим = РежимМышки.Отключенная;
        Проверить(Мышка.режим == РежимМышки.Свободная, "Смена режима камеры сохраняет свободный курсор на паузе");
        var режимКамеры = typeof(Мышка).GetField("режимДоОкон", BindingFlags.Static | BindingFlags.NonPublic);
        Проверить((РежимМышки)режимКамеры.GetValue(null) == РежимМышки.Отключенная, "Новый режим камеры запомнен");
        окно.Закончить();
        Проверить(меню.остановлена && Time.timeScale == 0 && Мышка.курсорОсвобождён,
            "Конец диалога оставляет паузу меню и курсор");
        Время.скоростьИгры = 0.6f;
        Проверить(Time.timeScale == 0, "Смена скорости не снимает паузу");
        меню.Продолжить();
        Проверить(Mathf.Approximately(Time.timeScale, 0.6f) && !Мышка.курсорОсвобождён,
            "После последней паузы восстановлена новая скорость");
        // В пакетном режиме ОС может не разрешить захват курсора.
        Мышка.режим = РежимМышки.Свободная;

        Поле(окно, "_приНачале", new События());
        меню.Пауза(); меню.Пауза();
        окно.Начать(диалог); окно.Начать(диалог);
        меню.Продолжить(); меню.Продолжить();
        Проверить(Time.timeScale == 0 && окно.идётРазговор && Мышка.курсорОсвобождён,
            "Продолжение меню оставляет паузу диалога");
        окно.enabled = false;
        Проверить(!окно.идётРазговор && Mathf.Approximately(Time.timeScale, 0.6f),
            "Выключение окна завершает разговор и освобождает паузу");

        окно.enabled = true;
        окно.Начать(диалог); меню.Пауза();
        меню.enabled = false;
        Проверить(Time.timeScale == 0 && окно.идётРазговор, "Выключение меню не снимает паузу диалога");
        окно.Закончить();
        Проверить(Mathf.Approximately(Time.timeScale, 0.6f), "Скорость сохранена после отключения меню");
        меню.enabled = true; меню.Пауза(); меню.enabled = false;
        Проверить(!меню.остановлена && Mathf.Approximately(Time.timeScale, 0.6f), "Меню освобождает свою паузу");
        var собеседник = new GameObject("Собеседник").AddComponent<Собеседник>();
        собеседник.окно = окно; собеседник.диалог = диалог;
        собеседник.Поговорить();
        Проверить(собеседник.говорит && окно.идётРазговор && Time.timeScale == 0, "Собеседник начал разговор");
        собеседник.enabled = false;
        Проверить(!собеседник.говорит && !окно.идётРазговор && Mathf.Approximately(Time.timeScale, 0.6f),
            "Отключение собеседника завершает разговор");
        собеседник.enabled = true; проба.собеседник = собеседник;
        Поле(собеседник, "_приНачалеРазговора", Действие(проба, nameof(проба.ВыключитьСобеседника)));
        собеседник.Поговорить();
        Проверить(!собеседник.говорит && !окно.идётРазговор && Mathf.Approximately(Time.timeScale, 0.6f),
            "Отключение из события начала не оставляет подписку и паузу");
        проба.окно = окно; проба.диалог = диалог;
        Поле(окно, "_приНачале", Действие(проба, nameof(проба.ПовторитьДиалог)));
        окно.Начать(диалог);
        Проверить(проба.вызовы == 1 && окно.идётРазговор, "Повторный запуск из события не зацикливается");
        окно.Закончить();
        Object.Destroy(собеседник.gameObject);
        Object.Destroy(меню.gameObject); Object.Destroy(панель.gameObject); Object.Destroy(окно.gameObject);
        Object.Destroy(проба.gameObject); Object.Destroy(диалог);
        Время.скоростьИгры = 1;
    }

    static ВидеоСКамеры Экран(string имя, Texture картинка)
    {
        var объект = new GameObject(имя, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        объект.GetComponent<RawImage>().texture = картинка;
        return объект.AddComponent<ВидеоСКамеры>();
    }

    static void ПроверитьВидео()
    {
        var камера = new GameObject("Камера").AddComponent<Camera>();
        var другая = new GameObject("Другая камера").AddComponent<Camera>();
        var цель = new RenderTexture(64, 64, 16);
        var внешняяЦель = new RenderTexture(32, 32, 16);
        камера.targetTexture = цель;
        var первый = Экран("Экран 1", Texture2D.whiteTexture);
        var второй = Экран("Экран 2", Texture2D.blackTexture);
        первый.камера = камера;
        var общая = камера.targetTexture;
        второй.камера = камера;
        первый.Включить(); второй.Включить();
        Проверить(общая != null && общая != цель && первый.оригинал.texture == общая && второй.оригинал.texture == общая,
            "Два экрана используют одну текстуру камеры");
        первый.enabled = false;
        Проверить(первый.оригинал.texture == Texture2D.whiteTexture && камера.targetTexture == общая,
            "Первый экран восстановлен, второй продолжает работать");
        второй.камера = другая;
        Проверить(камера.targetTexture == цель && другая.targetTexture == второй.оригинал.texture,
            "При смене камеры прежняя цель восстановлена");
        другая.targetTexture = внешняяЦель;
        второй.оригинал.texture = Texture2D.grayTexture;
        второй.enabled = false;
        Проверить(другая.targetTexture == внешняяЦель && второй.оригинал.texture == Texture2D.grayTexture,
            "Внешние изменения цели и картинки сохранены");
        второй.enabled = true; второй.enabled = false;
        Проверить(другая.targetTexture == внешняяЦель && второй.оригинал.texture == Texture2D.grayTexture,
            "Повторное включение восстанавливает новые значения");
        Object.Destroy(первый.gameObject); Object.Destroy(второй.gameObject);
        Object.Destroy(камера.gameObject); Object.Destroy(другая.gameObject);
        Object.Destroy(цель); Object.Destroy(внешняяЦель);
    }

    static void ПроверитьСпавн()
    {
        var образец = new GameObject("Образец");
        образец.SetActive(false);
        var спавнер = new GameObject("Спавнер").AddComponent<Спавнер>();
        спавнер.когоКопирует = образец;
        спавнер.количество = 3;
        спавнер.пауза = true;
        var проба = new GameObject("События спавна").AddComponent<RunityStage009Probe>();
        проба.спавнер = спавнер;
        Поле(спавнер, "_приСпавне", Действие(проба, nameof(проба.ПриКопии)));
        Поле(спавнер, "осталосьДоСпавна", 100f);
        спавнер.СрочныйСпавн();
        спавнер.пауза = false;
        Время.скоростьИгры = 0; спавнер.СрочныйСпавн(); Время.скоростьИгры = 1;
        ШагСпавнера(спавнер);
        Проверить(проба.вызовы == 0 && спавнер.количество == 3, "Запросы на паузе пропущены");
        спавнер.СрочныйСпавн(); спавнер.СрочныйСпавн();
        спавнер.пауза = true; ШагСпавнера(спавнер);
        Проверить(проба.вызовы == 0, "Принятые запросы ждут окончания паузы");
        спавнер.пауза = false;
        ШагСпавнера(спавнер);
        Проверить(проба.вызовы == 1 && спавнер.количество == 2, "Первый запрос создаёт одну копию");
        ШагСпавнера(спавнер); ШагСпавнера(спавнер);
        Проверить(проба.вызовы == 3 && спавнер.количество == 0, "Повторный запрос из события выполнен");
        спавнер.СрочныйСпавн(); ШагСпавнера(спавнер);
        Проверить(проба.вызовы == 3, "Лимит не превышен");
        спавнер.количество = 1;
        Поле(спавнер, "осталосьДоСпавна", 100f);
        спавнер.СрочныйСпавн(); спавнер.enabled = false; спавнер.enabled = true;
        ШагСпавнера(спавнер);
        Проверить(проба.вызовы == 3, "Отключение очищает очередь");
        Object.Destroy(спавнер.gameObject); Object.Destroy(образец); Object.Destroy(проба.gameObject);
    }
}
#endif
