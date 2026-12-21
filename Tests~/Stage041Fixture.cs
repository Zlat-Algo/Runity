#if UNITY_EDITOR
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class Stage041Fixture : Компонент
{
    [Обязательное] public GameObject цель;
    public ИсточникЗначения источник = new();
    public События события;
    public int чтения, вызовы;
    public bool Готов { get { чтения++; return true; } }
    public int Опасное => throw new System.InvalidOperationException("Свойство вызвано при проверке");
    public void Открыть() => вызовы++;
}
#endif
