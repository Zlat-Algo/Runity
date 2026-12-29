#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class Stage6BSpecialized
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Use an isolated validation project.");
        var root = new GameObject("Layout roundtrip", typeof(RectTransform), typeof(VerticalLayoutGroup));
        var jointRoot = new GameObject("Hinge anchors");
        try
        {
            var group = root.AddComponent<ГруппаЭлементов>();
            var line = root.GetComponent<VerticalLayoutGroup>();
            line.spacing = 12;
            line.childControlWidth = true;
            group.режим = РежимГруппы.Сеткой;
            var grid = root.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(37, 51);
            grid.startAxis = GridLayoutGroup.Axis.Vertical;
            grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
            grid.constraintCount = 3;
            group.режим = РежимГруппы.Вертикально;
            line = root.GetComponent<VerticalLayoutGroup>();
            Check(line.childControlWidth && Mathf.Approximately(line.spacing, 12), "Linear settings were lost.");
            group.режим = РежимГруппы.Сеткой;
            grid = root.GetComponent<GridLayoutGroup>();
            Check(grid.cellSize == new Vector2(37, 51) && grid.startAxis == GridLayoutGroup.Axis.Vertical &&
                grid.constraint == GridLayoutGroup.Constraint.FixedRowCount && grid.constraintCount == 3,
                "Grid settings were lost.");

            var hinge = jointRoot.AddComponent<Шарнир2D>();
            hinge.вычислятьВторуюТочку = false;
            hinge.втораяТочкаКрепления = new Vector2(3, 5);
            Check(!hinge.вычислятьВторуюТочку && ((HingeJoint2D)hinge.оригинал).connectedAnchor == new Vector2(3, 5),
                "Hinge anchor settings were not applied.");
            Debug.Log("RUNITY_STAGE6B_SPECIALIZED_PASS");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(jointRoot);
        }
    }
}
#endif
