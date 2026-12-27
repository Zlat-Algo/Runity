#if UNITY_EDITOR
using UnityEngine;

public static class Stage6CatalogRunner
{
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("/RunityTemp/"))
            throw new System.Exception("Use an isolated validation project.");
        // The regression runner invokes the semantic and inventory checks as well.
        Stage082CatalogRegression.Run();
    }
}
#endif
