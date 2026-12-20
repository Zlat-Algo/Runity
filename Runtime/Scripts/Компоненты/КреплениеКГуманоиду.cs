using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>Прикрепляет объект к выбранной части Humanoid с локальным смещением.</summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Персонажи/Крепление к гуманоиду")]
public class КреплениеКГуманоиду : RunityComponent
{
    [SerializeField] Animator _гуманоид;
    [SerializeField] HumanBodyBones _часть = HumanBodyBones.RightHand;
    [SerializeField] Vector3 _смещение;
    [SerializeField] Vector3 _поворот;
    [SerializeField] bool _приЗапуске = true;

    public Animator гуманоид { get => _гуманоид; set => _гуманоид = value; }
    public HumanBodyBones часть { get => _часть; set => _часть = value; }
    public Vector3 смещение { get => _смещение; set => _смещение = value; }
    public Vector3 поворот { get => _поворот; set => _поворот = value; }
    public bool приЗапуске { get => _приЗапуске; set => _приЗапуске = value; }
    public Transform кость => ГуманоидныеКости.Найти(_гуманоид != null ? _гуманоид : GetComponentInParent<Animator>(), _часть);

    protected override void OnEnable()
    {
        if (Application.isPlaying && _приЗапуске) Прикрепить();
    }

    /// <summary>Прикрепляет объект к кости. Возвращает false, если кость недоступна или возникнет цикл.</summary>
    public bool Прикрепить()
    {
        Transform цель = кость;
        if (цель == null || цель == transform || цель.IsChildOf(transform)) return false;
        transform.SetParent(цель, false);
        transform.localPosition = _смещение;
        transform.localRotation = Quaternion.Euler(_поворот);
        return true;
    }

    /// <summary>Отсоединяет объект с сохранением мировой позиции и поворота.</summary>
    public void Отсоединить() => transform.SetParent(null, true);
}

#if UNITY_EDITOR
[CustomEditor(typeof(КреплениеКГуманоиду))]
internal class КреплениеКГуманоидуEditor : RunityEditor<КреплениеКГуманоиду>
{
    protected override void Отрисовать()
    {
        НачатьСобытия();
        ОтобразитьСвойство("Гуманоид", "_гуманоид");
        if (компонент.гуманоид == null && GUILayout.Button("Найти аниматор в родителях"))
        {
            Undo.RecordObject(компонент, "Найти гуманоид");
            компонент.гуманоид = компонент.GetComponentInParent<Animator>();
            EditorUtility.SetDirty(компонент);
        }
        Отметить("часть");
        SerializedProperty часть = serializedObject.FindProperty("_часть");
        EditorGUI.showMixedValue = часть.hasMultipleDifferentValues;
        int выбранная = 0;
        var имена = new string[ГуманоидныеКости.Все.Count];
        for (int i = 0; i < имена.Length; i++)
        {
            HumanBodyBones кость = ГуманоидныеКости.Все[i];
            имена[i] = ГуманоидныеКости.Название(кость);
            if ((int)кость == часть.intValue) выбранная = i;
        }
        EditorGUI.BeginChangeCheck();
        выбранная = EditorGUILayout.Popup("Часть тела", выбранная, имена);
        if (EditorGUI.EndChangeCheck()) часть.intValue = (int)ГуманоидныеКости.Все[выбранная];
        EditorGUI.showMixedValue = false;
        ОтобразитьСвойство("Смещение", "_смещение");
        ОтобразитьСвойство("Поворот", "_поворот");
        ОтобразитьСвойство("Прикреплять при запуске", "_приЗапуске");
        ЗакончитьСобытия();
        Transform цель = компонент.кость;
        if (цель == null) EditorGUILayout.HelpBox("Назначьте Animator с действительным Humanoid Avatar и доступной костью.", MessageType.Info);
        using (new EditorGUI.DisabledScope(цель == null || цель == компонент.transform || цель.IsChildOf(компонент.transform)))
        {
            if (GUILayout.Button("Прикрепить сейчас"))
            {
                Undo.SetTransformParent(компонент.transform, цель, "Прикрепить к части тела");
                Undo.RecordObject(компонент.transform, "Смещение крепления");
                компонент.Прикрепить();
                PrefabUtility.RecordPrefabInstancePropertyModifications(компонент.transform);
            }
        }
        if (GUILayout.Button("Отсоединить"))
            Undo.SetTransformParent(компонент.transform, null, "Отсоединить предмет");
    }
}
#endif
