#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Объект сам движется к другому объекту
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Навигация/Преследователь", 202)]
public class Преследователь : RunityComponent, IОбновлениеДанных
{
    [SerializeField] Transform _цель;
    /// <summary>
    /// За кем движется объект
    /// </summary>
    [Обязательное]
    public Transform цель { get => _цель; set => _цель = value; }

    [SerializeField] bool _режим2D;
    /// <summary>
    /// Если "да", то объект не двигается по оси Z
    /// </summary>
    public bool режим2D { get => _режим2D; set => _режим2D = value; }

    // До версии 1.9 скорость считалась за физический кадр (50 раз в секунду). Переводится в скорость за секунду
    [SerializeField, HideInInspector, FormerlySerializedAs("_скорость")] float _скоростьЗаКадр;
    [SerializeField] float _скоростьВСекунду = -1;
    /// <summary>
    /// Сколько единиц объект проходит за секунду. Если включена относительная скорость - какую долю расстояния до цели
    /// </summary>
    public float скорость { get { ((IОбновлениеДанных)this).ОбновитьДанные(); return _скоростьВСекунду; } set => _скоростьВСекунду = value; }

    bool IОбновлениеДанных.ОбновитьДанные()
    {
        if (_скоростьВСекунду >= 0) return false;
        float кадр = Time.fixedDeltaTime > 0 ? Time.fixedDeltaTime : 0.02f;
        _скоростьВСекунду = _скоростьЗаКадр > 0 ? _скоростьЗаКадр / кадр : 3;
        _скоростьЗаКадр = 0;
        return true;
    }

    void OnValidate() => ((IОбновлениеДанных)this).ОбновитьДанные();

    void Awake() => ((IОбновлениеДанных)this).ОбновитьДанные();

    void Reset() => _режим2D = ПоискОбъектов.ПохожеНа2D(gameObject);

    [SerializeField] bool _относительнаяСкорость;
    /// <summary>
    /// Если "да", то чем дальше цель, тем быстрее движется объект
    /// </summary>
    public bool относительнаяСкорость { get => _относительнаяСкорость; set => _относительнаяСкорость = value; }

    [SerializeField] float _зонаДостиженияЦели = .5f;
    /// <summary>
    /// На каком расстоянии от цели считается, что объект её догнал
    /// </summary>
    public float зонаДостиженияЦели { get => _зонаДостиженияЦели; set => _зонаДостиженияЦели = value; }

    [SerializeField] События _приДостиженииЦели;
    /// <summary>
    /// Срабатывает один раз, когда объект догнал цель
    /// </summary>
    public События приДостиженииЦели => _приДостиженииЦели;

    bool цельДостигнута;

    /// <summary>
    /// Начинает преследовать того, кого последним заметило Поле зрения на этом объекте.
    /// Удобно подключать к событию "Когда заметил"
    /// </summary>
    public void ПреследоватьЗамеченного()
    {
        if (TryGetComponent(out ПолеЗрения полеЗрения) && полеЗрения.последнийЗамеченный != null)
        {
            цель = полеЗрения.последнийЗамеченный.transform;
        }
    }

    /// <summary>
    /// Убирает цель, и объект останавливается
    /// </summary>
    public void ПерестатьПреследовать()
    {
        цель = null;
    }

    Rigidbody тело;
    Rigidbody2D тело2D;

    void Start()
    {
        TryGetComponent(out тело);
        TryGetComponent(out тело2D);
    }

    void FixedUpdate()
    {
        if (цель == null)
        {
            if (цельДостигнута || тело != null || тело2D != null) Двигаться(Vector3.zero);
            цельДостигнута = false;
            return;
        }

        Vector3 доЦели = цель.position - transform.position;
        if (режим2D) доЦели.z = 0;
        // Тело с гравитацией бежит по земле, а вверх и вниз его ведёт сама гравитация
        bool поЗемле = (тело != null && !тело.isKinematic && тело.useGravity) || (тело2D != null && тело2D.bodyType == RigidbodyType2D.Dynamic && тело2D.gravityScale != 0);
        if (поЗемле) доЦели.y = 0;
        if (доЦели.magnitude <= зонаДостиженияЦели)
        {
            Двигаться(Vector3.zero);
            if (!цельДостигнута)
            {
                цельДостигнута = true;
                _приДостиженииЦели.ВызватьИз(this, "приДостиженииЦели");
            }
            return;
        }
        цельДостигнута = false;
        float время = Time.fixedDeltaTime;
        Vector3 шаг = (относительнаяСкорость ? доЦели * скорость : доЦели.normalized * скорость) * время;
        // Шаг не длиннее, чем осталось до цели: иначе быстрый объект перелетал бы её и дрожал рядом
        float можно = доЦели.magnitude - зонаДостиженияЦели * 0.5f;
        if (шаг.magnitude > можно) шаг = доЦели.normalized * Mathf.Max(0, можно);
        Двигаться(шаг);
    }

    // Объект с физическим телом движется через него, поэтому не проходит сквозь стены
    void Двигаться(Vector3 шаг)
    {
        float время = Time.fixedDeltaTime;
        if (тело != null)
        {
            if (тело.isKinematic) { if (шаг != Vector3.zero) тело.MovePosition(тело.position + шаг); }
            else
            {
                Vector3 скоростьТела = шаг / время;
                if (тело.useGravity) скоростьТела.y = тело.linearVelocity.y;
                тело.linearVelocity = скоростьТела;
            }
        }
        else if (тело2D != null)
        {
            if (тело2D.bodyType == RigidbodyType2D.Kinematic) { if (шаг != Vector3.zero) тело2D.MovePosition(тело2D.position + (Vector2)шаг); }
            else if (тело2D.bodyType == RigidbodyType2D.Dynamic)
            {
                Vector2 скоростьТела = шаг / время;
                if (тело2D.gravityScale != 0) скоростьТела.y = тело2D.linearVelocity.y;
                тело2D.linearVelocity = скоростьТела;
            }
        }
        else transform.position += шаг;
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Преследователь))]
internal class ПреследовательEditor : RunityEditor<Преследователь>
{
    protected override void Отрисовать()
    {

        Поле("Цель", x => x.цель,
            (title, value) => ПолеОбъекта<Transform>(title, value, true));

        Пробел();

        Поле("Режим 2D", x => x.режим2D,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        Поле("Скорость", x => x.скорость,
            (title, value) => EditorGUILayout.FloatField(title, value));

        if (ЕстьВыбранный(x => x.цель == null))
            Текст("Назначьте цель. Преследователь движется к ней по прямой без поиска пути.", MessageType.Info);
        Поле("Относительная скорость", x => x.относительнаяСкорость,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Текст("При относительной скорости значение задаёт долю расстояния до цели в секунду. Иначе скорость измеряется в м/с.");
        Поле("Радиус достижения (м)", x => x.зонаДостиженияЦели,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При достижении цели", "_приДостиженииЦели");
        ЗакончитьСобытия();
    }
}
#endif