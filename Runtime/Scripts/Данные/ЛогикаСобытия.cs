using System;
using UnityEngine;

/// <summary>Необязательная проверка действия или ветвление внутри события.</summary>
[Serializable]
public sealed class ЛогикаСобытия
{
    public УсловиеСобытия условие = new УсловиеСобытия();
    public bool ветвление;
    /// <summary>Дополнительные действия после основного действия при выполнении условия.</summary>
    public События далее;
    /// <summary>Действия при невыполненном условии.</summary>
    public События иначе;
}
