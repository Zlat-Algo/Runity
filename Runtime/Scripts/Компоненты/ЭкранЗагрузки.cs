using System;
using System.Collections;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Экран, который закрывает игру, пока грузится следующая сцена, и показывает, сколько загрузилось.
/// Он хранится образцом (префабом) и появляется сам при каждом переходе через Сцены. Какой образец использовать, выбирается в компоненте Сцены или в коде через Сцены.экранЗагрузки, а если не выбран - берётся «Экран загрузки» из папки Resources
/// и исчезает, когда сцена загрузилась. На сцену его класть не нужно. Создать образец: правый клик в окне Project - Create - Runity - Интерфейс - Экран загрузки
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasGroup))]
[AddComponentMenu("  Runity/Интерфейс/Экран загрузки", 1115)]
public class ЭкранЗагрузки : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable()
    {
        if (!идётЗагрузка) return;

        bool отменено = операция == null;
        StopAllCoroutines();
        if (операция != null) операция.allowSceneActivation = true;
        СброситьЭкран();
        if (отменено) СообщитьОбОтказе();
        else приОтказе = null;
        if (созданИзОбразца) Destroy(transform.root.gameObject);
    }

    [SerializeField] Картинка _полоска;
    /// <summary>
    /// Картинка в режиме Заполнение, которая показывает, сколько загрузилось
    /// </summary>
    public Картинка полоска { get => _полоска; set => _полоска = value; }

    [SerializeField] Graphic _текст;
    /// <summary>
    /// Текст, в котором пишется, сколько процентов загрузилось
    /// </summary>
    public Graphic текст { get => _текст; set => _текст = value; }

    [SerializeField] Строка _надпись = "Загрузка... {0}%";
    /// <summary>
    /// Что писать в тексте. Вместо {0} подставляются проценты
    /// </summary>
    public Строка надпись { get => _надпись; set => _надпись = value; }

    [SerializeField] Дробное _минимальноеВремя = 0.5f;
    /// <summary>
    /// Сколько секунд экран показывается хотя бы, даже если сцена загрузилась мгновенно. Так экран не мелькает
    /// </summary>
    public Дробное минимальноеВремя { get => _минимальноеВремя; set => _минимальноеВремя = value; }

    [SerializeField] Дробное _плавность = 0.3f;
    /// <summary>
    /// За сколько секунд экран плавно появляется и исчезает. 0 - без плавности
    /// </summary>
    public Дробное плавность { get => _плавность; set => _плавность = value; }

    [SerializeField] События _приНачалеЗагрузки;
    /// <summary>
    /// Срабатывает, когда началась загрузка сцены
    /// </summary>
    public События приНачалеЗагрузки => _приНачалеЗагрузки;

    [SerializeField] События _приОкончанииЗагрузки;
    /// <summary>
    /// Срабатывает, когда новая сцена загрузилась и экран исчез
    /// </summary>
    public События приОкончанииЗагрузки => _приОкончанииЗагрузки;

    /// <summary>
    /// Под каким именем образец экрана лежит в папке Resources
    /// </summary>
    public const string имяОбразца = "Экран загрузки";

    /// <summary>
    /// Образец экрана из папки Resources. Пусто, если образца нет: тогда сцены загружаются без экрана
    /// </summary>
    public static ЭкранЗагрузки образец
    {
        get
        {
            GameObject префаб = Resources.Load<GameObject>(имяОбразца);
            return префаб != null ? префаб.GetComponentInChildren<ЭкранЗагрузки>(true) : null;
        }
    }

    /// <summary>
    /// Экран, который показывается прямо сейчас. Пусто, если ничего не грузится
    /// </summary>
    public static ЭкранЗагрузки текущий { get; private set; }

    /// <summary>
    /// Даёт "да", пока идёт загрузка
    /// </summary>
    public Флажок идётЗагрузка { get; private set; }

    /// <summary>
    /// Сколько загрузилось: от 0 до 1
    /// </summary>
    public Дробное прогресс { get; private set; }

    CanvasGroup группа;
    AsyncOperation операция;
    Action приОтказе;
    bool созданИзОбразца;

    void Awake()
    {
        группа = GetComponent<CanvasGroup>();
        Показать(0);
    }

    void OnDestroy()
    {
        if (текущий == this) текущий = null;
    }

    // Создаёт экран из образца на время загрузки. Даёт "нет", если образца нет
    internal static bool Начать(Func<AsyncOperation> начать, Action приОтказе = null)
    {
        ЭкранЗагрузки шаблон = Сцены.экранЗагрузки;
        if (шаблон == null) return false;

        GameObject копия = Instantiate(шаблон.transform.root.gameObject);
        копия.name = шаблон.transform.root.name;
        ЭкранЗагрузки экран = копия.GetComponentInChildren<ЭкранЗагрузки>();
        // Экран в образце выключен: показать его нельзя, поэтому сцена загрузится обычным способом
        if (экран == null || !экран.isActiveAndEnabled)
        {
            Destroy(копия);
            Debug.LogWarning("Экран загрузки в образце выключен, поэтому сцена загрузится без него", шаблон);
            return false;
        }
        экран.созданИзОбразца = true;
        экран.приОтказе = приОтказе;
        экран.StartCoroutine(экран.Загрузка(начать));
        return true;
    }

    void Показать(float непрозрачность)
    {
        группа.alpha = непрозрачность;
        группа.blocksRaycasts = непрозрачность > 0;
        группа.interactable = непрозрачность > 0;
    }

    /// <summary>
    /// Показывает этот экран и загружает сцену по номеру
    /// </summary>
    public void Загрузить(Число номерСцены)
    {
        if (!isActiveAndEnabled || !Сцены.МожноНачатьПереход) return;
        if (номерСцены < 0 || номерСцены >= Сцены.количествоСцен)
        {
            Debug.LogWarning($"Сцены под номером {номерСцены} нет в списке сборки", this);
            return;
        }

        StartCoroutine(Загрузка(() => SceneManager.LoadSceneAsync((int)номерСцены)));
    }

    /// <summary>
    /// Показывает этот экран и загружает сцену по имени. В редакторе сцену можно запустить, даже если её нет в списке сцен
    /// </summary>
    public void Загрузить(Строка имяСцены)
    {
        if (!isActiveAndEnabled || !Сцены.МожноНачатьПереход) return;
        if (!Сцены.ПроверитьНаличиеСцены(имяСцены))
        {
            Debug.LogWarning($"Сцены «{имяСцены}» нет среди зарегистрированных", this);
            return;
        }

        string имя = имяСцены;
        StartCoroutine(Загрузка(() => Сцены.ЗагрузитьФоном(имя)));
    }

    /// <summary>
    /// Показывает этот экран и загружает текущую сцену заново
    /// </summary>
    public void Перезагрузить()
    {
        if (!isActiveAndEnabled || !Сцены.МожноНачатьПереход) return;
        Scene сцена = SceneManager.GetActiveScene();
        StartCoroutine(Загрузка(() => Сцены.ЗагрузитьФоном(сцена)));
    }

    IEnumerator Загрузка(Func<AsyncOperation> начать)
    {
        текущий = this;
        идётЗагрузка = да;
        прогресс = 0;
        if (!СообщитьОНачале())
        {
            Завершить(false);
            yield break;
        }
        if (!идётЗагрузка) yield break;

        yield return Плавно(0, 1);

        float начало = Time.unscaledTime;
        операция = Сцены.БезопасноНачать(начать);
        if (операция == null)
        {
            Завершить(false);
            yield break;
        }

        // Экран должен пережить выгрузку старой сцены.
        DontDestroyOnLoad(transform.root.gameObject);
        операция.allowSceneActivation = false;

        while (операция.progress < 0.9f || Time.unscaledTime - начало < минимальноеВремя)
        {
            прогресс = Mathf.Min(операция.progress / 0.9f, минимальноеВремя > 0 ? (Time.unscaledTime - начало) / минимальноеВремя : 1);
            ОбновитьПрогресс();
            yield return null;
        }

        прогресс = 1;
        ОбновитьПрогресс();
        операция.allowSceneActivation = true;
        while (!операция.isDone) yield return null;

        yield return Плавно(1, 0);
        // Сначала даём восстановленной сцене пройти первый кадр. Обработчик
        // окончания экрана уже должен иметь возможность сохранить или загрузить игру.
        while (!Сохраняемый.ГотовоЗавершитьЗагрузку) yield return null;
        Завершить(true);
    }

    bool СообщитьОНачале()
    {
        try
        {
            ОбновитьПрогресс();
            _приНачалеЗагрузки.ВызватьИз(this, "приНачалеЗагрузки");
            return true;
        }
        catch (Exception ошибка)
        {
            Debug.LogException(ошибка, this);
            return false;
        }
    }

    void СброситьЭкран()
    {
        Показать(0);
        идётЗагрузка = нет;
        операция = null;
        if (текущий == this) текущий = null;
    }

    void Завершить(bool успешно)
    {
        СброситьЭкран();
        if (успешно) приОтказе = null;
        else СообщитьОбОтказе();
        if (успешно || созданИзОбразца) Destroy(transform.root.gameObject);
        if (успешно)
        {
            Сохраняемый.ЗавершитьГотовуюЗагрузку();
            _приОкончанииЗагрузки.ВызватьИз(this, "приОкончанииЗагрузки");
        }
    }

    void СообщитьОбОтказе()
    {
        Action действие = приОтказе;
        приОтказе = null;
        действие?.Invoke();
    }

    IEnumerator Плавно(float от, float до)
    {
        for (float t = 0; t < плавность; t += Time.unscaledDeltaTime)
        {
            Показать(Mathf.Lerp(от, до, t / плавность));
            yield return null;
        }
        Показать(до);
    }

    void ОбновитьПрогресс()
    {
        if (полоска != null)
        {
            полоска.максимум = 1;
            полоска.значение = прогресс;
        }
        if (текст != null)
        {
            int проценты = Mathf.RoundToInt(прогресс * 100);
            string строка;
            // Ошибка в надписи (например, одинокая фигурная скобка) не должна обрывать загрузку
            try { строка = string.Format(надпись, проценты); }
            catch (FormatException) { строка = $"{надпись} {проценты}%"; }
            ЗаписьТекста.Записать(текст, строка);
        }
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ЭкранЗагрузки))]
internal class ЭкранЗагрузкиEditor : RunityEditor<ЭкранЗагрузки>
{
    protected override void Отрисовать()
    {

        if (!EditorUtility.IsPersistent(компонент))
        {
            Текст("Сохраните копию экрана. Для автоматической загрузки нужны папка Resources и имя «Экран загрузки». Объект сцены останется на месте.", MessageType.Info);
            using (new EditorGUI.DisabledScope(targets.Length != 1 ||
                PrefabUtility.IsPartOfPrefabInstance(компонент) && PrefabUtility.GetOutermostPrefabInstanceRoot(компонент.gameObject) != компонент.gameObject))
            {
                if (GUILayout.Button("Сохранить копию префаба…"))
                {
                    string путь = EditorUtility.SaveFilePanelInProject("Сохранить экран загрузки", ЭкранЗагрузки.имяОбразца, "prefab", "Выберите папку для копии");
                    if (!string.IsNullOrEmpty(путь))
                    {
                        if (AssetDatabase.LoadMainAssetAtPath(путь) != null)
                        {
                            EditorUtility.DisplayDialog("Файл уже существует", "Выберите свободный путь. Существующий префаб сохранён без изменений.", "Понятно");
                            return;
                        }
                        if ((!путь.Contains("/Resources/") || System.IO.Path.GetFileNameWithoutExtension(путь) != ЭкранЗагрузки.имяОбразца) &&
                            !EditorUtility.DisplayDialog("Копия экрана", "Для автоматической загрузки требуется имя «" +
                                ЭкранЗагрузки.имяОбразца + "» в Resources. Эту копию потребуется назначить вручную.", "Сохранить копию", "Отмена"))
                            return;
                        GameObject копия = PrefabUtility.SaveAsPrefabAsset(компонент.gameObject, путь);
                        if (копия != null) { Selection.activeObject = копия; EditorGUIUtility.PingObject(копия); }
                        else Debug.LogError("Runity: не удалось сохранить копию экрана.", компонент);
                    }
                }
            }
        }
        else if (компонент.transform.root.name != ЭкранЗагрузки.имяОбразца || !AssetDatabase.GetAssetPath(компонент).Contains("/Resources/"))
            Текст($"Для автоматического появления разместите префаб в Resources под именем «{ЭкранЗагрузки.имяОбразца}» или назначьте его в компоненте Сцены.", MessageType.Info);

        Пробел();

        Поле("Полоска", x => x.полоска, (title, value) => ПолеОбъекта<Картинка>(title, value, true));
        Поле("Текст", x => x.текст, (title, value) => ПолеОбъекта<Graphic>(title, value, true));
        Поле("Надпись", x => x.надпись, (title, value) => EditorGUILayout.TextField(title, value));

        Пробел();

        ОсновноеЕсли(true, nameof(ЭкранЗагрузки.минимальноеВремя), nameof(ЭкранЗагрузки.плавность));
        Поле("Минимальное время (с)", x => x.минимальноеВремя, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Появление и исчезание (сек)", x => x.плавность, (title, value) => EditorGUILayout.FloatField(title, value));

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При начале загрузки", "_приНачалеЗагрузки");
        ОтобразитьСобытие("При окончании загрузки", "_приОкончанииЗагрузки");
        ЗакончитьСобытия();
    }
}
#endif
