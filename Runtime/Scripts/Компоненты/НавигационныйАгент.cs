#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Сам находит путь к цели и обходит препятствия. Ему нужна Навигационная карта
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
[AddComponentMenu("  Runity/Навигация/Навигационный агент", 205)]
public class НавигационныйАгент : Передвижение
{
    void Awake() => оригинальныйКомпонент = GetComponent<NavMeshAgent>();
    void OnValidate() => Awake();
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public NavMeshAgent оригинал => (NavMeshAgent)оригинальныйКомпонент;

    [SerializeField] Transform _цель;
    /// <summary>
    /// К какому объекту идёт агент. Если убрать цель, агент остановится
    /// </summary>
    public Transform цель
    {
        get => _цель;
        set
        {
            if (_цель == value && !естьТочка && (value != null || ReferenceEquals(_цель, null))) return;
            _цель = value;
            естьТочка = false;
            предупредилиОПути = false;
            остановленУЦели = false;
            цельДостигнута = false;
            нужноОбновитьПуть = true;
            if (value == null && Application.isPlaying) Остановиться();
        }
    }

    [SerializeField] Флажок _продолжатьПреследование = да;
    /// <summary>
    /// Если "да", то агент идёт за целью и после того, как дошёл до неё. Если "нет", то он остановится, как только дойдёт
    /// </summary>
    public Флажок продолжатьПреследование { get => _продолжатьПреследование; set => _продолжатьПреследование = value; }

    /// <summary>
    /// Как быстро агент набирает скорость
    /// </summary>
    public float ускорение
    {
        get => оригинал.acceleration;
        set => оригинал.acceleration = value;
    }

    /// <summary>
    /// Как быстро агент поворачивается, в градусах в секунду
    /// </summary>
    public float скоростьПоворота
    {
        get => оригинал.angularSpeed;
        set => оригинал.angularSpeed = value;
    }

    /// <summary>
    /// На каком расстоянии от цели агент останавливается
    /// </summary>
    public float зонаДостиженияЦели
    {
        get => оригинал.stoppingDistance;
        set => оригинал.stoppingDistance = value;
    }

    /// <summary>
    /// На какой высоте над картой стоит агент. Если модель проваливается в пол или висит над ним, поменяйте это число:
    /// например, для капсулы с центром посередине нужна половина её высоты
    /// </summary>
    public float базовоеСмещение
    {
        get => оригинал.baseOffset;
        set => оригинал.baseOffset = value;
    }

    /// <summary>
    /// Рост агента: под препятствия ниже него он не проходит
    /// </summary>
    public float высота
    {
        get => оригинал.height;
        set => оригинал.height = value;
    }

    /// <summary>
    /// Насколько широк агент: так близко он подходит к стенам и другим агентам
    /// </summary>
    public float радиус
    {
        get => оригинал.radius;
        set => оригинал.radius = value;
    }

    /// <summary>
    /// Если "да", агент обходит других агентов, а не проходит сквозь них
    /// </summary>
    public Флажок обходитьДругих
    {
        get => оригинал.obstacleAvoidanceType != ObstacleAvoidanceType.NoObstacleAvoidance;
        set => оригинал.obstacleAvoidanceType = value ? ObstacleAvoidanceType.HighQualityObstacleAvoidance : ObstacleAvoidanceType.NoObstacleAvoidance;
    }

    /// <summary>
    /// Кто кому уступает дорогу: агент с меньшим числом важнее. От 0 до 99
    /// </summary>
    public Число важность
    {
        get => оригинал.avoidancePriority;
        set => оригинал.avoidancePriority = Mathf.Clamp(value, 0, 99);
    }

    [SerializeField] События _приДостиженииЦели;
    /// <summary>
    /// Срабатывает один раз, когда агент дошёл до цели или до точки
    /// </summary>
    public События приДостиженииЦели => _приДостиженииЦели;

    /// <summary>
    /// Даёт "да", пока агент идёт к цели или к точке
    /// </summary>
    public Флажок идёт => оригинал != null && оригинал.isOnNavMesh && (оригинал.pathPending || оригинал.hasPath && оригинал.remainingDistance > оригинал.stoppingDistance + 0.05f);

