#if UNITY_EDITOR
using System;
using System.Linq;
using Runity.PlayModeChanges.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Copy with AuditPlayModeFixture.cs to Assets/Editor in an isolated project.
// The individual methods are intended to fail while the corresponding bug exists.
public static class AuditPlayModeRegressions
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static void WithScene(Action<AuditPlayModeFixture> test)
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Run only in an isolated batch verification project under RunityTemp.");
        string folder = "Assets/RunityAudit-" + Guid.NewGuid().ToString("N");
        string guid = AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
        Check(!string.IsNullOrEmpty(guid), "Cannot create verification folder.");
        try
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var fixture = new GameObject("Audit object").AddComponent<AuditPlayModeFixture>();
            Check(EditorSceneManager.SaveScene(scene, folder + "/Audit.unity"), "Cannot save verification scene.");
            test(fixture);
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.GUIDToAssetPath(guid) == folder) AssetDatabase.DeleteAsset(folder);
        }
    }

    public static void LargeArray() => WithScene(fixture =>
    {
        var baseline = PlayModeChangeSession.CaptureBaseline();
        fixture.large[2049] = 123;
        var changes = PlayModeChangeSession.Compare(baseline);
        Check(changes.Any(c => c.PropertyPath == "large" || c.PropertyPath.StartsWith("large.Array.", StringComparison.Ordinal)),
            "A changed element of an oversized array was silently omitted.");
    });

    public static void HiddenArrayField() => WithScene(fixture =>
    {
        var baseline = PlayModeChangeSession.CaptureBaseline();
        fixture.items.Add(new AuditPlayModeFixture.Item { visible = 2, hidden = 99 });
        var change = PlayModeChangeSession.Compare(baseline).Single(c => c.PropertyPath == "items");
        if (!string.IsNullOrEmpty(change.Problem)) return; // A clear refusal is safe.
        fixture.items.RemoveAt(1);
        string result = PlayModeChangeSession.ApplyChanges(new[] { change });
        Check(fixture.items.Count == 2 && fixture.items[1].visible == 2 && fixture.items[1].hidden == 99,
            "Whole-list application lost a serialized hidden field. " + result);
    });

    public static void StructuralChanges() => WithScene(fixture =>
    {
        var baseline = PlayModeChangeSession.CaptureBaseline();
        fixture.gameObject.name = "Renamed";
        var created = new GameObject("Created during play");
        var changes = PlayModeChangeSession.Compare(baseline);
        Check(changes.Any(c => !string.IsNullOrEmpty(c.Problem) &&
            (c.ObjectName.Contains("Audit object") || c.ObjectName.Contains("Created"))),
            "Renamed/created objects were not reported as unsupported structural changes.");
        UnityEngine.Object.DestroyImmediate(created);
    });
}
#endif
