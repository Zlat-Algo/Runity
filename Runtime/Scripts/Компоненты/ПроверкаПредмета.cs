using System;
using UnityEngine;
using UnityEngine.Scripting;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>Позволяет событиям проверять количество выбранной вещи в инвентаре.</summary>
[AddComponentMenu("  Runity/Инвентарь/Проверка предмета", 1702)]
public sealed class ПроверкаПредмета : RunityComponent
{
    [SerializeField] Инвентарь _инвентарь;
    [SerializeField] Вещь _вещь;
    [SerializeField] Число _сколько = 1;

    /// <summary>Сколько вещей требуется для успешной проверки.</summary>
    public Число сколько { get => _сколько; set => _сколько = Mathf.Max(1, value); }

    /// <summary>Инвентарь для проверки. Если не указан, берётся с этого объекта.</summary>
    public Инвентарь инвентарь { get => _инвентарь; set => _инвентарь = value; }
    /// <summary>Какую вещь искать.</summary>
    public Вещь вещь { get => _вещь; set => _вещь = value; }
    /// <summary>Сколько выбранных вещей сейчас в инвентаре.</summary>
    [Preserve]
    public Число количество
    {
        get
        {
            Инвентарь источник = _инвентарь != null ? _инвентарь : GetComponent<Инвентарь>();
            if (источник == null) throw new InvalidOperationException("Инвентарь для проверки не указан.");
            if (_вещь == null) throw new InvalidOperationException("Вещь для проверки не выбрана.");
            return источник.Количество(_вещь);
        }
    }
    /// <summary>Даёт «да», если в инвентаре достаточно выбранных вещей.</summary>
    [Preserve] public Флажок есть => (int)количество >= Mathf.Max(1, (int)сколько);
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ПроверкаПредмета))]
internal sealed class ПроверкаПредметаEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_инвентарь"),
            new GUIContent("Инвентарь", "Если не указан, используется инвентарь этого объекта."));
        SerializedProperty вещь = serializedObject.FindProperty("_вещь");
        EditorGUILayout.PropertyField(вещь, new GUIContent("Вещь"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_сколько"), new GUIContent("Сколько нужно"));
        serializedObject.ApplyModifiedProperties();
        foreach (UnityEngine.Object объект in targets)
        {
            var проверка = (ПроверкаПредмета)объект;
            if (проверка.вещь == null || (проверка.инвентарь == null && проверка.GetComponent<Инвентарь>() == null))
            {
                if (проверка.вещь == null)
                    EditorGUILayout.HelpBox("Выберите вещь, количество которой нужно проверить.", MessageType.Warning);
                if (проверка.инвентарь == null && проверка.GetComponent<Инвентарь>() == null)
                    EditorGUILayout.HelpBox("Назначьте инвентарь или добавьте его на этот объект.", MessageType.Warning);
                break;
            }
        }
    }
}
#endif
