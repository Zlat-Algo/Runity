#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;

// Скопируйте этот файл в Assets/Editor пустого проверочного проекта с Runity.
public static class Stage005Unity
{
    [MenuItem("Runity/Проверки/Этап 005 (пустой проект)")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            UnityEngine.SceneManagement.SceneManager.sceneCount != 1 ||
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().rootCount != 0 ||
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty ||
            EditorBuildSettings.scenes.Length != 0 ||
            AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Length != 0 ||
            AssetDatabase.FindAssets("t:СписокСцен", new[] { "Assets" }).Length != 0)
            throw new InvalidOperationException("Запустите проверки в пустом проекте без списка сцен сборки.");

        VideoClip образец = Selection.activeObject as VideoClip;
        if (образец == null)
            образец = AssetDatabase.LoadAssetAtPath<VideoClip>("Packages/com.zlatalgo.runity/Примеры/Демо-игра/Видео/Кристаллы.mp4");
        string образецMp4 = образец != null ? AssetDatabase.GetAssetPath(образец) : null;
        if (образецMp4 != null && образецMp4.StartsWith("Packages/"))
        {
            var пакет = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(образецMp4);
            if (пакет != null)
            {
                string корень = string.Join("/", образецMp4.Split('/').Take(2));
                образецMp4 = Path.Combine(пакет.resolvedPath, образецMp4.Substring(корень.Length + 1));
            }
        }
        string имя = "__RunityStage005_" + Guid.NewGuid().ToString("N");
        string папка = "Assets/" + имя;
        AssetDatabase.CreateFolder("Assets", имя);

