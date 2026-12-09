#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.ProjectWindowCallback;
using UnityEngine;

public static class SceneCreator
{
    [MenuItem("Assets/Runity/Сцена", false, 2)]
    private static void CreateScene()
    {
        string parentFolder = GetSelectedFolder();

        string path = AssetDatabase.GenerateUniqueAssetPath(
            Path.Combine(parentFolder, "Новая сцена.unity")
        );

        Texture2D icon =
            EditorGUIUtility.IconContent("SceneAsset Icon").image
            as Texture2D;

        var action =
            ScriptableObject.CreateInstance<CreateSceneAction>();

        ProjectWindowUtil.StartNameEditingIfProjectWindowExists(
            EntityId.None,
            action,
            path,
            icon,
            null
        );
    }

    // Совсем пустая сцена при запуске показывает «No cameras rendering». Поэтому в новой сцене сразу есть камера,
    // а в 3D - ещё и солнце. 2D или 3D - как выбрано в проекте
    static void НаполнитьСцену(UnityEngine.SceneManagement.Scene сцена)
    {
        bool режим2D = EditorSettings.defaultBehaviorMode == EditorBehaviorMode.Mode2D;

        GameObject камера = new GameObject("Камера") { tag = "MainCamera" };
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(камера, сцена);
        камера.transform.position = режим2D ? new Vector3(0, 0, -10) : new Vector3(0, 1, -10);
        Камера своя = камера.AddComponent<Камера>();
        своя.перспектива = !режим2D;
        своя.близостьОтрисовки = режим2D ? 0.3 : 0.01;
        камера.AddComponent<СлушательЗвука>();

        if (!режим2D)
        {
            GameObject солнце = new GameObject("Солнце");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(солнце, сцена);
            солнце.transform.rotation = Quaternion.Euler(50, -30, 0);
            солнце.AddComponent<Свет>().тип = ТипСвета.Направленный;
        }
    }

    private sealed class CreateSceneAction : AssetCreationEndAction
    {
        public override void Action(
            EntityId entityId,
            string pathName,
            string resourceFile)
        {
            string temporaryPath =
                "Assets/__TemporarySceneForCreation.unity";

            temporaryPath = AssetDatabase.GenerateUniqueAssetPath(
                temporaryPath
            );

            var scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                NewSceneMode.Additive
            );

            try
            {
                НаполнитьСцену(scene);
                EditorSceneManager.SaveScene(scene, temporaryPath);

                AssetDatabase.MoveAsset(temporaryPath, pathName);

                AssetDatabase.ImportAsset(
                    pathName,
                    ImportAssetOptions.ForceSynchronousImport
                );

                Object sceneAsset =
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(pathName);

                ProjectWindowUtil.ShowCreatedAsset(sceneAsset);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        public override void Cancelled(
            EntityId entityId,
            string pathName,
            string resourceFile)
        {
        }
    }

    private static string GetSelectedFolder()
    {
        string path = "Assets";

        Object selected = Selection.activeObject;

        if (selected == null)
            return path;

        path = AssetDatabase.GetAssetPath(selected);

        if (string.IsNullOrEmpty(path))
            return "Assets";

        if (AssetDatabase.IsValidFolder(path))
            return path;

        string directory = Path.GetDirectoryName(path);

        return string.IsNullOrEmpty(directory)
            ? "Assets"
            : directory.Replace("\\", "/");
    }
}
#endif
