using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>Прикрепляет объект к выбранной части Humanoid с локальным смещением.</summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Персонажи/Крепление к гуманоиду", 108)]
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
[CanEditMultipleObjects]
[CustomEditor(typeof(КреплениеКГуманоиду))]
internal class КреплениеКГуманоидуEditor : RunityEditor<КреплениеКГуманоиду>
{
    static string[] именаКостей;
    static string[] ИменаКостей()
    {
        if (именаКостей != null) return именаКостей;
        именаКостей = new string[ГуманоидныеКости.Все.Count];
        for (int i = 0; i < именаКостей.Length; i++)
            именаКостей[i] = ГуманоидныеКости.Название(ГуманоидныеКости.Все[i]);
        return именаКостей;
    }

    protected override void Отрисовать()
    {
        НачатьСобытия();
        ОтобразитьСвойство("Гуманоид", "_гуманоид");
        if (ЕстьВыбранный(x => x.гуманоид == null) && GUILayout.Button("Найти аниматор в родителях"))
        {
            foreach (var выбранный in components)
            {
                if (выбранный.гуманоид != null) continue;
                Animator аниматор = выбранный.GetComponentInParent<Animator>();
                if (аниматор == null || !аниматор.isHuman) continue;
                Undo.RecordObject(выбранный, "Найти гуманоид");
                выбранный.гуманоид = аниматор;
                PrefabUtility.RecordPrefabInstancePropertyModifications(выбранный);
                EditorUtility.SetDirty(выбранный);
            }
            serializedObject.Update();
        }
        Отметить("часть");
        SerializedProperty часть = serializedObject.FindProperty("_часть");
        EditorGUI.showMixedValue = часть.hasMultipleDifferentValues;
        int выбранная = 0;
        var имена = ИменаКостей();
        for (int i = 0; i < имена.Length; i++)
        {
            HumanBodyBones кость = ГуманоидныеКости.Все[i];
            if ((int)кость == часть.intValue) выбранная = i;
        }
        EditorGUI.BeginChangeCheck();
        выбранная = EditorGUILayout.Popup("Часть тела", выбранная, имена);
        if (EditorGUI.EndChangeCheck()) часть.intValue = (int)ГуманоидныеКости.Все[выбранная];
        EditorGUI.showMixedValue = false;
        ОтобразитьСвойство("Локальное смещение", "_смещение");
        ОтобразитьСвойство("Локальный поворот", "_поворот");
        ОтобразитьСвойство("Прикреплять при запуске", "_приЗапуске");
        ЗакончитьСобытия();
        bool МожноПрикрепить(КреплениеКГуманоиду выбранный)
        {
            Transform цель = выбранный.кость;
            return цель != null && цель != выбранный.transform && !цель.IsChildOf(выбранный.transform);
        }
        if (ЕстьВыбранный(x => !МожноПрикрепить(x)))
            EditorGUILayout.HelpBox("Для крепления нужен Animator с действительным Humanoid Avatar и доступной костью вне прикрепляемого объекта.", MessageType.Info);
        using (new EditorGUI.DisabledScope(!ЕстьВыбранный(МожноПрикрепить)))
        {
            if (GUILayout.Button("Прикрепить сейчас"))
                foreach (var выбранный in components)
                {
                    if (!МожноПрикрепить(выбранный)) continue;
                    Undo.SetTransformParent(выбранный.transform, выбранный.кость, "Прикрепить к части тела");
                    Undo.RecordObject(выбранный.transform, "Смещение крепления");
                    выбранный.Прикрепить();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(выбранный.transform);
                }
        }
        if (GUILayout.Button("Отсоединить"))
            foreach (var выбранный in components)
                Undo.SetTransformParent(выбранный.transform, null, "Отсоединить предмет");
    }
}
#endif
