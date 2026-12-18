#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Запускайте только в отдельном пустом проекте с Runity и копией RunityStage010PlayerProbe.cs.
// -batchmode -nographics -buildTarget Win64 -executeMethod Stage010Unity.Run
public static class Stage010Unity
{
    static int проверок;
    static void Проверить(bool условие, string описание)
    {
        if (!условие) throw new InvalidOperationException(описание);
        проверок++;
    }

    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            UnityEngine.SceneManagement.SceneManager.sceneCount != 1 ||
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().rootCount != 0 ||
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty ||
            AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Length != 0 ||
            EditorBuildSettings.scenes.Length != 0)
            throw new InvalidOperationException("Запустите в отдельном пустом проекте без сцен сборки.");

        foreach (string имя in new[] { "Башня", "Деревня", "Меню", "Сетевая игра" })
        {
            string путь = "Packages/com.zlatalgo.runity/Примеры/Демо-игра/" + имя + ".unity";
            Проверить(AssetDatabase.LoadAssetAtPath<SceneAsset>(путь) != null, "Нет сцены " + имя);
            var сцена = EditorSceneManager.OpenScene(путь, OpenSceneMode.Single);
            foreach (GameObject корень in сцена.GetRootGameObjects())
                foreach (Transform узел in корень.GetComponentsInChildren<Transform>(true))
                    Проверить(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(узел.gameObject) == 0,
                        "Отсутствует скрипт в " + имя + "/" + узел.name);
        }

        RunityStage010PlayerProbe.вызовыСеттера = 0;
        var связи = СвязиСUnity.Связи(typeof(RunityStage010PlayerProbe));
        Проверить(связи.Count == 0 && RunityStage010PlayerProbe.вызовыСеттера == 0,
            "Открытие инспектора не вызывает произвольный сеттер");
        Проверить(СвязиСUnity.Связи(typeof(Камера)).Count > 0, "Связи камеры доступны без пробы");

        var новая = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        string папка = "Assets/__RunityStage010Smoke_" + Guid.NewGuid().ToString("N");
        if (AssetDatabase.IsValidFolder(папка)) throw new InvalidOperationException("Папка проверки уже существует.");
        AssetDatabase.CreateFolder("Assets", Path.GetFileName(папка));
        ПроверитьЭкспорт(папка);
        string путьСцены = папка + "/Учебная сцена.unity";
        var камера = new GameObject("Камера", typeof(Camera));
        камера.AddComponent<Камера>();
        var счётчик = new GameObject("Счётчик").AddComponent<Счётчик>();
        var объектКнопки = new GameObject("Кнопка", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var кнопка = объектКнопки.AddComponent<КнопкаИнтерфейса>();
        var вариант = Событие.Варианты(счётчик.gameObject).Single(в => в.владелец == счётчик &&
            в.член.Name == nameof(Счётчик.Прибавить) && в.член is MethodInfo метод && метод.GetParameters().Length == 1);
        var событие = new Событие
        {
            объект = счётчик.gameObject, компонент = вариант.название, компонентЦели = счётчик,
            сигнатура = Событие.Подпись(вариант), типЦели = Событие.ИмяТипа(вариант.типЦели), _int = 1
        };
        var поле = typeof(КнопкаИнтерфейса).GetField("_приНажатии", BindingFlags.Instance | BindingFlags.NonPublic);
        поле.SetValue(кнопка, new События { события = new List<Событие> { событие } });
        var проба = new GameObject("Проверка игры").AddComponent<RunityStage010PlayerProbe>();
        проба.кнопка = кнопка;
        проба.счётчик = счётчик;
        Проверить(EditorSceneManager.SaveScene(новая, путьСцены), "Сохранение учебной сцены");
        var сборщикСети = Type.GetType("Stage010NetworkScene, com.zlatalgo.runity.network", true);
        string путьСети = (string)сборщикСети.GetMethod("Создать").Invoke(null, new object[] { папка });
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(путьСцены, true), new EditorBuildSettingsScene(путьСети, true) };
        try
        {
            string вывод = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Player", "RunitySmoke.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(вывод));
            var параметры = new BuildPlayerOptions
            {
                scenes = new[] { путьСцены, путьСети }, locationPathName = вывод,
                target = BuildTarget.StandaloneWindows64, subtarget = (int)StandaloneBuildSubtarget.Player,
                options = BuildOptions.None
            };
            // Позволяет проверить игровую логику на сервере без компиляции графических шейдеров.
            if (Environment.GetCommandLineArgs().Contains("-runity-server-build"))
                параметры.subtarget = (int)StandaloneBuildSubtarget.Server;
            BuildReport отчёт = BuildPipeline.BuildPlayer(параметры);
            Проверить(отчёт.summary.result == BuildResult.Succeeded, "Сборка учебной игры: " + отчёт.summary.result);
        }
        finally
        {
            EditorBuildSettings.scenes = EditorBuildSettings.scenes
                .Where(сцена => !сцена.path.StartsWith(папка + "/", StringComparison.Ordinal)).ToArray();
        }
        Debug.Log("PASS Runity 010 Unity: " + проверок + " проверок");
    }

    static void ПроверитьЭкспорт(string папка)
    {
        string путь = папка + "/Кадр.png";
        var картинка = new Texture2D(4, 4);
        картинка.SetPixels(Enumerable.Repeat(Color.white, 16).ToArray());
        картинка.Apply();
        File.WriteAllBytes(путь, картинка.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(картинка);
        AssetDatabase.ImportAsset(путь, ImportAssetOptions.ForceSynchronousImport);
        var импортёр = (TextureImporter)AssetImporter.GetAtPath(путь);
        импортёр.textureType = TextureImporterType.Default;
        импортёр.SaveAndReimport();
        var анимация = ScriptableObject.CreateInstance<КадроваяАнимация>();
        анимация.картинки.Add(AssetDatabase.LoadAssetAtPath<Texture2D>(путь));
        var данные = new SerializedObject(анимация);
        данные.FindProperty("_пикселейНаЕдиницу").floatValue = 50;
        данные.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(анимация, папка + "/Кадры.asset");
        var клип = АнимацияВКлип.Превратить(анимация, typeof(SpriteRenderer));
        Проверить(клип != null && ((TextureImporter)AssetImporter.GetAtPath(путь)).textureType == TextureImporterType.Default,
            "Экспорт не меняет импортёр исходной картинки");
        var привязка = AnimationUtility.GetObjectReferenceCurveBindings(клип).Single();
        var спрайт = AnimationUtility.GetObjectReferenceCurve(клип, привязка)[0].value as Sprite;
        Проверить(спрайт != null && Mathf.Approximately(спрайт.pixelsPerUnit, 50), "Экспорт сохраняет масштаб кадра");

        var звук = AudioClip.Create("PCM", 16, 1, 8000, false);
        var отсчёты = Enumerable.Repeat(0.25f, 16).ToArray();
        звук.SetData(отсчёты, 0);
        var прочитано = ОбрезкаЗвука.ПрочитатьОтсчёты(звук, out int каналов, out int частота);
        Проверить(каналов == 1 && частота == 8000 && прочитано.Length == 16 && Mathf.Approximately(прочитано[0], 0.25f),
            "Чтение PCM сохраняет данные");
        UnityEngine.Object.DestroyImmediate(звук);
    }
}
#endif
