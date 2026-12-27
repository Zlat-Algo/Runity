#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Физический объём, повторяющий форму спрайта
/// </summary>
[RequireComponent(typeof(PolygonCollider2D))]
[AddComponentMenu("  Runity/Физика/Коллайдеры 2D/Полигон", 506)]
public class КоллайдерПолигональный2D : Коллайдер2D
{
    // Не включаем автоформу при загрузке: она может перезаписать ручные контуры.
    /*void OnValidate() => Awake();
    public BoxCollider2D оригинал => (BoxCollider2D)оригинальныйКомпонент;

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
[CustomEditor(typeof(КоллайдерПолигональный2D))]
internal class КоллайдерПолигональный2DEditor : ИнспекторКоллайдера2D<КоллайдерПолигональный2D>
{
    int контур;
    bool редактировать;

    void OnSceneGUI()
    {
        if (!редактировать || targets.Length != 1 || компонент.оригинал is not PolygonCollider2D полигон ||
            контур >= полигон.pathCount) return;
        РедакторТочекКоллайдера2D.Рисовать(полигон, полигон.GetPath(контур), точки =>
        {
            полигон.autoTiling = false;
            полигон.SetPath(контур, точки);
        }, true);
    }

    protected override void Отрисовать()
    {

        Синхрополе("Твёрдый", x => x.твёрдый,
            (title, value) => EditorGUILayout.Toggle(title, value));

        // Отскок и трение можно задать прямо здесь, без физического материала
        EditorGUI.BeginChangeCheck();
        using (new EditorGUI.DisabledScope(targets.Length != 1))
            редактировать = EditorGUILayout.Toggle("Редактировать в сцене", редактировать);
        if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
        if (targets.Length == 1 && компонент.оригинал is PolygonCollider2D полигон)
        {
            if (полигон.pathCount > 1)
                контур = EditorGUILayout.IntSlider("Контур", Mathf.Clamp(контур, 0, полигон.pathCount - 1), 0, полигон.pathCount - 1);
            else контур = 0;
            if (редактировать && полигон.autoTiling)
                Текст("Ручное изменение контура отключит автоподгонку по спрайту.", MessageType.Info);
            if (редактировать)
                Текст("В сцене Shift + щелчок по середине ребра добавляет точку, Ctrl + щелчок по точке удаляет её.", MessageType.Info);
        }
        Поле("Отскок", x => x.упругость, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Трение", x => x.трение, (title, value) => EditorGUILayout.FloatField(title, value));
    }

}
#endif
