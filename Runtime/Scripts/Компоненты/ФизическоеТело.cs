#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Объект подчиняется физике в 3D и что-то делает при столкновениях и пересечениях
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Физика/Физическое тело 3D", 501)]
public class ФизическоеТело : ФизическоеТелоЛюбое
{
    void Awake()
    {
        оригинальныйКомпонент = GetComponent<Rigidbody>();
        if (Application.isPlaying) ПроверитьПлотность();
    }
    void OnValidate() => Awake();
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public Rigidbody оригинал => (Rigidbody)оригинальныйКомпонент;

    protected override void OnEnable()
    {
        оригинал.detectCollisions = да;
        // Прыгучие коллайдеры тела, появившегося во время игры, тоже должны подбрасывать выше единицы
        if (Application.isPlaying) УсилениеОтскока.ВключитьКасанияОбъекта(gameObject);
    }
    protected override void OnDisable()
    {
        оригинал.detectCollisions = нет;
    }

    /// <summary>
    /// "Нет" означает, что объект двигается только из кода, а силы и столкновения на него не влияют
    /// </summary>
    public Флажок подчиняетсяФизике
    {
        get => !оригинал.isKinematic;
        set => оригинал.isKinematic = !value;
    }

    /// <summary>
    /// Масса объекта: тяжёлые объекты сложнее сдвинуть
    /// </summary>
    public Дробное масса
    {
        get => оригинал.mass;
        set
        {
            float число = value;
            if (!float.IsFinite(число) || число <= 0) return;
            _использоватьПлотность = false;
            ЗаписатьМассу(число);
        }
    }

    [SerializeField] bool _использоватьПлотность;
    [SerializeField, Min(0.0001f)] float _плотность = 1;
    readonly List<Collider> коллайдерыПлотности = new();
    List<СостояниеФормы> формы = new(), текущиеФормы = new();
    bool формаИзвестна;
    double последнийОбъём;
    int версияОбъёмов;

    struct СостояниеФормы
    {
        public Collider часть;
        public Vector3 масштаб, размер;
        public float радиус, высота;
        public int направление, вершин;
        public Mesh сетка;
        public Bounds границы;

        public static СостояниеФормы Из(Collider часть)
        {
            var форма = new СостояниеФормы { часть = часть, масштаб = часть.transform.lossyScale };
            if (часть is BoxCollider коробка) форма.размер = коробка.size;
            else if (часть is SphereCollider сфера) форма.радиус = сфера.radius;
            else if (часть is CapsuleCollider капсула)
            {
                форма.радиус = капсула.radius;
                форма.высота = капсула.height;
                форма.направление = капсула.direction;
            }
            else if (часть is MeshCollider меш && меш.sharedMesh != null)
            {
                форма.сетка = меш.sharedMesh;
                форма.границы = меш.sharedMesh.bounds;
                форма.вершин = меш.sharedMesh.vertexCount;
            }
            return форма;
        }

        public bool Совпадает(СостояниеФормы другая) => часть == другая.часть &&
            ОбъёмыКоллайдеров.МасштабОдинаков(масштаб, другая.масштаб) && размер.Equals(другая.размер) &&
            радиус == другая.радиус && высота == другая.высота && направление == другая.направление &&
            сетка == другая.сетка && границы.Equals(другая.границы) && вершин == другая.вершин;
    }

    /// <summary>Вычислять массу по плотности и объёму коллайдеров тела.</summary>
    public Флажок использоватьПлотность
    {
        get => _использоватьПлотность;
        set { _использоватьПлотность = value; ПроверитьПлотность(); }
    }

    /// <summary>Масса одного кубического метра. Учитываются коллайдеры этого тела, включая дочерние.</summary>
    public Дробное плотность
    {
        get
        {
            if (_использоватьПлотность) return _плотность;
            double объём = ОбъёмТела();
            return объём > 0 ? (float)(оригинал.mass / объём) : 0f;
        }
        set
        {
            float число = value;
            if (!float.IsFinite(число) || ОбъёмТела() <= 0) return;
            _плотность = Mathf.Max(0.0001f, число);
            _использоватьПлотность = true;
            ПроверитьПлотность();
        }
    }

