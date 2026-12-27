#if UNITY_EDITOR
using UnityEditor;
#endif
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Запускает сцены и рассказывает про них. Список сцен настраивается в меню Runity - Список сцен
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Сохранения и сцены/Сцены", 1902)]
public class Сцены : RunityComponent
{
    protected override void OnEnable() => Сохраняемый.играЗагружена += ПриЗагрузкеИгры;
    protected override void OnDisable() => Сохраняемый.играЗагружена -= ПриЗагрузкеИгры;

    [SerializeField] События _приЗагрузкеИгры;
    /// <summary>Срабатывает после восстановления сохранения и первого кадра сцены.</summary>
    public События приЗагрузкеИгры => _приЗагрузкеИгры;
    void ПриЗагрузкеИгры()
    {
        if (gameObject.scene == SceneManager.GetActiveScene()) _приЗагрузкеИгры.ВызватьИз(this, "приЗагрузкеИгры");
    }

    [SerializeField] ЭкранЗагрузки _экранЗагрузки;
    /// <summary>
    /// Какой экран загрузки показывать при переходах, начиная с этой сцены. Это образец (префаб) с компонентом Экран загрузки.
    /// Если пусто, остаётся тот, что был выбран раньше
    /// </summary>
    public ЭкранЗагрузки экранЗагрузкиСцены { get => _экранЗагрузки; set => _экранЗагрузки = value; }

    static ЭкранЗагрузки выбранныйЭкран;

    static AsyncOperation переход;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Сбросить()
    {
        выбранныйЭкран = null;
        переход = null;
    }

    internal static bool МожноНачатьПереход =>
        ЭкранЗагрузки.текущий == null && (переход == null || переход.isDone);

    internal static AsyncOperation БезопасноНачать(Func<AsyncOperation> начать)
    {
        try
        {
            переход = начать();
            return переход;
        }
        catch (Exception ошибка)
        {
            Debug.LogException(ошибка);
            return null;
        }
    }

    static bool НачатьПереход(Func<AsyncOperation> начать, Action приОтказе = null)
    {
        if (!МожноНачатьПереход) return false;
        try { return ЭкранЗагрузки.Начать(начать, приОтказе) || БезопасноНачать(начать) != null; }
        catch (Exception ошибка)
        {
            Debug.LogException(ошибка);
            return false;
        }
    }

    /// <summary>
    /// Какой экран загрузки показывается при переходах между сценами. Его можно менять прямо во время игры.
    /// Если не выбран, берётся образец «Экран загрузки» из папки Resources, а если и его нет - сцены загружаются без экрана
    /// </summary>
    public static ЭкранЗагрузки экранЗагрузки
    {
        get => выбранныйЭкран != null ? выбранныйЭкран : ЭкранЗагрузки.образец;
        set => выбранныйЭкран = value;
    }

    void Awake()
    {
        if (_экранЗагрузки != null) экранЗагрузки = _экранЗагрузки;
    }

    /// <summary>
    /// Запускает указанную сцену
    /// </summary>
    public static void Запустить(Число номерСцены)
    {
        if (номерСцены >= 0 && номерСцены < количествоСцен)
        {
            ЗагрузитьСцену(номерСцены);
        }
        else
        {
            Консоль.НапечататьОшибку($"Сцены под номером {номерСцены} нет среди зарегистрированных. Всего зарегистрировано {количествоСцен} сцен. Вы можете зарегистрировать новые сцены через меню Runity - Список сцен");
        }
    }
    /// <summary>
    /// Запускает указанную сцену. В редакторе её можно запустить, даже если её нет в списке сцен
    /// </summary>
    public static void Запустить(Строка имяСцены) => ПопробоватьЗапустить(имяСцены);

    internal static bool ПопробоватьЗапустить(string имя, Action<Scene> послеЗагрузки = null,
        Action передЗагрузкой = null, Action приОтказе = null)
    {
        if (!ПроверитьНаличиеСцены(имя))
        {
#if UNITY_EDITOR
            ПутьВПроекте(имя, out bool неоднозначно);
            if (неоднозначно)
            {
                Консоль.НапечататьОшибку($"Имя сцены «{имя}» неоднозначно. Укажите полный путь к сцене.");
                return false;
            }
#endif
            Консоль.НапечататьОшибку($"Сцены {имя} нет среди зарегистрированных. Вы можете зарегистрировать новые сцены через меню Runity - Список сцен");
            return false;
        }

        return НачатьПереход(() =>
        {
            AsyncOperation операция = ЗагрузитьФоном(имя);
            if (операция != null) передЗагрузкой?.Invoke();
            if (операция != null && послеЗагрузки != null)
                операция.completed += _ => послеЗагрузки(SceneManager.GetActiveScene());
            return операция;
        }, приОтказе);
    }

    static bool ЗагрузитьСцену(Число номер) =>
        НачатьПереход(() => SceneManager.LoadSceneAsync((int)номер));

    /// <summary>
    /// Запускает текущую сцену заново
    /// </summary>
    public static void Перезапустить() => ПопробоватьПерезапустить();

