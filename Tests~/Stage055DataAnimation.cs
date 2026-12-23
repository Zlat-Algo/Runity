#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Runity.GameData.Editor;
using UnityEditor;
using UnityEngine;

public static class Stage055DataAnimation
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static void Reject(Action operation)
    {
        try { operation(); }
        catch (IOException) { return; }
        throw new Exception("Операция должна остановиться при конфликте.");
    }

    static void InjectFailure(string method, РедактированиеКлипа doc, params object[] arguments)
    {
        var types = arguments.Select(a => a == null ? typeof(Action) : a.GetType()).ToArray();
        var info = typeof(РедактированиеКлипа).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic,
            null, types, null);
        Check(info != null, "Нет проверочного входа " + method);
        try { info.Invoke(doc, arguments); }
        catch (TargetInvocationException e) when (e.InnerException is InvalidOperationException) { return; }
        throw new Exception("Не сработал управляемый отказ.");
    }

    static void Data(string folder)
    {
        string path = folder + "/Sword.asset";
        var asset = (Stage042Fixture)GameDataStore.Create(typeof(Stage042Fixture), path);
        string disk = Path.GetFullPath(Path.Combine(Application.dataPath, "..", path));
        byte[] original = File.ReadAllBytes(disk);
        AssetDatabase.DisallowAutoRefresh();
        try
        {
            using (var so = new SerializedObject(asset))
            {
                so.FindProperty("price").intValue = 71;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(asset);
            File.AppendAllText(disk, "\n# external edit\n");
            byte[] external = File.ReadAllBytes(disk);
            Reject(() => GameDataStore.Duplicate(asset));
            Reject(() => GameDataStore.Rename(asset, "Other"));
            Reject(() => GameDataStore.SetValues(new[] { asset }, "price", 72));
            Check(File.ReadAllBytes(disk).SequenceEqual(external) && asset.price == 71,
                "Внешний файл или несохранённый объект затёрт.");
        }
        finally
        {
            File.WriteAllBytes(disk, original);
            AssetDatabase.AllowAutoRefresh();
        }
        string guid = AssetDatabase.AssetPathToGUID(path);
        Undo.IncrementCurrentGroup();
        GameDataStore.Rename(asset, "sword");
        string renamed = AssetDatabase.GetAssetPath(asset);
        Check(renamed == folder + "/sword.asset" && AssetDatabase.AssetPathToGUID(renamed) == guid,
            "Смена регистра потеряла GUID.");
        Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
        Check(AssetDatabase.AssetPathToGUID(path) == guid, "Undo смены регистра потерял GUID.");
        Undo.PerformRedo();
        Check(AssetDatabase.AssetPathToGUID(renamed) == guid, "Redo смены регистра потерял GUID.");

        Undo.IncrementCurrentGroup();
        string abandoned = folder + "/Abandoned.asset";
        GameDataStore.Create(typeof(Stage042Fixture), abandoned);
        string abandonedGuid = AssetDatabase.AssetPathToGUID(abandoned);
        Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
        string staged = Path.Combine(Application.dataPath, "..", "Library", "RunityGameDataUndo", abandonedGuid + ".asset");
        Check(File.Exists(staged) && File.Exists(staged + ".meta"), "Undo не сохранил файл для Redo.");
        Undo.IncrementCurrentGroup();
        GameDataStore.Create(typeof(Stage042Fixture), folder + "/Branch.asset");
        Check(!File.Exists(staged) && !File.Exists(staged + ".meta"), "Потерянная ветвь удерживает файл.");
        Undo.FlushUndoRecordObjects(); Undo.PerformUndo(); Undo.PerformRedo();
        Check(AssetDatabase.LoadMainAssetAtPath(folder + "/Branch.asset") != null, "Redo новой ветви не сработал.");

        Undo.IncrementCurrentGroup();
        string changed = folder + "/ChangedStage.asset";
        GameDataStore.Create(typeof(Stage042Fixture), changed);
        string changedGuid = AssetDatabase.AssetPathToGUID(changed);
        Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
        string stagedChanged = Path.Combine(Application.dataPath, "..", "Library", "RunityGameDataUndo", changedGuid + ".asset");
        byte[] stagedOriginal = File.ReadAllBytes(stagedChanged);
        File.AppendAllText(stagedChanged, "\n# external edit\n");
        byte[] stagedExternal = File.ReadAllBytes(stagedChanged);
        GameDataStore.Create(typeof(Stage042Fixture), folder + "/OtherBranch.asset");
        Check(File.Exists(stagedChanged) && File.ReadAllBytes(stagedChanged).SequenceEqual(stagedExternal),
            "Очистка удалила изменённый извне файл Undo.");
        File.WriteAllBytes(stagedChanged, stagedOriginal);
        GameDataStore.Create(typeof(Stage042Fixture), folder + "/CleanupBranch.asset");
        Check(!File.Exists(stagedChanged), "Не удалён подтверждённый файл потерянной ветви.");
    }

    static void Animation(string folder)
    {
        string path = folder + "/Source.anim";
        var binding = EditorCurveBinding.FloatCurve("Target", typeof(Transform), "m_LocalPosition.x");
        var muscle = EditorCurveBinding.FloatCurve("", typeof(Animator), ГуманоидныеКости.ИмяКривойМышцы(0));
        var clip = new AnimationClip { name = "Source", frameRate = 30 };
        AnimationUtility.SetEditorCurve(clip, binding, new AnimationCurve(new Keyframe(0, 0), new Keyframe(1, 1)));
        AssetDatabase.CreateAsset(clip, path); AssetDatabase.SaveAssetIfDirty(clip);
        using (var doc = new РедактированиеКлипа(clip))
        {
            var before = new float[HumanTrait.MuscleCount];
            var after = (float[])before.Clone(); after[0] = .5f;
            var goal = new НастройкиИКАнимации.Цель { конец = HumanBodyBones.RightHand, вес = 1,
                поворот = Quaternion.identity };
            doc.ЗаписатьПозу(15, after, before, goal);
            bool originalMuscleBinding = AnimationUtility.GetCurveBindings(clip).Contains(muscle);
            var originalMuscle = AnimationUtility.GetEditorCurve(clip, muscle);
            var originalKeys = originalMuscle?.keys;
            int originalIkCount = AssetDatabase.LoadAllAssetsAtPath(path).OfType<НастройкиИКАнимации>().Count();
            var curve = AnimationUtility.GetEditorCurve(doc.Клип, muscle);
            Check(curve != null && Mathf.Abs(curve.Evaluate(0)) < .001f && Mathf.Abs(curve.Evaluate(1)) < .001f &&
                Mathf.Abs(curve.Evaluate(.5f) - .5f) < .001f, "Разреженная кривая изменила границы клипа.");
            string disk = Path.GetFullPath(Path.Combine(Application.dataPath, "..", path));
            byte[] original = File.ReadAllBytes(disk);
            Action fail = () => throw new InvalidOperationException("Проверочный отказ");
            InjectFailure("СохранитьВИсходный", doc, fail);
            Check(File.ReadAllBytes(disk).SequenceEqual(original), "Отказ изменил исходный файл.");
            clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            int restoredIkCount = AssetDatabase.LoadAllAssetsAtPath(path).OfType<НастройкиИКАнимации>().Count();
            Check(restoredIkCount == originalIkCount, "Отказ оставил IK: " + restoredIkCount + ", было " + originalIkCount);
            bool restoredMuscleBinding = AnimationUtility.GetCurveBindings(clip).Contains(muscle);
            var restoredKeys = AnimationUtility.GetEditorCurve(clip, muscle)?.keys;
            Check(restoredMuscleBinding == originalMuscleBinding &&
                (originalKeys == null ? restoredKeys == null : restoredKeys != null && originalKeys.SequenceEqual(restoredKeys)),
                "Отказ изменил кривую мышцы. Привязка " + originalMuscleBinding + " → " + restoredMuscleBinding +
                ", ключей " + (originalKeys?.Length ?? -1) + " → " + (restoredKeys?.Length ?? -1));
            string copy = folder + "/Failed.anim";
            InjectFailure("СохранитьКак", doc, copy, fail);
            Check(!File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", copy))) &&
                AssetDatabase.LoadMainAssetAtPath(copy) == null, "Отказ оставил новый файл.");
        }
        string successPath = folder + "/Success.anim";
        Check(AssetDatabase.CopyAsset(path, successPath), "Не создана копия для успешного сохранения.");
        using (var doc = new РедактированиеКлипа(AssetDatabase.LoadAssetAtPath<AnimationClip>(successPath)))
        {
            var before = new float[HumanTrait.MuscleCount];
            var after = (float[])before.Clone(); after[0] = .5f;
            doc.ЗаписатьПозу(15, after, before, new НастройкиИКАнимации.Цель {
                конец = HumanBodyBones.RightHand, вес = 1, поворот = Quaternion.identity });
            doc.СохранитьВИсходный();
            Check(AssetDatabase.LoadAllAssetsAtPath(successPath).OfType<НастройкиИКАнимации>().Count() == 1,
                "Успешное сохранение не создало IK.");
            string copy = folder + "/SuccessCopy.anim";
            Check(doc.СохранитьКак(copy) != null &&
                AssetDatabase.LoadAllAssetsAtPath(copy).OfType<НастройкиИКАнимации>().Count() == 1,
                "Не удалось сохранить копию с IK.");
            foreach (string savedPath in new[] { successPath, copy })
            {
                AssetDatabase.ImportAsset(savedPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var savedClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(savedPath);
                var savedIk = AssetDatabase.LoadAllAssetsAtPath(savedPath).OfType<НастройкиИКАнимации>().Single();
                var savedCurve = AnimationUtility.GetEditorCurve(savedClip, muscle);
                Check(savedCurve != null && Mathf.Abs(savedCurve.Evaluate(.5f) - .5f) < .001f &&
                    savedIk.ключи.Any(k => k.кадр == 15 && k.цели.Any(g => g.конец == HumanBodyBones.RightHand && g.вес == 1)),
                    "Кривая или IK потеряны после повторного импорта " + savedPath);
            }
        }
        clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        using (var doc = new РедактированиеКлипа(clip))
        {
            AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0, 1, 42));
            EditorUtility.SetDirty(clip); AssetDatabase.SaveAssetIfDirty(clip);
            Reject(() => doc.СохранитьВИсходный());
            Check(Mathf.Abs(AnimationUtility.GetEditorCurve(clip, binding).Evaluate(.5f) - 42) < .001f,
                "Внешняя правка клипа потеряна.");
            Check(doc.СохранитьКак(folder + "/ConflictCopy.anim") != null, "Не удалось сохранить копию.");
        }

        string racePath = folder + "/Race.anim", externalPath = folder + "/External.anim";
        Check(AssetDatabase.CopyAsset(path, racePath) && AssetDatabase.CopyAsset(path, externalPath), "Копии для проверки гонки.");
        var externalClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(externalPath);
        AnimationUtility.SetEditorCurve(externalClip, binding, AnimationCurve.Constant(0, 1, 84));
        EditorUtility.SetDirty(externalClip); AssetDatabase.SaveAssetIfDirty(externalClip);
        string raceDisk = Path.GetFullPath(Path.Combine(Application.dataPath, "..", racePath));
        string externalDisk = Path.GetFullPath(Path.Combine(Application.dataPath, "..", externalPath));
        byte[] externalBytes = File.ReadAllBytes(externalDisk);
        using (var doc = new РедактированиеКлипа(AssetDatabase.LoadAssetAtPath<AnimationClip>(racePath)))
        {
            var before = new float[HumanTrait.MuscleCount];
            var after = (float[])before.Clone(); after[0] = .25f;
            doc.ЗаписатьПозу(15, after, before, new НастройкиИКАнимации.Цель
                { конец = HumanBodyBones.RightHand, вес = 1, поворот = Quaternion.identity });
            // Имитируем изменение диска внутри непрозрачного вызова без исключения.
            Action race = () => File.WriteAllBytes(raceDisk, externalBytes);
            var method = typeof(РедактированиеКлипа).GetMethod("СохранитьВИсходный", BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(Action) }, null);
            bool rejected = false;
            try { method.Invoke(doc, new object[] { race }); }
            catch (TargetInvocationException e) when (e.InnerException is AggregateException) { rejected = true; }
            Check(rejected && File.ReadAllBytes(raceDisk).SequenceEqual(externalBytes),
                "Откат затёр внешнюю версию файла.");
            string copyPath = folder + "/RaceCopy.anim";
            string copyDisk = Path.GetFullPath(Path.Combine(Application.dataPath, "..", copyPath));
            Action copyRace = () => File.WriteAllBytes(copyDisk, externalBytes);
            var saveAs = typeof(РедактированиеКлипа).GetMethod("СохранитьКак", BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(string), typeof(Action) }, null);
            rejected = false;
            try { saveAs.Invoke(doc, new object[] { copyPath, copyRace }); }
            catch (TargetInvocationException e) when (e.InnerException is IOException) { rejected = true; }
            Check(rejected && File.ReadAllBytes(copyDisk).SequenceEqual(externalBytes),
                "Сохранение копии затёрло внешнюю версию файла.");
        }
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Запускайте только в изолированном проекте RunityTemp.");
        string folder = "Assets/Stage055-" + Guid.NewGuid().ToString("N");
        Check(!string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets", folder.Substring(7))), "Не создана папка.");
        try { Data(folder); Animation(folder); }
        finally { AssetDatabase.DeleteAsset(folder); }
    }
}
#endif
