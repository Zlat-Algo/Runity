#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Физический объём в форме линии
/// </summary>
[RequireComponent(typeof(EdgeCollider2D))]
[AddComponentMenu("  Runity/Физика/Коллайдеры 2D/Линия", 505)]
public class КоллайдерЛиния2D : Коллайдер2D
{
    /*void Awake()
    {
        оригинальныйКомпонент = GetComponent<CircleCollider2D>();
        //оригинал.autoTiling = true;
    }
    void OnValidate() => Awake();
    public CircleCollider2D оригинал => (CircleCollider2D)оригинальныйКомпонент;

    public bool твёрдый
    {
        get => !оригинал.isTrigger;
        set => оригинал.isTrigger = !value;
    }

    public PhysicsMaterial2D материал
    {
        get => оригинал.sharedMaterial;
        set => оригинал.sharedMaterial = value;
    }*/
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(КоллайдерЛиния2D))]
internal class КоллайдерЛиния2DEditor : ИнспекторКоллайдера2D<КоллайдерЛиния2D>
{
    bool редактировать;

    void OnSceneGUI()
    {
        if (!редактировать || targets.Length != 1 || компонент.оригинал is not EdgeCollider2D линия) return;
        РедакторТочекКоллайдера2D.Рисовать(линия, линия.points, точки => линия.points = точки, false);
    }

    protected override void Отрисовать()
    {

        Синхрополе("Твёрдый", x => x.твёрдый,
            (title, value) => EditorGUILayout.Toggle(title, value));

        // Отскок и трение можно задать прямо здесь, без физического материала
        EditorGUI.BeginChangeCheck();
        using (new EditorGUI.DisabledScope(targets.Length != 1))
            редактировать = EditorGUILayout.Toggle("Редактировать точки в сцене", редактировать);
        if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
        if (редактировать && targets.Length == 1)
            Текст("В сцене Shift + щелчок по середине ребра добавляет точку, Ctrl + щелчок по точке удаляет её.", MessageType.Info);

        Поле("Отскок", x => x.упругость, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Трение", x => x.трение, (title, value) => EditorGUILayout.FloatField(title, value));
    }

}
// Ручки меняют только выбранный коллайдер. Изменение записывается в Undo и префаб.
internal static class РедакторТочекКоллайдера2D
{
    internal static void Рисовать(Collider2D коллайдер, Vector2[] точки, System.Action<Vector2[]> записать, bool замкнут)
    {
        Transform transform = коллайдер.transform;
        void Записать(Vector2[] новые)
        {
            Undo.RecordObject(коллайдер, "Изменить контур коллайдера");
            записать(новые);
            PrefabUtility.RecordPrefabInstancePropertyModifications(коллайдер);
            EditorUtility.SetDirty(коллайдер);
        }

        if (Event.current.shift)
        {
            int рёбер = замкнут ? точки.Length : Mathf.Max(0, точки.Length - 1);
            for (int i = 0; i < рёбер; i++)
            {
                Vector2 середина = (точки[i] + точки[(i + 1) % точки.Length]) * 0.5f;
                Vector3 позиция = transform.TransformPoint((Vector3)(середина + коллайдер.offset));
                float размер = HandleUtility.GetHandleSize(позиция) * 0.06f;
                if (!Handles.Button(позиция, Quaternion.identity, размер, размер, Handles.DotHandleCap)) continue;
                var новые = new System.Collections.Generic.List<Vector2>(точки);
                новые.Insert(i + 1, середина);
                Записать(новые.ToArray());
                return;
            }
        }
        for (int i = 0; i < точки.Length; i++)
        {
            Vector3 позиция = transform.TransformPoint((Vector3)(точки[i] + коллайдер.offset));
            float размер = HandleUtility.GetHandleSize(позиция) * 0.06f;
            if (Event.current.control && точки.Length > (замкнут ? 3 : 2))
            {
                if (!Handles.Button(позиция, Quaternion.identity, размер, размер, Handles.DotHandleCap)) continue;
                var новые = new System.Collections.Generic.List<Vector2>(точки);
                новые.RemoveAt(i);
                Записать(новые.ToArray());
                return;
            }
            EditorGUI.BeginChangeCheck();
            Vector3 новая = Handles.FreeMoveHandle(позиция, размер, Vector3.zero, Handles.DotHandleCap);
            if (!EditorGUI.EndChangeCheck()) continue;
            точки[i] = (Vector2)transform.InverseTransformPoint(новая) - коллайдер.offset;
            Записать(точки);
        }
    }
}
#endif
