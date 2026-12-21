using System;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Игрок может навестись на этот объект и нажать кнопку, чтобы что-то произошло
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Механики/Взаимодействие", 0)]
public class Взаимодействие : RunityComponent
{
    protected override void OnEnable() => все.Add(this);
    protected override void OnDisable()
    {
        все.Remove(this);
        if (!взаимодействиеДоступно) return;
        взаимодействиеДоступно = нет;
        _когдаНельзяВзаимодействовать.ВызватьИз(this, "когдаНельзяВзаимодействовать");
    }

    /// <summary>
    /// С какого расстояния от игрока (объекта с тегом Player) можно взаимодействовать. Если игрока нет - от камеры
    /// </summary>
    [SerializeField] float _дальностьВзаимодействия = 5;
    public float дальностьВзаимодействия{ get => _дальностьВзаимодействия; set => _дальностьВзаимодействия = value;}

    /// <summary>
    /// Если "нет", то с объектом нельзя взаимодействовать
    /// </summary>
    [SerializeField] bool _включен = да;
    public bool включен { get => _включен; set => _включен = value;}

    /// <summary>
    /// Если "нет", то взаимодействовать можно только один раз
    /// </summary>
    [SerializeField] bool _многоразовый = да;
    public bool многоразовый { get => _многоразовый; set => _многоразовый = value; }

    /// <summary>
    /// Если "да", то взаимодействие идёт по левой кнопке мыши, а не по клавише E
    /// </summary>
    [SerializeField] bool _ЛКМВместоЕ;
    public bool ЛКМВместоЕ { get => _ЛКМВместоЕ; set => _ЛКМВместоЕ = value; }

    bool взаимодействиеДоступно;

    /// <summary>
    /// Срабатывает, когда игрок навёлся на объект и находится достаточно близко
    /// </summary>
    [SerializeField] События _когдаМожноВзаимодействовать;
    public События когдаМожноВзаимодействовать => _когдаМожноВзаимодействовать;
    /// <summary>
    /// Срабатывает, когда взаимодействие снова стало недоступно
    /// </summary>
    [SerializeField] События _когдаНельзяВзаимодействовать;
    public События когдаНельзяВзаимодействовать => _когдаНельзяВзаимодействовать;
    /// <summary>
    /// Срабатывает, когда игрок нажал кнопку взаимодействия
    /// </summary>
    [SerializeField, КтоКоснулся("Игрок")] События _когдаВзаимодействует;
    public События когдаВзаимодействует => _когдаВзаимодействует;

    /// <summary>
    /// Даёт "да", пока игрок смотрит на объект и может с ним взаимодействовать
    /// </summary>
    public Флажок доступно => взаимодействиеДоступно;

    /// <summary>
    /// Срабатывает так, будто игрок нажал кнопку взаимодействия
    /// </summary>
    public void Взаимодействовать()
    {
        if (!включен) return;
        _когдаВзаимодействует.ВызватьИз(this, "когдаВзаимодействует", игрок != null ? игрок.gameObject : null);
        if (!многоразовый) включен = false;
    }

    void Update()
    {
        bool можно = включен && НаведеноНаМеня();
        if (можно != взаимодействиеДоступно)
        {
            взаимодействиеДоступно = можно;
            if (можно) _когдаМожноВзаимодействовать.ВызватьИз(this, "когдаМожноВзаимодействовать");
            else _когдаНельзяВзаимодействовать.ВызватьИз(this, "когдаНельзяВзаимодействовать");
        }

        // Пока игра стоит (пауза, разговор), нажатия не считаются
        if (взаимодействиеДоступно && Управление.игрокУправляет && ((!ЛКМВместоЕ && Управление.использоватьНажато) || (ЛКМВместоЕ && Управление.ЛКМНажата)))
        {
            Взаимодействовать();
        }
    }

    bool НаведеноНаМеня()
    {
        Transform цель = ЧтоПодПрицелом(out float расстояние);
        return цель != null && расстояние <= дальностьВзаимодействия && (цель == transform || цель.IsChildOf(transform));
    }

    // Луч из камеры ищется один раз за кадр для всех объектов сразу.
    // Если курсор спрятан (вид от первого лица) или мыши нет, луч идёт в центр экрана, иначе - под курсор
    static int кадрЛуча = -1;
    static Transform подПрицелом;
    static float расстояниеДоЦели;
    static RaycastHit[] попадания = new RaycastHit[16];

    // Без перезагрузки кода между запусками игры (быстрый вход в Play) прошлый луч иначе остался бы в памяти
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Сбросить()
    {
        кадрЛуча = -1;
        подПрицелом = null;
        все.Clear();
    }

    static Transform ЧтоПодПрицелом(out float расстояние)
    {
        if (кадрЛуча != Time.frameCount)
        {
            кадрЛуча = Time.frameCount;
            подПрицелом = null;
            расстояниеДоЦели = float.MaxValue;
            Camera камера = Camera.main;
            игрок = камера != null ? ПоискОбъектов.ИгрокРядом(камера.transform.position) : null;
            if (камера != null)
            {
                Vector2 точка = Мышка.режим == РежимМышки.Отключенная || UnityEngine.InputSystem.Mouse.current == null ? new Vector2(Screen.width / 2f, Screen.height / 2f) : (Vector2)Мышка.позицияНаЭкране;
                НайтиВ3D(камера.ScreenPointToRay(точка));
                if (подПрицелом == null) НайтиВ2D(камера, точка);
                // В 2D к предмету подходят и нажимают E, не наводя на него курсор: берётся ближайший к игроку
                if (игрок != null && (подПрицелом == null || подПрицелом.GetComponentInParent<Взаимодействие>() == null) && ПоискОбъектов.ПохожеНа2D(игрок.gameObject))
                    БлижайшееВ2D();
            }
        }
        расстояние = расстояниеДоЦели;
        return подПрицелом;
    }

