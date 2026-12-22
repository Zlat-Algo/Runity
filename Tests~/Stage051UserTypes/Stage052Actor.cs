using UnityEngine;

// Методы и свойство выбираются только через сериализованные привязки.
public sealed class Stage052Actor : MonoBehaviour
{
    public int seed, result;
    public int Score => seed * 3;
    public void Apply(int number) => result = number + 7;
    public void Apply(string text) => result = -1000;
}
