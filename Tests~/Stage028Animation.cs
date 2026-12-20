#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Скопировать в Assets/Editor отдельного проверочного проекта под RunityTemp.
public static class Stage028Animation
{
    const string Folder = "Assets/Stage028AnimationTest";
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static void Check(bool ok, string text) { if (!ok) throw new Exception(text); }
    static object Call(Type t, object obj, string name, params object[] args) => t.GetMethod(name, Flags).Invoke(obj, args);
    static EditorCurveBinding Binding(string name) => EditorCurveBinding.FloatCurve("", typeof(Animator), name);
    static float Value(AnimationClip clip, string name, float time) =>
        AnimationUtility.GetEditorCurve(clip, Binding(name)).Evaluate(time);
    static bool Near(float a, float b) => a.Equals(b) || Mathf.Abs(a - b) < .0001f;
    static void Root(AnimationClip clip)
    {
        string[] names = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
        float[] start = { 0, 1, 0, 0, 0, 0, 1 }, end = { 2, 1, 3, 0, 0, 0, 1 };
        for (int i = 0; i < names.Length; i++)
            AnimationUtility.SetEditorCurve(clip, Binding(names[i]), AnimationCurve.Linear(0, start[i], 1, end[i]));
    }
    static void Extras(AnimationClip clip)
    {
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("Prop", typeof(Transform), "m_LocalPosition.x"),
            AnimationCurve.Linear(0, 2, 1, 5));
        var material = Resources.Load<Material>("Runity/Ткань");
        Check(material != null, "Материал");
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("Prop", typeof(MeshRenderer), "m_Materials.Array.data[0]"),
            new[] { new ObjectReferenceKeyframe { time = 0, value = material }, new ObjectReferenceKeyframe { time = 1, value = material } });
        AnimationUtility.SetAnimationEvents(clip, new[] { new AnimationEvent { time = .25f, functionName = "Marker",
            stringParameter = "Событие", intParameter = 7, objectReferenceParameter = material } });
        var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = true; settings.cycleOffset = .2f;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
    }
    static void CheckExtras(AnimationClip clip)
    {
        Check(Mathf.Abs(Value(clip, "RootT.x", .5f) - 1) < .001f, "Движение корня");
        var b = EditorCurveBinding.FloatCurve("Prop", typeof(Transform), "m_LocalPosition.x");
        Check(Mathf.Abs(AnimationUtility.GetEditorCurve(clip, b).Evaluate(.5f) - 3.5f) < .001f, "Дополнительная кривая");
        var r = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single();
        Check(AnimationUtility.GetObjectReferenceCurve(clip, r).Length == 2, "Ссылки на объекты");
        var e = AnimationUtility.GetAnimationEvents(clip);
        Check(e.Length == 1 && e[0].functionName == "Marker" && e[0].stringParameter == "Событие" &&
            e[0].intParameter == 7 && e[0].objectReferenceParameter != null && Mathf.Abs(e[0].time - .25f) < .001f, "События");
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        Check(settings.loopTime && Mathf.Abs(settings.cycleOffset - .2f) < .001f, "Настройки клипа");
    }
    static void Compare(AnimationClip expected, AnimationClip actual, string skip = null)
    {
        var a = AnimationUtility.GetCurveBindings(expected);
        var b = AnimationUtility.GetCurveBindings(actual);
        Check(a.Length == b.Length && a.All(b.Contains), "Набор кривых");
        foreach (var binding in a)
        {
            if (binding.type == typeof(Animator) && binding.path == "" && binding.propertyName == skip) continue;
            var x = AnimationUtility.GetEditorCurve(expected, binding).keys;
            var y = AnimationUtility.GetEditorCurve(actual, binding).keys;
            Check(x.Length == y.Length && x.Zip(y, (u,v) => Near(u.time,v.time) && Near(u.value,v.value) &&
                Near(u.inTangent,v.inTangent) && Near(u.outTangent,v.outTangent) && u.weightedMode == v.weightedMode &&
                Near(u.inWeight,v.inWeight) && Near(u.outWeight,v.outWeight)).All(same => same), "Кривая " + binding.propertyName);
        }
        var refs = AnimationUtility.GetObjectReferenceCurveBindings(expected);
        Check(refs.Length == AnimationUtility.GetObjectReferenceCurveBindings(actual).Length, "Число ссылок");
        foreach (var binding in refs)
        {
            var x = AnimationUtility.GetObjectReferenceCurve(expected, binding);
            var y = AnimationUtility.GetObjectReferenceCurve(actual, binding);
            Check(x.Length == y.Length && x.Zip(y, (u,v) => u.value == v.value && Mathf.Abs(u.time-v.time) < .0001f).All(z=>z), "Ссылки");
        }
        var e = AnimationUtility.GetAnimationEvents(expected); var f = AnimationUtility.GetAnimationEvents(actual);
        Check(e.Length == f.Length && e.Zip(f, (u,v) => u.functionName == v.functionName &&
            u.stringParameter == v.stringParameter && u.intParameter == v.intParameter && Near(u.floatParameter,v.floatParameter) &&
            u.messageOptions == v.messageOptions &&
            u.objectReferenceParameter == v.objectReferenceParameter && Mathf.Abs(u.time-v.time) < .0001f).All(z=>z), "События копии");
        var s1 = AnimationUtility.GetAnimationClipSettings(expected); var s2 = AnimationUtility.GetAnimationClipSettings(actual);
        Check(s1.loopTime == s2.loopTime && s1.mirror == s2.mirror && s1.loopBlendPositionXZ == s2.loopBlendPositionXZ &&
            s1.loopBlendPositionY == s2.loopBlendPositionY && s1.loopBlendOrientation == s2.loopBlendOrientation &&
            Mathf.Abs(s1.cycleOffset-s2.cycleOffset) < .0001f, "Настройки копии");
    }
    static void BundledClips()
    {
        string[] paths = AssetDatabase.GetAllAssetPaths().Where(p => p.Contains("/Runtime/Персонажи/") &&
            p.EndsWith(".anim", StringComparison.OrdinalIgnoreCase)).OrderBy(p=>p, StringComparer.Ordinal).ToArray();
        Check(paths.Length == 481, "Число готовых клипов");
        int checkedCount = 0;
        for (int j = 0; j < paths.Length; j += 19)
        {
            var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(paths[j]);
            if (source == null || !source.humanMotion) continue;
            using (var doc = new РедактированиеКлипа(source))
            {
                Compare(source, doc.Клип);
                var bindings = AnimationUtility.GetCurveBindings(source);
                int muscle = Enumerable.Range(0, HumanTrait.MuscleCount).FirstOrDefault(i =>
                    bindings.Any(b => b.type == typeof(Animator) && b.path == "" &&
                        b.propertyName == ГуманоидныеКости.ИмяКривойМышцы(i)));
                string name = ГуманоидныеКости.ИмяКривойМышцы(muscle);
                float[] before = new float[HumanTrait.MuscleCount], after = new float[HumanTrait.MuscleCount];
                after[muscle] = .25f;
                doc.ЗаписатьПозу(Mathf.Max(1, doc.Кадр(source.length / 2)), after, before);
                Compare(source, doc.Клип, name);
                checkedCount++;
            }
        }
        Check(checkedCount >= 10, "Выборка готовых клипов " + checkedCount);
    }
    static void Document()
    {
        float[] a = new float[HumanTrait.MuscleCount], b = new float[HumanTrait.MuscleCount];
        b[39] = .5f;
        var source = ГуманоидныеКлипы.СоздатьИзМышц("Исходный", 30, new[] { 0f, 1f }, new[] { a, b });
        Root(source); Extras(source);
        string path = Folder + "/Исходный.anim";
        AssetDatabase.CreateAsset(source, path); AssetDatabase.SaveAssetIfDirty(source);
        string guid = AssetDatabase.AssetPathToGUID(path);
        using (var doc = new РедактированиеКлипа(source))
        {
            CheckExtras(doc.Клип);
            float[] edit = (float[])a.Clone(), before = (float[])a.Clone(); edit[39] = .3f;
            var goal = new НастройкиИКАнимации.Цель { конец = HumanBodyBones.RightHand, положение = new Vector3(1,2,3),
                подсказка = Vector3.up, поворот = Quaternion.identity, вес = 1 };
            doc.ЗаписатьПозу(0, edit, before, goal);
            Check(doc.Изменён && doc.МожноОтменить && doc.ИК.ключи.Count == 1, "Запись ключа");
            CheckExtras(doc.Клип); CheckExtras(source);
            Check(Mathf.Abs(Value(source, ГуманоидныеКости.ИмяКривойМышцы(39), 0)) < .001f, "Исходник изменён");
            doc.Отменить(); Check(!doc.Изменён && doc.ИК.ключи.Count == 0 && doc.МожноПовторить, "Отмена");
            doc.Повторить(); Check(doc.Изменён && doc.ИК.ключи.Count == 1, "Повтор");
            Check(doc.ПеренестиКадр(0, 15, true), "Копирование");
            Check(doc.ИК.ключи.Any(k => k.кадр == 15), "Копия IK");
            Check(doc.ПеренестиКадр(15, 30, false), "Обмен занятых кадров");
            Check(doc.ИК.ключи.Any(k => k.кадр == 30), "Перемещение IK");
            Check(doc.УдалитьКадр(30) && !doc.ИК.ключи.Any(k => k.кадр == 30), "Удаление");
            doc.Отменить(); Check(doc.ИК.ключи.Any(k => k.кадр == 30), "Отмена удаления");
            var buffer = doc.КопироватьКадр(0);
            Check(buffer != null && doc.УдалитьКадр(0) && doc.ВставитьКадр(buffer, 45), "Независимый буфер");
            Check(doc.ИК.ключи.Any(k => k.кадр == 45), "Вставка IK из буфера");
            doc.Отменить(); doc.Отменить();
            var saved = doc.СохранитьКак(Folder + "/Копия.anim");
            Check(!doc.Изменён && AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(saved))
                .OfType<НастройкиИКАнимации>().Single().ключи.Count == 2, "IK внутри клипа");
            CheckExtras(source);
            doc.ЗаписатьПозу(0, a, edit);
            var expected = Object.Instantiate(doc.Клип);
            try { doc.СохранитьВИсходный(); Compare(expected, saved); }
            finally { Object.DestroyImmediate(expected); }
            Check(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(saved)) != guid, "GUID копии");
            Check(AssetDatabase.AssetPathToGUID(path) == guid, "GUID исходника");
        }
        AssetDatabase.ImportAsset(Folder + "/Копия.anim", ImportAssetOptions.ForceUpdate);
        var reopened = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/Копия.anim");
        using (var doc = new РедактированиеКлипа(reopened))
            Check(doc.ИК.ключи.Count == 2, "Повторная загрузка IK");
    }

    static void Models()
    {
        string[] paths = AssetDatabase.GetAllAssetPaths().Where(p => p.Contains("/Runtime/Персонажи/") &&
            p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).ToArray();
        Check(paths.Length == 7, "Число моделей");
        var values = Enumerable.Range(0, HumanTrait.MuscleCount).Select(i => (i % 2 == 0 ? 1 : -1) * (.1f + i * .003f)).ToArray();
        var clip = ГуманоидныеКлипы.СоздатьИзМышц("Тест", 30, new[] { 0f, 1f }, new[] { values, values });
        Root(clip);
        var mirrored = Object.Instantiate(clip);
        var settings = AnimationUtility.GetAnimationClipSettings(mirrored); settings.mirror = true;
        AnimationUtility.SetAnimationClipSettings(mirrored, settings);
        Type type = typeof(ГуманоидныеКлипы).Assembly.GetType("ПредпросмотрПозы");
        try
        {
            foreach (string path in paths)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                try
                {
                    instance.transform.SetPositionAndRotation(new Vector3(3, 2, -4), Quaternion.Euler(7, 37, -3));
                    instance.transform.localScale *= 1.15f;
                    var animator = instance.GetComponentInChildren<Animator>(true);
                    Check(animator != null && animator.avatar.isHuman, "Аватар " + path);
                    var materials = instance.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                        .Where(m => m != null).Distinct().ToDictionary(m => m, m => EditorJsonUtility.ToJson(m));
                    var preview = (IDisposable)Activator.CreateInstance(type, animator, 2f);
                    try
                    {
                        Call(type, preview, "УстановитьКлип", clip); Call(type, preview, "Сэмплировать", .3f);
                        var original = (float[])Call(type, preview, "Мышцы");
                        Call(type, preview, "УстановитьКлип", mirrored); Call(type, preview, "Сэмплировать", .3f);
                        var native = (float[])Call(type, preview, "Мышцы");
                        var result = РедактированиеКлипа.Зеркало(original);
                        var errors = result.Zip(native, (x, y) => Mathf.Abs(x-y)).ToArray();
                        float error = errors.Average();
                        Debug.Log("Stage028 зеркало " + path + " средняя=" + error + " максимум=" + errors.Max());
                        Check(error < .04f && errors.Max() < .18f, "Зеркало " + path + " ошибка " + error);
                        var twice = РедактированиеКлипа.Зеркало(result);
                        Check(twice.Zip(original, (x,y) => Mathf.Abs(x-y)).Max() < .0001f, "Двойное зеркало");
                        Call(type, preview, "УстановитьКлип", clip); Call(type, preview, "Сэмплировать", .3f);
                        var hips = (Transform)Call(type, preview, "Кость", HumanBodyBones.Hips);
                        var hand = (Transform)Call(type, preview, "Кость", HumanBodyBones.RightHand);
                        var upper = (Transform)Call(type, preview, "Кость", HumanBodyBones.RightUpperArm);
                        var lower = (Transform)Call(type, preview, "Кость", HumanBodyBones.RightLowerArm);
                        Check(hips != null && hand != null && ГуманоиднаяИК.Решить(upper, lower, hand,
                            Vector3.Lerp(hand.position, upper.position, .15f), lower.position + Vector3.forward, hand.rotation), "IK " + path);
                        Check(((float[])Call(type, preview, "Мышцы")).All(x => !float.IsNaN(x)), "Поза " + path);
                        foreach (var chain in new[]
                        {
                            (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand),
                            (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand),
                            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot),
                            (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot)
                        })
                        {
                            Call(type, preview, "Сэмплировать", .3f);
                            var start = (Transform)Call(type, preview, "Кость", chain.Item1);
                            var mid = (Transform)Call(type, preview, "Кость", chain.Item2);
                            var end = (Transform)Call(type, preview, "Кость", chain.Item3);
                            var initial = (HumanPose)Call(type, preview, "ПолнаяПоза");
                            Check(ГуманоиднаяИК.Решить(start, mid, end, Vector3.Lerp(end.position, start.position, .1f),
                                mid.position + animator.transform.forward * .15f, end.rotation), "Цепочка " + path);
                            Vector3 wanted = end.position;
                            var solved = (HumanPose)Call(type, preview, "ПолнаяПоза");
                            using (var doc = new РедактированиеКлипа(clip))
                            {
                                doc.ЗаписатьПозу(9, solved.muscles, initial.muscles);
                                Call(type, preview, "УстановитьКлип", doc.Клип);
                                Call(type, preview, "Сэмплировать", .3f);
                                float distance = Vector3.Distance(end.position, wanted) / animator.humanScale;
                                Debug.Log("Stage028 IK " + path + " " + chain.Item3 + " ошибка=" + distance);
                                Check(distance < .06f, "Запекание IK " + path + " " + chain.Item3 + " " + distance);
                                Call(type, preview, "УстановитьКлип", clip);
                            }
                        }
                        if (path == paths[0])
                        {
                            Call(type, preview, "Сэмплировать", .3f);
                            var before = (HumanPose)Call(type, preview, "ПолнаяПоза");
                            var root = (Transform)type.GetProperty("Корень").GetValue(preview);
                            float scale = (float)type.GetProperty("МасштабЧеловека").GetValue(preview);
                            Vector3 basePos = Quaternion.Inverse(root.rotation) * (before.bodyPosition - root.position / scale);
                            Quaternion baseRot = Quaternion.Inverse(root.rotation) * before.bodyRotation;
                            hips.position += root.right * .12f;
                            hips.rotation = Quaternion.AngleAxis(8, root.up) * hips.rotation;
                            Vector3 expected = hips.position;
                            var after = (HumanPose)Call(type, preview, "ПолнаяПоза");
                            Vector3 pos = Quaternion.Inverse(root.rotation) * (after.bodyPosition - root.position / scale);
                            Quaternion rot = Quaternion.Inverse(root.rotation) * after.bodyRotation;
                            using (var doc = new РедактированиеКлипа(clip))
                            {
                                doc.ЗаписатьПозу(9, after.muscles, before.muscles);
                                doc.ЗаписатьКорень(9, pos, rot, true, true, basePos, baseRot);
                                Call(type, preview, "УстановитьКлип", doc.Клип);
                                Call(type, preview, "Сэмплировать", .3f);
                                float distance = Vector3.Distance(hips.position, expected);
                                Debug.Log("Stage028 таз ошибка=" + distance);
                                Check(distance < .035f, "Запись положения таза " + distance);
                                Call(type, preview, "УстановитьКлип", clip);
                            }
                            foreach (var bone in new[] { HumanBodyBones.Spine, HumanBodyBones.Head })
                            {
                                Call(type, preview, "Сэмплировать", .3f);
                                var t = (Transform)Call(type, preview, "Кость", bone);
                                var p0 = (HumanPose)Call(type, preview, "ПолнаяПоза");
                                t.rotation = Quaternion.AngleAxis(8, root.up) * t.rotation;
                                Quaternion wanted = t.rotation;
                                Call(type, preview, "Сэмплировать", .3f);
                                Call(type, preview, "ПовернутьКость", bone, wanted);
                                var p1 = (HumanPose)Call(type, preview, "ПолнаяПоза");
                                using (var doc = new РедактированиеКлипа(clip))
                                {
                                    doc.ЗаписатьПозу(9, p1.muscles, p0.muscles);
                                    Call(type, preview, "УстановитьКлип", doc.Клип);
                                    Call(type, preview, "Сэмплировать", .3f);
                                    float angle = Quaternion.Angle(t.rotation, wanted);
                                    Debug.Log("Stage028 " + bone + " ошибка=" + angle);
                                    Check(angle < 4, "Запись поворота " + bone + " " + angle);
                                    Call(type, preview, "УстановитьКлип", clip);
                                }
                            }
                        }
                    }
                    finally { preview.Dispose(); }
                    foreach (var m in materials) Check(EditorJsonUtility.ToJson(m.Key) == m.Value, "Исходный материал " + path);
                }
                finally { Object.DestroyImmediate(instance); }
            }
        }
        finally { Object.DestroyImmediate(clip); Object.DestroyImmediate(mirrored); }
    }
    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Нужен проверочный проект");
        Check(!Directory.Exists(Folder) && !File.Exists(Folder + ".meta"), "Путь тестов занят");
        AssetDatabase.CreateFolder("Assets", "Stage028AnimationTest");
        int result = 1;
        try { Document(); BundledClips(); Models(); Debug.Log("RUNITY_STAGE028_PASS"); result = 0; }
        catch (Exception e) { Debug.LogException(e); }
        finally { AssetDatabase.DeleteAsset(Folder); }
        EditorApplication.Exit(result);
    }
}
#endif
