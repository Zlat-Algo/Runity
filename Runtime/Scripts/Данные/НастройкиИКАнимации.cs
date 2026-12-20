using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Редактируемые цели IK, сохранённые внутри ассета клипа Runity.</summary>
public sealed class НастройкиИКАнимации : ScriptableObject
{
    [Serializable]
    public struct Цель
    {
        public HumanBodyBones конец;
        public Vector3 положение, подсказка;
        public Quaternion поворот;
        [Range(0, 1)] public float вес;
    }

    [Serializable]
    public sealed class Ключ
    {
        public int кадр;
        public List<Цель> цели = new();
        // Пустая отметка у старых ключей означает неизвестное состояние запекания.
        public string отпечатокЗапекания;
    }

    public int формат = 1;
    public List<Ключ> ключи = new();
}
