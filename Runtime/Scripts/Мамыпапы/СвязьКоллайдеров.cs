using System;
using System.Collections.Generic;
using UnityEngine;

// Каждый компонент Runity управляет своим коллайдером Unity на том же объекте.
internal static class СвязьКоллайдеров
{
    static readonly Dictionary<(Type, Type), Type> типы = new();

    static Type Тип(Type обёртка, Type основа)
    {
        var ключ = (обёртка, основа);
        if (типы.TryGetValue(ключ, out Type найден)) return найден;
        Type результат = основа;
        foreach (RequireComponent требование in обёртка.GetCustomAttributes(typeof(RequireComponent), true))
            foreach (Type тип in new[] { требование.m_Type0, требование.m_Type1, требование.m_Type2 })
                if (тип != null && тип != основа && основа.IsAssignableFrom(тип)) результат = тип;
        типы[ключ] = результат;
        return результат;
    }

    internal static T Найти<T, TОбёртка>(TОбёртка объект, T текущий, Func<TОбёртка, T> получить, bool создать)
        where T : Component where TОбёртка : Component
    {
        Type тип = Тип(объект.GetType(), typeof(T));
        if (текущий != null && текущий.gameObject == объект.gameObject && тип.IsInstanceOfType(текущий)) return текущий;
        var занятые = new HashSet<T>();
        foreach (TОбёртка другая in объект.GetComponents<TОбёртка>())
            if (другая != объект && получить(другая) != null) занятые.Add(получить(другая));
        foreach (Component кандидат in объект.GetComponents(тип))
            if (кандидат is T часть && !занятые.Contains(часть)) return часть;
        if (!создать || тип == typeof(T) || тип.IsAbstract) return null;
#if UNITY_EDITOR
        if (!Application.isPlaying) return UnityEditor.Undo.AddComponent(объект.gameObject, тип) as T;
#endif
        return объект.gameObject.AddComponent(тип) as T;
    }
}
