#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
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
    readonly List<(Transform кость, Vector3 pos, Quaternion rot, Vector3 scale)> покой = new();
    readonly Animator источник;
    readonly Animator аниматор;
    readonly Vector3 позиция;
    readonly Quaternion поворот;
    readonly Vector3 масштаб;
    PlayableGraph граф;
    AnimationClipPlayable клип;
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
                r.sharedMaterials = skin.sharedMaterials;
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
                r.sharedMaterials = meshRenderer.sharedMaterials;
                r.enabled = meshRenderer.enabled;
            }
        }
        foreach (Transform copy in кости.Values)
            if (copy != root) покой.Add((copy, copy.localPosition, copy.localRotation, copy.localScale));
        поза = new HumanPoseHandler(источник.avatar, root);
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
        if (source == null) return;
        граф = PlayableGraph.Create("Runity: предпросмотр позы");
        граф.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        клип = AnimationClipPlayable.Create(граф, source);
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
        HumanPose p = new HumanPose();
        поза.GetHumanPose(ref p);
        return (float[])p.muscles.Clone();
    }

    public void Dispose()
    {
        if (граф.IsValid()) граф.Destroy();
        поза?.Dispose();
        if (аниматор != null) Object.DestroyImmediate(аниматор.gameObject);
    }
}

public sealed class РедакторПозГуманоидов : EditorWindow
{
    struct Цель
    {
        public bool включена;
        public Vector3 позиция, подсказка;
        public Quaternion поворот;
    }
    sealed class Ключ
    {
        public float время;
        public float[] мышцы;
    }
    static readonly (HumanBodyBones начало, HumanBodyBones середина, HumanBodyBones конец, string имя)[] конечности =
    {
        (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, "Левая кисть"),
        (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, "Правая кисть"),
        (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, "Левая стопа"),
        (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, "Правая стопа")
    };
    [SerializeField] Animator гуманоид;
    [SerializeField] AnimationClip исходный;
    [SerializeField] GameObject предмет;
    [SerializeField] HumanBodyBones часть = HumanBodyBones.RightHand;
    [SerializeField] float время, отступ = 1.5f;
    [SerializeField] int выбранная;
    [SerializeField] bool показыватьКости, показыватьПодсказку = true, вращать = true, сохранитьМир = true;
    [SerializeField] string поиск = "";
    readonly Цель[] цели = new Цель[4];
    readonly List<Ключ> ключи = new();
    ПредпросмотрПозы preview;
    Vector2 прокрутка;
    bool обновить;

    [MenuItem("Window/Runity/Редактор поз гуманоидов")]
    public static void Открыть() => GetWindow<РедакторПозГуманоидов>("Позы гуманоидов");

    void OnEnable()
    {
        SceneView.duringSceneGui += ВесьСцены;
        AssemblyReloadEvents.beforeAssemblyReload += ЗакрытьПредпросмотр;
        EditorSceneManager.sceneSaving += ПередСохранением;
        EditorApplication.playModeStateChanged += РежимИгры;
        обновить = true;
    }

    void OnDisable()
    {
        SceneView.duringSceneGui -= ВесьСцены;
        AssemblyReloadEvents.beforeAssemblyReload -= ЗакрытьПредпросмотр;
        EditorSceneManager.sceneSaving -= ПередСохранением;
        EditorApplication.playModeStateChanged -= РежимИгры;
        ЗакрытьПредпросмотр();
    }

    void ПередСохранением(Scene _, string __) => ЗакрытьПредпросмотр();
    void РежимИгры(PlayModeStateChange _) { ЗакрытьПредпросмотр(); Repaint(); }
    void ЗакрытьПредпросмотр() { preview?.Dispose(); preview = null; обновить = true; SceneView.RepaintAll(); }
    bool Подходит => гуманоид != null && !EditorUtility.IsPersistent(гуманоид) &&
        гуманоид.gameObject.scene.IsValid() && гуманоид.avatar != null && гуманоид.avatar.isValid && гуманоид.avatar.isHuman;

    void Сбросить()
    {
        ЗакрытьПредпросмотр();
        Array.Clear(цели, 0, цели.Length);
        ключи.Clear();
        время = 0;
    }

    void ОбеспечитьПредпросмотр()
    {
        if (!Подходит || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (preview != null) ЗакрытьПредпросмотр();
            return;
        }
        if (preview == null)
        {
            preview = new ПредпросмотрПозы(гуманоид, отступ);
            preview.УстановитьКлип(исходный);
            обновить = true;
        }
        if (!обновить) return;
        preview.Сэмплировать(время);
        Transform root = preview.Корень;
        foreach (int i in new[] { 0, 1, 2, 3 })
        {
            if (!цели[i].включена) continue;
            var limb = конечности[i];
            ГуманоиднаяИК.Решить(preview.Кость(limb.начало), preview.Кость(limb.середина), preview.Кость(limb.конец),
                root.TransformPoint(цели[i].позиция), root.TransformPoint(цели[i].подсказка), root.rotation * цели[i].поворот);
        }
        обновить = false;
        SceneView.RepaintAll();
    }

