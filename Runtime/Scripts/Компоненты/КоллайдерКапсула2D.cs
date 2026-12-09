#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Физический объём в форме капсулы
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CapsuleCollider2D))]
[AddComponentMenu("  Runity/ Физика 2D/ Коллайдеры/Коллайдер Капсула 2D")]
public class КоллайдерКапсула2D : Коллайдер2D
{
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
internal class КоллайдерКапсула2DEditor : RunityEditor<КоллайдерКапсула2D>
{
    protected override void Отрисовать()
    {
        Текст("Этот объект имеет капсульный физический объём");

        Пробел();

        Синхрополе("Твёрдый", x => x.твёрдый,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Синхрополе("Материал", x => x.материал,
            (title, value) => ПолеФизическогоМатериала2D(title, value));
        // Упругость и трение можно задать прямо здесь, без физического материала
        Поле("Упругость", x => x.упругость, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Трение", x => x.трение, (title, value) => EditorGUILayout.FloatField(title, value));
    }

}
#endif