    /// <summary>Рассчитать массу заново по текущим коллайдерам. Возвращает нет, если объёма нет.</summary>
    public bool ПересчитатьМассуПоПлотности()
    {
        if (оригинальныйКомпонент == null) оригинальныйКомпонент = GetComponent<Rigidbody>();
        GetComponentsInChildren(false, коллайдерыПлотности);
        foreach (Collider часть in коллайдерыПлотности)
            if (часть is MeshCollider меш && меш.attachedRigidbody == оригинал) ОбновитьОбъёмСетки(меш.sharedMesh);
        _использоватьПлотность = true;
        формаИзвестна = false;
        return ПроверитьПлотность();
    }

    /// <summary>Сообщить Runity об изменении вершин сетки с прежними границами и числом вершин.</summary>
    public static void ОбновитьОбъёмСетки(Mesh сетка)
    {
        if (сетка != null) ОбъёмыКоллайдеров.Сбросить(сетка);
    }

    // Проверяем геометрию только в режиме плотности. Коллайдеры другого Rigidbody не входят в тело.
    internal bool ПроверитьПлотность(System.Action передЗаписью = null)
    {
        if (!_использоватьПлотность || оригинальныйКомпонент == null) return false;
        double объём = ОбъёмТела();
        if (объём <= 0) return false;
        float масса = Mathf.Clamp((float)(объём * _плотность), 0.0001f, 1e15f);
        if (оригинал.mass == масса) return false;
        передЗаписью?.Invoke();
        ЗаписатьМассу(масса);
        return true;
    }

    void ЗаписатьМассу(float масса)
    {
        if (float.IsFinite(масса) && масса > 0 && оригинал.mass != масса)
            оригинал.mass = масса;
    }

    internal double ОбъёмТела()
    {
        if (оригинальныйКомпонент == null) return 0;
        GetComponentsInChildren(false, коллайдерыПлотности);
        текущиеФормы.Clear();
        foreach (Collider часть in коллайдерыПлотности)
        {
            if (!часть.enabled || часть.isTrigger || часть.attachedRigidbody != оригинал ||
                !ОбъёмыКоллайдеров.Поддерживается(часть)) continue;
            текущиеФормы.Add(СостояниеФормы.Из(часть));
        }
        if (текущиеФормы.Count == 0) { формаИзвестна = false; return 0; }
        bool совпадает = формаИзвестна && версияОбъёмов == ОбъёмыКоллайдеров.Версия && формы.Count == текущиеФормы.Count;
        for (int i = 0; совпадает && i < формы.Count; i++) совпадает = формы[i].Совпадает(текущиеФормы[i]);
        if (совпадает) return последнийОбъём;
        double объём = 0;
        foreach (СостояниеФормы форма in текущиеФормы) объём += ОбъёмыКоллайдеров.Объём(форма.часть);
        (формы, текущиеФормы) = (текущиеФормы, формы);
        последнийОбъём = объём;
        версияОбъёмов = ОбъёмыКоллайдеров.Версия;
        формаИзвестна = объём > 0;
        return объём;
    }

    void FixedUpdate() => ПроверитьПлотность();

    /// <summary>Unity сама вычисляет центр тяжести по коллайдерам тела.</summary>
    public Флажок автоЦентрТяжести
    {
        get => оригинал.automaticCenterOfMass;
        set { if (value) оригинал.ResetCenterOfMass(); else оригинал.automaticCenterOfMass = false; }
    }

    /// <summary>Центр тяжести в координатах объекта. Изменение включает ручной режим.</summary>
    public Направление3D центрТяжести
    {
        get => оригинал.centerOfMass;
        set => оригинал.centerOfMass = value;
    }

    void OnDrawGizmosSelected()
    {
        Rigidbody тело = GetComponent<Rigidbody>();
        if (тело == null) return;
        Gizmos.color = new Color(1, 0.65f, 0.12f, 1);
        Gizmos.DrawWireSphere(тело.worldCenterOfMass, 0.12f);
    }

