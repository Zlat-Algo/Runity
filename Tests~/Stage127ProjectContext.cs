#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage127ProjectContext
{
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Use an isolated validation project.");
        const string folder = "Assets/Runity127ContextTest";
        Check(!AssetDatabase.IsValidFolder(folder), "Test folder already exists.");
        var previous = Selection.objects;
        GameObject incompatible = null;
        try
        {
            AssetDatabase.CreateFolder("Assets", "Runity127ContextTest");
            var asset = ScriptableObject.CreateInstance<КадроваяАнимация>();
            AssetDatabase.CreateAsset(asset, folder + "/Frames.asset");
            int creates = 0, opens = 0;
            string destination = null;
            void Invoke() => ДействияRunity.ВыбратьПапкуИлиАссет(
                path => { creates++; destination = path; },
                obj => obj is КадроваяАнимация, obj => { Check(obj == asset, "Wrong asset."); opens++; });

            Selection.objects = Array.Empty<Object>();
            Invoke();
            Check(creates == 1 && destination == "Assets" && opens == 0, "Empty selection.");
            Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(folder);
            Invoke();
            Check(creates == 2 && destination == folder && opens == 0, "Folder selection.");
            Selection.activeObject = asset;
            Invoke();
            Check(creates == 2 && opens == 1, "Asset selection.");
            incompatible = new GameObject("Incompatible selection");
            Selection.activeObject = incompatible;
            Invoke();
            Check(creates == 2 && opens == 1, "Incompatible selection must not write.");
            Debug.Log("RUNITY_127_PROJECT_CONTEXT_PASS");
        }
        finally
        {
            Selection.objects = previous;
            if (incompatible != null) Object.DestroyImmediate(incompatible);
            AssetDatabase.DeleteAsset(folder);
        }
    }
}
#endif
