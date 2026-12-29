#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class Stage6BManualSetup
{
    const string Root = "Assets/Stage6BManual";
    public const string ScenePath = Root + "/Stage6B_Manual.unity";

    static GameObject Make(string name, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        return go;
    }

    [MenuItem("Runity/Stage 6B/Open manual scene")]
    public static void Open()
    {
        if (!Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/Stage6BValidation/"))
            throw new Exception("Use Stage6BValidation only.");
        if (!System.IO.File.Exists(ScenePath)) throw new Exception("Build the manual scene first.");
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
        {
            Debug.LogWarning("Save or discard the current scene before opening the manual scene.");
            return;
        }
        EditorSceneManager.OpenScene(ScenePath);
        SelectFirst();
    }

    static void SelectFirst()
    {
        var go = GameObject.Find("01 Animator");
        Selection.activeGameObject = go;
        if (go != null) EditorGUIUtility.PingObject(go);
        SceneView.RepaintAll();
    }

    [MenuItem("Runity/Stage 6B/Finish scene setup %#&m")]
    public static void FinishScene()
    {
        if (!Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/Stage6BValidation/") ||
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != ScenePath)
            throw new Exception("Open the isolated manual scene first.");
        var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Water.mat");
        var shader = Shader.Find(GraphicsSettings.currentRenderPipeline == null
            ? "Standard" : "Universal Render Pipeline/Lit");
        if (material == null || shader == null) throw new Exception("Water material or shader missing.");
        material.shader = shader;
        var color = new Color(.1f, .55f, .8f);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        EditorUtility.SetDirty(material);
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Root + "/Underwater.asset");
        if (profile == null) throw new Exception("Underwater profile missing.");
        ColorAdjustments colors = null;
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(Root + "/Underwater.asset"))
            if (asset is ColorAdjustments existing) colors = existing;
        if (colors == null)
        {
            colors = ScriptableObject.CreateInstance<ColorAdjustments>();
            colors.name = "ColorAdjustments";
            colors.hideFlags = HideFlags.None;
            AssetDatabase.AddObjectToAsset(colors, profile);
        }
        profile.components.Clear();
        profile.components.Add(colors);
        colors.colorFilter.overrideState = true;
        colors.colorFilter.Override(new Color(.52f, .81f, .95f));
        EditorUtility.SetDirty(colors);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("RUNITY_STAGE6B_MANUAL_FINISHED");
    }

    [MenuItem("Runity/Stage 6B/Manual checklist %#&k")]
    public static void Checklist()
    {
        var window = EditorWindow.GetWindow<Stage6BManualChecklist>("Stage 6B checklist");
        window.minSize = new Vector2(280, 250);
    }

    // Explicit invocation only. Existing manual scenes are opened without overwriting.
    [MenuItem("Runity/Stage 6B/Prepare manual scene")]
    public static void Build()
    {
        if (!Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/Stage6BValidation/"))
            throw new Exception("Use Stage6BValidation only.");
        if (System.IO.File.Exists(ScenePath))
        {
            Open();
            return;
        }
        if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", "Stage6BManual");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var clip = new AnimationClip { name = "Idle sample" };
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("Model", typeof(Transform), "localPosition.y"),
            AnimationCurve.EaseInOut(0, 0, 1, 0.15f));
        AssetDatabase.CreateAsset(clip, Root + "/Idle.anim");
        var controller = AnimatorController.CreateAnimatorControllerAtPath(Root + "/Manual.controller");
        controller.AddMotion(clip);
        var animator = Make("01 Animator", new Vector3(0, 0, 0));
        animator.AddComponent<Animator>().runtimeAnimatorController = controller;
        var model = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        model.name = "Model";
        model.transform.SetParent(animator.transform, false);
        var player = animator.AddComponent<АниматорИгрока>();
        player.стоит.вид = ВидАнимации.Клип;
        player.стоит.клип = clip;
        player.идёт.вид = ВидАнимации.Клип;
        player.идёт.клип = clip;

        var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var textGo = new GameObject("02 Value output", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        textGo.transform.SetParent(canvasGo.transform, false);
        var text = textGo.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = "Health: 65";
        text.rectTransform.sizeDelta = new Vector2(220, 35);
        text.rectTransform.anchoredPosition = new Vector2(-220, 100);
        var healthGo = Make("Health source", new Vector3(3, 0, 0));
        var health = healthGo.AddComponent<Здоровье>();
        health.максимальное = 100;
        health.текущее = 65;
        var display = textGo.AddComponent<ВыводЗначения>();
        display.НазначитьИсточник(health, "доля");
        display.текст = text;
        display.текстДо = "Health: ";
        display.формат = ФорматВыводаЗначения.Проценты;

        var groupGo = new GameObject("03 Layout group", typeof(RectTransform), typeof(VerticalLayoutGroup));
        groupGo.transform.SetParent(canvasGo.transform, false);
        var rect = (RectTransform)groupGo.transform;
        rect.sizeDelta = new Vector2(240, 150);
        rect.anchoredPosition = new Vector2(180, 90);
        var group = groupGo.AddComponent<ГруппаЭлементов>();
        group.режим = РежимГруппы.Сеткой;
        group.отступМежду = 6;
        group.столбцов = 2;
        for (int i = 0; i < 4; i++)
        {
            var item = new GameObject("Card " + (i + 1), typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.transform.SetParent(groupGo.transform, false);
            ((RectTransform)item.transform).sizeDelta = new Vector2(55, 35);
            item.GetComponent<Image>().color = new Color(.2f + i * .12f, .55f, .8f);
        }

        var waterGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        waterGo.name = "04 Water";
        waterGo.transform.position = new Vector3(8, 0, 0);
        waterGo.transform.localScale = new Vector3(4, 1, 4);
        waterGo.GetComponent<Collider>().isTrigger = true;
        var shader = Shader.Find(GraphicsSettings.currentRenderPipeline == null ? "Standard" : "Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var material = new Material(shader) { name = "Water sample", color = new Color(.1f, .55f, .8f) };
        AssetDatabase.CreateAsset(material, Root + "/Water.mat");
        waterGo.GetComponent<Renderer>().sharedMaterial = material;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, Root + "/Underwater.asset");

        var water = waterGo.AddComponent<Вода>();
        water.подводныйЦвет = true;
        water.подводныйПрофиль = profile;

        var anchor = Make("Hinge anchor", new Vector3(13, 1, 0));
        var anchorBody = anchor.AddComponent<Rigidbody2D>();
        anchorBody.bodyType = RigidbodyType2D.Static;
        var door = Make("05 Hinge 2D", new Vector3(14, 1, 0));
        door.AddComponent<BoxCollider2D>();
        var body = door.AddComponent<Rigidbody2D>();
        body.gravityScale = 0;
        var hinge = door.AddComponent<Шарнир2D>();
        var joint = door.GetComponent<HingeJoint2D>();
        joint.connectedBody = anchorBody;
        joint.useLimits = true;
        joint.limits = new JointAngleLimits2D { min = -45, max = 45 };

        var touch = Make("06a Touch", new Vector3(18, 0, 0));
        touch.AddComponent<BoxCollider2D>();
        touch.AddComponent<CircleCollider2D>();
        touch.AddComponent<Касание>();
        var toucher = Make("Touch visitor", new Vector3(18, 2, 0));
        toucher.AddComponent<Rigidbody2D>().gravityScale = 0;
        toucher.AddComponent<CircleCollider2D>();

        var particles = Make("Particle prefab", Vector3.zero);
        var system = particles.AddComponent<ParticleSystem>();
        var main = system.main;
        main.playOnAwake = false;
        particles.AddComponent<Частицы>();
        var child = new GameObject("Child particles", typeof(ParticleSystem));
        child.transform.SetParent(particles.transform, false);
        var childMain = child.GetComponent<ParticleSystem>().main;
        childMain.playOnAwake = false;
        var prefab = PrefabUtility.SaveAsPrefabAsset(particles, Root + "/Particles.prefab");
        Object.DestroyImmediate(particles);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.name = "06b Particles";
        instance.transform.position = new Vector3(22, 0, 0);
        PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);

        var camera = Make("Camera", new Vector3(10, 7, -15));
        camera.transform.LookAt(new Vector3(10, 0, 0));
        camera.AddComponent<Camera>();
        var light = Make("Light", new Vector3(0, 8, 0));
        light.AddComponent<Light>().type = LightType.Directional;
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), ScenePath))
            throw new Exception("Could not save manual scene.");
        FinishScene();
        SelectFirst();
        Debug.Log("RUNITY_STAGE6B_MANUAL_READY " + ScenePath);
    }
}
#endif