    /// <summary>
    /// Падает ли объект вниз
    /// </summary>
    public Флажок гравитация
    {
        get => оригинал.useGravity;
        set => оригинал.useGravity = value;
    }

    /// <summary>
    /// Текущая скорость объекта по всем трём осям
    /// </summary>
    public Направление3D движение
    {
        get => оригинал.linearVelocity;
        set => оригинал.linearVelocity = value;
    }

    /// <summary>
    /// Текущая скорость объекта по оси X
    /// </summary>
    public Дробное движениеX
    {
        get => оригинал.linearVelocity.x;
        set => оригинал.linearVelocity = new Vector3(value, оригинал.linearVelocity.y, оригинал.linearVelocity.z);
    }

    /// <summary>
    /// Текущая скорость объекта по оси Y
    /// </summary>
    public Дробное движениеY
    {
        get => оригинал.linearVelocity.y;
        set => оригинал.linearVelocity = new Vector3(оригинал.linearVelocity.x, value, оригинал.linearVelocity.z);
    }

    /// <summary>
    /// Текущая скорость объекта по оси Z
    /// </summary>
    public Дробное движениеZ
    {
        get => оригинал.linearVelocity.z;
        set => оригинал.linearVelocity = new Vector3(оригинал.linearVelocity.x, оригинал.linearVelocity.y, value);
    }

    /// <summary>
    /// Насколько быстро объект сам замедляется при движении
    /// </summary>
    public Дробное замедлениеПриДвижении
    {
        get => оригинал.linearDamping;
        set => оригинал.linearDamping = value;
    }

    /// <summary>
    /// Текущая угловая скорость в радианах в секунду, как у Rigidbody.angularVelocity.
    /// </summary>
    public Направление3D вращение
    {
        get => оригинал.angularVelocity;
        set => оригинал.angularVelocity = value;
    }

    /// <summary>Угловая скорость в градусах в секунду по мировым осям.</summary>
    public Направление3D угловаяСкорость
    {
        get => оригинал.angularVelocity * Mathf.Rad2Deg;
        set => оригинал.angularVelocity = (Vector3)value * Mathf.Deg2Rad;
    }

    /// <summary>
    /// Насколько быстро объект сам замедляется при вращении
    /// </summary>
    public Дробное замедлениеПриВращении
    {
        get => оригинал.angularDamping;
        set => оригинал.angularDamping = value;
    }

    /// <summary>
    /// Может ли физика поворачивать объект. Для персонажей обычно выключают, чтобы они не падали
    /// </summary>
    public Флажок позволитьВращаться
    {
        get => !оригинал.freezeRotation;
        set => оригинал.freezeRotation = !value;
    }

    /// <summary>
    /// Прикладывает физический импульс к телу. Длина вектора задаёт импульс в Н·с.
    /// </summary>
    public void Толкнуть(Направление3D сила) => ПриложитьИмпульс(сила);

    /// <summary>Прикладывает силу в ньютонах на текущем физическом шаге. Для постоянной силы вызывайте каждый FixedUpdate.</summary>
    public void ПриложитьСилу(Направление3D сила) => оригинал.AddForce(сила, ForceMode.Force);

    /// <summary>Однократно изменяет скорость импульсом в Н·с с учётом массы тела.</summary>
    public void ПриложитьИмпульс(Направление3D импульс) => оригинал.AddForce(импульс, ForceMode.Impulse);

    /// <summary>Переносит тело в мировую позицию без расчёта пути. Для движения с физикой задайте скорость.</summary>
    public void УстановитьПозицию(Направление3D позиция) => оригинал.position = позиция;

    Флажок ТегПодходит(GameObject сКемСтолкнулись)
    {
        ПоискОбъектов.ПеренестиТег(ref _тегНаКоторыйРеагируютСобытия, _теги);
        return _теги.Подходит(сКемСтолкнулись);
    }

