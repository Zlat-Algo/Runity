#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Скопировать в Assets/Editor проверочного проекта с URP в RunityTemp.
[InitializeOnLoad]
public static class Stage030Editor
{
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static void Guard() => Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Проверочный проект.");
    static object Call(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, Flags).Invoke(target, args);
    static void Set(object target, string name, object value) => target.GetType().GetField(name, Flags).SetValue(target, value);
    static object Get(object target, string name) => target.GetType().GetField(name, Flags).GetValue(target);
    static object Prop(object target, string name) => target.GetType().GetProperty(name, Flags).GetValue(target);
    const string ReloadState = "Runity.Stage030.Reload";
    static Stage030Editor()
    {
        if (SessionState.GetBool(ReloadState, false)) EditorApplication.update += AfterReload;
    }
    public static void Suite()
    {
        Recovery();
        Poses();
        BuildUrp();
        Reload();
    }
    public static void Reload()
    {
        Guard();
        var window = EditorWindow.CreateWindow<РедакторАнимацийГуманоидов>();
        Call(window, "ОткрытьКлип", new object[] { null });
        var doc = (РедактированиеКлипа)Get(window, "документ");
        doc.ЗаписатьПозу(3, new float[HumanTrait.MuscleCount]);
        Call(window, "ОбновитьСписок");
        Call(window, "Перейти", 47);
        Call(window, "СохранитьКопию");
        string id = (string)Get(window, "копияId");
        Check(ВосстановлениеАнимаций.Прочитать(id).кадр == 47, "Кадр без изменения клипа.");
        const string trigger = "Assets/Editor/Stage030ReloadTrigger.cs";
        Check(!File.Exists(trigger), "Путь перезагрузки занят.");
        SessionState.SetString(ReloadState + ".id", id);
        SessionState.SetBool(ReloadState, true);
        File.WriteAllText(trigger, "internal static class Stage030ReloadTrigger { }");
        AssetDatabase.Refresh();
    }
    static void AfterReload()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        EditorApplication.update -= AfterReload;
        SessionState.SetBool(ReloadState, false);
        try
        {
            var window = Resources.FindObjectsOfTypeAll<РедакторАнимацийГуманоидов>().Single();
            Check((int)Get(window, "кадр") == 47 && ((РедактированиеКлипа)Get(window, "документ")).Изменён,
                "Кадр и клип после компиляции.");
            window.DiscardChanges(); window.Close();
            Check(ВосстановлениеАнимаций.Прочитать(SessionState.GetString(ReloadState + ".id", "")) == null, "Удаление после отказа.");
            AssetDatabase.DeleteAsset("Assets/Editor/Stage030ReloadTrigger.cs");
            Debug.Log("RUNITY_STAGE030_RELOAD_PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    public static void Recovery()
    {
        Guard();
        string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Library/Runity/AnimationRecovery");
        string id = ВосстановлениеАнимаций.НовыйId();
        var doc = new РедактированиеКлипа(null);
        try
        {
            doc.ЗаписатьПозу(3, new float[HumanTrait.MuscleCount]);
            ВосстановлениеАнимаций.Записать(id, doc, 3);
            var first = ВосстановлениеАнимаций.Прочитать(id);
            doc.ЗаписатьПозу(8, new float[HumanTrait.MuscleCount]);
            ВосстановлениеАнимаций.Записать(id, doc, 8);
            var second = ВосстановлениеАнимаций.Прочитать(id);
            string data = Path.Combine(folder, id + "." + second.поколение + ".bin");
            byte[] valid = File.ReadAllBytes(data);
            File.WriteAllBytes(data, new byte[] { 1, 2, 3 });
            Check(ВосстановлениеАнимаций.Прочитать(id).поколение == first.поколение, "Резерв при повреждении.");
            using (var restored = ВосстановлениеАнимаций.Восстановить(ВосстановлениеАнимаций.Прочитать(id)))
                Check(restored.КлючевыеКадры().Contains(3), "Чтение резерва.");
            File.WriteAllBytes(data, valid);
            ВосстановлениеАнимаций.ОбновитьКадр(id, 17);
            Check(ВосстановлениеАнимаций.Прочитать(id).кадр == 17, "Текущий кадр.");
            string manifest = Path.Combine(folder, id + ".json");
            File.WriteAllText(manifest, "{");
            var repaired = ВосстановлениеАнимаций.Прочитать(id);
            Check(repaired != null && File.Exists(manifest), "Восстановление описания.");
            ВосстановлениеАнимаций.Записать(id, doc, 18);
            Check(ВосстановлениеАнимаций.Прочитать(id).кадр == 18 && File.Exists(manifest + ".bak"), "Запись после повреждения.");
            string orphan = Path.Combine(folder, id + "." + ВосстановлениеАнимаций.НовыйId() + ".bin");
            string partial = Path.Combine(folder, id + ".json." + ВосстановлениеАнимаций.НовыйId() + ".tmp");
            File.WriteAllText(orphan, "orphan"); File.WriteAllText(partial, "partial");
            File.SetLastWriteTimeUtc(orphan, DateTime.UtcNow.AddDays(-2));
            File.SetLastWriteTimeUtc(partial, DateTime.UtcNow.AddDays(-2));
            ВосстановлениеАнимаций.ОчиститьСтарые();
            Check(!File.Exists(orphan) && !File.Exists(partial) && File.Exists(data), "Очистка прерванной записи.");
            ВосстановлениеАнимаций.Удалить(id);
            Check(ВосстановлениеАнимаций.Прочитать(id) == null && !File.Exists(data), "Удаление поколений.");
            string marker = Path.Combine(folder, id + ".deleted");
            File.SetLastWriteTimeUtc(marker, DateTime.UtcNow.AddDays(-2));
            ВосстановлениеАнимаций.ОчиститьСтарые();
            Check(!File.Exists(marker), "Очистка маркера.");
            Debug.Log("RUNITY_STAGE030_RECOVERY_PASS");
        }
        finally { doc.Dispose(); ВосстановлениеАнимаций.Удалить(id); }
    }

    public static void Poses()
    {
        Guard();
        string[] models = AssetDatabase.GetAllAssetPaths().Where(p => p.Contains("/Runtime/Персонажи/") &&
            p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).ToArray();
        Check(models.Length == 7, "Модели.");
        foreach (string path in models)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            var animator = model.GetComponentInChildren<Animator>(true);
            var window = EditorWindow.CreateWindow<РедакторАнимацийГуманоидов>();
            AnimationClip clip = null;
            try
            {
                Check(animator != null && animator.avatar.isHuman, "Humanoid.");
                clip = ГуманоидныеКлипы.СоздатьИзМышц("Поза", 30, new[] { 0f, 1f },
                    new[] { new float[HumanTrait.MuscleCount], new float[HumanTrait.MuscleCount] });
                Set(window, "гуманоид", animator);
                Call(window, "ОткрытьКлип", clip);
                Call(window, "ПодготовитьПросмотр");
                var preview = Get(window, "preview");
                var doc = (РедактированиеКлипа)Get(window, "документ");
                Call(preview, "Сэмплировать", 0f);
                var hand = (Transform)Call(preview, "Кость", HumanBodyBones.RightHand);
                var root = (Transform)Prop(preview, "Корень");
                float scale = Mathf.Max(.00001f, (float)Prop(preview, "МасштабЧеловека"));
                Vector3 initialHand = hand.position;
                Vector3 target = Vector3.Lerp(hand.position, ((Transform)Call(preview, "Кость", HumanBodyBones.RightUpperArm)).position, .18f);
                var goal = new НастройкиИКАнимации.Цель { конец = HumanBodyBones.RightHand,
                    положение = root.InverseTransformPoint(target) / scale,
                    подсказка = root.InverseTransformPoint(((Transform)Call(preview, "Кость", HumanBodyBones.RightLowerArm)).position + root.forward * .15f) / scale,
                    поворот = Quaternion.Inverse(root.rotation) * hand.rotation, вес = 1 };
                var muscles = new float[HumanTrait.MuscleCount];
                doc.ЗаписатьПозу(15, muscles, muscles, goal);
                Check(doc.КлючиБезЗапекания().Contains(15), "Ключ только IK.");
                Check((bool)Call(window, "ПодготовитьКСохранению"), "Запекание.");
                Check(doc.КлючиБезЗапекания().Length == 0, "Ключ запечён.");
                Call(window, "ПодготовитьПросмотр");
                Call(preview, "Сэмплировать", doc.Время(15));
                float error = Vector3.Distance(hand.position, target) / scale;
                Debug.Log("Stage030 результат " + path + " ошибка=" + error);
                Check(error < .065f, "Положение кисти в воспроизведении " + error);
                Call(preview, "Сэмплировать", .25f);
                Check(Vector3.Distance(hand.position, initialHand) / scale > .001f, "Промежуточная поза.");
                Call(window, "Перенести", 15, 20, true);
                Check(doc.КлючевыеКадры().Contains(20), "Копия ключа.");
                Call(window, "ПодготовитьПросмотр");
                Call(preview, "Сэмплировать", doc.Время(20));
                error = Vector3.Distance(hand.position, target) / scale;
                Check(error < .065f, "Воспроизведение копии IK " + error);
                Call(window, "Перенести", 20, 25, false);
                Check(!doc.КлючевыеКадры().Contains(20) && doc.КлючевыеКадры().Contains(25), "Перемещение ключа.");
                Call(window, "ПодготовитьПросмотр");
                Call(preview, "Сэмплировать", doc.Время(25));
                Check(Vector3.Distance(hand.position, target) / scale < .065f, "Воспроизведение переноса IK.");
            }
            finally
            {
                window.DiscardChanges();
                window.Close();
                if (clip != null) Object.DestroyImmediate(clip);
                Object.DestroyImmediate(model);
            }
        }
        Debug.Log("RUNITY_STAGE030_POSES_PASS");
    }

    public static void BuildUrp()
    {
        Guard();
        const string folder = "Assets/Stage030Urp";
        UniversalRenderPipelineAsset urp;
        if (!AssetDatabase.IsValidFolder(folder))
        {
            AssetDatabase.CreateFolder("Assets", "Stage030Urp");
            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, folder + "/Renderer.asset");
            urp = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(urp, folder + "/Pipeline.asset");
        }
        else urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(folder + "/Pipeline.asset");
        Check(urp != null, "Профиль URP.");
        GraphicsSettings.defaultRenderPipeline = urp;
        int level = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = urp; }
        QualitySettings.SetQualityLevel(level, false);
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.DefaultGameObjects, UnityEditor.SceneManagement.NewSceneMode.Single);
        Check(UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, folder + "/Scene.unity"), "Сцена.");
        Check(GraphicsSettings.currentRenderPipeline == urp, "Активный URP.");
        Check(AssetDatabase.LoadAssetAtPath<Material>("Assets/Runity/Runtime/Resources/Runity/Ткань.mat").shader.name ==
            "Universal Render Pipeline/Lit", "Исходный шейдер пакета.");
        string output = "D:/UnityProject/RunityTemp/Results/Stage030/URP/Stage030.exe";
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { folder + "/Scene.unity" },
            locationPathName = output, target = BuildTarget.StandaloneWindows64 });
        Check(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded && File.Exists(output), "Сборка URP.");
        Debug.Log("RUNITY_STAGE030_URP_PASS");
    }
}
#endif
