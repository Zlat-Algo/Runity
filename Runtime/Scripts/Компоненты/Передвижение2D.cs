#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Игрок управляет этим объектом клавишами WASD в 2D
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ФизическоеТело2D))]
[AddComponentMenu("  Runity/ Передвижение/ Управление игроком/Передвижение 2D")]
public class Передвижение2D : Передвижение
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }
    void Awake()
    {
        оригинальныйКомпонент = GetComponent<ФизическоеТело2D>();
        // Без трения персонаж не цепляется за стены, когда в прыжке прижимается к ним
        if (Application.isPlaying && неЦеплятьсяЗаСтены && TryGetComponent(out Collider2D коллайдер) && коллайдер.sharedMaterial == null)
        {
            // Материал создаётся во время игры и пропадает после неё: проверяем по-юнитиевски, а не через ??=
            if (безТрения == null) безТрения = new PhysicsMaterial2D("Без трения") { friction = 0, bounciness = 0 };
            коллайдер.sharedMaterial = безТрения;
        }
    }

    static PhysicsMaterial2D безТрения;

    // Опора под ногами: если она движется (платформа, лифт), игрок едет вместе с ней, как в 3D у Персонажа
    Transform опора;
    Vector3 прошлоеМестоОпоры;

    void OnCollisionStay2D(Collision2D касание)
    {
        for (int i = 0; i < касание.contactCount; i++)
        {
            if (касание.GetContact(i).normal.y <= 0.5f) continue;
            if (опора != касание.transform)
            {
                опора = касание.transform;
                прошлоеМестоОпоры = опора.position;
            }
            return;
        }
    }

    void OnCollisionExit2D(Collision2D касание)
    {
        if (касание.transform == опора) опора = null;
    }

    void FixedUpdate()
    {
        if (опора == null || оригинал == null) return;
        Vector3 сдвиг = опора.position - прошлоеМестоОпоры;
        прошлоеМестоОпоры = опора.position;
        // Огромный сдвиг - это телепорт опоры, а не движение: за ним не прыгаем
        if (сдвиг.sqrMagnitude > 0.0000001f && сдвиг.sqrMagnitude < 4) оригинал.оригинал.position += (Vector2)сдвиг;
    }

    [SerializeField] Флажок _неЦеплятьсяЗаСтены = да;
    /// <summary>
    /// Если "да", персонаж не прилипает к стенам, когда прыгает и прижимается к ним. Работает, если у коллайдера не выбран свой физический материал
    /// </summary>
    public Флажок неЦеплятьсяЗаСтены { get => _неЦеплятьсяЗаСтены; set => _неЦеплятьсяЗаСтены = value; }
    void OnValidate() => Awake();
    /// <summary>
    /// Физическое тело, которое двигает этот компонент
    /// </summary>
    public ФизическоеТело2D оригинал => (ФизическоеТело2D)оригинальныйКомпонент;

    /// <summary>
    /// Может ли объект двигаться вверх
    /// </summary>
    [SerializeField] Флажок _вверх = нет;
    public Флажок вверх { get => _вверх; set => _вверх = value; }

    /// <summary>
    /// Может ли объект двигаться вниз
    /// </summary>
    [SerializeField] Флажок _вниз = нет;
    public Флажок вниз { get => _вниз; set => _вниз = value; }

    /// <summary>
    /// Может ли объект двигаться влево
    /// </summary>
    [SerializeField] Флажок _влево = да;
    public Флажок влево { get => _влево; set => _влево = value; }

    /// <summary>
    /// Может ли объект двигаться вправо
    /// </summary>
    [SerializeField] Флажок _вправо = да;
    public Флажок вправо { get => _вправо; set => _вправо = value; }

    [SerializeField] Флажок _отзеркаливатьСпрайт = да;
    /// <summary>
    /// Если "да", то при движении влево Спрайтер этого объекта отзеркалится
    /// </summary>
    public Флажок отзеркаливатьСпрайт { get => _отзеркаливатьСпрайт; set => _отзеркаливатьСпрайт = value; }

    void Update()
    {
        // На паузе и во время разговора клавиши не двигают игрока
        bool можно = Управление.игрокУправляет;
        Направление2D движение = !можно ? new Направление2D(0, 0) : скорость * new Направление2D(
            (Управление.вправоУдерживается && вправо ? 1 : 0) +
            (Управление.влевоУдерживается && влево ? -1 : 0),
            (Управление.вперёдУдерживается && вверх ? 1 : 0) +
            (Управление.назадУдерживается && вниз ? -1 : 0)).единичное;

        if (влево || вправо)
        {
            оригинал.движениеX = движение.x;
        }
        if (вверх || вниз)
        {
            оригинал.движениеY = движение.y;
        }

        ОбновитьДвижение(Или(движение.x != 0, движение.y != 0));

        if (отзеркаливатьСпрайт && движение.x != 0 && TryGetComponent(out Спрайтер спрайтер))
        {
            спрайтер.отзеркалитьГоризонтально = движение.x < 0;
        }
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Передвижение2D))]
internal class Передвижение2DСверхуEditor : ПередвижениеEditor<Передвижение2D>
{
    protected override void Отрисовать()
    {
        Текст("Этим объектом может управлять игрок, чтобы перемещаться по двум осям");

        Пробел();

        ПредупреждениеПроУправление();

        Поле("Скорость", x => x.скорость,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Поле("Не цепляться за стены", x => x.неЦеплятьсяЗаСтены,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        GUILayout.Label("Объект сможет перемещаться");

        Поле("Вверх", x => x.вверх,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Поле("Вниз", x => x.вниз,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Поле("Влево", x => x.влево,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Поле("Вправо", x => x.вправо,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        Поле("Отзеркаливать спрайт", x => x.отзеркаливатьСпрайт,
            (title, value) => EditorGUILayout.Toggle(title, value));

        // Вверх и вниз - это вид сверху: там гравитация тянула бы игрока вниз экрана, а задетые углы крутили бы его
        if ((компонент.вверх || компонент.вниз) && компонент.TryGetComponent(out Rigidbody2D тело) && (тело.gravityScale != 0 || !тело.freezeRotation))
        {
            Текст("Для движения вверх и вниз (вид сверху) у физического тела нужно убрать гравитацию и вращение, иначе объект будет сползать вниз и крутиться", MessageType.Warning);
            Кнопка("Убрать гравитацию и вращение", () =>
            {
                foreach (Object цель in targets)
                {
                    if (!((Передвижение2D)цель).TryGetComponent(out Rigidbody2D т)) continue;
                    Undo.RecordObject(т, "Вид сверху");
                    т.gravityScale = 0;
                    т.freezeRotation = true;
                }
            });
        }
        else if (!компонент.вверх && !компонент.вниз && компонент.TryGetComponent(out Rigidbody2D тело2) && тело2.gravityScale == 0)
        {
            Текст("Гравитации нет, поэтому объект не будет падать. Для платформера верните гравитацию в Физическом теле 2D", MessageType.Info);
        }

        Пробел();

        ОтобразитьСобытияДвижения();
    }
}
#endif