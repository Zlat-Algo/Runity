#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Физический объём в форме прямоугольника
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
[AddComponentMenu("  Runity/ Физика 2D/ Коллайдеры/Коллайдер Прямоугольник 2D")]
public class КоллайдерПрямоугольник2D : Коллайдер2D
{
    protected override void Awake()
    {
        //оригинальныйКомпонент = GetComponent<BoxCollider2D>();
        base.Awake();
        ((BoxCollider2D)оригинал).autoTiling = true;
    }

    /// <summary>
    /// Ширина и высота прямоугольника
    /// </summary>
    public Направление2D размер
    {
        get => ((BoxCollider2D)оригинал).size;
        set => ((BoxCollider2D)оригинал).size = value;
    }

    /// <summary>
    /// Насколько центр прямоугольника сдвинут от центра объекта
    /// </summary>
    public Направление2D смещение
    {
        get => ((BoxCollider2D)оригинал).offset;
        set => ((BoxCollider2D)оригинал).offset = value;
    }
    /*void OnValidate() => Awake();
    public BoxCollider2D оригинал => (BoxCollider2D)оригинальныйКомпонент;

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
[CustomEditor(typeof(КоллайдерПрямоугольник2D))]
internal class КоллайдерПрямоугольник2DEditor : RunityEditor<КоллайдерПрямоугольник2D>
{
    protected override void Отрисовать()
    {
        Текст("Этот объект имеет прямоугольный физический объём");

        Пробел();

        Синхрополе("Твёрдый", x => x.твёрдый,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Поле("Размер", x => x.размер, (title, value) => EditorGUILayout.Vector2Field(title, value));
        Поле("Смещение", x => x.смещение, (title, value) => EditorGUILayout.Vector2Field(title, value));

        Синхрополе("Материал", x => x.материал,
            (title, value) => ПолеФизическогоМатериала2D(title, value));
        // Упругость и трение можно задать прямо здесь, без физического материала
        Поле("Упругость", x => x.упругость, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Трение", x => x.трение, (title, value) => EditorGUILayout.FloatField(title, value));
    }

}
#endif