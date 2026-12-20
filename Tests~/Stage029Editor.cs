#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Скопировать в Assets/Editor отдельного проекта под RunityTemp.
// Запустить Write, Reload, Run и VerifyProfiles в отдельных процессах Unity.
// Windows-билд использует встроенный рендерер тестового проекта.
[InitializeOnLoad]
public static class Stage029Editor
{
    const string Folder = "Assets/Stage029Test";
    const string Id = "02902902902902902902902902902902";
    const string State = "Runity.Stage029.State";
    const string ReloadState = "Runity.Stage029.Reload";
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static void Guard() => Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Нужен проверочный проект.");

    static Stage029Editor()
    {
        if (SessionState.GetInt(State, 0) != 0) EditorApplication.update += Продолжить;
        if (SessionState.GetBool(ReloadState, false)) EditorApplication.update += ПроверитьПерезагрузку;
    }

    public static void Reload()
    {
        Guard();
        var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/Исходник.anim");
        Check(source != null, "Исходник для перезагрузки.");
        var window = EditorWindow.CreateWindow<РедакторАнимацийГуманоидов>();
        typeof(РедакторАнимацийГуманоидов).GetMethod("ОткрытьКлип", Flags).Invoke(window, new object[] { source });
        var doc = (РедактированиеКлипа)typeof(РедакторАнимацийГуманоидов).GetField("документ", Flags).GetValue(window);
        var muscles = new float[HumanTrait.MuscleCount];
        doc.ЗаписатьПозу(120, muscles, muscles, new НастройкиИКАнимации.Цель {
            конец = HumanBodyBones.RightFoot, поворот = Quaternion.identity, вес = 1 });
        typeof(РедакторАнимацийГуманоидов).GetMethod("ОбновитьСписок", Flags).Invoke(window, null);
        Check(window.hasUnsavedChanges, "Окно должно быть изменено.");
        SessionState.SetBool(ReloadState, true);
        string trigger = Application.dataPath + "/Editor/Stage029ReloadTrigger.cs";
        Check(!File.Exists(trigger), "Путь проверки занят.");
        File.WriteAllText(trigger, "internal static class Stage029ReloadTrigger { }");
        AssetDatabase.Refresh();
    }