    void УстановитьЦель(int i)
    {
        if (preview == null) return;
        // Берём исходную позу, чтобы повторное включение не накапливало решение.
        preview.Сэмплировать(время);
        var limb = конечности[i];
        Transform a = preview.Кость(limb.начало), b = preview.Кость(limb.середина), c = preview.Кость(limb.конец);
        if (a == null || b == null || c == null) { цели[i] = default; обновить = true; return; }
        Transform root = preview.Корень;
        Vector3 axis = (c.position - a.position).normalized;
        Vector3 side = Vector3.ProjectOnPlane(b.position - a.position, axis);
        if (side.sqrMagnitude < 0.000001f) side = root.forward;
        цели[i] = new Цель { включена = true, позиция = root.InverseTransformPoint(c.position),
            подсказка = root.InverseTransformPoint(b.position + side.normalized * Vector3.Distance(a.position, b.position)),
            поворот = Quaternion.Inverse(root.rotation) * c.rotation };
        обновить = true;
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Предпросмотр позы", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        Animator новый = (Animator)EditorGUILayout.ObjectField("Гуманоид", гуманоид, typeof(Animator), true);
        AnimationClip новыйКлип = (AnimationClip)EditorGUILayout.ObjectField("Исходный клип", исходный, typeof(AnimationClip), false);
        if (EditorGUI.EndChangeCheck())
        {
            if (ключи.Count == 0 || EditorUtility.DisplayDialog("Сменить источник", "Ключи текущей сессии будут очищены.", "Сменить", "Отмена"))
            { Сбросить(); гуманоид = новый; исходный = новыйКлип; }
        }
        if (GUILayout.Button("Взять Animator из выделения"))
        {
            Animator найден = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<Animator>() : null;
            if (найден != null && (ключи.Count == 0 || EditorUtility.DisplayDialog("Сменить гуманоид", "Ключи сессии будут очищены.", "Сменить", "Отмена")))
            { Сбросить(); гуманоид = найден; }
        }
        if (!Подходит) EditorGUILayout.HelpBox("Выберите Animator с действительным Humanoid Avatar в сцене.", MessageType.Info);
        if (исходный != null && !исходный.humanMotion)
            EditorGUILayout.HelpBox("Для точного предпросмотра выберите Humanoid-клип.", MessageType.Warning);
        if (Подходит && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            float новыйОтступ = EditorGUILayout.FloatField("Отступ копии", отступ);
            if (!Mathf.Approximately(новыйОтступ, отступ)) { отступ = новыйОтступ; ЗакрытьПредпросмотр(); }
            float max = исходный != null ? Mathf.Max(0.001f, исходный.length) : 1;
            float t = EditorGUILayout.Slider("Время (с)", время, 0, max);
            if (t != время) { время = t; обновить = true; }
            ОбеспечитьПредпросмотр();
            string[] имена = Array.ConvertAll(конечности, x => x.имя);
            выбранная = EditorGUILayout.Popup("Конечность", Mathf.Clamp(выбранная, 0, 3), имена);
            bool on = EditorGUILayout.Toggle("Использовать цель", цели[выбранная].включена);
            if (on != цели[выбранная].включена)
            {
                if (on) УстановитьЦель(выбранная);
                else { цели[выбранная].включена = false; обновить = true; }
            }
            using (new EditorGUI.DisabledScope(!цели[выбранная].включена))
            {
                if (GUILayout.Button("Вернуть цель к исходной позе")) УстановитьЦель(выбранная);
                показыватьПодсказку = EditorGUILayout.Toggle("Перемещать локоть / колено", показыватьПодсказку);
                вращать = EditorGUILayout.Toggle("Поворачивать кисть / стопу", вращать);
            }
            EditorGUILayout.HelpBox("В окне Scene перемещайте ручки на копии персонажа. Жёлтая ручка задаёт направление локтя или колена.", MessageType.Info);
            if (GUILayout.Button("Записать позу в ключ") && preview != null)
            {
                обновить = true; ОбеспечитьПредпросмотр();
                float[] muscles = preview.Мышцы();
                Ключ key = ключи.Find(k => Mathf.Abs(k.время - время) < 0.0001f);
                if (key == null) { key = new Ключ(); ключи.Add(key); }
                key.время = время; key.мышцы = muscles;
                ключи.Sort((a, b) => a.время.CompareTo(b.время));
            }
            for (int i = 0; i < ключи.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Ключ " + ключи[i].время.ToString("0.000") + " с")) { время = ключи[i].время; обновить = true; }
                if (GUILayout.Button("Удалить", GUILayout.Width(70))) { ключи.RemoveAt(i); i--; }
                EditorGUILayout.EndHorizontal();
            }
            using (new EditorGUI.DisabledScope(ключи.Count == 0))
                if (GUILayout.Button("Сохранить новый Humanoid-клип")) СохранитьКлип();
            EditorGUILayout.HelpBox("Прототип сохраняет ключи мышц в новый клип. Исходные события, перемещение корня и дополнительные кривые в экспорт не входят.", MessageType.None);
        }
        показыватьКости = EditorGUILayout.Foldout(показыватьКости, "Кости и крепления", true);
        if (показыватьКости) НарисоватьКости();
    }