    internal static bool ПопробоватьПерезапустить(Action послеНачала = null)
    {
        Scene сцена = SceneManager.GetActiveScene();
        return НачатьПереход(() =>
        {
            AsyncOperation операция = ЗагрузитьФоном(сцена);
            if (операция != null) послеНачала?.Invoke();
            return операция;
        });
    }

    // Загружает сцену по имени. В редакторе находит её в проекте, даже если её нет в списке сцен
    internal static AsyncOperation ЗагрузитьФоном(string имя)
    {
#if UNITY_EDITOR
        // В редакторе сцена грузится по пути: так она загрузится, даже если список сцен поменяли уже во время игры
        string путь = ПутьВПроекте(имя);
        if (путь != null)
        {
            return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(путь, new LoadSceneParameters(LoadSceneMode.Single));
        }
#endif
        return SceneManager.LoadSceneAsync(имя);
    }

    internal static AsyncOperation ЗагрузитьФоном(Scene сцена)
    {
#if UNITY_EDITOR
        if (НомерВСпискеСборки(сцена) < 0)
        {
            if (string.IsNullOrEmpty(сцена.path))
            {
                Консоль.НапечататьОшибку("Нельзя перезапустить сцену без сохранённого файла.");
                return null;
            }
            return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(сцена.path, new LoadSceneParameters(LoadSceneMode.Single));
        }
#endif
        if (сцена.buildIndex < 0 || сцена.buildIndex >= SceneManager.sceneCountInBuildSettings)
        {
            Консоль.НапечататьОшибку("Текущей сцены нет в списке сборки. Добавьте её через Runity → Список сцен.");
            return null;
        }
        return SceneManager.LoadSceneAsync(сцена.buildIndex);
    }

    // В редакторе Unity может дать открытой сцене временный номер даже вне списка сборки.
    static int НомерВСпискеСборки(Scene сцена)
    {
#if UNITY_EDITOR
        int номер = 0;
        foreach (EditorBuildSettingsScene запись in EditorBuildSettings.scenes)
        {
            if (!запись.enabled) continue;
            if (!string.IsNullOrEmpty(сцена.path) && запись.path == сцена.path) return номер;
            номер++;
        }
        return -1;
#else
        return сцена.buildIndex;
#endif
    }

#if UNITY_EDITOR
    static string ПутьВПроекте(string имя) => ПутьВПроекте(имя, out _);

    static string ПутьВПроекте(string имя, out bool неоднозначно)
    {
        неоднозначно = false;
        if (string.IsNullOrWhiteSpace(имя)) return null;
        if (имя.Contains("/"))
            return AssetDatabase.LoadAssetAtPath<SceneAsset>(имя) != null ? имя : null;

        // Unity выбирает первую сцену с таким именем в списке сборки.
        // Соблюдаем тот же порядок при запуске в редакторе.
        foreach (EditorBuildSettingsScene запись in EditorBuildSettings.scenes)
            if (запись.enabled && System.IO.Path.GetFileNameWithoutExtension(запись.path) == имя &&
                AssetDatabase.LoadAssetAtPath<SceneAsset>(запись.path) != null)
                return запись.path;

        string найденныйПуть = null;
        foreach (string guid in AssetDatabase.FindAssets("t:Scene " + имя))
        {
            string путь = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(путь) != имя) continue;
            if (найденныйПуть != null && найденныйПуть != путь)
            {
                неоднозначно = true;
                return null;
            }
            найденныйПуть = путь;
        }
        return найденныйПуть;
    }
