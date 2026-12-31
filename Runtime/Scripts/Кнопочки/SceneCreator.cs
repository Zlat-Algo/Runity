#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.ProjectWindowCallback;
using UnityEngine;

public static class SceneCreator
{
    [MenuItem("Assets/Runity/Сцены/Сцена", false, -1350)]
    private static void СценаИзКонтекста() => ДействияRunity.ВыбратьПапкуИлиАссет(
        CreateSceneInFolder, о => о is SceneAsset, о =>
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(AssetDatabase.GetAssetPath(о));
        });

    [MenuItem("Assets/Runity/Сцены/Сцена", true)]
    private static bool МожноОткрытьСцену() => ДействияRunity.МожноСоздатьИлиОткрыть(о => о is SceneAsset);

    [MenuItem("Assets/Create/Runity/Сцены/Сцена", false, 12)]
    private static void CreateScene() => CreateSceneInFolder(GetSelectedFolder());

    private static void CreateSceneInFolder(string parentFolder)
    {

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
            bool сохранена = false;

            try
            {
                НаполнитьСцену(scene);
                if (AssetDatabase.LoadMainAssetAtPath(pathName) != null || File.Exists(pathName))
                    throw new IOException("Сцена уже существует: " + pathName);
                if (!EditorSceneManager.SaveScene(scene, temporaryPath))
                    throw new IOException("Не удалось сохранить сцену: " + temporaryPath);
                сохранена = true;
                string ошибка = AssetDatabase.MoveAsset(temporaryPath, pathName);
                if (!string.IsNullOrEmpty(ошибка)) throw new IOException(ошибка);
                AssetDatabase.ImportAsset(pathName, ImportAssetOptions.ForceSynchronousImport);
                SceneAsset сцена = AssetDatabase.LoadAssetAtPath<SceneAsset>(pathName);
                if (сцена != null) ProjectWindowUtil.ShowCreatedAsset(сцена);
            }
            catch (System.Exception ошибка) { Debug.LogError("Runity: создание сцены не завершено. " + ошибка.Message); }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (сохранена && AssetDatabase.LoadMainAssetAtPath(temporaryPath) != null)
                    AssetDatabase.DeleteAsset(temporaryPath);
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
