#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage078InventoryReview
{
    static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    public static void Run()
    {
        Check(Application.dataPath.Contains("/RunityTemp/"), "Use an isolated validation project");
        GameObject root = null;
        Вещь first = null, second = null;
        int exit = 0;
        try
        {
            root = new GameObject("Inventory review", typeof(RectTransform));
            var inventory = root.AddComponent<Инвентарь>();
            first = ScriptableObject.CreateInstance<Вещь>();
            second = ScriptableObject.CreateInstance<Вещь>();
            first.name = second.name = "Same name";
            inventory.Добавить(first, 2);
            inventory.Добавить(second, 1);
            Check((int)inventory.Количество(first) == 2 && (int)inventory.Количество(second) == 1, "Distinct assets were merged");
            var check = root.AddComponent<ПроверкаПредмета>();
            check.инвентарь = inventory;
            check.вещь = first;
            check.сколько = 3;
            Check(!(bool)check.есть, "Threshold ignored");
            inventory.Добавить(first, 1);
            Check(check.есть, "Threshold not reached");

            var block = root.AddComponent<БлокИнвентаря>();
            block.инвентарь = inventory;
            block.количествоЯчеек = 2;
            var cell = ЯчейкаИнвентаря.СоздатьСтандартную(root.transform);
            cell.name = "Hand edited";
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            var method = typeof(БлокИнвентаря).GetMethod("ДополнитьВРедакторе", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(method != null, "Editor action missing");
            method.Invoke(block, null);
            Undo.FlushUndoRecordObjects();
            Undo.CollapseUndoOperations(group);
            Check(block.ячейки.Length == 2 && cell != null && cell.name == "Hand edited", "Existing cell was replaced");
            Undo.PerformUndo();
            Check(block.ячейки.Length == 1 && cell != null, "Undo did not restore hierarchy");
            Undo.PerformRedo();
            Check(block.ячейки.Length == 2, "Redo did not restore created cell");
            Debug.Log("RUNITY_078_INVENTORY_PASS");
        }
        catch (Exception e) { Debug.LogException(e); exit = 1; }
        finally
        {
            if (root != null) Object.DestroyImmediate(root);
            if (first != null) Object.DestroyImmediate(first);
            if (second != null) Object.DestroyImmediate(second);
        }
        EditorApplication.Exit(exit);
    }
}
#endif
