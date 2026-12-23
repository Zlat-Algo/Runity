#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Copy to Assets/Editor in an isolated verification project.
public static class AuditAnimatorRegressions
{
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    // Exercise workspace commands without showing a window or rendering a model.
    // The preview and docking checks run separately in the graphical editor.
    public static void WorkspaceCommands()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new Exception("Run only in an isolated batch verification project under RunityTemp.");
        var type = typeof(РедакторАнимацийГуманоидов);
        var window = ScriptableObject.CreateInstance<РедакторАнимацийГуманоидов>();
        void Set(string field, object value) => type.GetField(field, Fields).SetValue(window, value);
        object Get(string field) => type.GetField(field, Fields).GetValue(window);
        void Call(string method, params object[] args) => type.GetMethod(method, Fields).Invoke(window, args);
        void Check(bool ok, string detail) { if (!ok) throw new Exception(detail); }
        try
        {
            Call("ВыбратьЧасть", 4);
            var mode = type.GetField("режим", Fields);
            var joint = Enum.Parse(mode.FieldType, "Сустав");
            mode.SetValue(window, joint);
            Call("ВыбратьЧасть", 3);
            Check(mode.GetValue(window).Equals(joint), "Joint mode on another limb");
            Call("ВыбратьЧасть", 2);
            Check(!mode.GetValue(window).Equals(joint), "Joint mode on head");
            var doc = new РедактированиеКлипа(null);
            Set("документ", doc);
            var pose = new float[HumanTrait.MuscleCount];
            doc.ЗаписатьПозу(0, pose);
            pose[0] = .25f;
            doc.ЗаписатьПозу(30, pose);
            Set("выбранный", 0);
            Call("Копировать");
            Call("Перейти", 12);
            Call("Вставить");
            Check(doc.КлючевыеКадры().Contains(12), "Paste key");
            Call("Отмена", false);
            Check(!doc.КлючевыеКадры().Contains(12), "Undo paste");
            Call("Перейти", 0);
            int version = doc.Версия, prompts = 0;
            Set("подтверждениеВставки", new Func<string, string, bool>((a, b) => { prompts++; return false; }));
            Call("Вставить");
            Check(prompts == 1 && doc.Версия == version, "Cancel overwrite");
            Set("подтверждениеВставки", new Func<string, string, bool>((a, b) => true));
            Call("Вставить");
            Check(doc.Версия != version, "Overwrite key");
            Call("Отмена", false);
            Check(doc.Версия == version, "Undo overwrite");
        }
        finally
        {
            window.DiscardChanges();
            UnityEngine.Object.DestroyImmediate(window);
        }
    }

    public static void SparseMuscleCurve()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new Exception("Run only in an isolated batch verification project under RunityTemp.");
        using var document = new РедактированиеКлипа(null);
        document.Клип.frameRate = 30;
        var other = EditorCurveBinding.FloatCurve("Target", typeof(Transform), "m_LocalPosition.x");
        AnimationUtility.SetEditorCurve(document.Клип, other,
            new AnimationCurve(new Keyframe(0, 0), new Keyframe(1, 1)));
        var before = new float[HumanTrait.MuscleCount];
        var after = (float[])before.Clone();
        after[0] = .5f;
        document.ЗаписатьПозу(15, after, before);
        var binding = EditorCurveBinding.FloatCurve("", typeof(Animator), ГуманоидныеКости.ИмяКривойМышцы(0));
        var curve = AnimationUtility.GetEditorCurve(document.Клип, binding);
        if (curve == null || Mathf.Abs(curve.Evaluate(.5f) - after[0]) > .0001f ||
            Mathf.Abs(curve.Evaluate(0) - before[0]) > .0001f ||
            Mathf.Abs(curve.Evaluate(1) - before[0]) > .0001f)
            throw new Exception("A newly created muscle curve changes the pose outside the edited frame.");
    }
}
#endif
