using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Заготовка для всех 3D-коллайдеров
/// </summary>
[RequireComponent(typeof(Collider))]
[AddComponentMenu("")]
public class Коллайдер3D : RunityComponent
{
    [SerializeField, HideInInspector] Collider _свойКоллайдер;
    void Связать(bool создать)
    {
        _свойКоллайдер = СвязьКоллайдеров.Найти<Collider, Коллайдер3D>(
            this, _свойКоллайдер, другой => другой._свойКоллайдер, создать);
        оригинальныйКомпонент = _свойКоллайдер;
    }
    protected virtual void Awake() => Связать(true);
    void OnValidate() => Связать(false);
    void Reset() => Связать(true);
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public Collider оригинал => (Collider)оригинальныйКомпонент;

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
    public PhysicsMaterial материал
    {
        get => оригинал.sharedMaterial;
        set
        {
            // Указали материал - теперь упругость и трение берутся из него
            _упругость = _трение = -1;
            оригинал.sharedMaterial = value;
            Применить();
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
        get => _упругость >= 0 ? _упругость : оригинал != null && оригинал.sharedMaterial != null ? УсилениеОтскока.Упругость(оригинал.sharedMaterial) : 0;
        set { _упругость = Mathf.Max(0, value); if (_трение < 0) _трение = трение; Применить(); }
    }

    /// <summary>
    /// Насколько объект «цепляется» за другие: 0 - скользкий как лёд, 1 - не скользит. Задаётся прямо здесь, без физического материала
    /// </summary>
    public Дробное трение
    {
        get => _трение >= 0 ? _трение : оригинал != null && оригинал.sharedMaterial != null ? оригинал.sharedMaterial.dynamicFriction : 0.6f;
        set { _трение = Mathf.Max(0, value); if (_упругость < 0) _упругость = упругость; Применить(); }
    }

    // Во время игры упругость и трение превращаются в общий материал Unity. В редакторе материал не ставится:
    // созданный на лету материал нельзя сохранить в сцене
    void Применить()
    {
        if (оригинал == null || !Application.isPlaying) return;
        if (_упругость >= 0 || _трение >= 0) оригинал.sharedMaterial = МатериалыКоллайдеров.Для3D(трение, упругость);
        // О столкновениях с прыгучим коллайдером нужно знать, чтобы подбросить выше единицы
        if (упругость > 1) оригинал.providesContacts = true;
    }

    void Start() => Применить();
}

#if UNITY_EDITOR
[CustomEditor(typeof(Коллайдер3D))]
[CanEditMultipleObjects]
internal class Коллайдер3DBaseEditor : ИнспекторКоллайдера3D<Коллайдер3D>
{
    protected override void Отрисовать()
    {
        Синхрополе("Твёрдый", x => x.твёрдый, (title, value) => EditorGUILayout.Toggle(title, value));
        Поле("Отскок", x => x.упругость, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Трение", x => x.трение, (title, value) => EditorGUILayout.FloatField(title, value));
    }
}

internal abstract class ИнспекторКоллайдера3D<T> : RunityEditor<T> where T : Коллайдер3D
{
    protected override bool ЕстьДополнительныеНастройки => true;
    protected override void ОтрисоватьДополнительно()
    {
        Синхрополе("Материал", x => x.материал, (title, value) =>
            ПолеФизическогоМатериала(new GUIContent(title.text, "Выбор материала заменяет заданные здесь отскок и трение."), value), записатьОбёртку: true);
    }
}
#endif
