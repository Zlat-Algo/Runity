#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;

// Обрабатывает перетаскивание ассета Runity в Scene View.
[InitializeOnLoad]
internal static class НазначениеМатериаловВСцене
{
    static НазначениеМатериаловВСцене() => SceneView.duringSceneGui += Обработать;

    static void Обработать(SceneView view)
    {
        Event e = Event.current;
        if (e == null || (e.type != EventType.DragUpdated && e.type != EventType.DragPerform)) return;
        var refs = DragAndDrop.objectReferences;
        if (refs.Length != 1 || !(refs[0] is Материал asset) || asset.оригинал == null) return;
        GameObject hit = HandleUtility.PickGameObject(e.mousePosition, false);
        if (hit == null || !hit.TryGetComponent(out Renderer renderer) || renderer.sharedMaterials.Length == 0) return;
        if (renderer is ParticleSystemRenderer || hit.GetComponent("TextMeshPro") != null) return;
        DragAndDrop.visualMode = DragAndDropVisualMode.Link;
        if (e.type == EventType.DragPerform)
        {
            DragAndDrop.AcceptDrag();
            var slots = renderer.sharedMaterials;
            if (slots.Length == 1) Назначить(renderer, asset.оригинал, 0);
            else
            {
                var menu = new GenericMenu();
                for (int i = 0; i < slots.Length; i++)
                {
                    int slot = i;
                    string name = slots[i] != null ? slots[i].name : "Пусто";
                    menu.AddItem(new GUIContent($"Слот {i + 1} — {name.Replace("/", "∕")}"), false,
                        () => Назначить(renderer, asset != null ? asset.оригинал : null, slot));
                }
                menu.ShowAsContext();
            }
        }
        e.Use();
    }

    internal static void Назначить(Renderer renderer, Material material, int slot)
    {
        if (renderer == null || material == null) return;
        var slots = renderer.sharedMaterials;
        if (slot < 0 || slot >= slots.Length) return;
        Undo.RecordObject(renderer, "Назначить материал Runity");
        slots[slot] = material;
        renderer.sharedMaterials = slots;
        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        EditorUtility.SetDirty(renderer);
        if (renderer.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(renderer.gameObject.scene);
    }
}
#endif
