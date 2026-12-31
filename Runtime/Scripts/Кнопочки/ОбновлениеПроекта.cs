#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Переводит все сцены, префабы и ассеты проекта на нынешнюю версию Runity одной кнопкой и сообщает, что нужно поправить руками
/// </summary>
public static class ОбновлениеПроекта
{
    // Пути пакетов виртуальны и могут быть доступны только для чтения.
    internal static bool МожноИзменять(string путь) => !string.IsNullOrEmpty(путь) &&
        путь.StartsWith("Assets/", System.StringComparison.Ordinal) &&
        File.Exists(путь) &&
        AssetDatabase.IsOpenForEdit(путь) &&
        (File.GetAttributes(путь) & FileAttributes.ReadOnly) == 0;

    // Вызывается ОбновлениемRunity, когда проект открыли с новой версией, где поменялось хранение настроек
    internal static void Предложить(string версия)
    {
        if (Application.isBatchMode) return;
        // В новом пустом проекте обновлять нечего
        if (AssetDatabase.FindAssets("t:Scene t:Prefab", new[] { "Assets" }).Length == 0) return;
        if (EditorUtility.DisplayDialog("Runity обновился",
            $"В версии {версия} некоторые настройки компонентов хранятся по-новому. Старые сцены уже работают, но лучше один раз записать их " +
            "в новом виде и проверить, не нужно ли что-то поправить руками.\n\nСделать это сейчас? Позже можно через меню Runity - Обновить проект",
            "Обновить проект", "Позже"))
        {
            Обновить();
        }
        else Debug.Log("Runity: обновить проект можно в любой момент через меню Runity - Обновить проект");
    }

