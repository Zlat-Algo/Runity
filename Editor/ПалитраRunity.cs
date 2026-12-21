#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// <summary>Общая палитра цветов для редакторов изображений проекта.</summary>
public sealed class ПалитраRunity : ScriptableObject
{
    public List<Color> цвета = new();
}
#endif