    /// <summary>
    /// Даёт "да", если агент стоит у цели или у точки, куда шёл
    /// </summary>
    public Флажок дошёл => цельДостигнута;

    /// <summary>
    /// Куда агент идёт сейчас
    /// </summary>
    public Направление3D точкаНазначения => естьТочка ? сохранённаяТочка : цель != null ? цель.position : оригинал != null && оригинал.isOnNavMesh ? оригинал.destination : Vector3.zero;

    /// <summary>
    /// Сколько ещё идти по пути до цели
    /// </summary>
    public Дробное оставшеесяРасстояние => оригинал != null && оригинал.isOnNavMesh && оригинал.hasPath ? оригинал.remainingDistance : 0;

    Vector3 предыдущаяПозиция;
    float предыдущаяСкорость;
    bool цельДостигнута;
    bool остановленУЦели;
    bool нужноОбновитьПуть = true;
    bool естьТочка;
    bool предупредилиОПути;
    Vector3 сохранённаяТочка;

    /// <summary>Команда ожидает появления NavMesh или принятия пути агентом.</summary>
    public Флажок ожидаетПути => !остановленУЦели && нужноОбновитьПуть && (естьТочка || цель != null);

    /// <summary>
    /// Отправляет агента в точку. Цель при этом убирается
    /// </summary>
    public void ИдтиВТочку(Направление3D точка)
    {
        _цель = null;
        естьТочка = true;
        сохранённаяТочка = точка;
        остановленУЦели = false;
        цельДостигнута = false;
        нужноОбновитьПуть = true;
        предупредилиОПути = false;
        ОбновитьПуть();
    }

    /// <summary>
    /// Отправляет агента к объекту
    /// </summary>
    public void ИдтиК(Transform новаяЦель) => цель = новаяЦель;

    /// <summary>
    /// Останавливает агента на месте. Цель остаётся, и агент снова пойдёт к ней после вызова «Продолжить преследование»
    /// </summary>
    public void Остановиться()
    {
        остановленУЦели = true;
        if (оригинал != null && оригинал.isOnNavMesh) оригинал.ResetPath();
    }

    /// <summary>
    /// Снова отправляет агента к цели, если он остановился
    /// </summary>
    public void ПродолжитьПреследование()
    {
        остановленУЦели = false;
        нужноОбновитьПуть = true;
        предупредилиОПути = false;
    }

    void ОбновитьПуть()
    {
        if (остановленУЦели || оригинал == null || !оригинал.isOnNavMesh) return;
        if (!естьТочка && цель == null) return;
        Vector3 назначение = естьТочка ? сохранённаяТочка : цель.position;
        if (!нужноОбновитьПуть && (естьТочка || назначение == предыдущаяПозиция)) return;

        if (оригинал.SetDestination(назначение))
        {
            нужноОбновитьПуть = false;
            предыдущаяПозиция = назначение;
            предупредилиОПути = false;
        }
        else
        {
            нужноОбновитьПуть = true;
            if (!предупредилиОПути)
                Debug.LogWarning("Навигационный агент не смог принять путь. Команда будет повторена.", this);
            предупредилиОПути = true;
        }
    }

