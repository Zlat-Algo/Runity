using System.Collections.Generic;
using Unity.Collections;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Как сочетаются трение или упругость двух касающихся объектов
/// </summary>
public enum СочетаниеФизики { Среднее, Наименьшее, Наибольшее, Произведение }

/// <summary>
/// Физический материал: насколько поверхность скользкая и прыгучая. Один материал работает и в 3D, и в 2D: лёд, резина, батут, липкая грязь.
/// Перетащите его в поле «Материал» любого коллайдера
/// </summary>
public class ФизическийМатериал : ScriptableObject
{
    [SerializeField, HideInInspector] PhysicsMaterial _для3D;
    [SerializeField, HideInInspector] PhysicsMaterial2D _для2D;

    [SerializeField, Диапазон(0, 1)] float _трение = 0.6f;
    /// <summary>
    /// Насколько поверхность шершавая: 0 - скользит, как лёд, 1 - почти не скользит
    /// </summary>
    public Дробное трение { get => _трение; set { _трение = Mathf.Clamp01(value); Обновить(); } }

    [SerializeField, Диапазон(0, 5)] float _упругость = 0;
    /// <summary>
    /// Насколько объект отскакивает: 0 - не отскакивает, 1 - отскакивает так же высоко, как падал (мячик), больше 1 - выше, чем падал (батут).
    /// В 2D больше 1 умеет сам Unity, в 3D лишний отскок добавляет Runity
    /// </summary>
    public Дробное упругость { get => _упругость; set { _упругость = Mathf.Max(0, value); Обновить(); } }

    [SerializeField] СочетаниеФизики _сочетаниеТрения = СочетаниеФизики.Среднее;
    /// <summary>
    /// Как сочетается трение с поверхностью другого объекта. «Наименьшее» - лёд скользкий, даже если на него наступили резиной
    /// </summary>
    public СочетаниеФизики сочетаниеТрения { get => _сочетаниеТрения; set { _сочетаниеТрения = value; Обновить(); } }

    // Упругость - это то, как от предмета отскакивают: батут отталкивает, даже если на него упал обычный мяч
    [SerializeField] СочетаниеФизики _сочетаниеУпругости = СочетаниеФизики.Наибольшее;
    /// <summary>
    /// Как сочетается упругость с поверхностью другого объекта. «Наибольшее» - батут пружинит всегда
    /// </summary>
    public СочетаниеФизики сочетаниеУпругости { get => _сочетаниеУпругости; set { _сочетаниеУпругости = value; Обновить(); } }

    /// <summary>
    /// Настоящий физический материал Unity для 3D
    /// </summary>
    public PhysicsMaterial для3D { get { Создать(); return _для3D; } }

    /// <summary>
    /// Настоящий физический материал Unity для 2D
    /// </summary>
    public PhysicsMaterial2D для2D { get { Создать(); return _для2D; } }

    public static implicit operator PhysicsMaterial(ФизическийМатериал материал) => материал != null ? материал.для3D : null;
    public static implicit operator PhysicsMaterial2D(ФизическийМатериал материал) => материал != null ? материал.для2D : null;

    static PhysicsMaterialCombine Сочетание(СочетаниеФизики сочетание) => сочетание switch
    {
        СочетаниеФизики.Наименьшее => PhysicsMaterialCombine.Minimum,
        СочетаниеФизики.Наибольшее => PhysicsMaterialCombine.Maximum,
        СочетаниеФизики.Произведение => PhysicsMaterialCombine.Multiply,
        _ => PhysicsMaterialCombine.Average
    };

    static PhysicsMaterialCombine2D Сочетание2D(СочетаниеФизики сочетание) => сочетание switch
    {
        СочетаниеФизики.Наименьшее => PhysicsMaterialCombine2D.Minimum,
        СочетаниеФизики.Наибольшее => PhysicsMaterialCombine2D.Maximum,
        СочетаниеФизики.Произведение => PhysicsMaterialCombine2D.Multiply,
        _ => PhysicsMaterialCombine2D.Average
    };

