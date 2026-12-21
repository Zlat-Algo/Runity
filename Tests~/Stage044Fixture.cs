#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// <summary>Источник значений и получатель действий для проверки машины состояний.</summary>
public class Stage044Fixture : MonoBehaviour
{
    public МашинаСостояний машина;
    public bool флаг;
    public bool допуск;
    public int чтения;
    public bool Проверяемый { get { чтения++; return флаг; } }
    public readonly List<string> журнал = new List<string>();

    public void Записать(string метка)
    {
        журнал.Add(метка + ":" + машина.текущееСостояние);
    }

    public void Запросить(string состояние)
    {
        машина.СменитьСостояние(состояние);
    }

    public void ПерегруженноеДействие(string значение) { }
    public void ПерегруженноеДействие(int значение) { }
}
#endif