    private void FixedUpdate()
    {
        if (оригинал == null) return;
        if (!ReferenceEquals(_цель, null) && _цель == null)
        {
            _цель = null;
            Остановиться();
        }
        if (!оригинал.isOnNavMesh && (естьТочка || цель != null)) нужноОбновитьПуть = true;
        ОбновитьПуть();

        if (оригинал.isOnNavMesh && !оригинал.pathPending && оригинал.hasPath)
        {
            ОбновитьДвижение(оригинал.velocity.sqrMagnitude > 0.01f);

            // Агент Unity останавливается не ровно в точке, поэтому нужен небольшой запас
            float зона = оригинал.stoppingDistance + 0.05f;
            if (оригинал.remainingDistance <= зона && !цельДостигнута)
            {
                цельДостигнута = true;
                if (цель != null && !продолжатьПреследование) Остановиться();
                _приДостиженииЦели.ВызватьИз(this, "приДостиженииЦели");
            }
            else if (оригинал.remainingDistance > зона)
            {
                цельДостигнута = false;
            }
        }
        else if (!оригинал.isOnNavMesh || !оригинал.pathPending)
        {
            ОбновитьДвижение(false);
        }

        if (целеваяСкорость != предыдущаяСкорость)
        {
            предыдущаяСкорость = целеваяСкорость;
            оригинал.speed = целеваяСкорость;
        }
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(НавигационныйАгент))]
internal class НавигационныйАгентEditor : ПередвижениеEditor<НавигационныйАгент>
{
    protected override void Отрисовать()
    {

        int oldIndex = -1;
        string[] agentNames = new string[NavMesh.GetSettingsCount()];
        for (int i = 0; i < NavMesh.GetSettingsCount(); i++)
        {
            NavMeshBuildSettings agentData = NavMesh.GetSettingsByIndex(i);
            if (agentData.agentTypeID == компонент.оригинал.agentTypeID)
            {
                oldIndex = i;
            }
            agentNames[i] = (NavMesh.GetSettingsNameFromID(agentData.agentTypeID));
        }

        if (agentNames.Length == 0)
            Текст("В проекте нет типов агентов. Добавьте тип в окне Navigation.", MessageType.Warning);
        else
        {
            EditorGUI.showMixedValue = IsChanged(x => x.оригинал.agentTypeID);
            EditorGUI.BeginChangeCheck();
            int newIndex = EditorGUILayout.Popup(new GUIContent("Тип агента", "Размер и способности агента. Типы настраиваются в окне Navigation"), oldIndex, System.Array.ConvertAll(agentNames, имя => new GUIContent(имя)));
            if (EditorGUI.EndChangeCheck() && newIndex >= 0)
                foreach (var агент in components)
                {
                    Undo.RecordObject(агент.оригинал, "Тип агента");
                    агент.оригинал.agentTypeID = NavMesh.GetSettingsByIndex(newIndex).agentTypeID;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(агент.оригинал);
                    EditorUtility.SetDirty(агент.оригинал);
                }
            EditorGUI.showMixedValue = false;
        }

        Пробел();

        Синхрополе("Скорость (м/с)", x => x.скорость,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Синхрополе("Ускорение (м/с²)", x => x.ускорение,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Синхрополе("Скорость поворота (°/с)", x => x.скоростьПоворота,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Пробел();

        Синхрополе("Базовое смещение (м)", x => x.базовоеСмещение,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Синхрополе("Высота (м)", x => x.высота,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Синхрополе("Радиус (м)", x => x.радиус,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Синхрополе("Обходить других", x => x.обходитьДругих,
            (title, value) => EditorGUILayout.Toggle(title, value));

        ОсновноеЕсли(ЕстьВыбранный(x => x.обходитьДругих), nameof(НавигационныйАгент.важность));
        if (ЕстьВыбранный(x => x.обходитьДругих))
        {
            СинхрополеДля(x => x.обходитьДругих, "Важность", x => x.важность,
                (title, value) => EditorGUILayout.IntSlider(title, value, 0, 99));
        }

        if (ЕстьВыбранный(x => x.оригинал == null || !x.оригинал.enabled))
            Текст("Для движения включите NavMeshAgent. При отключённом агенте движение по карте недоступно.", MessageType.Info);
        if (Application.isPlaying && ЕстьВыбранный(x => x.оригинал.isActiveAndEnabled && !x.оригинал.isOnNavMesh))
            Текст("Агент находится вне навигационной карты. Просчитайте карту и проверьте положение объекта.", MessageType.Warning);

        Пробел();

        Поле("Цель", x => x.цель,
            (title, value) => ПолеОбъекта<Transform>(title, value, true));

        Поле("Продолжать преследование", x => x.продолжатьПреследование,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Синхрополе("Радиус достижения (м)", x => x.зонаДостиженияЦели,
            (title, value) => EditorGUILayout.FloatField(title, value));

        if (компонент.GetComponent<РасширениеАгента>() != null)
        {
            Текст("Цель выбирают расширения агента ниже", MessageType.Info);
        }

        Пробел();

        ОтобразитьСобытияДвижения();
        НачатьСобытия();
        ОтобразитьСобытие("При достижении цели", "_приДостиженииЦели");
        ЗакончитьСобытия();
    }
}
#endif
