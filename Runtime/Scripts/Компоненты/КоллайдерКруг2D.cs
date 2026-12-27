#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Физический объём в форме круга
/// </summary>
[RequireComponent(typeof(CircleCollider2D))]
[AddComponentMenu("  Runity/Физика/Коллайдеры 2D/Круг", 503)]
public class КоллайдерКруг2D : Коллайдер2D
{
    /// <summary>Радиус круга в локальных единицах.</summary>
    public Дробное радиус { get => ((CircleCollider2D)оригинал).radius; set => ((CircleCollider2D)оригинал).radius = value; }

    /// <summary>Сдвиг центра круга относительно объекта.</summary>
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
[CustomEditor(typeof(КоллайдерКруг2D))]
internal class КоллайдерКруг2DEditor : ИнспекторКоллайдера2D<КоллайдерКруг2D>
{
    protected override void Отрисовать()
    {

        Синхрополе("Твёрдый", x => x.твёрдый,
            (title, value) => EditorGUILayout.Toggle(title, value));

        // Отскок и трение можно задать прямо здесь, без физического материала
        Синхрополе("Радиус (м)", x => x.радиус, (title, value) => EditorGUILayout.FloatField(title, value));
        Синхрополе("Смещение (м)", x => x.смещение, (title, value) => EditorGUILayout.Vector2Field(title, value));
        Пробел();
        Поле("Отскок", x => x.упругость, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Трение", x => x.трение, (title, value) => EditorGUILayout.FloatField(title, value));
    }

}
#endif
