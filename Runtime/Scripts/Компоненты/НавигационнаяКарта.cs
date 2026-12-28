using System.Collections.Generic;
using Unity.AI.Navigation;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Запекает карту, по которой ходят Навигационные агенты
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshSurface))]
[AddComponentMenu("  Runity/Навигация/Навигационная карта", 204)]
public class НавигационнаяКарта : RunityComponent
{
    void Awake()
    {
        оригинальныйКомпонент = GetComponent<NavMeshSurface>();
        if (Application.isPlaying && просчитыватьПриЗапуске) Просчитать();
    }
    void OnValidate() => оригинальныйКомпонент = GetComponent<NavMeshSurface>();
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public NavMeshSurface оригинал => (NavMeshSurface)оригинальныйКомпонент;

    [SerializeField] int _типАгентов;
    /// <summary>
    /// Номер типа агентов, для которых просчитывается карта
    /// </summary>
    public int типАгентов
    {
        get
        {
            int ID = оригинал.agentTypeID;
            int count = NavMesh.GetSettingsCount();
            for(int i = 0; i < count; i++)
            {
                if (NavMesh.GetSettingsByIndex(i).agentTypeID == ID)
                {
                    return i;
                }
            }
            return -1;
        }
        set => оригинал.agentTypeID = NavMesh.GetSettingsByIndex(value).agentTypeID;
    }

    [SerializeField] Флажок _просчитыватьПриЗапуске = нет;
    /// <summary>
    /// Если "да", то пути просчитываются сами при запуске игры. Удобно, если уровень собирается во время игры
    /// </summary>
    public Флажок просчитыватьПриЗапуске { get => _просчитыватьПриЗапуске; set => _просчитыватьПриЗапуске = value; }

    /// <summary>
    /// Заново просчитывает пути. Нужно делать после изменения уровня. В редакторе карта сохраняется в папку рядом со сценой
    /// </summary>
    public void Просчитать()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying && string.IsNullOrEmpty(gameObject.scene.path))
        {
            Debug.LogWarning("Runity: сохраните сцену перед расчётом навигационной карты.", this);
            return;
        }
#endif
        оригинал.BuildNavMesh();

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            СохранитьВПроект();
            return;
        }
#endif

        // Агенты, появившиеся раньше карты, сами на неё не встают
        foreach (NavMeshAgent агент in FindObjectsByType<NavMeshAgent>())
        {
            if (агент.isActiveAndEnabled && !агент.isOnNavMesh) агент.Warp(агент.transform.position);
        }
    }

#if UNITY_EDITOR
    // Без сохранения просчитанная карта живёт только до закрытия сцены
    void СохранитьВПроект()
    {
        string путьСцены = gameObject.scene.path;
        if (string.IsNullOrEmpty(путьСцены))
        {
            Консоль.НапечататьПредупреждение("Сохраните сцену, чтобы навигационная карта сохранилась вместе с ней", this);
            return;
        }

        string папка = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(путьСцены), System.IO.Path.GetFileNameWithoutExtension(путьСцены)).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(папка)) AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(путьСцены).Replace('\\', '/'), System.IO.Path.GetFileNameWithoutExtension(путьСцены));
        string путь = AssetDatabase.GenerateUniqueAssetPath($"{папка}/Навигационная карта {gameObject.name}.asset");
        if (оригинал.navMeshData == null) return;
        AssetDatabase.CreateAsset(оригинал.navMeshData, путь);
        EditorUtility.SetDirty(оригинал);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }
#endif
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(НавигационнаяКарта))]
internal class НавигационнаяКартаEditor : RunityEditor<НавигационнаяКарта>
{
    protected override void Отрисовать()
    {

        int oldIndex = -1;
        string[] agentNames = new string[NavMesh.GetSettingsCount()];
        for (int i = 0; i < NavMesh.GetSettingsCount(); i++)
        {
            NavMeshBuildSettings agentData = NavMesh.GetSettingsByIndex(i);
            if (agentData.agentTypeID == компонент.оригинал.agentTypeID)
            {
                oldIndex = i;
            }
            agentNames[i] = (NavMesh.GetSettingsNameFromID(agentData.agentTypeID));
        }

        if (agentNames.Length == 0)
            Текст("В проекте нет типов агентов. Добавьте тип в окне Navigation.", MessageType.Warning);
        else
        {
            EditorGUI.showMixedValue = IsChanged(x => x.оригинал.agentTypeID);
            EditorGUI.BeginChangeCheck();
            int newIndex = EditorGUILayout.Popup(Подпись("Тип агентов", nameof(НавигационнаяКарта.типАгентов)), oldIndex, System.Array.ConvertAll(agentNames, имя => new GUIContent(имя)));
            if (EditorGUI.EndChangeCheck() && newIndex >= 0)
                foreach (var карта in components)
                {
                    Undo.RecordObject(карта.оригинал, "Тип агентов");
                    карта.оригинал.agentTypeID = NavMesh.GetSettingsByIndex(newIndex).agentTypeID;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(карта.оригинал);
                    EditorUtility.SetDirty(карта.оригинал);
                }
            EditorGUI.showMixedValue = false;
        }

        if (ЕстьВыбранный(x => x.оригинал.navMeshData == null && !x.просчитыватьПриЗапуске))
            Текст("Карта ещё не просчитана. Нажмите «Просчитать» или включите расчёт при запуске.", MessageType.Warning);
        Поле("Просчитывать при запуске", x => x.просчитыватьПриЗапуске,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Пробел();

        Кнопка("Просчитать карту", x => x.Просчитать());
        Текст("В редакторе расчёт сохраняет новый ресурс рядом со сценой. Предыдущие ресурсы остаются в Project.");
        if (GUILayout.Button("Настройки типов агентов…"))
            EditorApplication.ExecuteMenuItem("Window/AI/Navigation");
    }
}
#endif