    static void ПроверитьПерезагрузку()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        EditorApplication.update -= ПроверитьПерезагрузку;
        SessionState.SetBool(ReloadState, false);
        try
        {
            var window = Resources.FindObjectsOfTypeAll<РедакторАнимацийГуманоидов>().Single();
            var doc = (РедактированиеКлипа)typeof(РедакторАнимацийГуманоидов).GetField("документ", Flags).GetValue(window);
            Check(doc != null && doc.Изменён && doc.КлючевыеКадры().Contains(120), "Открытое окно восстановлено после перезагрузки.");
            window.DiscardChanges(); window.Close();
            Debug.Log("RUNITY_STAGE029_RELOAD_PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Fail(e); }
    }

    public static void Write()
    {
        Guard();
        Check(!AssetDatabase.IsValidFolder(Folder) && ВосстановлениеАнимаций.Прочитать(Id) == null, "Путь проверки занят.");
        AssetDatabase.CreateFolder("Assets", "Stage029Test");
        var source = new AnimationClip { name = "Исходник", frameRate = 30 };
        var material = new Material(Shader.Find("Standard"));
        AssetDatabase.CreateAsset(material, Folder + "/Материал.mat");
        AnimationUtility.SetEditorCurve(source, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.x"),
            AnimationCurve.Linear(0, 1, 1, 3));
        AnimationUtility.SetObjectReferenceCurve(source, EditorCurveBinding.PPtrCurve("Prop", typeof(MeshRenderer), "m_Materials.Array.data[0]"),
            new[] { new ObjectReferenceKeyframe { time = 0, value = material } });
        AnimationUtility.SetAnimationEvents(source, new[] { new AnimationEvent { time = .5f, functionName = "Marker", objectReferenceParameter = material } });
        AssetDatabase.CreateAsset(source, Folder + "/Исходник.anim");
        AssetDatabase.SaveAssetIfDirty(source);
        using (var doc = new РедактированиеКлипа(source))
        {
            var muscles = new float[HumanTrait.MuscleCount];
            var goal = new НастройкиИКАнимации.Цель { конец = HumanBodyBones.LeftHand, положение = Vector3.one,
                подсказка = Vector3.up, поворот = Quaternion.identity, вес = .75f };
            doc.ЗаписатьПозу(60, muscles, muscles, goal);
            Check(doc.КлючевыеКадры().Contains(60) && doc.ПоследнийКадр == 60, "Ключ только IK отсутствует.");
            Check(doc.КопироватьКадр(60) != null, "Буфер IK.");
            Check(doc.ПеренестиКадр(60, 75, false) && doc.КлючевыеКадры().Contains(75), "Перемещение IK.");
            Check(doc.ПеренестиКадр(75, 90, true) && doc.КлючевыеКадры().Contains(90), "Копия IK.");
            Check(doc.УдалитьКадр(90) && !doc.КлючевыеКадры().Contains(90), "Удаление IK.");
            doc.Отменить();
            var buffer = doc.КопироватьКадр(90);
            Check(doc.ВставитьКадр(buffer, 105) && doc.КлючевыеКадры().Contains(105), "Вставка IK.");
            ВосстановлениеАнимаций.Записать(Id, doc, 75);
        }
        Debug.Log("RUNITY_STAGE029_WRITE_PASS");
    }

    public static void Run()
    {
        Guard();
        try
        {
            var record = ВосстановлениеАнимаций.Прочитать(Id);
            Check(record != null && record.кадр == 75, "Нет записи восстановления.");
            using (var doc = ВосстановлениеАнимаций.Восстановить(record))
            {
                Check(doc.Изменён && doc.Исходный != null && doc.Исходный.name == "Исходник", "Исходник и состояние.");
                Check(doc.КлючевыеКадры().Contains(75) && doc.КлючевыеКадры().Contains(105), "Ключи IK после перезапуска.");
                Check(doc.ИК.ключи.All(k => k.цели.Count == 1 && k.цели[0].конец == HumanBodyBones.LeftHand), "Цели IK.");
                var binding = AnimationUtility.GetObjectReferenceCurveBindings(doc.Клип).Single();
                Check(AnimationUtility.GetObjectReferenceCurve(doc.Клип, binding)[0].value != null, "Ссылка на материал.");
                Check(AnimationUtility.GetAnimationEvents(doc.Клип).Single().objectReferenceParameter != null, "Ссылка события.");
                var copy = doc.СохранитьКак(Folder + "/Копия.anim");
                Check(copy != null && !doc.Изменён, "Сохранение восстановленного клипа.");
            }
            ВосстановлениеАнимаций.Удалить(Id);
            Check(ВосстановлениеАнимаций.Прочитать(Id) == null, "Удаление рабочей копии.");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Проверка сборки");
            Check(EditorSceneManager.SaveScene(scene, Folder + "/Первая.unity"), "Первая сцена.");
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Check(EditorSceneManager.SaveScene(scene, Folder + "/Вторая.unity"), "Вторая сцена.");
            // Создаём штатные профили средствами Unity для текущей платформы.
            var guid = typeof(EditorUserBuildSettings).GetProperty("activePlatformGuid", Flags);
            Check(guid != null, "Unity не предоставила GUID платформы.");
            object platform = guid.GetValue(null);
            var create = typeof(BuildProfile).GetMethod("CreateBuildProfile", Flags);
            Check(create != null, "Фабрика профилей Unity недоступна.");
            foreach (string name in new[] { "Stage029A", "Stage029B" })
            {
                var p = (BuildProfile)create.Invoke(null, new object[] { platform, name, null });
                Check(p != null, "Создание профиля.");
                p.overrideGlobalScenes = true;
                p.scenes = new[] { new EditorBuildSettingsScene(Folder + (name.EndsWith("A") ? "/Первая.unity" : "/Вторая.unity"), true) };
                EditorUtility.SetDirty(p); AssetDatabase.SaveAssetIfDirty(p);
                SessionState.SetString(name, AssetDatabase.GetAssetPath(p));
            }
            SessionState.SetInt(State, 1);
            EditorApplication.update += Продолжить;
        }
        catch (Exception e) { Fail(e); }
    }

    // Для повторного запуска сборки после прерывания долгой компиляции шейдеров.
    public static void ResumeBuild()
    {
        Guard();
        var a = AssetDatabase.LoadAssetAtPath<BuildProfile>("Assets/Settings/Build Profiles/Stage029A.asset");
        var b = AssetDatabase.LoadAssetAtPath<BuildProfile>("Assets/Settings/Build Profiles/Stage029B.asset");
        Check(a != null && b != null, "Профили для повторной сборки.");
        SessionState.SetString("Stage029A", AssetDatabase.GetAssetPath(a));
        SessionState.SetString("Stage029B", AssetDatabase.GetAssetPath(b));
        SessionState.SetInt(State, 1);
        EditorApplication.update += Продолжить;
    }

    static void ПодготовитьРендерер()
    {
        UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = null;
        int original = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = null;
        }
        QualitySettings.SetQualityLevel(original, false);
        // Материал копии пакета использует URP/Lit. Для быстрой проверки сборки меняем только тестовую копию.
        var fabric = AssetDatabase.LoadAssetAtPath<Material>("Assets/Runity/Runtime/Resources/Runity/Ткань.mat");
        var standard = Shader.Find("Standard");
        Check(fabric != null && standard != null, "Материал тестового проекта.");
        fabric.shader = standard;
        EditorUtility.SetDirty(fabric);
        AssetDatabase.SaveAssets();
    }

