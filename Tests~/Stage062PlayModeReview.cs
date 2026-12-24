#if UNITY_EDITOR
using System;
using System.Linq;
using Runity.PlayModeChanges.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Stage062PlayModeReview
{
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new InvalidOperationException("Нужен изолированный проверочный проект.");
        string folder = "Assets/PlayModeReview-" + Guid.NewGuid().ToString("N");
        string guid = AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
        try
        {
            var main = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(main, folder + "/Main.unity");
            var other = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var duplicates = new GameObject[10];
            for (int i = 0; i < duplicates.Length; i++)
            {
                duplicates[i] = new GameObject("Одинаковое имя");
                SceneManager.MoveGameObjectToScene(duplicates[i], other);
            }
            EditorSceneManager.SaveScene(other, folder + "/Other.unity");
            var baseline = PlayModeChangeSession.CaptureBaseline();
            duplicates[0].name = "Новое имя";
            var renamed = PlayModeChangeSession.Compare(baseline);
            if (renamed.Count(c => c.PropertyPath == "@structure.name") != 1 ||
                renamed.Any(c => c.PropertyPath == "@structure.missing" || c.PropertyPath == "@structure.new"))
                throw new Exception("Одноимённые объекты сопоставлены неверно.");
            EditorSceneManager.CloseScene(other, true);
            var changes = PlayModeChangeSession.Compare(baseline);
            if (changes.Count(c => c.PropertyPath == "@structure.unloadedScene") != 1 ||
                changes.Any(c => c.PropertyPath == "@structure.missing" || c.PropertyPath == "@structure.missingComponent"))
                throw new Exception("Выгрузка сцены создала ложные изменения объектов.");
            Debug.Log("RUNITY_STAGE062_PLAYMODE_REVIEW_PASS");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!string.IsNullOrEmpty(guid) && AssetDatabase.GUIDToAssetPath(guid) == folder) AssetDatabase.DeleteAsset(folder);
        }
    }
}
#endif