    // Материалы Unity хранятся внутри этого ассета, поэтому не теряются и попадают в сборку
    void Создать()
    {
        bool новые = _для3D == null || _для2D == null;
        if (_для3D == null) _для3D = new PhysicsMaterial(name) { hideFlags = HideFlags.NotEditable };
        if (_для2D == null) _для2D = new PhysicsMaterial2D(name) { hideFlags = HideFlags.NotEditable };
        поМатериалу[_для3D] = this;
#if UNITY_EDITOR
        if (EditorUtility.IsPersistent(this) && (!AssetDatabase.Contains(_для3D) || !AssetDatabase.Contains(_для2D)))
        {
            // Пока Unity импортирует ассеты, добавлять в них ничего нельзя - добавим чуть позже
            if (EditorApplication.isUpdating) EditorApplication.delayCall += () => { if (this != null) Создать(); };
            else
            {
                if (!AssetDatabase.Contains(_для3D)) AssetDatabase.AddObjectToAsset(_для3D, this);
                if (!AssetDatabase.Contains(_для2D)) AssetDatabase.AddObjectToAsset(_для2D, this);
                AssetDatabase.SaveAssetIfDirty(this);
            }
        }
#endif
        if (новые) Обновить();
    }

    /// <summary>
    /// Переносит настройки в материалы Unity
    /// </summary>
    public void Обновить()
    {
        if (_для3D != null)
        {
            _для3D.dynamicFriction = _трение;
            _для3D.staticFriction = _трение;
            // Физика 3D не умеет отскакивать выше единицы: остальное добавляет УсилениеОтскока после столкновения
            _для3D.bounciness = Mathf.Min(1, _упругость);
            _для3D.frictionCombine = Сочетание(_сочетаниеТрения);
            _для3D.bounceCombine = Сочетание(_сочетаниеУпругости);
            _для3D.name = name;
        }
        if (_для2D != null)
        {
            _для2D.friction = _трение;
            _для2D.bounciness = _упругость;
            _для2D.frictionCombine = Сочетание2D(_сочетаниеТрения);
            _для2D.bounceCombine = Сочетание2D(_сочетаниеУпругости);
            _для2D.name = name;
        }
#if UNITY_EDITOR
        if (_для3D != null) EditorUtility.SetDirty(_для3D);
        if (_для2D != null) EditorUtility.SetDirty(_для2D);
#endif
    }

    // По материалу Unity нужно находить материал Runity, чтобы знать настоящую упругость
    internal static readonly Dictionary<PhysicsMaterial, ФизическийМатериал> поМатериалу = new Dictionary<PhysicsMaterial, ФизическийМатериал>();

    void OnEnable()
    {
        if (_для3D != null) поМатериалу[_для3D] = this;
    }

    void OnDisable()
    {
        if (_для3D != null) поМатериалу.Remove(_для3D);
    }

    void OnValidate()
    {
        if (_для3D != null) поМатериалу[_для3D] = this;
#if UNITY_EDITOR
        if (_упругость > 1) EditorApplication.delayCall += () => { if (this != null) УсилениеОтскока.ВключитьКасания(_для3D); };
#endif
#if UNITY_EDITOR
        EditorApplication.delayCall += () => { if (this != null) Создать(); };
#endif
        Обновить();
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(ФизическийМатериал))]
internal class ФизическийМатериалEditor : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox("Перетащите этот материал в поле «Материал» любого коллайдера - 3D или 2D", MessageType.None);
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_трение"), new GUIContent("Трение", Справка.Описание(typeof(ФизическийМатериал), "трение")));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_упругость"), new GUIContent("Упругость", Справка.Описание(typeof(ФизическийМатериал), "упругость")));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_сочетаниеТрения"), new GUIContent("Сочетание трения", Справка.Описание(typeof(ФизическийМатериал), "сочетаниеТрения")));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_сочетаниеУпругости"), new GUIContent("Сочетание упругости", Справка.Описание(typeof(ФизическийМатериал), "сочетаниеУпругости")));
        serializedObject.ApplyModifiedProperties();
    }
}
#endif

