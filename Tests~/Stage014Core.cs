#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class Stage014Core
{
    const string Ключ = "Runity014Core";

    static Stage014Core() => EditorApplication.playModeStateChanged += ПриСменеРежима;

    public static void Run()
    {
        if (!Application.isBatchMode || !(Application.dataPath.Contains("Runity-014-Verification") ||
            Application.dataPath.Contains("Runity-012-Verification")))
            throw new InvalidOperationException("Нужен отдельный проверочный проект Runity.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Ключ, true);
        EditorApplication.isPlaying = true;
    }

    static void Проверить(bool условие, string сообщение)
    {
        if (!условие) throw new InvalidOperationException(сообщение);
    }

    static void ВызватьСкрытыйМетод(object объект, string имя, params object[] аргументы)
    {
        MethodInfo метод = объект.GetType().GetMethod(имя, BindingFlags.Instance | BindingFlags.NonPublic);
        Проверить(метод != null, "Не найден метод " + имя);
        метод.Invoke(объект, аргументы);
    }

    static void ПроверитьСчётчик()
    {
        var объект = new GameObject("Проверка счётчика");
        var счётчик = объект.AddComponent<Счётчик>();
        счётчик.начальное = 10;
        // Изменение до Start, как из Awake другого объекта.
        счётчик.Прибавить();
        Проверить((int)счётчик.значение == 11, "Прибавление должно учитывать начальное значение");
        ВызватьСкрытыйМетод(счётчик, "Start");
        Проверить((int)счётчик.значение == 11, "Start не должен затирать раннее изменение");

        объект.SetActive(false);
        счётчик.Убавить(3);
        Проверить((int)счётчик.значение == 8, "Изменение выключенного счётчика");
        ВызватьСкрытыйМетод(счётчик, "УстановитьТихо", 42);
        ВызватьСкрытыйМетод(счётчик, "Start");
        Проверить((int)счётчик.значение == 42, "Восстановленное значение должно сохраниться");
        UnityEngine.Object.DestroyImmediate(объект);

        // Именованное сохранение должно загрузиться до раннего прибавления.
        const string список = "Runity.Прогресс.Ключи";
        bool былСписок = PlayerPrefs.HasKey(список);
        string старыйСписок = PlayerPrefs.GetString(список, "");
        string имя = "Stage014." + Guid.NewGuid().ToString("N");
        string ключ = Сохранения.КлючПрогресса("Счётчик." + имя);
        try
        {
            PlayerPrefs.SetInt(ключ, 7);
            объект = new GameObject("Проверка сохранённого счётчика");
            счётчик = объект.AddComponent<Счётчик>();
            счётчик.начальное = 10;
            счётчик.сохранятьПодИменем = имя;
            счётчик.Прибавить();
            ВызватьСкрытыйМетод(счётчик, "Start");
            Проверить((int)счётчик.значение == 8 && PlayerPrefs.GetInt(ключ) == 8,
                "Раннее изменение должно учитывать сохранённое значение");
        }
        finally
        {
            if (объект != null) UnityEngine.Object.DestroyImmediate(объект);
            PlayerPrefs.DeleteKey(ключ);
            if (былСписок) PlayerPrefs.SetString(список, старыйСписок);
            else PlayerPrefs.DeleteKey(список);
        }
    }

    static void ПроверитьКэш()
    {
        FieldInfo поле = typeof(Событие).GetField("найденные", BindingFlags.Static | BindingFlags.NonPublic);
        Проверить(поле != null, "Не найден кэш событий");
        var кэш = (IDictionary)поле.GetValue(null);
        GameObject перваяЦель = null;
        for (int i = 0; i < 600; i++)
        {
            var объект = new GameObject("Временная цель");
            if (i == 0) перваяЦель = объект;
            var счётчик = объект.AddComponent<Счётчик>();
            var действие = new Событие { объект = объект, компонент = "Счётчик/ Прибавить ()" };
            действие.Вызвать();
            if (i == 0)
            {
                действие.Вызвать();
                Проверить((int)счётчик.значение == 2, "Повторный вызов из кэша");
            }
            else Проверить((int)счётчик.значение == 1, "Вызов действия на временной цели");
            UnityEngine.Object.DestroyImmediate(объект);
            Проверить(кэш.Count <= 512, "Кэш удерживает слишком много целей");
        }
        // После переполнения старые уничтоженные цели должны быть освобождены.
        foreach (object ключ in кэш.Keys)
        {
            object цель = ключ.GetType().GetField("Item1").GetValue(ключ);
            Проверить(!ReferenceEquals(цель, перваяЦель), "Кэш удерживает старую уничтоженную цель");
        }
    }

    static void ПриСменеРежима(PlayModeStateChange состояние)
    {
        if (!SessionState.GetBool(Ключ, false)) return;
        if (состояние == PlayModeStateChange.EnteredPlayMode)
        {
            try
            {
                ПроверитьСчётчик();
                ПроверитьКэш();
                Debug.Log("PASS Runity 014: счётчик и кэш событий");
                SessionState.SetInt(Ключ + "Result", 0);
            }
            catch (Exception ошибка)
            {
                Debug.LogException(ошибка);
                SessionState.SetInt(Ключ + "Result", 1);
            }
            EditorApplication.isPlaying = false;
        }
        else if (состояние == PlayModeStateChange.EnteredEditMode)
        {
            int результат = SessionState.GetInt(Ключ + "Result", 1);
            SessionState.EraseBool(Ключ);
            EditorApplication.Exit(результат);
        }
    }
}
#endif
