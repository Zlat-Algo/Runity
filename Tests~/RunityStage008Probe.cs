using UnityEngine;

// Запоминает, какое значение счётчика было доступно в Start.
public class RunityStage008Probe : MonoBehaviour
{
    public int увидел;
    void Start() => увидел = (int)GetComponents<Счётчик>()[0].значение;
}
