#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Stage014Scenes
{
    static void Проверить(bool условие, string описание)
    {
        if (!условие) throw new InvalidOperationException(описание);
    }

    static string Найти(string имя, out bool неоднозначно)
    {
        var метод = typeof(Сцены).GetMethod("ПутьВПроекте", BindingFlags.Static | BindingFlags.NonPublic,
            null, new[] { typeof(string), typeof(bool).MakeByRefType() }, null);
        object[] аргументы = { имя, false };
        string путь = (string)метод.Invoke(null, аргументы);
        неоднозначно = (bool)аргументы[1];
        return путь;
    }

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("Runity-012-Verification"))
            throw new InvalidOperationException("Нужен отдельный проверочный проект.");
        string папкаИмя = "__Runity014Scenes_" + Guid.NewGuid().ToString("N");
        string папка = "Assets/" + папкаИмя;
        var исходные = EditorBuildSettings.scenes;
        try
        {
            AssetDatabase.CreateFolder("Assets", папкаИмя);
            AssetDatabase.CreateFolder(папка, "A");
            AssetDatabase.CreateFolder(папка, "B");
            string имя = "Scene_" + папкаИмя;
            string а = папка + "/A/" + имя + ".unity";
            string б = папка + "/B/" + имя + ".unity";
            var сцена = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Проверить(EditorSceneManager.SaveScene(сцена, а), "Сохранение первой сцены");
            сцена = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Проверить(EditorSceneManager.SaveScene(сцена, б), "Сохранение второй сцены");

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(б, true), new EditorBuildSettingsScene(а, true) };
            Проверить(Найти(имя, out bool спорно) == б && !спорно, "Первый путь из списка сборки");
            Проверить(Найти(а, out спорно) == а && !спорно, "Полный путь однозначен");
            var статика = BindingFlags.Static | BindingFlags.NonPublic;
            var ожидание = typeof(Сохраняемый).GetField("ожидающаяИгра", статика);
            var прочитать = typeof(Сохраняемый).GetMethod("ПрочитатьСнимок", статика);
            var запомнить = typeof(Сохраняемый).GetMethod("ЗапомнитьОбъектыСцены", статика);
            object снимок = прочитать.Invoke(null, new object[] { JsonUtility.ToJson(new ДанныеСцены { сцена = имя, путьСцены = а }) });
            object прежнееОжидание = ожидание.GetValue(null);
            try
            {
                ожидание.SetValue(null, снимок);
                запомнить.Invoke(null, new object[] { сцена, LoadSceneMode.Single });
                Проверить(ReferenceEquals(ожидание.GetValue(null), снимок), "Одноимённая сцена не забирает загрузку");
                object копия = прочитать.Invoke(null, new object[] { JsonUtility.ToJson(new ДанныеСцены { сцена = имя, путьСцены = б }) });
                ожидание.SetValue(null, копия);
                запомнить.Invoke(null, new object[] { сцена, LoadSceneMode.Additive });
                Проверить(ReferenceEquals(ожидание.GetValue(null), копия), "Дополнительная сцена не забирает загрузку");
            }
            finally { ожидание.SetValue(null, прежнееОжидание); }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(б, false), new EditorBuildSettingsScene(а, true) };
            Проверить(Найти(имя, out спорно) == а && !спорно, "Отключённая сцена пропущена");
            EditorBuildSettings.scenes = Array.Empty<EditorBuildSettingsScene>();
            Проверить(Найти(имя, out спорно) == null && спорно, "Одинаковые имена вне сборки неоднозначны");
            Debug.Log("PASS Runity 014 scenes");
        }
        finally
        {
            EditorBuildSettings.scenes = исходные;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.IsValidFolder(папка)) AssetDatabase.DeleteAsset(папка);
        }
    }

    [Serializable]
    class ДанныеСцены
    {
        public int версия = 1;
        public string сцена;
        public string путьСцены;
    }
}
#endif
