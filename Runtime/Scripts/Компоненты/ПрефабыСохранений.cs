using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Префабы, из которых можно восстановить созданные во время игры объекты.</summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Сохранения и сцены/Префабы сохранений", 1901)]
public class ПрефабыСохранений : MonoBehaviour
{
    [SerializeField, Tooltip("Перетащите сюда префабы с компонентом Сохраняемый на корне.")]
    List<Сохраняемый> _префабы = new List<Сохраняемый>();

    internal static bool ЕстьВложенные(Сохраняемый префаб)
        => префаб != null && префаб.GetComponentsInChildren<Сохраняемый>(true).Length > 1;

    internal static Dictionary<string, Сохраняемый> Найти(Scene сцена)
    {
        var результат = new Dictionary<string, Сохраняемый>();
        foreach (GameObject корень in сцена.GetRootGameObjects())
            foreach (ПрефабыСохранений каталог in корень.GetComponentsInChildren<ПрефабыСохранений>(true))
                foreach (Сохраняемый префаб in каталог._префабы)
                {
                    if (префаб == null || string.IsNullOrEmpty(префаб.ключПрефаба)) continue;
                    string ключ = префаб.ключПрефаба;
                    if (результат.TryGetValue(ключ, out var другой) && другой != префаб)
                    {
                        результат[ключ] = null;
                        Debug.LogWarning("Runity: неоднозначный префаб сохранения.", каталог);
                    }
                    else результат[ключ] = префаб;
                }
        return результат;
    }

#if UNITY_EDITOR
    // Подготовка записывает общие prefab-ассеты и выполняется только по команде.
    [MenuItem("Runity/Проект/Подготовить префабы сохранений", false, 304)]
    static void ПодготовитьПрефабы()
    {
        if (!EditorUtility.DisplayDialog("Подготовить префабы сохранений?",
            "Команда проверит каталоги в открытых сценах и сохранит изменённые префабы в Project. Проверьте ссылки в каталогах перед продолжением.",
            "Подготовить", "Отмена")) return;
        ПодготовитьКаталоги(FindObjectsByType<ПрефабыСохранений>(FindObjectsInactive.Include));
    }

    internal static void ПодготовитьКаталоги(IEnumerable<ПрефабыСохранений> каталоги)
    {
        foreach (ПрефабыСохранений каталог in каталоги)
        {
            foreach (Сохраняемый префаб in каталог._префабы)
            {
                if (префаб == null) continue;
                string путь = AssetDatabase.GetAssetPath(префаб);
                if (string.IsNullOrEmpty(путь) || !PrefabUtility.IsPartOfPrefabAsset(префаб)
                    || префаб.transform.parent != null)
                {
                    Debug.LogWarning("Runity: в каталог нужно добавить компонент с корня префаба из окна Project.", каталог);
                    continue;
                }
                if (ЕстьВложенные(префаб))
                {
                    Debug.LogWarning("Runity: в префабе несколько Сохраняемых. Оставьте один на корне, чтобы избежать копий при загрузке.", каталог);
                    continue;
                }
                string guid = AssetDatabase.AssetPathToGUID(путь);
                if (string.IsNullOrEmpty(guid)) continue;
                bool изменено = префаб.ПодготовитьПрефаб(guid);
                if (изменено || EditorUtility.IsDirty(префаб))
                    PrefabUtility.SavePrefabAsset(префаб.gameObject);
            }
        }
    }
#endif
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ПрефабыСохранений))]
internal class ПрефабыСохраненийEditor : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox("Добавьте префабы объектов, которые появляются во время игры. В каждом префабе оставьте один Сохраняемый на корне.", MessageType.Info);
        DrawDefaultInspector();
        if (!Application.isPlaying && GUILayout.Button("Подготовить префабы выбранных каталогов…") &&
            EditorUtility.DisplayDialog("Подготовить префабы?", "Команда сохранит изменения в общих ресурсах префабов из выбранных каталогов. Проверьте ссылки и систему контроля версий.", "Подготовить", "Отмена"))
        {
            var каталоги = new List<ПрефабыСохранений>();
            foreach (Object цель in targets) if (цель is ПрефабыСохранений каталог) каталоги.Add(каталог);
            ПрефабыСохранений.ПодготовитьКаталоги(каталоги);
        }
    }
}
#endif
