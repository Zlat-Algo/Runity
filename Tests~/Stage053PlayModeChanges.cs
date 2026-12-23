#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Runity.PlayModeChanges.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Регрессии переноса сериализованных данных в изолированном проекте.</summary>
public static class Stage053PlayModeChanges
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static string Id(Object obj) => GlobalObjectId.GetGlobalObjectIdSlow(obj).ToString();

    static List<PlayModeChange> Fields(PlayModeBaseline baseline, Stage053Fixture fixture, string prefix) =>
        PlayModeChangeSession.Compare(baseline).Where(c => c.ComponentId == Id(fixture) &&
            (c.PropertyPath == prefix || c.PropertyPath.StartsWith(prefix + ".", StringComparison.Ordinal))).ToList();

    // У некоторых версий Unity изменение массива представлено родителем, у других отдельными полями.
    static List<PlayModeChange> Topmost(List<PlayModeChange> fields) => fields.Where(c =>
        !fields.Any(parent => parent != c && c.PropertyPath.StartsWith(parent.PropertyPath + ".", StringComparison.Ordinal))).ToList();

    static void RowsEqual(Stage053Fixture f, Object scene, Object asset, bool changed)
    {
        Check(f.rows != null && f.rows.Count == (changed ? 3 : 2), "Неверный размер внешнего списка.");
        var a = f.rows[changed ? 1 : 0]; var b = f.rows[changed ? 0 : 1];
        Check(a.name == "A" && a.hidden == 11 && a.cells.Count == 1 && a.cells[0].visible == 1 &&
            a.cells[0].hidden == 21 && a.cells[0].reference == scene, "Потеряны скрытые поля или ссылка строки A.");
        Check(b.name == "B" && b.hidden == 12 && b.cells.Count == (changed ? 2 : 1) &&
            b.cells[0].visible == 2 && b.cells[0].hidden == 22 && b.cells[0].reference == asset,
            "Потеряны скрытые поля или ссылка строки B.");
        if (!changed) return;
        Check(b.cells[1].visible == 9 && b.cells[1].hidden == 99 && b.cells[1].reference == scene,
            "Потеряны данные нового вложенного элемента.");
        var c = f.rows[2];
        Check(c.name == "C" && c.hidden == 99 && c.cells.Count == 1 && c.cells[0].visible == 8 &&
            c.cells[0].hidden == 98 && c.cells[0].reference == asset, "Потеряны данные новой строки.");
    }

    static void HiddenAndNested(Stage053Fixture f, Object scene, Object asset)
    {
        f.SetRows(scene, asset, false);
        var baseline = PlayModeChangeSession.CaptureBaseline();
        f.SetRows(scene, asset, true);
        var fields = Topmost(Fields(baseline, f, "rows"));
        Check(fields.Count > 0 && fields.All(c => string.IsNullOrEmpty(c.Problem)), "Список недоступен для переноса.");
        f.SetRows(scene, asset, false);
        Undo.IncrementCurrentGroup();
        PlayModeChangeSession.ApplyChanges(fields);
        RowsEqual(f, scene, asset, true);
        Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
        RowsEqual(f, scene, asset, false);
        Undo.PerformRedo();
        RowsEqual(f, scene, asset, true);

        // Перестановка при прежнем размере и последующее удаление.
        baseline = PlayModeChangeSession.CaptureBaseline();
        f.rows.RemoveAt(1);
        var removed = Topmost(Fields(baseline, f, "rows"));
        Check(removed.Count > 0 && removed.All(c => string.IsNullOrEmpty(c.Problem)), "Удаление не обнаружено.");
        f.SetRows(scene, asset, true);
        Undo.IncrementCurrentGroup(); PlayModeChangeSession.ApplyChanges(removed);
        Check(f.rows.Count == 2 && f.rows[0].name == "B" && f.rows[1].name == "C" &&
            f.rows[0].cells[1].hidden == 99 && f.rows[1].hidden == 99, "Удаление повредило соседние данные.");

        f.SetRows(scene, asset, false);
        baseline = PlayModeChangeSession.CaptureBaseline();
        f.rows.Reverse();
        var reordered = Topmost(Fields(baseline, f, "rows"));
        Check(reordered.Count > 0 && reordered.All(c => string.IsNullOrEmpty(c.Problem)), "Перестановка не обнаружена.");
        f.SetRows(scene, asset, false);
        Undo.IncrementCurrentGroup(); PlayModeChangeSession.ApplyChanges(reordered);
        Check(f.rows.Count == 2 && f.rows[0].name == "B" && f.rows[0].hidden == 12 &&
            f.rows[0].cells[0].reference == asset && f.rows[1].name == "A" && f.rows[1].hidden == 11 &&
            f.rows[1].cells[0].reference == scene, "Перестановка потеряла скрытые поля или ссылки.");
    }

    static void PartialAndConflicts(Stage053Fixture a, Stage053Fixture b)
    {
        var baseline = PlayModeChangeSession.CaptureBaseline();
        a.visible = 40; a.hidden = 70; b.visible = 50;
        var changes = PlayModeChangeSession.Compare(baseline);
        var av = changes.Single(c => c.ComponentId == Id(a) && c.PropertyPath == "visible");
        Check(changes.Any(c => c.ComponentId == Id(a) && c.PropertyPath == "hidden"), "Скрытое поле не найдено.");
        a.visible = 3; a.hidden = 7; b.visible = 3;
        Undo.IncrementCurrentGroup(); PlayModeChangeSession.ApplyChanges(new[] { av });
        Check(a.visible == 40 && a.hidden == 7 && b.visible == 3, "Частичный выбор изменил лишние поля.");
        Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
        Check(a.visible == 3 && a.hidden == 7, "Undo частичного выбора не сработал.");

        // Конфликт во втором компоненте должен отменить весь выбранный перенос.
        baseline = PlayModeChangeSession.CaptureBaseline();
        a.visible = 40; a.hidden = 70; b.visible = 50;
        changes = PlayModeChangeSession.Compare(baseline);
        av = changes.Single(c => c.ComponentId == Id(a) && c.PropertyPath == "visible");
        var ah = changes.Single(c => c.ComponentId == Id(a) && c.PropertyPath == "hidden");
        var bv = changes.Single(c => c.ComponentId == Id(b) && c.PropertyPath == "visible");
        a.visible = 3; a.hidden = 7; b.visible = 99;
        Undo.IncrementCurrentGroup(); PlayModeChangeSession.ApplyChanges(new[] { av, ah, bv });
        Check(a.visible == 3 && a.hidden == 7 && b.visible == 99 && !av.Applied && !ah.Applied && !bv.Applied,
            "При конфликте применена часть выбранных изменений.");
        b.visible = 3;
    }

    static void EditedPermutation(Stage053Fixture f, Object scene, Object asset)
    {
        f.SetRows(scene, asset, false);
        var baseline = PlayModeChangeSession.CaptureBaseline();
        f.rows.Reverse();
        // Ни один перемещённый элемент не совпадает с исходным снимком.
        f.rows[0].name = "B edited"; f.rows[0].hidden = 112;
        f.rows[1].name = "A edited"; f.rows[1].hidden = 111;
        var fields = Fields(baseline, f, "rows");
        Check(fields.Count == 1 && fields[0].PropertyPath == "rows" && string.IsNullOrEmpty(fields[0].Problem),
            "Перестановка с правками должна предлагать только перенос списка целиком.");
        f.SetRows(scene, asset, false);
        Undo.IncrementCurrentGroup();
        PlayModeChangeSession.ApplyChanges(fields);
        Check(fields[0].Applied && f.rows[0].name == "B edited" && f.rows[0].hidden == 112 &&
            f.rows[0].cells[0].reference == asset && f.rows[1].name == "A edited" &&
            f.rows[1].hidden == 111 && f.rows[1].cells[0].reference == scene,
            "Перенос перестановки с правками смешал элементы.");
        Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
        RowsEqual(f, scene, asset, false);
    }

    static void MissingReference(Stage053Fixture a, Stage053Fixture b, GameObject target)
    {
        a.visible = 3; b.sceneReference = null;
        var baseline = PlayModeChangeSession.CaptureBaseline();
        a.visible = 42; b.sceneReference = target;
        var changes = PlayModeChangeSession.Compare(baseline);
        var av = changes.Single(c => c.ComponentId == Id(a) && c.PropertyPath == "visible");
        var br = changes.Single(c => c.ComponentId == Id(b) && c.PropertyPath == "sceneReference");
        a.visible = 3; b.sceneReference = null;
        Object.DestroyImmediate(target);
        Undo.IncrementCurrentGroup(); PlayModeChangeSession.ApplyChanges(new[] { av, br });
        Check(a.visible == 3 && b.sceneReference == null && !av.Applied && !br.Applied,
            "Недоступная ссылка привела к частичному применению.");
    }

    static void ArrayConflict(Stage053Fixture f, Object scene, Object asset)
    {
        f.SetRows(scene, asset, false);
        var baseline = PlayModeChangeSession.CaptureBaseline();
        var cell = f.rows[0].cells[0]; cell.visible = 77; f.rows[0].cells[0] = cell;
        var fields = Fields(baseline, f, "rows");
        var selected = fields.Single(c => c.PropertyPath == "rows.Array.data[0].cells.Array.data[0].visible");
        f.SetRows(scene, asset, false);
        cell = f.rows[0].cells[0]; cell.hidden = 66; f.rows[0].cells[0] = cell;
        Undo.IncrementCurrentGroup(); PlayModeChangeSession.ApplyChanges(new[] { selected });
        Check(f.rows[0].cells[0].visible == 1 && f.rows[0].cells[0].hidden == 66 && !selected.Applied,
            "Конфликт соседнего скрытого поля массива был перезаписан.");
        f.SetRows(scene, asset, false);
    }

    static void Large(Stage053Fixture f)
    {
        var baseline = PlayModeChangeSession.CaptureBaseline();
        f.large[2049] = 123;
        var fields = Fields(baseline, f, "large");
        Check(fields.Any(c => !string.IsNullOrEmpty(c.Problem) || c.PropertyPath == "large.Array.data[2049]" ||
            c.PropertyPath == "large"), "Изменение большого массива исчезло без предупреждения.");
        f.large[2049] = 0;
    }

    static PlayModeValue TypesSnapshot(Stage053Fixture f)
    {
        using var so = new SerializedObject(f);
        return PlayModePropertyCodec.Capture(so.FindProperty("types"), obj => Id(obj));
    }

    static void SupportedTypes(Stage053Fixture f)
    {
        f.SetTypes(false);
        var baseline = PlayModeChangeSession.CaptureBaseline();
        f.SetTypes(true);
        var curve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(.5f, 4), new Keyframe(1, 1));
        AnimationUtility.SetKeyBroken(curve, 1, true);
        AnimationUtility.SetKeyLeftTangentMode(curve, 1, AnimationUtility.TangentMode.Linear);
        AnimationUtility.SetKeyRightTangentMode(curve, 1, AnimationUtility.TangentMode.Constant);
        f.types.curve = curve;
        var expected = TypesSnapshot(f);
        var fields = Topmost(Fields(baseline, f, "types"));
        Check(fields.Count > 10 && fields.All(c => string.IsNullOrEmpty(c.Problem)),
            "Поддерживаемые типы недоступны для переноса.");
        f.SetTypes(false);
        Undo.IncrementCurrentGroup(); PlayModeChangeSession.ApplyChanges(fields);
        Check(PlayModePropertyCodec.Equal(expected, TypesSnapshot(f)), "Поддерживаемые типы изменились при переносе.");
        Check(AnimationUtility.GetKeyBroken(f.types.curve, 1) &&
            AnimationUtility.GetKeyLeftTangentMode(f.types.curve, 1) == AnimationUtility.TangentMode.Linear &&
            AnimationUtility.GetKeyRightTangentMode(f.types.curve, 1) == AnimationUtility.TangentMode.Constant,
            "Режимы касательных кривой потеряны.");
        Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
        Check(f.types.signed == -1234567890123L && !f.types.flag && f.types.choice == Stage053Fixture.Choice.First,
            "Undo типов не восстановил исходные данные.");
        Undo.PerformRedo();
        Check(PlayModePropertyCodec.Equal(expected, TypesSnapshot(f)), "Redo типов не восстановил данные.");
    }

    static void Structural(string folder)
    {
        var rename = new GameObject("PM053 Rename");
        var active = new GameObject("PM053 Active");
        var add = new GameObject("PM053 Add");
        var move = new GameObject("PM053 Move");
        var source = rename.scene;
        Check(EditorSceneManager.SaveScene(source), "Не удалось сохранить структурную проверку.");
        var other = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        Check(EditorSceneManager.SaveScene(other, folder + "/Other.unity"), "Не удалось сохранить вторую сцену.");
        var baseline = PlayModeChangeSession.CaptureBaseline();
        rename.name = "PM053 Renamed"; active.SetActive(false);
        add.AddComponent<BoxCollider>();
        SceneManager.MoveGameObjectToScene(move, other);
        var created = new GameObject("PM053 Created");
        var changes = PlayModeChangeSession.Compare(baseline);
        foreach (var name in new[] { "PM053 Rename", "PM053 Active", "PM053 Add", "PM053 Move", "PM053 Created" })
            Check(changes.Any(c => (c.ObjectName ?? "").Contains(name) &&
                (c.PropertyPath ?? "").StartsWith("@", StringComparison.Ordinal) && !string.IsNullOrEmpty(c.Problem)),
                "Структурное изменение не показано: " + name);
        Object.DestroyImmediate(rename); Object.DestroyImmediate(active); Object.DestroyImmediate(add);
        Object.DestroyImmediate(move); Object.DestroyImmediate(created);
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Запускайте только в проверочном проекте RunityTemp.");
        string folder = "Assets/Stage053-" + Guid.NewGuid().ToString("N");
        string guid = AssetDatabase.CreateFolder("Assets", folder.Substring(7));
        Check(!string.IsNullOrEmpty(guid), "Не удалось создать папку проверки.");
        var failures = new List<string>();
        void Test(string name, Action action)
        {
            try { action(); Debug.Log("STAGE053 " + name + " PASS"); }
            catch (Exception e) { failures.Add(name + ": " + e); }
        }
        try
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var a = new GameObject("A").AddComponent<Stage053Fixture>();
            var b = new GameObject("B").AddComponent<Stage053Fixture>();
            var target = new GameObject("Target");
            var asset = new Texture2D(1, 1);
            AssetDatabase.CreateAsset(asset, folder + "/Texture.asset");
            Check(EditorSceneManager.SaveScene(scene, folder + "/Test.unity"), "Не удалось сохранить сцену.");
            Test("hidden-nested", () => HiddenAndNested(a, target, asset));
            Test("partial-conflict", () => PartialAndConflicts(a, b));
            Test("array-conflict", () => ArrayConflict(a, target, asset));
            Test("edited-permutation", () => EditedPermutation(a, target, asset));
            var missing = new GameObject("Temporary reference");
            Check(EditorSceneManager.SaveScene(scene), "Не удалось сохранить ссылку.");
            Test("missing-reference", () => MissingReference(a, b, missing));
            Test("supported-types", () => SupportedTypes(a));
            Test("large", () => Large(a));
            Test("structure", () => Structural(folder));
            if (failures.Count != 0) throw new Exception(string.Join("\n", failures));
            Debug.Log("STAGE053 EDIT PASS");
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.GUIDToAssetPath(guid) == folder) AssetDatabase.DeleteAsset(folder);
        }
    }
}
#endif
