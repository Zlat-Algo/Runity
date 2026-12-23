#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

// Used only in an isolated verification project. This file is excluded from UPM.
public sealed class AuditPlayModeFixture : MonoBehaviour
{
    [Serializable]
    public struct Item
    {
        public int visible;
        [HideInInspector] public int hidden;
    }

    public int[] large = new int[2050];
    public List<Item> items = new() { new Item { visible = 1, hidden = 7 } };
}
#endif
