using System.Collections.Generic;
#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using Object = UnityEngine.Object;
#endif
using UnityEngine;

/// <summary>
/// Список сцен активного профиля сборки Unity
/// </summary>
public class СписокСцен : ScriptableObject
{
    // Старые ассеты содержат ссылки на сцены без флага включения.
    [SerializeField] List<Object> _сцены = new List<Object>();

    /// <summary>
    /// Файлы сцен по порядку. В редакторе изменения списка записываются через Применить
    /// </summary>
    public List<Object> сцены
    {
        get
        {
#if UNITY_EDITOR
            if (основа == null) ВзятьИзНастроекСборки();
            return копия;
#else
            return _сцены;
#endif
        }
    }

#if UNITY_EDITOR
    const string путьПоУмолчанию = "Assets/Список сцен.asset";
    [SerializeField, HideInInspector] bool _перенесён;
    [SerializeField, HideInInspector] List<string> _профилиПереноса = new List<string>();
    EditorBuildSettingsScene[] основа;
    UnityEditor.Build.Profile.BuildProfile профиль;
    string ключПрофиля;
    readonly List<Object> копия = new List<Object>();

    /// <summary>
    /// Открывает список сцен активного профиля сборки
    /// </summary>
    [MenuItem("Runity/Проект/Список сцен", false, 300)]
    public static void ОткрытьВРедакторе()
    {
        Подготовить();
        СписокСцен список = AssetDatabase.LoadAssetAtPath<СписокСцен>(путьПоУмолчанию) ?? СтарыеСписки().FirstOrDefault();
        if (список == null)
        {
            список = CreateInstance<СписокСцен>();
            список._перенесён = true;
            AssetDatabase.CreateAsset(список, AssetDatabase.GenerateUniqueAssetPath(путьПоУмолчанию));
            AssetDatabase.SaveAssetIfDirty(список);
        }

        Selection.activeObject = список;
        EditorGUIUtility.PingObject(список);
    }

    static IEnumerable<СписокСцен> СтарыеСписки() =>
        AssetDatabase.FindAssets("t:СписокСцен", new[] { "Assets" })
            .Select(guid => AssetDatabase.LoadAssetAtPath<СписокСцен>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(список => список != null);

    // Профили без собственного списка используют общие сцены.
    internal static string КлючПрофиля()
    {
        var профиль = UnityEditor.Build.Profile.BuildProfile.GetActiveBuildProfile();
        if (профиль == null || !профиль.overrideGlobalScenes) return "";
        string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(профиль));
        if (!string.IsNullOrEmpty(guid)) return guid;
        Debug.LogWarning("Runity: не удалось определить GUID активного профиля сборки. Сначала сохраните профиль.");
        return null;
    }

    internal static void Подготовить(СписокСцен выбранный = null)
    {
        var списки = СтарыеСписки().ToList();
        if (выбранный != null && !списки.Contains(выбранный) && AssetDatabase.GetAssetPath(выбранный).StartsWith("Assets/", StringComparison.Ordinal))
            списки.Add(выбранный);
        string ключ = КлючПрофиля();
        if (ключ == null) return;
        var старые = списки.Where(список => ключ.Length == 0 ? !список._перенесён :
            !список._профилиПереноса.Contains(ключ)).ToList();
        var результат = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        var ужеВПрофиле = результат.Select(запись => КлючСцены(запись.path)).ToList();
        var пути = new HashSet<string>(ужеВПрофиле, StringComparer.Ordinal);
        foreach (var список in старые)
        {
            var общие = список._сцены.OfType<SceneAsset>().Select(сцена => КлючСцены(AssetDatabase.GetAssetPath(сцена)))
                .Where(ужеВПрофиле.Contains).Distinct().ToList();
            if (!общие.SequenceEqual(ужеВПрофиле.Where(общие.Contains).Distinct()))
                Debug.LogWarning("Runity: порядок сцен в старом ассете отличается от активного профиля сборки. Сохранён порядок профиля.", список);

            foreach (Object сцена in список._сцены)
            {
                if (!(сцена is SceneAsset))
                {
                    if (!ReferenceEquals(сцена, null))
                        Debug.LogWarning("Runity: в старом списке есть недоступная или неверная ссылка на сцену. Исходная запись оставлена в ассете.", список);
                    continue;
                }

                string путь = AssetDatabase.GetAssetPath(сцена);
                if (пути.Add(КлючСцены(путь)))
                {
                    результат.Add(new EditorBuildSettingsScene(путь, false));
                    Debug.LogWarning($"Runity: сцена «{путь}» была только в старом списке, без состояния для сборки. Она добавлена отключённой. При необходимости включите её в списке сцен.", список);
                }
            }
        }

        Записать(результат);
        foreach (var список in старые)
        {
            if (ключ.Length == 0) список._перенесён = true;
            else список._профилиПереноса.Add(ключ);
            EditorUtility.SetDirty(список);
            AssetDatabase.SaveAssetIfDirty(список);
        }
    }

