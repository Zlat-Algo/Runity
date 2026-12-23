#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

// Copy to Assets/Editor in an isolated verification project.
public static class AuditAnimatorRegressions
{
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
        if (curve == null || Mathf.Abs(curve.Evaluate(0) - before[0]) > .0001f ||
            Mathf.Abs(curve.Evaluate(1) - before[0]) > .0001f)
            throw new Exception("A newly created muscle curve changes the pose outside the edited frame.");
    }
}
#endif