    void НарисоватьКости()
    {
        if (!Подходит) { EditorGUILayout.HelpBox("Сначала выберите гуманоид в сцене.", MessageType.Info); return; }
        предмет = (GameObject)EditorGUILayout.ObjectField("Предмет", предмет, typeof(GameObject), true);
        сохранитьМир = EditorGUILayout.Toggle("Сохранить мировое положение", сохранитьМир);
        поиск = EditorGUILayout.TextField("Поиск части тела", поиск);
        прокрутка = EditorGUILayout.BeginScrollView(прокрутка, GUILayout.MaxHeight(180));
        foreach (HumanBodyBones bone in ГуманоидныеКости.Все)
        {
            string имя = ГуманоидныеКости.Название(bone);
            if (поиск.Length > 0 && имя.IndexOf(поиск, StringComparison.OrdinalIgnoreCase) < 0) continue;
            Transform t = ГуманоидныеКости.Найти(гуманоид, bone);
            if (t == null) continue;
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Toggle(часть == bone, имя, "Button")) часть = bone;
            if (GUILayout.Button("Выбрать", GUILayout.Width(70))) Selection.activeTransform = t;
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
        Transform цель = ГуманоидныеКости.Найти(гуманоид, часть);
        using (new EditorGUI.DisabledScope(предмет == null || EditorUtility.IsPersistent(предмет) || цель == null ||
            цель == (предмет != null ? предмет.transform : null) || (предмет != null && цель != null && цель.IsChildOf(предмет.transform))))
        {
            if (GUILayout.Button("Прикрепить предмет к выбранной части"))
            {
                Transform item = предмет.transform;
                Vector3 pos = сохранитьМир ? цель.InverseTransformPoint(item.position) : Vector3.zero;
                Quaternion rot = сохранитьМир ? Quaternion.Inverse(цель.rotation) * item.rotation : Quaternion.identity;
                var binding = предмет.GetComponent<КреплениеКГуманоиду>();
                if (binding == null) binding = Undo.AddComponent<КреплениеКГуманоиду>(предмет);
                Undo.RecordObject(binding, "Крепление к гуманоиду");
                binding.гуманоид = гуманоид; binding.часть = часть; binding.смещение = pos; binding.поворот = rot.eulerAngles;
                Undo.SetTransformParent(item, цель, "Крепление к гуманоиду");
                Undo.RecordObject(item, "Смещение крепления");
                binding.Прикрепить();
                PrefabUtility.RecordPrefabInstancePropertyModifications(binding);
                PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            }
        }
    }

    void ВесьСцены(SceneView view)
    {
        if (preview == null || !Подходит || EditorApplication.isPlayingOrWillChangePlaymode) return;
        ОбеспечитьПредпросмотр();
        if (!цели[выбранная].включена) return;
        Transform root = preview.Корень;
        Цель goal = цели[выбранная];
        Vector3 p = root.TransformPoint(goal.позиция);
        Quaternion q = root.rotation * goal.поворот;
        EditorGUI.BeginChangeCheck();
        p = Handles.PositionHandle(p, Tools.pivotRotation == PivotRotation.Local ? q : Quaternion.identity);
        if (вращать) q = Handles.RotationHandle(q, p);
        Vector3 pole = root.TransformPoint(goal.подсказка);
        if (показыватьПодсказку)
        {
            Handles.color = Color.yellow;
            pole = Handles.PositionHandle(pole, root.rotation);
        }
        if (EditorGUI.EndChangeCheck())
        {
            goal.позиция = root.InverseTransformPoint(p);
            goal.поворот = Quaternion.Inverse(root.rotation) * q;
            goal.подсказка = root.InverseTransformPoint(pole);
            цели[выбранная] = goal;
            обновить = true; Repaint(); SceneView.RepaintAll();
        }
    }

    void СохранитьКлип()
    {
        string path = EditorUtility.SaveFilePanelInProject("Сохранить клип поз", "Поза гуманоидов", "anim", "Выберите новый файл");
        if (string.IsNullOrEmpty(path)) return;
        if (AssetDatabase.LoadMainAssetAtPath(path) != null)
        { EditorUtility.DisplayDialog("Файл существует", "Выберите новое имя, чтобы сохранить исходные данные.", "ОК"); return; }
        var times = new float[ключи.Count];
        var poses = new float[ключи.Count][];
        for (int i = 0; i < ключи.Count; i++) { times[i] = ключи[i].время; poses[i] = ключи[i].мышцы; }
        var result = ГуманоидныеКлипы.СоздатьИзМышц(System.IO.Path.GetFileNameWithoutExtension(path),
            исходный != null ? исходный.frameRate : 30, times, poses);
        AssetDatabase.CreateAsset(result, path);
        AssetDatabase.SaveAssets();
        Selection.activeObject = result;
    }
}
#endif
