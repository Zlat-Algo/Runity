using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Тело персонажа для вида от первого лица: голова прячется, чтобы камера не смотрела изнутри неё, а остальное тело видно,
/// если посмотреть вниз. Ставится на модель человека (Humanoid) внутри Игрока
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Персонажи/Тело от первого лица", 107)]
public class ТелоОтПервогоЛица : Компонент
{
    [SerializeField] Флажок _прятатьГолову = да;
    /// <summary>
    /// Если "да", голова (а с ней волосы, шлем и борода) не рисуется, чтобы не загораживать камеру
    /// </summary>
    public Флажок прятатьГолову { get => _прятатьГолову; set => _прятатьГолову = value; }

    Transform голова;
    Vector3 исходныйРазмер = Vector3.one;

    void Start()
    {
        Animator аниматор = GetComponentInChildren<Animator>();
        if (аниматор != null && аниматор.isHuman) голова = аниматор.GetBoneTransform(HumanBodyBones.Head);
        if (голова != null) исходныйРазмер = голова.localScale;
    }

    // Анимации человека не меняют размер костей, поэтому голову достаточно сжать после того, как анимация поставила позу
    void LateUpdate()
    {
        if (голова != null) голова.localScale = прятатьГолову ? исходныйРазмер * 0.0001f : исходныйРазмер;
    }

    // Без этого компонента голова снова видна (например, когда игрок переключился на вид от третьего лица)
    void OnDisable()
    {
        if (голова != null) голова.localScale = исходныйРазмер;
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(ТелоОтПервогоЛица))]
[CanEditMultipleObjects]
internal class ТелоОтПервогоЛицаEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_прятатьГолову"),
            new GUIContent("Прятать голову", "Скрывает голову и волосы, чтобы они не закрывали вид от первого лица."));
        serializedObject.ApplyModifiedProperties();
        foreach (UnityEngine.Object выбранный in targets)
        {
            var тело = (ТелоОтПервогоЛица)выбранный;
            Animator аниматор = тело.GetComponentInChildren<Animator>();
            if (аниматор != null && аниматор.isHuman && аниматор.GetBoneTransform(HumanBodyBones.Head) != null) continue;
            EditorGUILayout.HelpBox("Для скрытия головы нужен дочерний Animator с Humanoid Avatar и костью головы.", MessageType.Warning);
            break;
        }
    }
}
#endif
