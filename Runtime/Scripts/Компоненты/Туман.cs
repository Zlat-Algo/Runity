#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Настраивает туман на сцене
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Окружение/Туман", 805)]
public class Туман : RunityComponent
{
    protected override void OnEnable() => RenderSettings.fog = true;
    protected override void OnDisable() => RenderSettings.fog = false;

    /// <summary>
    /// Цвет тумана
    /// </summary>
    public static Цвет цвет
    {
        get => RenderSettings.fogColor;
        set => RenderSettings.fogColor = value;
    }
    /// <summary>
    /// Насколько густой туман
    /// </summary>
    public static float сила
    {
        get => RenderSettings.fogDensity;
        set => RenderSettings.fogDensity = Математика.Ограничить(value, 0, 1);
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Туман))]
internal class ТуманEditor : RunityEditor<Туман>
{
    protected override void Отрисовать()
    {

        EditorGUILayout.HelpBox("Туман задаётся глобально для сцены. Изменения влияют на все камеры.", MessageType.Info);
        var активнаяСцена = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        foreach (var выбранный in components)
            if (выбранный.gameObject.scene != активнаяСцена)
            {
                EditorGUILayout.HelpBox("Для изменения тумана выберите объекты активной сцены.", MessageType.Warning);
                return;
            }
        // RenderSettings принадлежит сцене. Запись выполняется только после изменения.
        EditorGUI.BeginChangeCheck();
        Color цвет = EditorGUILayout.ColorField("Цвет тумана", (Color)Туман.цвет);
        bool изменитьЦвет = EditorGUI.EndChangeCheck();
        EditorGUI.BeginChangeCheck();
        float плотность = EditorGUILayout.Slider("Плотность", Туман.сила, 0, 1);
        bool изменитьПлотность = EditorGUI.EndChangeCheck();
        if (изменитьЦвет || изменитьПлотность)
        {
            UnityEngine.Object настройки = Unsupported.GetSerializedAssetInterfaceSingleton("RenderSettings");
            if (настройки == null)
            {
                EditorGUILayout.HelpBox("Не удалось получить настройки сцены для отмены изменения.", MessageType.Warning);
                return;
            }
            Undo.RecordObject(настройки, "Изменить туман");
            if (изменитьЦвет) Туман.цвет = цвет;
            if (изменитьПлотность) Туман.сила = плотность;
            EditorUtility.SetDirty(настройки);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }
    }
}
#endif
