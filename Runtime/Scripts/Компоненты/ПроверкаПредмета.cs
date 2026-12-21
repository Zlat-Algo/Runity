using System;
using UnityEngine;
using UnityEngine.Scripting;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>Позволяет событиям проверять количество выбранной вещи в инвентаре.</summary>
[AddComponentMenu("  Runity/Инвентарь/Проверка предмета", 0)]
public sealed class ПроверкаПредмета : RunityComponent
{
    [SerializeField] Инвентарь _инвентарь;
    [SerializeField] Вещь _вещь;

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
    /// <summary>Даёт «да», если в инвентаре есть хотя бы одна выбранная вещь.</summary>
    [Preserve] public Флажок есть => (int)количество > 0;
}

#if UNITY_EDITOR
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
        if (вещь.objectReferenceValue == null)
            EditorGUILayout.HelpBox("Выберите вещь, наличие которой нужно проверить.", MessageType.Info);
        var проверка = (ПроверкаПредмета)target;
        if (проверка.инвентарь == null && проверка.GetComponent<Инвентарь>() == null)
            EditorGUILayout.HelpBox("Укажите инвентарь или добавьте его на этот объект.", MessageType.Warning);
        serializedObject.ApplyModifiedProperties();
    }
}
#endif