#endif

    /// <summary>
    /// Запускает сцену со следующим номером
    /// </summary>
    public static Флажок ЗапуститьСледующую()
    {
        int номер = НомерВСпискеСборки(SceneManager.GetActiveScene());
        if (номер < 0 || номер >= количествоСцен)
        {
            Консоль.НапечататьОшибку("Текущей сцены нет в списке сборки. Следующая сцена не выбрана. Добавьте текущую через Runity → Список сцен.");
            return false;
        }
        if (номер + 1 < количествоСцен)
        {
            return ЗагрузитьСцену(номер + 1);
        }
        else
        {
            Консоль.НапечататьОшибку($"Следующая сцена не существует!. Всего зарегистрировано {количествоСцен} сцен. Вы можете зарегистрировать новые сцены через меню Runity - Список сцен");
            return false;
        }
    }
    /// <summary>
    /// Запускает сцену с предыдущим номером
    /// </summary>
    public static Флажок ЗапуститьПредыдущую()
    {
        int номер = НомерВСпискеСборки(SceneManager.GetActiveScene());
        if (номер < 0 || номер >= количествоСцен)
        {
            Консоль.НапечататьОшибку("Текущей сцены нет в списке сборки. Предыдущая сцена не выбрана. Добавьте текущую через Runity → Список сцен.");
            return false;
        }
        if (номер > 0)
        {
            return ЗагрузитьСцену(номер - 1);
        }
        else
        {
            Консоль.НапечататьОшибку("Предыдущая сцена не существует!");
            return false;
        }
    }
    /// <summary>
    /// Номер текущей сцены. Если записать сюда другой номер, запустится другая сцена
    /// </summary>
    public static Число номерАктивнойСцены
    {
        get => НомерВСпискеСборки(SceneManager.GetActiveScene());
        set => Запустить(value);
    }
    /// <summary>
    /// Имя текущей сцены
    /// </summary>
    public static Строка имяАктивнойСцены => SceneManager.GetActiveScene().name;
    /// <summary>
    /// Сколько сцен зарегистрировано в игре
    /// </summary>
    public static Число количествоСцен
    {
        get
        {
#if UNITY_EDITOR
            int число = 0;
            foreach (EditorBuildSettingsScene запись in EditorBuildSettings.scenes)
                if (запись.enabled) число++;
            return число;
#else
            return SceneManager.sceneCountInBuildSettings;
#endif
        }
    }
    /// <summary>
    /// Даёт "да", если сцена с таким именем зарегистрирована
    /// </summary>
    public static Флажок ПроверитьНаличиеСцены(Строка имяСцены)
    {
        if (string.IsNullOrWhiteSpace(имяСцены)) return false;
#if UNITY_EDITOR
        // В редакторе можно запускать любые сцены проекта
        if (ПутьВПроекте(имяСцены, out bool неоднозначно) != null) return true;
        if (неоднозначно) return false;
#endif
        return Application.CanStreamedLevelBeLoaded(имяСцены);
    }
    /// <summary>
    /// Даёт имя зарегистрированной сцены по её номеру
    /// </summary>
    public static Строка ИмяСцены(Число номерСцены)
    {
        return System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(номерСцены));
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Сцены))]
internal class СценыEditor : RunityEditor<Сцены>
{
    SceneAsset выбраннаяСцена;

    protected override void Отрисовать()
    {

        // Номер считается с нуля, как в списке сцен
        int номер = Сцены.номерАктивнойСцены;
        EditorGUILayout.LabelField(new GUIContent("Текущая сцена", Справка.Описание(typeof(Сцены), nameof(Сцены.номерАктивнойСцены))),
            new GUIContent(номер >= 0 ? $"№{номер} «{(string)Сцены.имяАктивнойСцены}» из {(int)Сцены.количествоСцен}" : $"«{(string)Сцены.имяАктивнойСцены}» - без номера"));
        Отметить(nameof(Сцены.номерАктивнойСцены), nameof(Сцены.имяАктивнойСцены), nameof(Сцены.количествоСцен));
        if (номер < 0)
        {
            string путь = SceneManager.GetActiveScene().path;
            if (Array.Exists(EditorBuildSettings.scenes, сцена => сцена.path == путь && !сцена.enabled))
                Текст("Сцена отключена в списке сборки. Включите её через Runity → Список сцен, если она нужна в игре.", MessageType.Warning);
            else
            {
                Текст("Этой сцены нет в списке сцен. В редакторе она запускается по имени, а в собранную игру не попадёт.", MessageType.Warning);
                if (!string.IsNullOrEmpty(путь) && GUILayout.Button("Добавить в список сцен"))
                    СписокСцен.ДобавитьВСборку(путь);
            }
        }

        Пробел();

        Поле("Экран загрузки", x => x.экранЗагрузкиСцены, (title, value) => ПолеОбъекта<ЭкранЗагрузки>(title, value, false));
        if (компонент.экранЗагрузкиСцены == null)
        {
            Текст(ЭкранЗагрузки.образец != null ? "Используется общий экран загрузки из папки Resources" : "Экрана загрузки нет: сцены загружаются сразу. Создайте его: правый клик в окне Project - Create - Runity - Интерфейс - Экран загрузки");
        }

        Пробел();

        Кнопка("Настроить список сцен", СписокСцен.ОткрытьВРедакторе);

        Пробел();

        if (!Application.isPlaying)
        {
            Текст("Переключать сцены можно во время игры");
            return;
        }

        выбраннаяСцена = (SceneAsset)EditorGUILayout.ObjectField(
            new GUIContent("Сцена для запуска", "В редакторе можно выбрать любую сцену проекта."), выбраннаяСцена, typeof(SceneAsset), false);
        using (new EditorGUI.DisabledScope(выбраннаяСцена == null))
        {
            if (GUILayout.Button("Запустить выбранную сцену"))
                Сцены.Запустить((Строка)AssetDatabase.GetAssetPath(выбраннаяСцена));
        }

        КнопкаМетода("Запустить предыдущую", nameof(Сцены.ЗапуститьПредыдущую), () =>
        {
            Сцены.ЗапуститьПредыдущую();
        });

        КнопкаМетода("Перезапустить текущую", nameof(Сцены.Перезапустить), () =>
        {
            Сцены.Перезапустить();
        });

        КнопкаМетода("Запустить следующую", nameof(Сцены.ЗапуститьСледующую), () =>
        {
            Сцены.ЗапуститьСледующую();
        });
    }
}
#endif