    [SerializeField, HideInInspector] Строка _тегНаКоторыйРеагируютСобытия;

    [SerializeField] Теги _теги = new Теги();
    /// <summary>
    /// События сработают только с объектами этих тегов. Если теги не выбраны, то с любыми объектами
    /// </summary>
    public Теги теги => _теги;

    [SerializeField, КтоКоснулся("С кем столкнулись")] События _приНачалеСтолкновения;
    /// <summary>
    /// Срабатывает в момент столкновения с твёрдым объектом
    /// </summary>
    public События приНачалеСтолкновения => _приНачалеСтолкновения;
    void OnCollisionEnter(Collision collision)
    {
        if (ТегПодходит(collision.gameObject))
            _приНачалеСтолкновения.ВызватьИз(this, "приНачалеСтолкновения", ПоискОбъектов.Владелец(collision.collider));
    }

    [SerializeField, КтоКоснулся("С кем столкнулись")] События _приПродолженииСтолкновения;
    /// <summary>
    /// Срабатывает каждый физический кадр, пока объекты касаются друг друга
    /// </summary>
    public События приПродолженииСтолкновения => _приПродолженииСтолкновения;
    void OnCollisionStay(Collision collision)
    {
        if (ТегПодходит(collision.gameObject))
            _приПродолженииСтолкновения.ВызватьИз(this, "приПродолженииСтолкновения", ПоискОбъектов.Владелец(collision.collider));
    }

    [SerializeField, КтоКоснулся("С кем столкнулись")] События _приКонцеСтолкновения;
    /// <summary>
    /// Срабатывает, когда объекты перестали касаться
    /// </summary>
    public События приКонцеСтолкновения => _приКонцеСтолкновения;
    void OnCollisionExit(Collision collision)
    {
        if (ТегПодходит(collision.gameObject))
            _приКонцеСтолкновения.ВызватьИз(this, "приКонцеСтолкновения", ПоискОбъектов.Владелец(collision.collider));
    }

    [SerializeField, КтоКоснулся("С кем пересеклись")] События _приНачалеПересечения;
    /// <summary>
    /// Срабатывает, когда объект вошёл в нетвёрдый коллайдер
    /// </summary>
    public События приНачалеПересечения => _приНачалеПересечения;
    void OnTriggerEnter(Collider other)
    {
        if (ТегПодходит(other.gameObject))
            _приНачалеПересечения.ВызватьИз(this, "приНачалеПересечения", ПоискОбъектов.Владелец(other));
    }

    [SerializeField, КтоКоснулся("С кем пересеклись")] События _приПродолженииПересечения;
    /// <summary>
    /// Срабатывает каждый физический кадр, пока объект находится внутри нетвёрдого коллайдера
    /// </summary>
    public События приПродолженииПересечения => _приПродолженииПересечения;
    void OnTriggerStay(Collider other)
    {
        if (ТегПодходит(other.gameObject))
            _приПродолженииПересечения.ВызватьИз(this, "приПродолженииПересечения", ПоискОбъектов.Владелец(other));
    }

    [SerializeField, КтоКоснулся("С кем пересеклись")] События _приКонцеПересечения;
    /// <summary>
    /// Срабатывает, когда объект вышел из нетвёрдого коллайдера
    /// </summary>
    public События приКонцеПересечения => _приКонцеПересечения;
    void OnTriggerExit(Collider other)
    {
        if (ТегПодходит(other.gameObject))
            _приКонцеПересечения.ВызватьИз(this, "приКонцеПересечения", ПоискОбъектов.Владелец(other));
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ФизическоеТело))]
internal class ФизическоеТелоEditor : RunityEditor<ФизическоеТело>
{
    bool eventFoldout = false;

