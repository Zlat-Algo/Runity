using System;
using System.Collections.Generic;
using UnityEngine;

// Пользовательский тип данных. Имя файла совпадает с именем ScriptableObject.
public class Stage042Fixture : ScriptableObject
{
    [Flags]
    public enum Options { None = 0, First = 1, Second = 2 }

    [Serializable]
    public class Line
    {
        public string text = "Реплика";
    }

    public int price = 10;
    public string title = "Название";
    public bool enabledForGame = true;
    public Options options = Options.First | Options.Second;
    public ulong largeNumber = ulong.MaxValue;
    [Range(0, 5)] public int bounded = 2;
    public Stage042Fixture link;
    [Обязательное] public UnityEngine.Object required;
    public List<Line> lines = new() { new Line() };
    [SerializeField, HideInInspector] int internalNumber = 17;
    public int InternalNumber => internalNumber;
}
