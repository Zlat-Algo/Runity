#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Создаёт новый Humanoid-клип из ключей мышц прототипа.</summary>
public static class ГуманоидныеКлипы
{
    public static AnimationClip СоздатьИзМышц(string имя, float частота, float[] время, float[][] мышцы)
    {
        if (время == null || мышцы == null || время.Length == 0 || время.Length != мышцы.Length)
            throw new ArgumentException("Нужны времена и позы одинаковой длины.");
        for (int i = 0; i < время.Length; i++)
            if (мышцы[i] == null || мышцы[i].Length != HumanTrait.MuscleCount ||
                (i > 0 && время[i] <= время[i - 1]))
                throw new ArgumentException("Ключи должны идти по времени и содержать все мышцы.");
        var result = new AnimationClip { name = имя, frameRate = Mathf.Max(1, частота) };
        for (int m = 0; m < HumanTrait.MuscleCount; m++)
        {
            var frames = new List<Keyframe>();
            for (int i = 0; i < время.Length; i++) frames.Add(new Keyframe(время[i] - время[0], мышцы[i][m]));
            if (frames.Count == 1) frames.Add(new Keyframe(1 / result.frameRate, frames[0].value));
            AnimationUtility.SetEditorCurve(result, EditorCurveBinding.FloatCurve("", typeof(Animator), ГуманоидныеКости.ИмяКривойМышцы(m)), new AnimationCurve(frames.ToArray()));
        }
        return result;
    }
}

// Копирует только иерархию и отображение. Скрипты и физика персонажа в предпросмотр не попадают.
internal sealed class ПредпросмотрПозы : IDisposable
{
    readonly Dictionary<Transform, Transform> кости = new();
    readonly Dictionary<Material, Material> материалы = new();
    readonly List<(Transform кость, Vector3 pos, Quaternion rot, Vector3 scale)> покой = new();
    readonly Animator источник;
    readonly Animator аниматор;
    readonly Vector3 позиция;
    readonly Quaternion поворот;
    readonly Vector3 масштаб;
    PlayableGraph граф;
    AnimationClipPlayable клип;
    AnimationClip копияКлипа;
    HumanPoseHandler поза;
    public Transform Корень => аниматор.transform;
    public Transform Кость(HumanBodyBones часть)
    {
        Transform original = ГуманоидныеКости.Найти(источник, часть);
        return original != null && кости.TryGetValue(original, out Transform copy) ? copy : null;
    }

    public ПредпросмотрПозы(Animator источник, float отступ)
    {
        this.источник = источник;
        Transform t = источник.transform;
        позиция = t.position + t.right * отступ;
        поворот = t.rotation;
        масштаб = t.lossyScale;
        Transform root = Копировать(t, null);
        if (root.gameObject.scene != источник.gameObject.scene) SceneManager.MoveGameObjectToScene(root.gameObject, источник.gameObject.scene);
        root.SetPositionAndRotation(позиция, поворот);
        root.localScale = масштаб;
        аниматор = root.gameObject.AddComponent<Animator>();
        аниматор.avatar = источник.avatar;
        аниматор.applyRootMotion = false;
        аниматор.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        foreach (var пара in кости)
        {
            Transform original = пара.Key, copy = пара.Value;
            var skin = original.GetComponent<SkinnedMeshRenderer>();
            if (skin != null)
            {
                var r = copy.gameObject.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = skin.sharedMesh;
                r.sharedMaterials = МатериалыПросмотра(skin.sharedMaterials);
                Transform[] sourceBones = skin.bones, bones = new Transform[sourceBones.Length];
                for (int i = 0; i < bones.Length; i++)
                    if (sourceBones[i] != null && кости.TryGetValue(sourceBones[i], out Transform b)) bones[i] = b;
                r.bones = bones;
                if (skin.rootBone != null && кости.TryGetValue(skin.rootBone, out Transform rb)) r.rootBone = rb;
                r.localBounds = skin.localBounds;
                r.updateWhenOffscreen = true;
                r.enabled = skin.enabled;
            }
            var filter = original.GetComponent<MeshFilter>();
            var meshRenderer = original.GetComponent<MeshRenderer>();
            if (filter != null && meshRenderer != null)
            {
                copy.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var r = copy.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterials = МатериалыПросмотра(meshRenderer.sharedMaterials);
                r.enabled = meshRenderer.enabled;
            }
        }
        foreach (Transform copy in кости.Values)
            if (copy != root) покой.Add((copy, copy.localPosition, copy.localRotation, copy.localScale));
        поза = new HumanPoseHandler(источник.avatar, root);
    }