/// <summary>
/// Отскок сильнее единицы для 3D: физика Unity отскакивает не выше, чем объект падал, а недостающую скорость добавляет этот помощник.
/// Работает сам для коллайдеров с Физическим материалом Runity, у которого упругость больше 1
/// </summary>
public static class УсилениеОтскока
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Подготовить()
    {
        Physics.ContactEvent -= ПослеСтолкновений;
        Physics.ContactEvent += ПослеСтолкновений;
        SceneManager.sceneLoaded -= ПриЗагрузке;
        SceneManager.sceneLoaded += ПриЗагрузке;
        ВключитьКасания(null);
    }

    static void ПриЗагрузке(Scene сцена, LoadSceneMode режим) => ВключитьКасания(null);

    /// <summary>
    /// Просит коллайдеры с прыгучим материалом сообщать о касаниях. Если материал не указан - для всех прыгучих материалов
    /// </summary>
    public static void ВключитьКасания(PhysicsMaterial материал)
    {
        foreach (Collider коллайдер in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include))
        {
            PhysicsMaterial свой = коллайдер.sharedMaterial;
            if (свой == null || (материал != null && свой != материал) || Упругость(свой) <= 1 || коллайдер.providesContacts) continue;
            коллайдер.providesContacts = true;
#if UNITY_EDITOR
            if (!Application.isPlaying) EditorUtility.SetDirty(коллайдер);
#endif
        }
    }

    /// <summary>
    /// Настоящая упругость материала: у прыгучих материалов Runity она может быть больше единицы
    /// </summary>
    public static float Упругость(PhysicsMaterial материал)
    {
        if (материал == null) return 0;
        if (ФизическийМатериал.поМатериалу.TryGetValue(материал, out ФизическийМатериал свой) && свой != null) return свой.упругость;
        return МатериалыКоллайдеров.настоящаяУпругость.TryGetValue(материал, out float своя) ? своя : материал.bounciness;
    }

    // Тела, появившиеся во время игры (спавн), тоже должны сообщать о касаниях, если они прыгучие
    internal static void ВключитьКасанияОбъекта(GameObject объект)
    {
        foreach (Collider коллайдер in объект.GetComponentsInChildren<Collider>(true))
            if (!коллайдер.providesContacts && Упругость(коллайдер.sharedMaterial) > 1) коллайдер.providesContacts = true;
    }

    // Упругость пары считается так же, как в Unity: у какого сочетания выше важность, тот и решает
    static float Вместе(Collider а, Collider б)
    {
        float ea = Упругость(а.sharedMaterial), eb = Упругость(б.sharedMaterial);
        PhysicsMaterialCombine са = а.sharedMaterial != null ? а.sharedMaterial.bounceCombine : PhysicsMaterialCombine.Average;
        PhysicsMaterialCombine сб = б.sharedMaterial != null ? б.sharedMaterial.bounceCombine : PhysicsMaterialCombine.Average;
        PhysicsMaterialCombine сочетание = (int)са > (int)сб ? са : сб;
        return сочетание switch
        {
            PhysicsMaterialCombine.Maximum => Mathf.Max(ea, eb),
            PhysicsMaterialCombine.Minimum => Mathf.Min(ea, eb),
            PhysicsMaterialCombine.Multiply => ea * eb,
            _ => (ea + eb) / 2
        };
    }

    static void ПослеСтолкновений(PhysicsScene сцена, NativeArray<ContactPairHeader>.ReadOnly заголовки)
    {
        for (int i = 0; i < заголовки.Length; i++)
        {
            ContactPairHeader заголовок = заголовки[i];
            for (int j = 0; j < заголовок.pairCount; j++)
            {
                ref readonly ContactPair пара = ref заголовок.GetContactPair(j);
                if (!пара.isCollisionEnter || пара.contactCount == 0) continue;
                Collider а = пара.collider, б = пара.otherCollider;
                if (а == null || б == null) continue;
                float упругость = Вместе(а, б);
                if (упругость <= 1) continue;

                Rigidbody тa = а.attachedRigidbody, тб = б.attachedRigidbody;
                bool подвижноА = тa != null && !тa.isKinematic, подвижноБ = тб != null && !тб.isKinematic;
                if (!подвижноА && !подвижноБ) continue;

                Vector3 нормаль = пара.GetContactPoint(0).normal;
                Vector3 относительная = (тa != null ? тa.linearVelocity : Vector3.zero) - (тб != null ? тб.linearVelocity : Vector3.zero);
                float поНормали = Vector3.Dot(относительная, нормаль);
                // После обычного отскока тела уже расходятся со скоростью падения: добавляем остальное в ту же сторону
                Vector3 добавка = нормаль * (поНормали >= 0 ? 1 : -1) * Mathf.Abs(поНормали) * (упругость - 1);
                float массаА = подвижноА ? тa.mass : 0, массаБ = подвижноБ ? тб.mass : 0;
                if (подвижноА) тa.linearVelocity += добавка * (подвижноБ ? массаБ / (массаА + массаБ) : 1);
                if (подвижноБ) тб.linearVelocity -= добавка * (подвижноА ? массаА / (массаА + массаБ) : 1);
            }
        }
    }
}
