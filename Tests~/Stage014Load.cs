#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class Stage014Load
{
    const string Активен = "Runity014Load";
    const string Папка = Активен + "Folder";
    const string Слот = Активен + "Slot";
    static IEnumerator тест;
    static double срок;
    static int загрузок;
    static bool переходДоступенПриСобытии;
    static Stage014Load() => EditorApplication.playModeStateChanged += ПриСменеРежима;

    public static void Run()
    {
        string проект = System.IO.Directory.GetParent(Application.dataPath)?.Name;
        if (!Application.isBatchMode || проект != "Runity-012-Verification-20261218")
            throw new InvalidOperationException("Нужен отдельный проверочный проект Runity.");
        string имя = "__Runity014Load_" + Guid.NewGuid().ToString("N");
        string папка = "Assets/" + имя;
        AssetDatabase.CreateFolder("Assets", имя);
        SessionState.SetString(Папка, папка);
        SessionState.SetString(Слот, "__Stage014Load_" + Guid.NewGuid().ToString("N"));
        var сцена = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var объект = new GameObject("Счётчик проверки");
        объект.AddComponent<Сохраняемый>();
        объект.AddComponent<Счётчик>().начальное = 10;
        if (!EditorSceneManager.SaveScene(сцена, папка + "/Test.unity"))
            throw new InvalidOperationException("Не удалось сохранить проверочную сцену.");
        AssetDatabase.SaveAssets();
        SessionState.SetBool(Активен, true);
        EditorApplication.isPlaying = true;
    }

    static void Проверить(bool условие, string сообщение)
    {
        if (!условие) throw new InvalidOperationException(сообщение);
    }

    static Счётчик СчётчикНаСцене() => UnityEngine.Object.FindAnyObjectByType<Счётчик>();

    static IEnumerator Проверки()
    {
        int кадр = Time.frameCount + 3;
        while (Time.frameCount < кадр) yield return null;
        string слот = SessionState.GetString(Слот, "");
        string ключ = "Runity.Игра." + слот;
        Проверить(ЭкранЗагрузки.образец == null, "В проверочном проекте не должно быть общего экрана загрузки.");
        Сцены.экранЗагрузки = null;
        Сохраняемый.играЗагружена += ОбОтметкеЗагрузки;

        for (int вариант = 0; вариант < 2; вариант++)
        {
            if (вариант == 1)
            {
                var шаблон = new GameObject("Экран проверки", typeof(RectTransform), typeof(CanvasGroup), typeof(ЭкранЗагрузки))
                    .GetComponent<ЭкранЗагрузки>();
                шаблон.плавность = 0.15f;
                шаблон.минимальноеВремя = 0;
                var цель = шаблон.gameObject.AddComponent<Сохраняемый>();
                var действие = new Событие { объект = цель.gameObject,
                    компонент = "Сохраняемый/ СохранитьИгру (Строка слот)", _string = слот + ".Screen" };
                typeof(ЭкранЗагрузки).GetField("_приОкончанииЗагрузки", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(шаблон, new События { события = new List<Событие> { действие } });
                UnityEngine.Object.DontDestroyOnLoad(шаблон.gameObject);
                Сцены.экранЗагрузки = шаблон;
            }
            var счётчик = СчётчикНаСцене();
            Проверить(счётчик != null, "Нет счётчика на сцене.");
            счётчик.Установить(42);
            Сохраняемый.СохранитьИгру(слот);
            string json = PlayerPrefs.GetString(ключ);
            Проверить(!string.IsNullOrEmpty(json), "Слот не записан.");
            счётчик.Установить(99);
            int до = загрузок;
            Сохраняемый.ЗагрузитьИгру(слот);
            Проверить(Сохраняемый.идётЗагрузка, "Загрузка должна резервироваться сразу.");
            if (вариант == 1) Проверить(ЭкранЗагрузки.текущий != null, "Экран не начал появление.");
            string другой = json.Replace("\"значение\":42", "\"значение\":7");
            Проверить(другой != json, "Не удалось подготовить второй слот.");
            PlayerPrefs.SetString(ключ + ".B", другой);
            Сохраняемый.ЗагрузитьИгру(слот + ".B");
            Проверить(Сохраняемый.идётЗагрузка, "Повторный запрос снял блокировку первого.");
            Сохраняемый.СохранитьИгру(слот);
            Проверить(PlayerPrefs.GetString(ключ) == json, "Слот изменился во время перехода.");
            while (загрузок == до) yield return null;
            Проверить(!Сохраняемый.идётЗагрузка && (int)СчётчикНаСцене().значение == 42,
                "Сцена и счётчик должны восстановиться.");
            Проверить(переходДоступенПриСобытии, "Событие загрузки вызвано до освобождения перехода.");
            if (вариант == 1)
                Проверить(PlayerPrefs.HasKey(ключ + ".Screen"), "Событие окончания экрана не смогло сохранить игру.");
        }

        // Выключение экрана до начала операции отменяет ожидание загрузки.
        var новыйШаблон = new GameObject("Отмена проверки", typeof(RectTransform), typeof(CanvasGroup), typeof(ЭкранЗагрузки))
            .GetComponent<ЭкранЗагрузки>();
        новыйШаблон.плавность = 2;
        Сцены.экранЗагрузки = новыйШаблон;
        Сохраняемый.ЗагрузитьИгру(слот);
        var текущий = ЭкранЗагрузки.текущий;
        Проверить(текущий != null && Сохраняемый.идётЗагрузка, "Переход с экраном не начат.");
        текущий.gameObject.SetActive(false);
        Проверить(!Сохраняемый.идётЗагрузка, "Отмена экрана оставила блокировку загрузки.");
        Сохраняемый.играЗагружена -= ОбОтметкеЗагрузки;
    }

    static void ОбОтметкеЗагрузки()
    {
        загрузок++;
        переходДоступенПриСобытии = (bool)typeof(Сцены).GetProperty("МожноНачатьПереход",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
    }

    static void Шаг()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > срок) throw new TimeoutException("Время проверки истекло.");
            if (тест.MoveNext()) return;
            Debug.Log("PASS Runity 014 load");
            SessionState.SetInt(Активен + "Result", 0);
        }
        catch (Exception ошибка)
        {
            Debug.LogException(ошибка);
            SessionState.SetInt(Активен + "Result", 1);
        }
        EditorApplication.update -= Шаг;
        EditorApplication.isPlaying = false;
    }

    static void ПриСменеРежима(PlayModeStateChange режим)
    {
        if (!SessionState.GetBool(Активен, false)) return;
        if (режим == PlayModeStateChange.EnteredPlayMode)
        {
            загрузок = 0;
            тест = Проверки();
            срок = EditorApplication.timeSinceStartup + 90;
            EditorApplication.update += Шаг;
        }
        else if (режим == PlayModeStateChange.EnteredEditMode)
        {
            int результат = SessionState.GetInt(Активен + "Result", 1);
            string ключ = "Runity.Игра." + SessionState.GetString(Слот, "");
            PlayerPrefs.DeleteKey(ключ);
            PlayerPrefs.DeleteKey(ключ + ".B");
            PlayerPrefs.DeleteKey(ключ + ".Screen");
            PlayerPrefs.Save();
            string папка = SessionState.GetString(Папка, "");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.IsValidFolder(папка)) AssetDatabase.DeleteAsset(папка);
            SessionState.EraseBool(Активен);
            EditorApplication.Exit(результат);
        }
    }
}
#endif
