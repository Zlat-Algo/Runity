#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Точка сохранения: когда игрок касается её, он запоминает это место и после потери здоровья
/// возрождается здесь (если у его Здоровья выбрано «Возрождение на чекпоинте»). Нужен коллайдер-триггер
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/ Механики/ Бой/Чекпоинт")]
public class Чекпоинт : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    [SerializeField] Теги _теги = new Теги("Player");
    /// <summary>
    /// Кто сохраняется на этом чекпоинте. По умолчанию - игрок
    /// </summary>
    public Теги теги => _теги;

    [SerializeField, КтоКоснулся("Тот, кто дошёл")] События _приАктивации;
    /// <summary>
    /// Срабатывает, когда игрок впервые добрался до этого чекпоинта (например, для звука или флажка)
    /// </summary>
    public События приАктивации => _приАктивации;

    /// <summary>
    /// Последний чекпоинт, до которого добрался игрок на этой сцене
    /// </summary>
    public static Чекпоинт последний { get; private set; }

    /// <summary>
    /// Даёт "да", если игрок уже добирался до этого чекпоинта
    /// </summary>
    public Флажок активирован { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Подготовить()
    {
        последний = null;
        SceneManager.sceneUnloaded -= ПриВыгрузке;
        SceneManager.sceneUnloaded += ПриВыгрузке;
    }

    // На новой сцене прошлые чекпоинты не действуют
    static void ПриВыгрузке(Scene сцена) => последний = null;

    void Reset()
    {
        // Без триггера игрок упирался бы в чекпоинт, как в стену
        if (TryGetComponent(out Collider коллайдер)) коллайдер.isTrigger = true;
        if (TryGetComponent(out Collider2D коллайдер2D)) коллайдер2D.isTrigger = true;
    }

    /// <summary>
    /// Делает этот чекпоинт местом возрождения
    /// </summary>
    public void Активировать() => Активировать(null);

    void Активировать(GameObject кто)
    {
        последний = this;
        if (активирован) return;
        активирован = да;
        _приАктивации.Вызвать(кто);
    }

    // Для загрузки сохранения: чекпоинт становится местом возрождения без события активации
    internal void СделатьПоследним()
    {
        последний = this;
        активирован = да;
    }

    void OnTriggerEnter(Collider other) => Коснулся(other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject);
    void OnTriggerEnter2D(Collider2D other) => Коснулся(other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject);

    void Коснулся(GameObject кто)
    {
        // Unity присылает касания и выключенным компонентам: выключенный чекпоинт не сохраняет
        if (enabled && _теги.Подходит(кто)) Активировать(кто);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.3f, 1, 0.4f, 0.8f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * 0.5f, new Vector3(0.6f, 1, 0.6f));
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Чекпоинт))]
internal class ЧекпоинтEditor : RunityEditor<Чекпоинт>
{
    protected override void Отрисовать()
    {
        Текст("Игрок, коснувшийся этой точки, после потери здоровья возродится здесь. У Здоровья игрока выберите действие «Возрождение на чекпоинте»");

        if (!компонент.TryGetComponent(out Collider к) && !компонент.TryGetComponent(out Collider2D к2))
            Текст("Добавьте коллайдер и включите у него «Триггер» - по нему игрок отмечает чекпоинт", MessageType.Warning);

        Пробел();

        ОтобразитьТеги("Кто сохраняется", "_теги");

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При активации", "_приАктивации");
        ЗакончитьСобытия();
    }
}
#endif