    internal static string КлючСцены(string путь)
    {
        if (string.IsNullOrEmpty(путь)) return "";
        string guid = AssetDatabase.AssetPathToGUID(путь);
        return string.IsNullOrEmpty(guid) ? путь : guid;
    }

    internal static bool Совпадают(IList<EditorBuildSettingsScene> первый, IList<EditorBuildSettingsScene> второй) =>
        первый.Count == второй.Count && первый.Zip(второй, (а, б) => а.path == б.path && а.enabled == б.enabled).All(равны => равны);

    internal static void Записать(IEnumerable<EditorBuildSettingsScene> записи)
    {
        var результат = new List<EditorBuildSettingsScene>();
        var индексы = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var запись in записи)
        {
            if (string.IsNullOrEmpty(запись.path))
            {
                результат.Add(запись);
                continue;
            }

            string ключ = КлючСцены(запись.path);
            if (индексы.TryGetValue(ключ, out int индекс))
            {
                if (результат[индекс].enabled != запись.enabled)
                {
                    результат[индекс] = new EditorBuildSettingsScene(результат[индекс].path, false);
                    Debug.LogWarning($"Runity: у дубликатов «{запись.path}» разные состояния. Сцена оставлена отключённой.");
                }
                continue;
            }

            индексы.Add(ключ, результат.Count);
            результат.Add(запись);
        }

        if (!Совпадают(результат, EditorBuildSettings.scenes))
            EditorBuildSettings.scenes = результат.ToArray();
    }

    internal static void ДобавитьВСборку(string путь)
    {
        if (string.IsNullOrEmpty(путь)) return;
        Подготовить();
        var список = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        string ключ = КлючСцены(путь);
        if (список.Any(запись => !string.IsNullOrEmpty(запись.path) && КлючСцены(запись.path) == ключ)) return;
        список.Add(new EditorBuildSettingsScene(путь, true));
        Записать(список);
    }

    /// <summary>
    /// Записывает явно изменённую копию списка. Состояние существующих сцен сохраняется
    /// </summary>
    public void Применить()
    {
        if (основа == null) ВзятьИзНастроекСборки();
        if (профиль != UnityEditor.Build.Profile.BuildProfile.GetActiveBuildProfile() ||
            ключПрофиля != КлючПрофиля() ||
            !Совпадают(основа, EditorBuildSettings.scenes))
        {
            Debug.LogWarning("Runity: настройки сборки изменились после чтения списка. Изменения копии не записаны. Обновите список и повторите правку.", this);
            return;
        }

        var результат = new List<EditorBuildSettingsScene>();
        foreach (SceneAsset сцена in копия.OfType<SceneAsset>())
        {
            string путь = AssetDatabase.GetAssetPath(сцена);
            string ключ = КлючСцены(путь);
            var прежняя = основа.FirstOrDefault(запись => КлючСцены(запись.path) == ключ);
            результат.Add(прежняя ?? new EditorBuildSettingsScene(путь, true));
        }
        // Старый API возвращает ссылки на ассеты и не может представить отсутствующие сцены.
        for (int i = 0; i < основа.Length; i++)
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(основа[i].path) == null)
                результат.Insert(Math.Min(i, результат.Count), основа[i]);
        Записать(результат);
        ВзятьИзНастроекСборки();
    }

    /// <summary>
    /// Обновляет копию списка из настроек сборки активного профиля
    /// </summary>
    public void ВзятьИзНастроекСборки()
    {
        Подготовить(this);
        основа = EditorBuildSettings.scenes;
        профиль = UnityEditor.Build.Profile.BuildProfile.GetActiveBuildProfile();
        ключПрофиля = КлючПрофиля();
        копия.Clear();
        копия.AddRange(основа.Select(запись => AssetDatabase.LoadAssetAtPath<SceneAsset>(запись.path)).Where(сцена => сцена != null));
    }

    /// <summary>
    /// Добавляет в копию списка сцены из Assets. Запишите изменения через Применить
    /// </summary>
    public void ДобавитьВсеСценыПроекта()
    {
        foreach (SceneAsset сцена in СценыИзAssets())
            if (!сцены.Contains(сцена)) сцены.Add(сцена);
    }

    internal static IEnumerable<SceneAsset> СценыИзAssets() =>
        AssetDatabase.FindAssets("t:SceneAsset", new[] { "Assets" })
            .Select(guid => AssetDatabase.LoadAssetAtPath<SceneAsset>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(сцена => сцена != null);
#endif
}

