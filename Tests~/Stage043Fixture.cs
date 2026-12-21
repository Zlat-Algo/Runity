#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

// Пользовательский компонент. Два экземпляра могут находиться на одном объекте.
public class Stage043Fixture : MonoBehaviour
{
    [Serializable]
    public struct Settings
    {
        public float multiplier;
    }

    [Serializable]
    public class ManagedSettings
    {
        public float coefficient = 2;
        public UnityEngine.Object target;
    }

    [Serializable]
    public class OtherSettings : ManagedSettings
    {
        public int extra = 1;
    }

    public float speed = 3;
    public int health = 100;
    public UnityEngine.Object link;
    public Settings settings = new Settings { multiplier = 1 };
    public List<int> values = new List<int> { 2, 4 };
    [SerializeReference] public ManagedSettings managed = new ManagedSettings();
}
#endif
