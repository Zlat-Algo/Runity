using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>Задаёт вытесненный водой объём герметичной части корпуса. Добавьте на дочерний объект с коробкой-триггером.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
[AddComponentMenu("  Runity/Физика/Объём плавучести", 0)]
public class ОбъёмПлавучести : RunityComponent
{
    /// <summary>Коробка описывает вытесненную воду, включая сухое пространство внутри корпуса.</summary>
    public BoxCollider коробка => GetComponent<BoxCollider>();

    void Awake() => коробка.isTrigger = true;
    void Reset() => коробка.isTrigger = true;
    void OnValidate()
    {
        if (коробка != null) коробка.isTrigger = true;
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        BoxCollider b = коробка;
        if (b == null) return;
        Gizmos.matrix = b.transform.localToWorldMatrix;
        Gizmos.color = new Color(0.1f, 0.8f, 1, 0.7f);
        Gizmos.DrawWireCube(b.center, b.size);
    }
#endif
}