#if UNITY_EDITOR
[CustomEditor(typeof(СписокСцен))]
internal class СписокСценEditor : Editor
{
    readonly List<EditorBuildSettingsScene> записи = new List<EditorBuildSettingsScene>();
    ReorderableList список;
    string ключПрофиля;

    void OnEnable()
    {
        СписокСцен.Подготовить((СписокСцен)target);
        ключПрофиля = СписокСцен.КлючПрофиля();
        список = new ReorderableList(записи, typeof(EditorBuildSettingsScene), true, true, false, true);
        список.drawHeaderCallback = rect => EditorGUI.LabelField(rect, "Сцены активного профиля сборки");
        список.drawElementCallback = ОтрисоватьСтроку;
        список.onReorderCallback = _ => СписокСцен.Записать(записи);
        список.onRemoveCallback = текущий =>
        {
            if (текущий.index < 0 || текущий.index >= записи.Count) return;
            записи.RemoveAt(текущий.index);
            текущий.index = Mathf.Min(текущий.index, записи.Count - 1);
            СписокСцен.Записать(записи);
        };
    }

    void ОтрисоватьСтроку(Rect rect, int index, bool active, bool focused)
    {
        var запись = записи[index];
        rect.height = EditorGUIUtility.singleLineHeight;
        var флажок = new Rect(rect.x, rect.y, 18, rect.height);
        bool включена = EditorGUI.Toggle(флажок, запись.enabled);
        rect.xMin += 20;
        int номер = записи.Take(index).Count(сцена => сцена.enabled);
        string путь = запись.path;
        EditorGUI.LabelField(rect, new GUIContent((включена ? $"{номер}. " : "") + путь, путь));
        if (включена != запись.enabled)
        {
            записи[index] = new EditorBuildSettingsScene(запись.path, включена);
            СписокСцен.Записать(записи);
        }
    }

    public override void OnInspectorGUI()
    {
        string текущийКлюч = СписокСцен.КлючПрофиля();
        if (ключПрофиля != текущийКлюч)
        {
            СписокСцен.Подготовить((СписокСцен)target);
            ключПрофиля = текущийКлюч;
        }
        var актуальные = EditorBuildSettings.scenes;
        if (!СписокСцен.Совпадают(записи, актуальные))
        {
            записи.Clear();
            записи.AddRange(актуальные);
            список.index = -1;
        }

        EditorGUILayout.HelpBox("Номера слева считаются среди включённых сцен. Первая включённая сцена запускается при старте игры. Изменения применяются к активному профилю сборки.", MessageType.None);
        список.DoLayoutList();

        var новая = (SceneAsset)EditorGUILayout.ObjectField("Добавить сцену", null, typeof(SceneAsset), false);
        if (новая != null) СписокСцен.ДобавитьВСборку(AssetDatabase.GetAssetPath(новая));

        if (GUILayout.Button("Добавить все сцены проекта"))
        {
            var пути = new HashSet<string>(записи.Select(запись => СписокСцен.КлючСцены(запись.path)), StringComparer.Ordinal);
            foreach (var сцена in СписокСцен.СценыИзAssets())
            {
                string путь = AssetDatabase.GetAssetPath(сцена);
                if (пути.Add(СписокСцен.КлючСцены(путь))) записи.Add(new EditorBuildSettingsScene(путь, true));
            }
            СписокСцен.Записать(записи);
        }
    }
}
#endif