#if UNITY_EDITOR
public sealed class Stage6BManualChecklist : EditorWindow
{
    static readonly string[] Names = { "01 Animator", "02 Value output", "03 Layout group",
        "04 Water", "05 Hinge 2D", "06a Touch", "06b Particles" };
    static readonly string[] Steps = {
        "Раскройте состояние и смените тип.", "Раскройте источник и выберите поле.",
        "Смените расположение и проверьте карточки.", "Измените направление и подводный цвет.",
        "Измените ограничения и проверьте Scene View.", "Выберите триггер среди коллайдеров.",
        "Примените пресет, Undo/Redo, проверьте Overrides." };
    readonly bool[] done = new bool[Names.Length];
    Vector2 scroll;
    void OnGUI()
    {
        EditorGUILayout.HelpBox("Откройте Stage6B_Manual. Выберите объект ниже и работайте в Inspector. " +
            "Меняйте ширину, проверяйте фокус и прокрутку.", MessageType.Info);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        for (int i = 0; i < Names.Length; i++)
        {
            EditorGUILayout.BeginHorizontal();
            done[i] = EditorGUILayout.Toggle(done[i], GUILayout.Width(20));
            if (GUILayout.Button(Names[i]))
            {
                var go = GameObject.Find(Names[i]);
                if (go != null)
                {
                    Selection.activeGameObject = go;
                    EditorGUIUtility.PingObject(go);
                    if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
                }
                else Debug.LogWarning("Open Stage6B_Manual first. Object not found: " + Names[i]);
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField(Steps[i], EditorStyles.wordWrappedLabel);
        }
        EditorGUILayout.EndScrollView();
        if (GUILayout.Button("Reset checkmarks")) Array.Clear(done, 0, done.Length);
    }
}
#endif