        try
        {
            Require(EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), папка + "/Основа.unity"), "Не удалось сохранить исходную сцену проверки.");
            ПроверитьСцены(папка);
            ПроверитьВидео(папка, образецMp4);
            Debug.Log("PASS Runity 005: список сцен и публикация видео");
        }
        finally
        {
            EditorBuildSettings.scenes = EditorBuildSettings.scenes
                .Where(сцена => !сцена.path.StartsWith(папка + "/", StringComparison.Ordinal)).ToArray();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(папка);
        }
    }

    static void ПроверитьСцены(string папка)
    {
        string отключена = СоздатьСцену(папка, "Отключена");
        string активна = СоздатьСцену(папка, "Активна");
        string толькоВАссете = СоздатьСцену(папка, "Из старого списка");
        string новая = СоздатьСцену(папка, "Добавлена кнопкой");
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(отключена, false),
            new EditorBuildSettingsScene(активна, true)
        };

        var список = ScriptableObject.CreateInstance<СписокСцен>();
        var сериализация = new SerializedObject(список);
        var старые = сериализация.FindProperty("_сцены");
        старые.arraySize = 2;
        старые.GetArrayElementAtIndex(0).objectReferenceValue = AssetDatabase.LoadAssetAtPath<SceneAsset>(отключена);
        старые.GetArrayElementAtIndex(1).objectReferenceValue = AssetDatabase.LoadAssetAtPath<SceneAsset>(толькоВАссете);
        сериализация.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(список, папка + "/Старый список.asset");

        список.ВзятьИзНастроекСборки();
        Require(EditorBuildSettings.scenes.Length == 3 && !EditorBuildSettings.scenes[0].enabled &&
            !EditorBuildSettings.scenes[2].enabled, "Первичный перенос потерял сцену или включил отключённую.");
        Invoke(typeof(СписокСцен), "ДобавитьВСборку", отключена);
        Invoke(typeof(СписокСцен), "ДобавитьВСборку", новая);
        Invoke(typeof(СписокСцен), "ДобавитьВСборку", новая);
        список.Применить(); // Устаревшая копия не должна удалить новую запись.
        Require(EditorBuildSettings.scenes.Length == 4 && EditorBuildSettings.scenes[3].path == новая,
            "Сцена потерялась либо появилась повторная запись.");

        список.ВзятьИзНастроекСборки();
        список.сцены.Reverse();
        список.Применить();
        Require(EditorBuildSettings.scenes[0].path == новая &&
            !EditorBuildSettings.scenes.Single(сцена => сцена.path == отключена).enabled,
            "Смена порядка изменила состояние сцены.");

        список.сцены.Remove(AssetDatabase.LoadAssetAtPath<SceneAsset>(толькоВАссете));
        список.Применить();
        список.ВзятьИзНастроекСборки();
        Require(!EditorBuildSettings.scenes.Any(сцена => сцена.path == толькоВАссете),
            "Повторная синхронизация вернула удалённую сцену.");
    }

    static string СоздатьСцену(string папка, string имя)
    {
        string путь = папка + "/" + имя + ".unity";
        var текущая = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var сцена = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try { Require(EditorSceneManager.SaveScene(сцена, путь), "Не удалось создать временную сцену."); }
        finally
        {
            EditorSceneManager.CloseScene(сцена, true);
            if (текущая.IsValid()) UnityEngine.SceneManagement.SceneManager.SetActiveScene(текущая);
        }
        return путь;
    }

    static void ПроверитьВидео(string папка, string образецMp4)
    {
        string mp4 = папка + "/Клип.mp4";
        string webm = папка + "/Клип.webm";
        string временный = Path.GetTempFileName();
        byte[] исходник = { 10, 20, 30 };
        byte[] мета = System.Text.Encoding.UTF8.GetBytes("fileFormatVersion: 2\nguid: " + Guid.NewGuid().ToString("N") + "\n");

        // Данные создаются без Refresh, чтобы не запустить автоперевод WebM.
        File.WriteAllBytes(webm, исходник);
        File.WriteAllBytes(webm + ".meta", мета);
        try
        {
            File.WriteAllBytes(mp4 + ".meta", мета);
            ОжидатьОшибкуВидео(временный, mp4);
            Require(!File.Exists(mp4) && File.ReadAllBytes(mp4 + ".meta").SequenceEqual(мета),
                "Осиротевший .meta изменился.");
            File.Delete(mp4 + ".meta");

            File.WriteAllBytes(mp4, исходник);
            ОжидатьОшибкуВидео(временный, mp4);
            Require(File.ReadAllBytes(mp4).SequenceEqual(исходник), "Занятый MP4 изменился.");
            File.Delete(mp4);

            File.WriteAllBytes(временный, исходник);
            ОжидатьОшибкуВидео(временный, mp4);
            Require(!File.Exists(mp4) && !File.Exists(mp4 + ".meta"), "Неудачный импорт заблокировал повтор.");
            Require(File.ReadAllBytes(webm).SequenceEqual(исходник) && File.ReadAllBytes(webm + ".meta").SequenceEqual(мета),
                "После сбоя изменился исходный WebM или его .meta.");

            if (string.Equals(Path.GetExtension(образецMp4), ".mp4", StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(образецMp4, временный, true);
                Invoke(typeof(КонвертацияФорматов), "ОпубликоватьВидео", временный, mp4);
                var результат = AssetDatabase.LoadAssetAtPath<VideoClip>(mp4);
                Require(результат != null, "Правильный MP4 не распознан.");
                byte[] метаMp4 = File.ReadAllBytes(mp4 + ".meta");
                ОжидатьОшибкуВидео(временный, mp4);
                Require(File.ReadAllBytes(mp4 + ".meta").SequenceEqual(метаMp4) &&
                    File.ReadAllBytes(mp4).SequenceEqual(File.ReadAllBytes(временный)) &&
                    File.ReadAllBytes(webm).SequenceEqual(исходник) &&
                    File.ReadAllBytes(webm + ".meta").SequenceEqual(мета), "Повторная публикация изменила существующие файлы.");
            }
            else Debug.Log("Успешный импорт пропущен. Для него выделите импортированный MP4 перед проверкой.");
        }
        finally
        {
            File.Delete(временный);
            File.Delete(webm);
            File.Delete(webm + ".meta");
        }
    }

    static void ОжидатьОшибкуВидео(string временный, string mp4)
    {
        try { Invoke(typeof(КонвертацияФорматов), "ОпубликоватьВидео", временный, mp4); }
        catch (TargetInvocationException ошибка) when (ошибка.InnerException is IOException) { return; }
        throw new Exception("Публикация ошибочно сообщила об успехе.");
    }

    static void Invoke(Type тип, string имя, params object[] аргументы) =>
        тип.GetMethod(имя, BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, аргументы);

    static void Require(bool условие, string причина)
    {
        if (!условие) throw new Exception(причина);
    }
}
#endif