    public static void VerifyProfiles()
    {
        Guard();
        var a = AssetDatabase.LoadAssetAtPath<BuildProfile>("Assets/Settings/Build Profiles/Stage029A.asset");
        var b = AssetDatabase.LoadAssetAtPath<BuildProfile>("Assets/Settings/Build Profiles/Stage029B.asset");
        Check(a != null && b != null && a.overrideGlobalScenes && b.overrideGlobalScenes, "Сохранённые профили.");
        Check(a.GetScenesForBuild().Single().path.EndsWith("Первая.unity") &&
            b.GetScenesForBuild().Single().path.EndsWith("Вторая.unity"), "Сохранённые сцены.");
        string key = "Runity.BuildOutput." + Application.dataPath + "." +
            AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(a));
        Check(EditorPrefs.GetString(key, "") == "путь A", "Путь профиля после перезапуска.");
        EditorPrefs.DeleteKey(key);
        var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/Исходник.anim");
        using (var doc = new РедактированиеКлипа(source))
        {
            var muscles = new float[HumanTrait.MuscleCount];
            doc.ЗаписатьПозу(150, muscles, muscles, new НастройкиИКАнимации.Цель {
                конец = HumanBodyBones.LeftFoot, поворот = Quaternion.identity, вес = 1 });
            string id = ВосстановлениеАнимаций.НовыйId();
            try
            {
                ВосстановлениеАнимаций.Записать(id, doc, 150);
                string generation = ВосстановлениеАнимаций.Прочитать(id).поколение;
                ВосстановлениеАнимаций.Записать(id, doc, 151);
                var record = ВосстановлениеАнимаций.Прочитать(id);
                Check(record.поколение != generation && record.кадр == 151, "Замена рабочей копии.");
                using (var restored = ВосстановлениеАнимаций.Восстановить(record))
                    Check(restored.КлючевыеКадры().Contains(150), "Чтение нового поколения.");
            }
            finally { ВосстановлениеАнимаций.Удалить(id); }
        }
        Debug.Log("RUNITY_STAGE029_PERSISTENCE_PASS");
    }

    static void Продолжить()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        EditorApplication.update -= Продолжить;
        try
        {
            var a = AssetDatabase.LoadAssetAtPath<BuildProfile>(SessionState.GetString("Stage029A", ""));
            var b = AssetDatabase.LoadAssetAtPath<BuildProfile>(SessionState.GetString("Stage029B", ""));
            Check(a != null && b != null, "Профили Unity.");
            Check(ПодготовкаСборки.Профили().Contains(a) && ПодготовкаСборки.Профили().Contains(b), "Список профилей.");
            int state = SessionState.GetInt(State, 0);
            if (state == 1)
            {
                SessionState.SetInt(State, 2); BuildProfile.SetActiveBuildProfile(a);
            }
            else if (state == 2)
            {
                Check(BuildProfile.GetActiveBuildProfile() == a && ПодготовкаСборки.Сцены().Single().EndsWith("Первая.unity"), "Профиль A.");
                ПодготовкаСборки.ПутьВывода = "путь A";
                SessionState.SetInt(State, 3); BuildProfile.SetActiveBuildProfile(b);
            }
            else if (state == 3)
            {
                Check(BuildProfile.GetActiveBuildProfile() == b && ПодготовкаСборки.Сцены().Single().EndsWith("Вторая.unity"), "Профиль B.");
                Check(ПодготовкаСборки.ПутьВывода != "путь A", "Независимые пути.");
                SessionState.SetInt(State, 4);
                BuildProfile.SetActiveBuildProfile(a);
            }
            else if (state == 4)
            {
                Check(BuildProfile.GetActiveBuildProfile() == a && ПодготовкаСборки.ПутьВывода == "путь A", "Сохранение пути A.");
                Check(ПодготовкаСборки.Проверить().Length == 0, "Проверка сборки.");
                ПодготовитьРендерер();
                string output = Path.GetFullPath("D:/UnityProject/RunityTemp/Results/Stage029/Player/Stage029.exe");
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                var report = ПодготовкаСборки.Собрать(output);
                Check(report.summary.result == BuildResult.Succeeded && File.Exists(output), "Сборка игры.");
                BuildProfile.SetActiveBuildProfile(null);
                EditorApplication.update -= Продолжить;
                SessionState.SetInt(State, 0);
                Debug.Log("RUNITY_STAGE029_PASS");
                EditorApplication.Exit(0); return;
            }
            else throw new Exception("Неизвестный этап.");
            EditorApplication.update += Продолжить;
        }
        catch (Exception e) { Fail(e); }
    }

    static void Fail(Exception e)
    {
        SessionState.SetInt(State, 0); Debug.LogException(e); EditorApplication.Exit(1);
    }
}
#endif
