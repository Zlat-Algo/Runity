using System;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Позиция, поворот и размер объекта. Альтернатива Transform
/// </summary>
[Serializable]
public class Трансформация : IEquatable<Трансформация>
{
    [SerializeField] Transform значение;

    public Трансформация(Transform трансформация)
    {
        значение = трансформация;
    }

    public static implicit operator Transform(Трансформация трансформация)
        => Получить(трансформация);

    public static implicit operator Трансформация(Transform трансформация)
        => new Трансформация(трансформация);

    static Transform Получить(Трансформация трансформация)
        => ReferenceEquals(трансформация, null) || трансформация.значение == null ? null : трансформация.значение;

    public static Флажок operator ==(Трансформация первое, Трансформация второе)
        => Получить(первое) == Получить(второе);

    public static Флажок operator !=(Трансформация первое, Трансформация второе)
        => Получить(первое) != Получить(второе);

    public bool Equals(Трансформация другое)
        => Получить(this) == Получить(другое);

    public override bool Equals(object obj)
        => obj is null ? Получить(this) == null : obj is Трансформация другое && Equals(другое);

    public override int GetHashCode()
        => Получить(this) is Transform трансформация ? трансформация.GetHashCode() : 0;

    public override string ToString()
        => Получить(this) is Transform трансформация ? трансформация.ToString() : "Нет трансформации";

    /// <summary>
    /// Объект, которому принадлежит эта трансформация
    /// </summary>
    public Объект объект => Получить(this) is Transform трансформация ? new Объект(трансформация.gameObject) : null;
    /// <summary>
    /// Трансформация родительского объекта
    /// </summary>
    public Трансформация родитель
    {
        get
        {
            Transform родитель = Получить(this) is Transform трансформация ? трансформация.parent : null;
            return родитель != null ? new Трансформация(родитель) : null;
        }
        set { if (Получить(this) is Transform трансформация) трансформация.parent = Получить(value); }
    }

    /// <summary>
    /// Где находится объект
    /// </summary>
    public Направление3D позиция
    {
        get => значение != null ? значение.position : Vector3.zero;
        set { if (значение != null) значение.position = value; }
    }

    /// <summary>
    /// Положение объекта по оси X
    /// </summary>
    public Дробное позицияX
    {
        get => значение != null ? значение.position.x : 0;
        set { if (значение != null) значение.position = new Vector3(value, значение.position.y, значение.position.z); }
    }

    /// <summary>
    /// Положение объекта по оси Y
    /// </summary>
    public Дробное позицияY
    {
        get => значение != null ? значение.position.y : 0;
        set { if (значение != null) значение.position = new Vector3(значение.position.x, value, значение.position.z); }
    }

    /// <summary>
    /// Положение объекта по оси Z
    /// </summary>
    public Дробное позицияZ
    {
        get => значение != null ? значение.position.z : 0;
        set { if (значение != null) значение.position = new Vector3(значение.position.x, значение.position.y, value); }
    }

    /// <summary>
    /// Как повёрнут объект, в градусах
    /// </summary>
    public Направление3D поворот
    {
        get => значение != null ? значение.eulerAngles : Vector3.zero;
        set { if (значение != null) значение.eulerAngles = value; }
    }

    /// <summary>
    /// Поворот объекта вокруг оси X
    /// </summary>
    public Дробное поворотX
    {
        get => значение != null ? значение.eulerAngles.x : 0;
        set { if (значение != null) значение.eulerAngles = new Vector3(value, значение.eulerAngles.y, значение.eulerAngles.z); }
    }

    /// <summary>
    /// Поворот объекта вокруг оси Y
    /// </summary>
    public Дробное поворотY
    {
        get => значение != null ? значение.eulerAngles.y : 0;
        set { if (значение != null) значение.eulerAngles = new Vector3(значение.eulerAngles.x, value, значение.eulerAngles.z); }
    }

    /// <summary>
    /// Поворот объекта вокруг оси Z
    /// </summary>
    public Дробное поворотZ
    {
        get => значение != null ? значение.eulerAngles.z : 0;
        set { if (значение != null) значение.eulerAngles = new Vector3(значение.eulerAngles.x, значение.eulerAngles.y, value); }
    }

    /// <summary>
    /// Размер объекта по трём осям
    /// </summary>
    public Направление3D размер
    {
        get => значение != null ? значение.localScale : Vector3.zero;
        set { if (значение != null) значение.localScale = value; }
    }

    /// <summary>
    /// Размер объекта по оси X
    /// </summary>
    public Дробное размерX
    {
        get => значение != null ? значение.localScale.x : 0;
        set { if (значение != null) значение.localScale = new Vector3(value, значение.localScale.y, значение.localScale.z); }
    }

    /// <summary>
    /// Размер объекта по оси Y
    /// </summary>
    public Дробное размерY
    {
        get => значение != null ? значение.localScale.y : 0;
        set { if (значение != null) значение.localScale = new Vector3(значение.localScale.x, value, значение.localScale.z); }
    }

    /// <summary>
    /// Размер объекта по оси Z
    /// </summary>
    public Дробное размерZ
    {
        get => значение != null ? значение.localScale.z : 0;
        set { if (значение != null) значение.localScale = new Vector3(значение.localScale.x, значение.localScale.y, value); }
    }
}

#if UNITY_EDITOR
[CustomPropertyDrawer(typeof(Трансформация))] internal class ТрансформацияDrawer : ПолеDrawer { }
#endif