    /// <summary>
    /// Стирает все сохранения игры в редакторе: числа и строки Сохранений, флажки диалогов, сохранённые игры, рекорды.
    /// Нужно, чтобы проверить игру «с нуля»: сохранения помнятся между запусками
    /// </summary>
    [MenuItem("Runity/Обслуживание/Стереть сохранения", false, 605)]
    public static void СтеретьСохранения()
    {
        if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Стереть сохранения?",
            "Будут стёрты все сохранения игры в редакторе: числа, флажки диалогов, сохранённые игры и рекорды. Это не отменить", "Стереть", "Отмена")) return;
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
        Debug.Log("Runity: сохранения стёрты");
    }

    /// <summary>
    /// Открывает по очереди все сцены и префабы проекта, переводит настройки компонентов Runity в нынешний вид,
    /// сохраняет изменённое и пишет в консоль, что нужно поправить руками
    /// </summary>
    [MenuItem("Runity/Обслуживание/Обновить проект", false, 600)]
    public static void Обновить()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Обновление проекта", "Сначала остановите игру", "Понятно");
            return;
        }
        if (Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
            .Any(с => string.IsNullOrEmpty(с.path) || с.isDirty))
        {
            if (!EditorUtility.DisplayDialog("Обновление проекта", "Для обновления нужно сохранить все открытые сцены.",
                "Сохранить и обновить", "Отмена")) return;
            if (!EditorSceneManager.SaveOpenScenes()) return;
            if (Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                .Any(с => string.IsNullOrEmpty(с.path) || с.isDirty)) return;
        }
        SceneSetup[] открытые = EditorSceneManager.GetSceneManagerSetup();
        List<string> замечания = new List<string>();
        int изменено = 0;

        try
        {
            string[] префабы = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            string[] сцены = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            string[] ассеты = AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToArray();
            int всего = префабы.Length + сцены.Length + ассеты.Length, сделано = 0;

            foreach (string путь in ассеты)
            {
                if (!МожноИзменять(путь)) continue;
                EditorUtility.DisplayProgressBar("Обновление проекта", путь, (float)сделано++ / всего);
                foreach (Object ассет in AssetDatabase.LoadAllAssetsAtPath(путь))
                {
                    if (ассет is IОбновлениеДанных обновляемый && обновляемый.ОбновитьДанные())
                    {
                        EditorUtility.SetDirty(ассет);
                        AssetDatabase.SaveAssetIfDirty(ассет);
                        изменено++;
                    }
                }
            }
            foreach (string путь in префабы)
            {
                if (!МожноИзменять(путь)) continue;
                EditorUtility.DisplayProgressBar("Обновление проекта", путь, (float)сделано++ / всего);
                // Модели (fbx, glb) тоже считаются префабами, но менять их нельзя
                if (!путь.EndsWith(".prefab")) continue;
                GameObject корень = PrefabUtility.LoadPrefabContents(путь);
                try
                {
                    if (ОбновитьОбъекты(new[] { корень }, путь, замечания) > 0)
                    {
                        PrefabUtility.SaveAsPrefabAsset(корень, путь);
                        изменено++;
                    }
                }
                finally { PrefabUtility.UnloadPrefabContents(корень); }
            }

            foreach (string путь in сцены)
            {
                if (!МожноИзменять(путь)) continue;
                EditorUtility.DisplayProgressBar("Обновление проекта", путь, (float)сделано++ / всего);
                // Сцены из пакетов и только для чтения не трогаются
                if ((File.GetAttributes(путь) & FileAttributes.ReadOnly) != 0) continue;
                Scene сцена = EditorSceneManager.OpenScene(путь, OpenSceneMode.Single);
                if (ОбновитьОбъекты(сцена.GetRootGameObjects(), путь, замечания) > 0)
                {
                    EditorSceneManager.MarkSceneDirty(сцена);
                    EditorSceneManager.SaveScene(сцена);
                    изменено++;
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            // Возвращаем сцены, которые были открыты до обновления
            if (открытые.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(открытые);
        }

        foreach (string замечание in замечания) Debug.LogWarning(замечание);
        string итог = $"Обновлено файлов: {изменено}." + (замечания.Count > 0
            ? $"\n\nНужно поправить руками: {замечания.Count}. Список - в консоли (Window - General - Console)."
            : "\n\nРучных правок не нужно.");
        Debug.Log("Runity: обновление проекта закончено. " + итог.Replace("\n\n", " "));
        if (!Application.isBatchMode) EditorUtility.DisplayDialog("Обновление проекта", итог, "Хорошо");
    }

    // Даёт количество изменённых компонентов
    internal static int ОбновитьОбъекты(IEnumerable<GameObject> корни, string где, List<string> замечания)
    {
        int изменено = 0;
        foreach (GameObject корень in корни)
        {
            foreach (Component компонент in корень.GetComponentsInChildren<Component>(true))
            {
                if (компонент == null) continue;
                bool изменён = компонент is IОбновлениеДанных обновляемый && обновляемый.ОбновитьДанные();
                if (ПроверитьСобытия(компонент, где, замечания, true) || изменён)
                {
                    EditorUtility.SetDirty(компонент);
                    изменено++;
                }
            }
        }
        return изменено;
    }

    // Событие, чьё действие пропало (компонент удалили, метод переименовали), молча ничего не делает. Такие события перечисляются
    internal static bool ПроверитьСобытия(Component компонент, string где, List<string> замечания, bool перенести = false)
    {
        SerializedObject данные = new SerializedObject(компонент);
        SerializedProperty поле = данные.GetIterator();
        while (поле.Next(true))
        {
            if (поле.propertyType != SerializedPropertyType.Generic || поле.type != nameof(Событие)) continue;
            if (поле.FindPropertyRelative("компонент") == null) continue;
            Событие событие = СобытиеDrawer.Прочитать(поле);
            if (string.IsNullOrEmpty(событие.компонент) && string.IsNullOrEmpty(событие.сигнатура)) continue;
            string место = $"{где}: «{компонент.gameObject.name}» ({компонент.GetType().Name}), {поле.propertyPath}";
            string действие = событие.компонент;

            if (событие.сДругим)
            {
                замечания.Add(событие.ЕстьВДинамическомКаталоге()
                    ? $"{место}: действие «{действие}» для участника касания проверяется при появлении объекта в игре."
                    : $"{место}: действие «{действие}» для участника касания отсутствует в каталоге или неоднозначно. Выберите действие заново.");
                continue;
            }

            bool динамическое = событие.поИмени;
            GameObject объект = динамическое
                ? (string.IsNullOrEmpty(событие.имяОбъекта) ? null : GameObject.Find(событие.имяОбъекта))
                : событие.объект;
            if (объект == null)
            {
                замечания.Add(динамическое
                    ? $"{место}: объект «{событие.имяОбъекта}» сейчас не найден. Действие «{действие}» нужно проверить в игре."
                    : $"{место}: для действия «{действие}» не указан объект. Выберите объект и действие.");
                continue;
            }
            if (событие.ПопробоватьНайти(объект, динамическое, out Событие.Вариант вариант, out string ошибка))
            {
                // Только однозначная прямая ссылка. Динамические цели могут меняться в игре.
                if (перенести && !динамическое && string.IsNullOrEmpty(событие.сигнатура))
                    СобытиеDrawer.ЗаписатьПривязку(поле, вариант, false);
                continue;
            }
            замечания.Add($"{место}: объект «{объект.name}», действие «{действие}». " +
                (ошибка ?? "Метод или свойство не найдены. Выберите действие заново."));
        }
        return данные.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
