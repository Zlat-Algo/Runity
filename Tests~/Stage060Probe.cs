using System;
using UnityEngine;

public sealed class Stage060Probe : MonoBehaviour
{
    public static int reads, calls, attributes;
    public int ОпасноеЧтение { get { reads++; return 7; } }
    public void Записать(int значение) { calls++; }
    public void Завершить() { calls++; }
    public void Принять(GameObject объект) { calls++; }
    public void ВыполнитьОченьДлинноеДействиеДляПроверкиОтображенияНазвания() { calls++; }
    [Stage060Participant] public События события;
}

public sealed class Stage060ParticipantAttribute : КтоКоснулсяAttribute
{
    public Stage060ParticipantAttribute() : base("Участник") { Stage060Probe.attributes++; }
}
