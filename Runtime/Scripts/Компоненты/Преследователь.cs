#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Объект сам движется к другому объекту
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/ Передвижение/ Самостоятельное/Преследователь")]
public class Преследователь : RunityComponent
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

    [SerializeField] float _скорость;
    /// <summary>
    /// На сколько объект сдвигается за физический кадр
    /// </summary>
    public float скорость { get => _скорость; set => _скорость = value; }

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

    void FixedUpdate()
    {
        if (цель == null)
        {
            цельДостигнута = false;
            return;
        }

        Vector3 доЦели = цель.position - transform.position;
        if (режим2D) доЦели.z = 0;
        if (доЦели.magnitude <= зонаДостиженияЦели)
        {
            if (!цельДостигнута)
            {
                цельДостигнута = true;
                _приДостиженииЦели.Вызвать();
            }
            return;
        }
        цельДостигнута = false;
        Vector3 шаг = относительнаяСкорость ? доЦели * скорость : доЦели.normalized * скорость;
        // Шаг не длиннее, чем осталось до цели: иначе быстрый объект перелетал бы её и дрожал рядом
        float можно = доЦели.magnitude - зонаДостиженияЦели * 0.5f;
        if (шаг.magnitude > можно) шаг = доЦели.normalized * Mathf.Max(0, можно);
        transform.position += шаг;
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Преследователь))]
internal class ПреследовательEditor : RunityEditor<Преследователь>
{
    protected override void Отрисовать()
    {
        Текст("Этот объект движется в направлении другого объекта");

        Пробел();

        Поле("Цель", x => x.цель,
            (title, value) => ПолеОбъекта<Transform>(title, value, true));

        Пробел();

        Поле("Режим 2D", x => x.режим2D,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        Поле("Скорость", x => x.скорость,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Поле("Относительная скорость", x => x.относительнаяСкорость,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Поле("Зона достижения цели", x => x.зонаДостиженияЦели,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Пробел();

        НачатьСобытия();
        ОтобразитьСобытие("При достижении цели", "_приДостиженииЦели");
        ЗакончитьСобытия();
    }
}
#endif