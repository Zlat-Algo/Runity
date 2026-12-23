#if UNITY_EDITOR
using System;
using System.Linq;
using Runity.PlayModeChanges.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Проверки идентичности managed-ссылок и отката побочных изменений.</summary>
public static class Stage053SafetyChecks
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static string Id(Object obj) => GlobalObjectId.GetGlobalObjectIdSlow(obj).ToString();

    static long ManagedId(Stage053ManagedFixture fixture, string path)
    {
        using var so = new SerializedObject(fixture);
        var property = so.FindProperty(path);
        Check(property != null && property.propertyType == SerializedPropertyType.ManagedReference,
            "Не найдена managed-ссылка: " + path);
        return property.managedReferenceId;
    }

    static PlayModeChange Field(PlayModeBaseline baseline, Stage053ManagedFixture fixture, string path)
    {
        var matches = PlayModeChangeSession.Compare(baseline)
            .Where(c => c.ComponentId == Id(fixture) && c.PropertyPath == path).ToArray();
        Check(matches.Length == 1, "Не найдено единственное изменение: " + path);
        return matches[0];
    }

    static void Leaf(Stage053ManagedFixture fixture)
    {
        long id = ManagedId(fixture, "first");
        Check(id >= 0, "Unity не присвоила managed-ссылке идентификатор.");
        var baseline = PlayModeChangeSession.CaptureBaseline();
        fixture.first.value = 42;
        var change = Field(baseline, fixture, "first.value");
        Check(string.IsNullOrEmpty(change.Problem), "Изменение поля managed-ссылки недоступно.");
        fixture.first.value = 2;
        Undo.IncrementCurrentGroup();
        PlayModeChangeSession.ApplyChanges(new[] { change });
        Check(change.Applied && fixture.first.value == 42 && fixture.first.hidden == 7 &&
            fixture.second.value == 3 && ManagedId(fixture, "first") == id,
            "Перенос поля изменил идентичность или соседние данные.");
        Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
        Check(fixture.first.value == 2 && ManagedId(fixture, "first") == id, "Undo managed-поля не сработал.");
        Undo.PerformRedo();
        Check(fixture.first.value == 42 && ManagedId(fixture, "first") == id, "Redo managed-поля не сработал.");
    }

    static void Replacement(Stage053ManagedFixture fixture)
    {
        var original = fixture.first;
        long id = ManagedId(fixture, "first");
        Check(id >= 0, "Исходная managed-ссылка не получила ID.");
        var baseline = PlayModeChangeSession.CaptureBaseline();
        fixture.first = new Stage053ManagedFixture.Item { value = 42, hidden = 99 };
        var change = Field(baseline, fixture, "first");
        Check(!string.IsNullOrEmpty(change.Problem), "Замена managed-ссылки того же типа доступна для переноса.");
        fixture.first = original;
        // Unity может выдать новый ID при повторном присвоении исходного экземпляра.
        long restoredId = ManagedId(fixture, "first");
        Undo.IncrementCurrentGroup();
        PlayModeChangeSession.ApplyChanges(new[] { change });
        Check(!change.Applied && ReferenceEquals(fixture.first, original) && fixture.first.value == 2 &&
            fixture.first.hidden == 7 && ManagedId(fixture, "first") == restoredId,
            "Замена ссылки частично изменила исходный объект.");
    }

    static void Reorder(Stage053ManagedFixture fixture)
    {
        var first = fixture.items[0]; var second = fixture.items[1];
        long a = ManagedId(fixture, "items.Array.data[0]");
        long b = ManagedId(fixture, "items.Array.data[1]");
        Check(a >= 0 && b >= 0 && a != b, "Элементы списка не получили разные managed ID.");
        var baseline = PlayModeChangeSession.CaptureBaseline();
        fixture.items.Reverse();
        var changes = PlayModeChangeSession.Compare(baseline).Where(c => c.ComponentId == Id(fixture) &&
            (c.PropertyPath == "items" || c.PropertyPath.StartsWith("items.", StringComparison.Ordinal))).ToArray();
        Check(changes.Length > 0 && changes.All(c => !string.IsNullOrEmpty(c.Problem)),
            "Перестановка managed-ссылок не показана как недоступная.");
        fixture.items.Reverse();
        Undo.IncrementCurrentGroup();
        PlayModeChangeSession.ApplyChanges(changes);
        Check(changes.All(c => !c.Applied) && ReferenceEquals(fixture.items[0], first) &&
            ReferenceEquals(fixture.items[1], second) && ManagedId(fixture, "items.Array.data[0]") == a &&
            ManagedId(fixture, "items.Array.data[1]") == b, "Перестановка изменила идентичность ссылок.");
    }

    static void Shared(Stage053ManagedFixture fixture)
    {
        Check(ReferenceEquals(fixture.first, fixture.second), "Общие ссылки не созданы.");
        long id = ManagedId(fixture, "first");
        Check(id >= 0 && ManagedId(fixture, "second") == id, "Unity не сохранила общий managed ID.");
        var baseline = PlayModeChangeSession.CaptureBaseline();
        fixture.first.value = 42;
        var change = Field(baseline, fixture, "first.value");
        Check(!string.IsNullOrEmpty(change.Problem), "Изменение через общую ссылку доступно для переноса.");
        fixture.first.value = 2;
        Undo.IncrementCurrentGroup();
        PlayModeChangeSession.ApplyChanges(new[] { change });
        Check(!change.Applied && ReferenceEquals(fixture.first, fixture.second) && fixture.first.value == 2 &&
            ManagedId(fixture, "first") == id && ManagedId(fixture, "second") == id,
            "Перенос через общую ссылку изменил связанные поля.");
    }

    static void Validation(Stage053ManagedFixture fixture)
    {
        var baseline = PlayModeChangeSession.CaptureBaseline();
        fixture.trigger = 42;
        var change = Field(baseline, fixture, "trigger");
        fixture.trigger = 3;
        Stage053ManagedFixture.ValidationHits = 0;
        Stage053ManagedFixture.InjectValidation = true;
        try
        {
            Undo.IncrementCurrentGroup();
            PlayModeChangeSession.ApplyChanges(new[] { change });
        }
        finally { Stage053ManagedFixture.InjectValidation = false; }
        Check(Stage053ManagedFixture.ValidationHits > 0, "Unity не вызвала OnValidate при записи SerializedObject.");
        Check(!change.Applied && fixture.trigger == 3 && fixture.untouched == 7,
            "Побочное изменение OnValidate не было отменено.");
    }

    static void OtherObjectsValidation(Stage053ManagedFixture fixture, Stage053ManagedFixture target)
    {
        var baseline = PlayModeChangeSession.CaptureBaseline();
        fixture.trigger = 42;
        var change = Field(baseline, fixture, "trigger");
        fixture.trigger = 3;
        string name = target.gameObject.name;
        Stage053ManagedFixture.ValidationTarget = target;
        Stage053ManagedFixture.ValidationHits = 0;
        Stage053ManagedFixture.InjectValidation = true;
        string result;
        try
        {
            Undo.IncrementCurrentGroup();
            result = PlayModeChangeSession.ApplyChanges(new[] { change });
        }
        finally
        {
            Stage053ManagedFixture.InjectValidation = false;
            Stage053ManagedFixture.ValidationTarget = null;
        }
        Check(Stage053ManagedFixture.ValidationHits > 0 && !change.Applied && result.Contains("другой объект"),
            "Изменение невыбранного объекта не обнаружено: " + result);
        Check(fixture.trigger == 3 && fixture.untouched == 7 && target.untouched == 7 &&
            target.gameObject.name == name && target.gameObject.activeSelf,
            "Undo не восстановил изменения другого объекта сцены.");
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Запускайте только в проверочном проекте RunityTemp.");
        string folder = "Assets/Stage053Safety-" + Guid.NewGuid().ToString("N");
        string guid = AssetDatabase.CreateFolder("Assets", folder.Substring(7));
        Check(!string.IsNullOrEmpty(guid), "Не удалось создать папку проверки.");
        try
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Stage053ManagedFixture Make(string name) => new GameObject(name).AddComponent<Stage053ManagedFixture>();
            var leaf = Make("Leaf"); var replacement = Make("Replacement"); var reorder = Make("Reorder");
            var shared = Make("Shared"); var validation = Make("Validation");
            shared.second = shared.first;
            Check(EditorSceneManager.SaveScene(scene, folder + "/Safety.unity"), "Не удалось сохранить сцену проверки.");
            var validationTarget = Make("ValidationTarget");
            Check(EditorSceneManager.SaveScene(scene), "Не удалось сохранить объект проверки.");
            Leaf(leaf); Replacement(replacement); Reorder(reorder); Shared(shared); Validation(validation);
            OtherObjectsValidation(validation, validationTarget);
            Debug.Log("STAGE053 SAFETY PASS");
        }
        finally
        {
            Stage053ManagedFixture.InjectValidation = false;
            Stage053ManagedFixture.ValidationTarget = null;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.GUIDToAssetPath(guid) == folder) AssetDatabase.DeleteAsset(folder);
        }
    }
}
#endif