    protected override void Отрисовать()
    {

        Синхрополе("Подчиняется физике", x => x.подчиняетсяФизике,
            (title, value) => EditorGUILayout.Toggle(title, value));

        ДляВыбранных(x => x.подчиняетсяФизике, () =>
        {
            if (!ЕстьВыбранный(x => x.подчиняетсяФизике)) return;
            ОсновноеЕсли(true, nameof(ФизическоеТело.использоватьПлотность));
            Синхрополе("Вычислять массу по плотности", x => x.использоватьПлотность,
                (title, value) => EditorGUILayout.Toggle(title, value));
            bool плотность = ЕстьВыбранный(x => x.подчиняетсяФизике && x.использоватьПлотность);
            bool масса = ЕстьВыбранный(x => x.подчиняетсяФизике && !x.использоватьПлотность);
            ОсновноеЕсли(плотность, nameof(ФизическоеТело.плотность));
            ДляВыбранных(x => x.подчиняетсяФизике && !x.использоватьПлотность, () =>
            {
                if (масса)
                    Синхрополе("Масса (кг)", x => x.масса,
                        (title, value) => EditorGUILayout.DelayedFloatField(title, value), записатьОбёртку: true);
            });
            ДляВыбранных(x => x.подчиняетсяФизике && x.использоватьПлотность, () =>
            {
                if (плотность)
                {
                    // Пересчёт выполняется при изменении настройки или по явной команде.
                    if (!Application.isPlaying && GUILayout.Button("Пересчитать массу по коллайдерам"))
                    {
                        Undo.IncrementCurrentGroup();
                        int группа = Undo.GetCurrentGroup();
                        Undo.SetCurrentGroupName("Пересчитать массу по плотности");
                        foreach (ФизическоеТело тело in components)
                        {
                            if (!тело.подчиняетсяФизике || !тело.использоватьПлотность) continue;
                            if (тело.ПроверитьПлотность(() => Undo.RecordObject(тело.оригинал, "Пересчитать массу")))
                            {
                                PrefabUtility.RecordPrefabInstancePropertyModifications(тело.оригинал);
                                EditorUtility.SetDirty(тело.оригинал);
                            }
                        }
                        Undo.CollapseUndoOperations(группа);
                    }
                    if (components.Length == 1 && компонент.оригинал != null)
                        using (new EditorGUI.DisabledScope(true))
                            EditorGUILayout.FloatField("Вычисленная масса (кг)", компонент.оригинал.mass);
                    bool нетОбъёма = ЕстьВыбранный(x => x.подчиняетсяФизике && x.использоватьПлотность && x.ОбъёмТела() <= 0);
                    if (нетОбъёма)
                        Текст("Для расчёта массы нужен включённый коллайдер с объёмом на этом теле.", MessageType.Warning);
                    using (new EditorGUI.DisabledScope(нетОбъёма))
                        Синхрополе("Плотность (кг/м³)", x => x.плотность,
                            (title, value) => EditorGUILayout.DelayedFloatField(title, value), записатьОбёртку: true);
                }
            });
            Синхрополе("Гравитация", x => x.гравитация,
                (title, value) => EditorGUILayout.Toggle(title, value));
            Пробел();
            ОсновноеЕсли(true, nameof(ФизическоеТело.автоЦентрТяжести));
            ОсновноеЕсли(ЕстьВыбранный(x => x.подчиняетсяФизике && !x.автоЦентрТяжести),
                nameof(ФизическоеТело.центрТяжести));
            Синхрополе("Автоматический центр тяжести", x => x.автоЦентрТяжести,
                (title, value) => EditorGUILayout.Toggle(title, value));
            ДляВыбранных(x => x.подчиняетсяФизике && !x.автоЦентрТяжести, () =>
            {
                if (ЕстьВыбранный(x => x.подчиняетсяФизике && !x.автоЦентрТяжести))
                    Синхрополе("Центр тяжести (м)", x => x.центрТяжести,
                        (title, value) => EditorGUILayout.Vector3Field(title, value));
            });
            Пробел();
            Синхрополе("Линейная скорость (м/с)", x => x.движение,
                (title, value) => EditorGUILayout.Vector3Field(title, value));
            Синхрополе("Замедление при движении", x => x.замедлениеПриДвижении,
                (title, value) => EditorGUILayout.FloatField(title, value));
            Пробел();
            Синхрополе("Позволить вращаться", x => x.позволитьВращаться,
                (title, value) => EditorGUILayout.Toggle(title, value));
            ДляВыбранных(x => x.подчиняетсяФизике && x.позволитьВращаться, () =>
            {
                if (ЕстьВыбранный(x => x.подчиняетсяФизике && x.позволитьВращаться))
                {
                    ОсновноеЕсли(true, nameof(ФизическоеТело.вращение), nameof(ФизическоеТело.угловаяСкорость), nameof(ФизическоеТело.замедлениеПриВращении));
                    Синхрополе("Угловая скорость (°/с)", x => x.угловаяСкорость,
                        (title, value) => EditorGUILayout.Vector3Field(title, value));
                    Синхрополе("Замедление при вращении", x => x.замедлениеПриВращении,
                        (title, value) => EditorGUILayout.FloatField(title, value));
                }
            });
        });
        Отметить(nameof(ФизическоеТело.использоватьПлотность), nameof(ФизическоеТело.плотность),
            nameof(ФизическоеТело.масса), nameof(ФизическоеТело.центрТяжести),
            nameof(ФизическоеТело.вращение), nameof(ФизическоеТело.замедлениеПриВращении));

        Пробел();

        Отметить("теги", "_теги", "приНачалеСтолкновения", "приПродолженииСтолкновения",
            "приКонцеСтолкновения", "приНачалеПересечения", "приПродолженииПересечения", "приКонцеПересечения");
        eventFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(eventFoldout, "События");
        if (eventFoldout)
        {
            ОтобразитьТеги("Теги, на которые реагируют события", "_теги");

            Пробел();

            НачатьСобытия();

            ОтобразитьСобытие("Когда столкнулся", "_приНачалеСтолкновения");
            ОтобразитьСобытие("Пока продолжает контакт", "_приПродолженииСтолкновения");
            ОтобразитьСобытие("Когда контакт прекратился", "_приКонцеСтолкновения");
            Пробел();
            ОтобразитьСобытие("Когда пересёкся", "_приНачалеПересечения");
            ОтобразитьСобытие("Пока продолжает пересекаться", "_приПродолженииПересечения");
            ОтобразитьСобытие("Когда закончил пересекаться", "_приКонцеПересечения");

            ЗакончитьСобытия();
        }
        EditorGUILayout.EndFoldoutHeaderGroup();
    }
}
// Изменения геометрии из Inspector/Scene View пересчитывают массу вне отрисовки.
[InitializeOnLoad]
internal static class СинхронизацияПлотностиРедактора
{
    static readonly HashSet<ФизическоеТело> ожидающие = new HashSet<ФизическоеТело>();

