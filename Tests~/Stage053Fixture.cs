#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class Stage053Fixture : MonoBehaviour
{
    [Serializable]
    public struct Cell
    {
        public int visible;
        [HideInInspector] public int hidden;
        [HideInInspector] public UnityEngine.Object reference;
    }

    [Serializable]
    public sealed class Row
    {
        public string name;
        [HideInInspector] public int hidden;
        public List<Cell> cells = new();
    }

    public int visible = 3;
    [HideInInspector] public int hidden = 7;
    public UnityEngine.Object sceneReference, assetReference;
    public List<Row> rows = new();
    public int[] large = new int[2050];

    public enum Choice { First, Second }

    [Serializable]
    public struct Types
    {
        public long signed;
        public ulong unsigned;
        public double precise;
        public bool flag;
        public string text;
        public Choice choice;
        public Vector2 v2;
        public Vector3 v3;
        public Vector4 v4;
        public Quaternion rotation;
        public Color color;
        public Rect rect;
        public Bounds bounds;
        public Vector2Int i2;
        public Vector3Int i3;
        public RectInt rectInt;
        public BoundsInt boundsInt;
        public AnimationCurve curve;
        public Gradient gradient;
        public Hash128 hash;
    }

    public Types types;

    public void SetTypes(bool changed)
    {
        int n = changed ? 3 : 1;
        types = new Types
        {
            signed = -1234567890123L * n, unsigned = ulong.MaxValue - (ulong)n,
            precise = 1.234567890123 * n, flag = changed, text = changed ? "После" : "До",
            choice = changed ? Choice.Second : Choice.First,
            v2 = new Vector2(n, 2), v3 = new Vector3(n, 2, 3), v4 = new Vector4(n, 2, 3, 4),
            rotation = Quaternion.Euler(n * 10, 20, 30), color = new Color(n * .1f, .2f, .3f, .4f),
            rect = new Rect(n, 2, 3, 4), bounds = new Bounds(new Vector3(n, 2, 3), new Vector3(4, 5, 6)),
            i2 = new Vector2Int(n, 2), i3 = new Vector3Int(n, 2, 3), rectInt = new RectInt(n, 2, 3, 4),
            boundsInt = new BoundsInt(n, 2, 3, 4, 5, 6),
            curve = new AnimationCurve(new Keyframe(0, n), new Keyframe(1, n + 1)),
            gradient = new Gradient(), hash = Hash128.Compute("test" + n)
        };
        types.gradient.SetKeys(new[] { new GradientColorKey(Color.red, 0), new GradientColorKey(new Color(n * .1f, .2f, .3f), 1) },
            new[] { new GradientAlphaKey(.5f, 0), new GradientAlphaKey(1, 1) });
    }

    public void SetRows(UnityEngine.Object scene, UnityEngine.Object asset, bool changed)
    {
        rows = new List<Row>
        {
            new Row { name = "A", hidden = 11, cells = new List<Cell>
                { new Cell { visible = 1, hidden = 21, reference = scene } } },
            new Row { name = "B", hidden = 12, cells = new List<Cell>
                { new Cell { visible = 2, hidden = 22, reference = asset } } }
        };
        if (!changed) return;
        rows.Reverse();
        rows[0].cells.Add(new Cell { visible = 9, hidden = 99, reference = scene });
        rows.Add(new Row { name = "C", hidden = 99, cells = new List<Cell>
            { new Cell { visible = 8, hidden = 98, reference = asset } } });
    }
}
#endif
