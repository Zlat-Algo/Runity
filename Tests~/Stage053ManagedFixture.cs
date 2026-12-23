#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class Stage053ManagedFixture : MonoBehaviour
{
    [Serializable]
    public sealed class Item
    {
        public int value = 2;
        [HideInInspector] public int hidden = 7;
        public UnityEngine.Object reference;
    }

    [SerializeReference] public Item first = new Item();
    [SerializeReference] public Item second = new Item { value = 3 };
    [SerializeReference] public List<Item> items = new() { new Item { value = 10 }, new Item { value = 20 } };
    public int trigger = 3;
    public int untouched = 7;

    // Включается только проверкой побочных изменений OnValidate.
    public static bool InjectValidation;
    public static int ValidationHits;

    void OnValidate()
    {
        if (!InjectValidation || trigger != 42) return;
        ValidationHits++;
        untouched = 999;
    }
}
#endif
