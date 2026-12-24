#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
internal static class НазначениеКадровойАнимации
{
    static НазначениеКадровойАнимации()
    {
#if UNITY_6000_5_OR_NEWER
        EditorApplication.hierarchyWindowItemByEntityIdOnGUI += Обработать;
#else
        EditorApplication.hierarchyWindowItemOnGUI += Обработать;
#endif
    }

#if UNITY_6000_5_OR_NEWER
    static void Обработать(EntityId instanceId, Rect rect)
#else
    static void Обработать(int instanceId, Rect rect)
#endif
    {
        var e = Event.current;
        if (EditorApplication.isPlayingOrWillChangePlaymode || e == null || !rect.Contains(e.mousePosition) ||
            (e.type != EventType.DragUpdated && e.type != EventType.DragPerform)) return;
        var refs = DragAndDrop.objectReferences;
        if (refs.Length != 1 || !(refs[0] is КадроваяАнимация animation)) return;
#if UNITY_6000_5_OR_NEWER
        var target = EditorUtility.EntityIdToObject(instanceId) as GameObject;
#else
        var target = EditorUtility.InstanceIDToObject(instanceId) as GameObject;
#endif
        if (!Подходит(target)) return;
        DragAndDrop.visualMode = DragAndDropVisualMode.Link;
        if (e.type == EventType.DragPerform)
        {
            DragAndDrop.AcceptDrag();
            Назначить(target, animation);
        }
        e.Use();
    }

    static bool Подходит(GameObject target) => target != null && !EditorUtility.IsPersistent(target) &&
        target.scene.IsValid() && target.scene.isLoaded && (target.hideFlags & HideFlags.NotEditable) == 0;

    internal static void Назначить(GameObject target, КадроваяАнимация animation)
    {
        if (!Подходит(target) || animation == null) return;
        var player = target.GetComponent<ПроигрывательКадров>();
        if (player != null && player.анимация == animation) return;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Назначить кадровую анимацию");
        try
        {
            if (player == null) player = Undo.AddComponent<ПроигрывательКадров>(target);
            if (player == null) return;
            Undo.RecordObject(player, "Назначить кадровую анимацию");
            player.анимация = animation;
            PrefabUtility.RecordPrefabInstancePropertyModifications(player);
            EditorUtility.SetDirty(player);
            EditorSceneManager.MarkSceneDirty(target.scene);
        }
        finally { Undo.CollapseUndoOperations(group); }
    }
}
#endif
