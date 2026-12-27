#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Физический объём в форме капсулы
/// </summary>
[RequireComponent(typeof(CapsuleCollider2D))]
[AddComponentMenu("  Runity/Физика/Коллайдеры 2D/Капсула", 504)]
public class КоллайдерКапсула2D : Коллайдер2D
{
    /// <summary>Ширина и высота капсулы в локальных единицах.</summary>
    public Направление2D размер { get => ((CapsuleCollider2D)оригинал).size; set => ((CapsuleCollider2D)оригинал).size = value; }

    /// <summary>Ось, вдоль которой вытянута капсула.</summary>
    public CapsuleDirection2D ось { get => ((CapsuleCollider2D)оригинал).direction; set => ((CapsuleCollider2D)оригинал).direction = value; }

    /// <summary>Сдвиг капсулы относительно объекта.</summary>
    public Направление2D смещение { get => оригинал.offset; set => оригинал.offset = value; }


    /*void Awake()
    {
        оригинальныйКомпонент = GetComponent<CircleCollider2D>();
        //оригинал.autoTiling = true;
    }
    void OnValidate() => Awake();
    public CircleCollider2D оригинал => (CircleCollider2D)оригинальныйКомпонент;

    public bool твёрдый
    {
        get => !оригинал.isTrigger;
        set => оригинал.isTrigger = !value;
    }

    public PhysicsMaterial2D материал
    {
        get => оригинал.sharedMaterial;
        set => оригинал.sharedMaterial = value;
    }*/
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(КоллайдерКапсула2D))]
internal class КоллайдерКапсула2DEditor : ИнспекторКоллайдера2D<КоллайдерКапсула2D>
{
    protected override void Отрисовать()
    {

        Синхрополе("Твёрдый", x => x.твёрдый,
            (title, value) => EditorGUILayout.Toggle(title, value));

        // Отскок и трение можно задать прямо здесь, без физического материала
        Синхрополе("Размер (м)", x => x.размер, (title, value) => EditorGUILayout.Vector2Field(title, value));
        Синхрополе("Ось", x => x.ось, (title, value) => (CapsuleDirection2D)EditorGUILayout.EnumPopup(title, value));
        Синхрополе("Смещение (м)", x => x.смещение, (title, value) => EditorGUILayout.Vector2Field(title, value));
        Пробел();
        Поле("Отскок", x => x.упругость, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Трение", x => x.трение, (title, value) => EditorGUILayout.FloatField(title, value));
    }

}
#endif
