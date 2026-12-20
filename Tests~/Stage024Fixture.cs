using System;
using UnityEngine;

public sealed class Stage024Fixture : MonoBehaviour
{
    [SerializeField] int _первое, _второе;
    [SerializeField] int _статическое;
    public int первое => _второе;
    public int сПобочнымИзменением { get => _второе; set => _первое = value; }
    public static int статическое => 0;
    public int сумма => _первое + _второе;
    public int очки;
    public string пусто => null;
    public int ошибка => throw new InvalidOperationException();
}
