using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>Задаёт вытесненный водой объём герметичной части корпуса. Добавьте на дочерний объект с коробкой-триггером.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
[AddComponentMenu("  Runity/Физика/Объём плавучести", 521)]
public class ОбъёмПлавучести : RunityComponent
{
    /// <summary>Коробка описывает вытесненную воду, включая сухое пространство внутри корпуса.</summary>
    public BoxCollider коробка => GetComponent<BoxCollider>();

    /// <summary>Размер вытесняющего воду объёма в локальных единицах.</summary>
    public Направление3D размер { get => коробка.size; set => коробка.size = value; }

    /// <summary>Положение центра объёма относительно объекта.</summary>
    public Направление3D смещение { get => коробка.center; set => коробка.center = value; }

    void Awake()
    {
        оригинальныйКомпонент = коробка;
        if (коробка != null) коробка.isTrigger = true;
    }
    protected override void OnEnable() { }
    protected override void OnDisable() { }
    void Reset() => Awake();
    void OnValidate() => Awake();

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        BoxCollider b = коробка;
        if (b == null) return;
        Matrix4x4 матрица = Gizmos.matrix;
        Color цвет = Gizmos.color;
        Gizmos.matrix = b.transform.localToWorldMatrix;
        Gizmos.color = new Color(0.1f, 0.8f, 1, 0.7f);
        Gizmos.DrawWireCube(b.center, b.size);
        Gizmos.matrix = матрица;
        Gizmos.color = цвет;
    }
#endif
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ОбъёмПлавучести))]
internal class ОбъёмПлавучестиEditor : RunityEditor<ОбъёмПлавучести>
{
    protected override void Отрисовать()
    {
        Синхрополе("Размер объёма (м)", x => x.размер, (title, value) => EditorGUILayout.Vector3Field(title, value));
        Синхрополе("Смещение (м)", x => x.смещение, (title, value) => EditorGUILayout.Vector3Field(title, value));
        if (ЕстьВыбранный(x => x.коробка == null || x.коробка.attachedRigidbody == null))
            Текст("Для плавучести разместите коробку на корпусе или под его Rigidbody.", MessageType.Warning);
        else if (ЕстьВыбранный(x => x.коробка.attachedRigidbody.GetComponent<Лодка>() == null))
            Текст("Этот объём учитывается при настройке корпуса лодки.", MessageType.Info);
    }
}
#endif