    static Transform игрок;
    static readonly System.Collections.Generic.HashSet<Взаимодействие> все = new System.Collections.Generic.HashSet<Взаимодействие>();

    static void БлижайшееВ2D()
    {
        float ближе = float.MaxValue;
        foreach (Взаимодействие объект in все)
        {
            if (объект == null || !объект.включен || объект.transform.IsChildOf(игрок)) continue;
            Collider2D коллайдер = объект.GetComponentInChildren<Collider2D>();
            Vector3 точка = коллайдер != null ? (Vector3)коллайдер.ClosestPoint(игрок.position) : объект.transform.position;
            float расстояние = ОтИгрока(точка, float.MaxValue);
            if (расстояние > объект.дальностьВзаимодействия || расстояние >= ближе) continue;
            ближе = расстояние;
            подПрицелом = объект.transform;
            расстояниеДоЦели = расстояние;
        }
    }

    // Расстояние меряется от игрока: камера от третьего лица стоит в нескольких метрах позади него
    static float ОтИгрока(Vector3 точка, float запасное)
    {
        if (игрок == null) return запасное;
        Bounds тело = игрок.TryGetComponent(out Collider к3) ? к3.bounds : игрок.TryGetComponent(out Collider2D к2) ? к2.bounds : new Bounds(игрок.position, Vector3.zero);
        return Vector3.Distance(тело.ClosestPoint(точка), точка);
    }

    static void НайтиВ3D(Ray луч)
    {
        float ближеВсегоПоЛучу = float.MaxValue;
        int сколько = Physics.RaycastNonAlloc(луч, попадания, 1000, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        // Попадания приходят не по порядку: если их больше, чем помещается, ближайшее могло потеряться - ищем с запасом
        if (сколько == попадания.Length)
        {
            попадания = new RaycastHit[попадания.Length * 2];
            сколько = Physics.RaycastNonAlloc(луч, попадания, 1000, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        }
        for (int i = 0; i < сколько; i++)
        {
            RaycastHit попадание = попадания[i];
            if (попадание.distance >= ближеВсегоПоЛучу) continue;
            // Невидимые зоны-триггеры не загораживают объекты, если с ними самими нельзя взаимодействовать
            if (попадание.collider.isTrigger && попадание.collider.GetComponentInParent<Взаимодействие>() == null) continue;
            // Свой персонаж тоже не загораживает: камера стоит внутри него (первое лицо) или за ним (третье лицо).
            // Другие персонажи (жители, торговцы) не пропускаются - с ними можно говорить
            if (попадание.collider is CharacterController && (попадание.collider.transform.root.CompareTag("Player") || попадание.collider.bounds.Contains(луч.origin))) continue;
            if (игрок != null && попадание.collider.transform.IsChildOf(игрок)) continue;
            подПрицелом = попадание.collider.transform;
            ближеВсегоПоЛучу = попадание.distance;
            расстояниеДоЦели = ОтИгрока(попадание.point, попадание.distance);
        }
    }

    static void НайтиВ2D(Camera камера, Vector2 точка)
    {
        Vector3 вМире = камера.ScreenToWorldPoint(new Vector3(точка.x, точка.y, -камера.transform.position.z));
        Collider2D найденный = Physics2D.OverlapPoint(вМире);
        if (найденный == null) return;
        подПрицелом = найденный.transform;
        Vector3 откуда = игрок != null ? игрок.position : камера.transform.position;
        Vector2 ближняяТочка = найденный.ClosestPoint(откуда);
        расстояниеДоЦели = игрок != null ? ОтИгрока(ближняяТочка, 0) : Vector2.Distance(откуда, найденный.transform.position);
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Взаимодействие))]
internal class ВзаимодействиеEditor : RunityEditor<Взаимодействие>
{
    //bool eventFoldout = true;

    protected override void Отрисовать()
    {

        ПредупреждениеПроУправление();

        Поле("Дальность взаимодействия", x => x.дальностьВзаимодействия,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Поле("Включен", x => x.включен,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Поле("Многоразовый", x => x.многоразовый,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        Поле("Кнопка", x => x.ЛКМВместоЕ,
            (title, value) => GUILayout.Toolbar(value ? 1 : 0, new[] { new GUIContent("E", title.tooltip), new GUIContent("ЛКМ", title.tooltip) }) == 1);

        Пробел();

        //eventFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(eventFoldout, "События");
        //if (eventFoldout)
        {
            НачатьСобытия();

            ОтобразитьСобытие("Когда можно взаимодействовать", "_когдаМожноВзаимодействовать");
            ОтобразитьСобытие("Когда нельзя взаимодействовать", "_когдаНельзяВзаимодействовать");
            Пробел();
            ОтобразитьСобытие("Когда взаимодействует", "_когдаВзаимодействует");

            ЗакончитьСобытия();
        }
        //EditorGUILayout.EndFoldoutHeaderGroup();

        Пробел();
    }
}
#endif