    static СинхронизацияПлотностиРедактора()
    {
        Undo.postprocessModifications += ОтследитьИзменения;
    }

    static UndoPropertyModification[] ОтследитьИзменения(UndoPropertyModification[] изменения)
    {
        if (Application.isPlaying) return изменения;
        foreach (var изменение in изменения)
        {
            var объект = изменение.currentValue.target;
            if (!(объект is Transform) && !(объект is Collider)) continue;
            var компонент = (Component)объект;
            var тело = компонент.GetComponentInParent<ФизическоеТело>();
            if (тело != null && !EditorUtility.IsPersistent(тело)) ожидающие.Add(тело);
        }
        if (ожидающие.Count > 0)
        {
            EditorApplication.delayCall -= Пересчитать;
            EditorApplication.delayCall += Пересчитать;
        }
        return изменения;
    }

    static void Пересчитать()
    {
        if (Application.isPlaying) { ожидающие.Clear(); return; }
        foreach (var тело in ожидающие)
        {
            if (тело == null || !тело.использоватьПлотность || тело.оригинал == null) continue;
            if (тело.ПроверитьПлотность(() => Undo.RecordObject(тело.оригинал, "Пересчитать массу по плотности")))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(тело.оригинал);
                EditorUtility.SetDirty(тело.оригинал);
            }
        }
        ожидающие.Clear();
    }
}
#endif
