using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

[RequireComponent(typeof(Collider2D))]
[AddComponentMenu("")]
//[AddComponentMenu("  Runity/Физика/Коллайдеры/Коллайдер круг 2D", 0)]
/// <summary>
/// Заготовка для всех 2D-коллайдеров
/// </summary>
public class Коллайдер2D : RunityComponent
{
    [SerializeField, HideInInspector] Collider2D _свойКоллайдер;
    void Связать(bool создать)
    {
        _свойКоллайдер = СвязьКоллайдеров.Найти<Collider2D, Коллайдер2D>(
            this, _свойКоллайдер, другой => другой._свойКоллайдер, создать);
        оригинальныйКомпонент = _свойКоллайдер;
    }
    protected virtual void Awake() => Связать(true);
    void OnValidate() => Связать(false);
    void Reset() => Связать(true);
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public Collider2D оригинал => (Collider2D)оригинальныйКомпонент;

    /// <summary>
    /// "Да" - другие объекты сталкиваются с этим. "Нет" - проходят сквозь него, и срабатывает пересечение
    /// </summary>
    public bool твёрдый
    {
        get => !оригинал.isTrigger;
        set => оригинал.isTrigger = !value;
    }

    /// <summary>
    /// Физический материал: определяет трение и упругость
    /// </summary>
    public PhysicsMaterial2D материал
    {
        get => оригинал.sharedMaterial;
        set
        {
            // Указали материал - теперь упругость и трение берутся из него
            _упругость = _трение = -1;
            оригинал.sharedMaterial = value;
        }
    }

    // -1 - не задано в коллайдере: берётся из физического материала
    [SerializeField] float _упругость = -1;
    [SerializeField] float _трение = -1;

    /// <summary>
    /// Насколько сильно от этого объекта отскакивают: 0 - не отскакивают, 1 - на ту же высоту, больше 1 - выше (батут).
    /// Задаётся прямо здесь, без физического материала
    /// </summary>
    public Дробное упругость
    {
        get => _упругость >= 0 ? _упругость : оригинал != null && оригинал.sharedMaterial != null ? оригинал.sharedMaterial.bounciness : 0;
        set { _упругость = Mathf.Max(0, value); if (_трение < 0) _трение = трение; Применить(); }
    }

    /// <summary>
    /// Насколько объект «цепляется» за другие: 0 - скользкий как лёд, 1 - не скользит. Задаётся прямо здесь, без физического материала
    /// </summary>
    public Дробное трение
    {
        get => _трение >= 0 ? _трение : оригинал != null && оригинал.sharedMaterial != null ? оригинал.sharedMaterial.friction : 0.4f;
        set { _трение = Mathf.Max(0, value); if (_упругость < 0) _упругость = упругость; Применить(); }
    }

    // Во время игры упругость и трение превращаются в общий материал Unity. В редакторе материал не ставится:
    // созданный на лету материал нельзя сохранить в сцене
    void Применить()
    {
        if (оригинал == null || !Application.isPlaying) return;
        if (_упругость >= 0 || _трение >= 0) оригинал.sharedMaterial = МатериалыКоллайдеров.Для2D(трение, упругость);
    }

    void Start() => Применить();
}

/*[CanEditMultipleObjects]
[CustomEditor(typeof(Коллайдер2D))]
public class Коллайдер2DEditor : ИнспекторКоллайдера2D<Коллайдер2D>
{
    protected override void Отрисовать()
    {
        Текст("Этот объект имеет физический объём");

        Пробел();

        Синхрополе("Твёрдый", x => x.твёрдый,
            (title, value) => EditorGUILayout.Toggle(title, value));

    }

}*/

#if UNITY_EDITOR
[CustomEditor(typeof(Коллайдер2D))]
[CanEditMultipleObjects]
internal class Коллайдер2DBaseEditor : ИнспекторКоллайдера2D<Коллайдер2D>
{
    protected override void Отрисовать()
    {
        Синхрополе("Твёрдый", x => x.твёрдый, (title, value) => EditorGUILayout.Toggle(title, value));
        Поле("Отскок", x => x.упругость, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Трение", x => x.трение, (title, value) => EditorGUILayout.FloatField(title, value));
    }
}

internal abstract class ИнспекторКоллайдера2D<T> : RunityEditor<T> where T : Коллайдер2D
{
    protected override bool ЕстьДополнительныеНастройки => true;
    protected override void ОтрисоватьДополнительно()
    {
        Синхрополе("Материал", x => x.материал, (title, value) =>
            ПолеФизическогоМатериала2D(new GUIContent(title.text, "Выбор материала заменяет заданные здесь отскок и трение."), value), записатьОбёртку: true);
    }
}
#endif
