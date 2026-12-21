using System;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Игровой объект. Альтернатива GameObject
/// </summary>
[Serializable]
public class Объект : IEquatable<Объект>
{
    [SerializeField] GameObject значение;

    public Объект(GameObject объект)
    {
        значение = объект;
    }

    public static implicit operator GameObject(Объект объект)
        => Получить(объект);

    public static implicit operator Объект(GameObject объект)
        => new Объект(объект);

    public static implicit operator UnityEngine.Object(Объект объект)
        => Получить(объект);

    // Unity считает уничтоженные объекты равными null, хотя ссылка CLR ещё существует.
    static GameObject Получить(Объект объект)
        => ReferenceEquals(объект, null) || объект.значение == null ? null : объект.значение;

    public static Флажок operator ==(Объект первое, Объект второе)
        => Получить(первое) == Получить(второе);

    public static Флажок operator !=(Объект первое, Объект второе)
        => Получить(первое) != Получить(второе);

    public bool Equals(Объект другое)
        => Получить(this) == Получить(другое);

    public override bool Equals(object obj)
        => obj is null ? Получить(this) == null : obj is Объект другое && Equals(другое);

    public override int GetHashCode()
        => Получить(this) is GameObject объект ? объект.GetHashCode() : 0;

    public override string ToString()
        => Получить(this) is GameObject объект ? объект.ToString() : "Нет объекта";

    /// <summary>
    /// Позиция, поворот и размер объекта
    /// </summary>
    public Трансформация трансформация => Получить(this) is GameObject объект ? new Трансформация(объект.transform) : null;
    /// <summary>
    /// Внутри какого объекта лежит этот объект
    /// </summary>
    public Объект родитель
    {
        get
        {
            Transform родитель = Получить(this) is GameObject объект ? объект.transform.parent : null;
            return родитель != null ? new Объект(родитель.gameObject) : null;
        }
        set
        {
            if (Получить(this) is GameObject объект)
                объект.transform.parent = Получить(value) is GameObject родитель ? родитель.transform : null;
        }
    }
    /// <summary>
    /// Название объекта
    /// </summary>
    public Строка имя
    {
        get => Получить(this) is GameObject объект ? объект.name : "";
        set { if (Получить(this) is GameObject объект) объект.name = value; }
    }
    /// <summary>
    /// Метка объекта. Её можно проверять при столкновениях
    /// </summary>
    public Строка тег
    {
        get => Получить(this) is GameObject объект ? объект.tag : "";
        set { if (Получить(this) is GameObject объект) объект.tag = value; }
    }
    /// <summary>
    /// Если "нет", то объект выключен и не виден
    /// </summary>
    public Флажок активный
    {
        get => Получить(this) is GameObject объект && объект.activeSelf;
        set { if (Получить(this) is GameObject объект) объект.SetActive(value); }
    }

    /// <summary>
    /// Даёт компонент указанного типа с этого объекта
    /// </summary>
    public ТипКомпонента НайтиКомпонент<ТипКомпонента>()
        => Получить(this) is GameObject объект ? объект.GetComponent<ТипКомпонента>() : default;
    /// <summary>
    /// Ищет компонент и даёт "да", если он есть
    /// </summary>
    public Флажок ПопробоватьНайтиКомпонент<ТипКомпонента>(out ТипКомпонента компонент)
    {
        компонент = default;
        return Получить(this) is GameObject объект && объект.TryGetComponent(out компонент);
    }
    /// <summary>
    /// Даёт "да", если у объекта есть один из этих тегов
    /// </summary>
    public Флажок ПроверитьТег(params Строка[] теги)
    {
        if (Получить(this) == null || теги == null) return false;
        foreach(Строка тег in теги)
        {
            if (тег == null || тег == "") continue;
            if (значение.CompareTag(тег)) return true;
        }
        return false;
    }

}

#if UNITY_EDITOR
[CustomPropertyDrawer(typeof(Объект))] internal class ОбъектDrawer : ПолеDrawer { }
#endif