    // Материалы копии адаптируются к активному рендереру. Ассеты материалов остаются неизменными.
    Material[] МатериалыПросмотра(Material[] source)
    {
        bool srp = GraphicsSettings.currentRenderPipeline != null;
        var result = new Material[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            Material m = source[i]; result[i] = m;
            if (m == null || m.shader == null) continue;
            string shader = m.shader.name;
            bool convert = !srp && shader.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal) ||
                srp && shader == "Standard" && GraphicsSettings.currentRenderPipeline.GetType().Name.Contains("Universal");
            if (!материалы.TryGetValue(m, out Material copy))
            {
                Shader target = convert ? Shader.Find(srp ? "Universal Render Pipeline/Lit" : "Standard") : null;
                copy = new Material(m);
                copy.hideFlags = HideFlags.HideAndDontSave; copy.name = m.name + " (просмотр)";
                материалы.Add(m, copy);
                result[i] = copy;
                if (target == null) continue;
                // HasProperty и чтение параметров могут запускать проверку материала Unity.
                // Выполняем их на копии, чтобы Unity не меняла сериализованный исходник.
                string from = copy.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                string to = srp ? "_BaseMap" : "_MainTex";
                bool hasTexture = copy.HasProperty(from);
                Texture texture = hasTexture ? copy.GetTexture(from) : null;
                Vector2 scale = hasTexture ? copy.GetTextureScale(from) : Vector2.one;
                Vector2 offset = hasTexture ? copy.GetTextureOffset(from) : Vector2.zero;
                string color = copy.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
                bool hasColor = copy.HasProperty(color), hasMetal = copy.HasProperty("_Metallic");
                Color tint = hasColor ? copy.GetColor(color) : Color.white;
                float metal = hasMetal ? copy.GetFloat("_Metallic") : 0;
                string smooth = copy.HasProperty("_Smoothness") ? "_Smoothness" : "_Glossiness";
                bool hasSmooth = copy.HasProperty(smooth);
                float gloss = hasSmooth ? copy.GetFloat(smooth) : 0;
                Texture normal = copy.HasProperty("_BumpMap") ? copy.GetTexture("_BumpMap") : null;
                copy.shader = target;
                if (hasTexture && copy.HasProperty(to))
                {
                    copy.SetTexture(to, texture); copy.SetTextureScale(to, scale); copy.SetTextureOffset(to, offset);
                }
                if (hasColor) copy.SetColor(srp ? "_BaseColor" : "_Color", tint);
                if (hasMetal) copy.SetFloat("_Metallic", metal);
                if (hasSmooth) copy.SetFloat(srp ? "_Smoothness" : "_Glossiness", gloss);
                if (normal != null)
                {
                    copy.SetTexture("_BumpMap", normal); copy.EnableKeyword("_NORMALMAP");
                }
            }
            result[i] = copy;
        }
        return result;
    }

    Transform Копировать(Transform original, Transform parent)
    {
        var obj = new GameObject(original.name) { hideFlags = HideFlags.HideAndDontSave, layer = original.gameObject.layer };
        Transform t = obj.transform;
        if (parent != null)
        {
            t.SetParent(parent, false);
            t.localPosition = original.localPosition;
            t.localRotation = original.localRotation;
            t.localScale = original.localScale;
        }
        кости.Add(original, t);
        for (int i = 0; i < original.childCount; i++) Копировать(original.GetChild(i), t);
        return t;
    }

    public void УстановитьКлип(AnimationClip source)
    {
        if (граф.IsValid()) граф.Destroy();
        if (копияКлипа != null) { Object.DestroyImmediate(копияКлипа); копияКлипа = null; }
        if (source == null) return;
        // В предпросмотре оставляем траекторию в позе, чтобы видеть движение относительно неподвижной копии.
        копияКлипа = Object.Instantiate(source);
        копияКлипа.hideFlags = HideFlags.HideAndDontSave;
        var settings = AnimationUtility.GetAnimationClipSettings(копияКлипа);
        settings.loopTime = false;
        settings.loopBlendOrientation = true;
        settings.loopBlendPositionY = true;
        settings.loopBlendPositionXZ = true;
        settings.keepOriginalOrientation = true;
        settings.keepOriginalPositionY = true;
        settings.keepOriginalPositionXZ = true;
        AnimationUtility.SetAnimationClipSettings(копияКлипа, settings);
        граф = PlayableGraph.Create("Runity: предпросмотр позы");
        граф.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        клип = AnimationClipPlayable.Create(граф, копияКлипа);
        клип.SetApplyFootIK(false);
        клип.SetApplyPlayableIK(false);
        клип.SetSpeed(0);
        var output = AnimationPlayableOutput.Create(граф, "Поза", аниматор);
        output.SetSourcePlayable(клип);
        граф.Play();
    }

    public void Сэмплировать(float time)
    {
        foreach (var p in покой)
        {
            p.кость.localPosition = p.pos;
            p.кость.localRotation = p.rot;
            p.кость.localScale = p.scale;
        }
        Корень.SetPositionAndRotation(позиция, поворот);
        Корень.localScale = масштаб;
        if (граф.IsValid())
        {
            клип.SetTime(time);
            граф.Evaluate(0);
            Корень.SetPositionAndRotation(позиция, поворот);
            Корень.localScale = масштаб;
        }
    }

    public float[] Мышцы()
    {
        HumanPose p = ПолнаяПоза();
        return (float[])p.muscles.Clone();
    }

    public HumanPose ПолнаяПоза()
    {
        HumanPose p = new HumanPose();
        поза.GetHumanPose(ref p);
        return p;
    }

    public void Применить(ref HumanPose p) => поза.SetHumanPose(ref p);
    public float МасштабЧеловека => аниматор.humanScale;

    static Vector3 ОшибкаПоворота(Quaternion q)
    {
        q.ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180) angle -= 360;
        return Mathf.Abs(angle) < .00001f ? Vector3.zero : axis * (angle * Mathf.Deg2Rad);
    }

    // Подбираем мышцы выбранной кости по её повороту. Прямой поворот Transform
    // частично меняет центр массы при чтении HumanPose и даёт другой результат после запекания.
    public void ПовернутьКость(HumanBodyBones bone, Quaternion target)
    {
        Transform t = Кость(bone), root = Корень;
        if (t == null) return;
        int[] muscles = Enumerable.Range(0, 3).Select(i => HumanTrait.MuscleFromBone((int)bone, i)).Where(i => i >= 0).ToArray();
        if (muscles.Length == 0) return;
        HumanPose p = ПолнаяПоза();
        p.bodyPosition = Quaternion.Inverse(root.rotation) * (p.bodyPosition - root.position / Mathf.Max(.00001f, МасштабЧеловека));
        p.bodyRotation = Quaternion.Inverse(root.rotation) * p.bodyRotation;
        const float h = .01f;
        var jacobian = new Vector3[muscles.Length];
        for (int iteration = 0; iteration < 8; iteration++)
        {
            поза.SetHumanPose(ref p);
            Quaternion current = t.rotation;
            Vector3 error = ОшибкаПоворота(target * Quaternion.Inverse(current));
            if (error.sqrMagnitude < .000001f) break;
            Vector3 c0 = Vector3.right * .002f, c1 = Vector3.up * .002f, c2 = Vector3.forward * .002f;
            for (int i = 0; i < muscles.Length; i++)
            {
                int m = muscles[i]; float value = p.muscles[m];
                p.muscles[m] = value + h; поза.SetHumanPose(ref p);
                Vector3 j = ОшибкаПоворота(t.rotation * Quaternion.Inverse(current)) / h;
                p.muscles[m] = value; jacobian[i] = j;
                c0 += j * j.x; c1 += j * j.y; c2 += j * j.z;
            }
            float det = Vector3.Dot(c0, Vector3.Cross(c1, c2));
            if (Mathf.Abs(det) < .00000001f) break;
            Vector3 y = new Vector3(Vector3.Dot(error, Vector3.Cross(c1,c2)),
                Vector3.Dot(c0, Vector3.Cross(error,c2)), Vector3.Dot(c0, Vector3.Cross(c1,error))) / det;
            for (int i = 0; i < muscles.Length; i++)
            {
                int m = muscles[i];
                p.muscles[m] = Mathf.Clamp(p.muscles[m] + Mathf.Clamp(Vector3.Dot(jacobian[i], y), -.5f, .5f), -1.5f, 1.5f);
            }
        }
        поза.SetHumanPose(ref p);
    }

    public void Dispose()
    {
        if (граф.IsValid()) граф.Destroy();
        if (копияКлипа != null) Object.DestroyImmediate(копияКлипа);
        поза?.Dispose();
        if (аниматор != null) Object.DestroyImmediate(аниматор.gameObject);
        foreach (Material m in материалы.Values) if (m != null) Object.DestroyImmediate(m);
        материалы.Clear();
    }
}

// Старое имя окна сохранено для вызовов из пользовательского кода.
public sealed class РедакторПозГуманоидов : РедакторАнимацийГуманоидов
{
    [MenuItem("Runity/Редакторы/Редактор поз гуманоидов", false, 205)]
    public new static void Открыть() => РедакторАнимацийГуманоидов.Открыть();
}
#endif
