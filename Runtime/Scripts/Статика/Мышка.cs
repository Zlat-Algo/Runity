using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public enum РежимМышки { Отключенная, Ограниченная, ОграниченнаяНевидимая, Свободная}

/// <summary>
/// Всё, что связано с мышкой
/// </summary>
public static class Мышка
{
    static readonly HashSet<Object> свободныеОкна = new HashSet<Object>();
    static РежимМышки режимДоОкон;
    internal static bool курсорОсвобождён => свободныеОкна.Count > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void СброситьОкна()
    {
        bool былиОкна = свободныеОкна.Count > 0;
        свободныеОкна.Clear();
        if (былиОкна) ПрименитьРежим(режимДоОкон);
    }

    internal static void ОсвободитьДля(Object владелец)
    {
        if (владелец == null || !свободныеОкна.Add(владелец)) return;
        if (свободныеОкна.Count == 1) режимДоОкон = режим;
        ПрименитьРежим(РежимМышки.Свободная);
    }

    internal static void ВернутьПосле(Object владелец)
    {
        if (ReferenceEquals(владелец, null) || !свободныеОкна.Remove(владелец)) return;
        if (свободныеОкна.Count == 0) режим = режимДоОкон;
    }

    /// <summary>
    /// Видно ли курсор и может ли он выходить за окно игры
    /// </summary>
    public static РежимМышки режим
    {
        get => Cursor.lockState switch
        {
            CursorLockMode.Locked => РежимМышки.Отключенная,
            CursorLockMode.None => РежимМышки.Свободная,
            CursorLockMode.Confined => Cursor.visible ? РежимМышки.Ограниченная : РежимМышки.ОграниченнаяНевидимая,
            _ => РежимМышки.Отключенная
        };
        set
        {
            // Камера может смениться во время паузы. Запоминаем её режим до закрытия окон.
            if (свободныеОкна.Count > 0)
            {
                режимДоОкон = value;
                ПрименитьРежим(РежимМышки.Свободная);
            }
            else ПрименитьРежим(value);
        }
    }

    static void ПрименитьРежим(РежимМышки режим)
    {
        switch (режим)
        {
            case РежимМышки.Отключенная:
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                break;
            case РежимМышки.Свободная:
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                break;
            case РежимМышки.Ограниченная:
                Cursor.lockState = CursorLockMode.Confined;
                Cursor.visible = true;
                break;
            case РежимМышки.ОграниченнаяНевидимая:
                Cursor.lockState = CursorLockMode.Confined;
                Cursor.visible = false;
                break;
        }
    }

    /// <summary>
    /// Прокрутка колёсика за этот кадр: больше нуля - вверх, меньше нуля - вниз
    /// </summary>
    public static Дробное прокрутка => Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;

    /// <summary>
    /// Смещение мышки за этот кадр в пикселях
    /// </summary>
    public static Направление2D смещение => Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;

    static bool предупреждён;

    // Без мыши (геймпад, телевизор) сообщаем один раз, а не в каждом кадре
    static void ПредупредитьОдинРаз()
    {
        if (предупреждён) return;
        предупреждён = true;
        Debug.LogWarning("Runity: мышь не найдена. Вместо курсора используется середина экрана");
    }

    /// <summary>
    /// Где находится курсор на экране, в пикселях
    /// </summary>
    public static Направление2D позицияНаЭкране
    {
        get
        {
            if (Mouse.current != null) return Mouse.current.position.ReadValue();
            // На телефоне и планшете мыши нет: «курсор» - это палец, а без него - середина экрана
            if (UnityEngine.InputSystem.Touchscreen.current != null) return UnityEngine.InputSystem.Touchscreen.current.primaryTouch.position.ReadValue();
            if (Pointer.current != null) return Pointer.current.position.ReadValue();
            ПредупредитьОдинРаз();
            return new Vector2(Screen.width / 2f, Screen.height / 2f);
        }
        set
        {
            if (Mouse.current != null) Mouse.current.WarpCursorPosition(value);
            else ПредупредитьОдинРаз();
        }
    }
    /// <summary>
    /// На какую точку мира указывает курсор в 2D
    /// </summary>
    public static Направление2D позицияВМире2D
    {
        get
        {
            if (Camera.main != null)
            {
                return Camera.main.ScreenToWorldPoint(позицияНаЭкране);
            }
            else
            {
                Debug.LogError("Камера не найдена");
                return Vector2.zero;
            }
        }
    }
    /// <summary>
    /// На какую точку мира указывает курсор, если смотреть главной камерой
    /// </summary>
    public static Направление3D позицияВМире3D
    {
        get
        {
            if (Camera.main != null)
            {
                return Camera.main.ScreenToWorldPoint(позицияНаЭкране);
            }
            else
            {
                Debug.LogError("Камера не найдена");
                return Vector3.zero;
            }
        }
    }
}
