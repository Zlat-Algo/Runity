#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Stage012Unity
{
    static int проверок;
    static void Проверить(bool условие, string сообщение)
    {
        if (!условие) throw new InvalidOperationException(сообщение);
        проверок++;
    }

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("Runity-012-Verification"))
            throw new InvalidOperationException("Запускайте только в отдельном проверочном проекте этапа 012.");
        проверок = 0;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var объект = new GameObject("Составное тело");
        var первый = объект.AddComponent<КоллайдерКуб>();
        var второй = объект.AddComponent<КоллайдерКуб>();
        // Reset привязывает отдельный BoxCollider и при программном добавлении.
        if (первый.оригинал == null || второй.оригинал == null || первый.оригинал == второй.оригинал)
        {
            MethodInfo reset = typeof(Коллайдер3D).GetMethod("Reset", BindingFlags.Instance | BindingFlags.NonPublic);
            reset.Invoke(первый, null);
            reset.Invoke(второй, null);
        }
        Проверить(первый.оригинал is BoxCollider && второй.оригинал is BoxCollider &&
            первый.оригинал != второй.оригинал, "Две обёртки должны управлять разными BoxCollider");
        первый.размер = new Vector3(2, 2, 2);
        второй.размер = Vector3.one;
        второй.центр = new Vector3(3, 0, 0);
        var тело = объект.AddComponent<ФизическоеТело>();
        тело.плотность = 10f;
        тело.использоватьПлотность = true;
        Проверить(Mathf.Abs(тело.оригинал.mass - 90) < 0.1f, "Масса составного тела");
        var ребёнок = new GameObject("Дочерняя часть");
        ребёнок.transform.SetParent(объект.transform, false);
        ребёнок.AddComponent<BoxCollider>().size = Vector3.one * 2;
        typeof(ФизическоеТело).GetMethod("ПроверитьПлотность", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(тело, new object[] { null });
        Проверить(Mathf.Abs(тело.оригинал.mass - 170) < 0.1f, "Масса дочернего коллайдера");
        тело.автоЦентрТяжести = false;
        тело.центрТяжести = new Vector3(0, -0.5f, 0);
        Проверить(!тело.оригинал.automaticCenterOfMass, "Ручной центр тяжести");
        тело.автоЦентрТяжести = true;
        Проверить(тело.оригинал.automaticCenterOfMass, "Автоцентр тяжести");
        тело.масса = 12f;
        Проверить(!(bool)тело.использоватьПлотность && Mathf.Abs(тело.оригинал.mass - 12) < 0.01f, "Ручная масса");
        Проверить(Mathf.Abs((float)тело.плотность - 12f / 17f) < 0.001f, "Плотность следует за массой");
        Vector3 центрДо = тело.оригинал.centerOfMass;
        тело.плотность = 5f;
        Проверить(Mathf.Abs(тело.оригинал.mass - 85f) < 0.01f, "Масса следует за плотностью");
        var пересчитать = typeof(ФизическоеТело).GetMethod("ПроверитьПлотность", BindingFlags.Instance | BindingFlags.NonPublic);
        for (int i = 0; i < 5; i++)
            Проверить(!(bool)пересчитать.Invoke(тело, new object[] { null }) &&
                (центрДо - тело.оригинал.centerOfMass).sqrMagnitude < 0.000001f,
                "При неизменных коллайдерах масса не перезаписывается и автоцентр остаётся прежним");
        var вода = new GameObject("Вода").AddComponent<Вода>();
        вода.течение = new Vector3(2, 0, -1);
        var поток = (Vector3)typeof(Вода).GetMethod("ДвижениеВолны", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(вода, new object[] { Vector3.zero });
        Проверить(поток.sqrMagnitude > 0.1f, "Течение передаётся плавающим объектам");
        Проверить(Resources.Load<Material>("Runity/Вода")?.shader != null, "Материал воды");
        Проверить(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath("7ceee99a12434931bd90d716d64baf64")) != null,
            "Импорт модели машины");
        Проверить(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath("6cc5bf0b56bb4ddaa6c2f5c50857f5fd")) != null,
            "Импорт корпуса");
        Проверить(Type.GetType("АтласКартинок, Runity.Editor") != null, "Редактор атласа");
        var shader = Resources.Load<Shader>("Runity/Вода");
        Проверить(shader != null && !Array.Exists(ShaderUtil.GetShaderMessages(shader), m => m.severity.ToString() == "Error"),
            "Компиляция шейдера воды");
        var миграция = typeof(ОбновлениеПроекта).GetMethod("МожноИзменять", BindingFlags.Static | BindingFlags.NonPublic);
        Проверить(!(bool)миграция.Invoke(null, new object[] { "Packages/com.zlatalgo.runity/Пример.asset" }),
            "Миграция не изменяет пакет");
        var задания = AssetDatabase.FindAssets("t:Задание", new[] { "Packages/com.zlatalgo.runity" });
        Проверить(задания.Length > 0, "Примеры заданий в пакете");
        var снимки = new System.Collections.Generic.Dictionary<Задание, string>();
        foreach (string guid in задания)
        {
            var задание = AssetDatabase.LoadAssetAtPath<Задание>(AssetDatabase.GUIDToAssetPath(guid));
            Проверить(задание != null && задание.идентификатор == guid, "Постоянный номер задания");
            снимки[задание] = EditorJsonUtility.ToJson(задание);
            var номера = new System.Collections.Generic.HashSet<string>();
            foreach (var цель in задание.цели)
                Проверить(цель != null && !string.IsNullOrEmpty(цель.идентификатор) && номера.Add(цель.идентификатор),
                    "Постоянный номер цели задания");
        }
        typeof(Задание).Assembly.GetType("ПодготовкаЗаданий", true)
            .GetMethod("Подготовить", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        foreach (var снимок in снимки)
            Проверить(EditorJsonUtility.ToJson(снимок.Key) == снимок.Value, "Подготовка не меняет задания пакета");
        var пакеты = typeof(ОбновлениеПроекта).Assembly.GetType("ПакетыRunity", true);
        object[] поиск = { "com.unity.render-pipelines.universal", false };
        var ссылки = (System.Collections.Generic.List<string>)пакеты.GetMethod("НайтиСсылки", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, поиск);
        Проверить((bool)поиск[1] && ссылки.Count > 0, "Проверка ссылок на установленный пакет");
        Debug.Log("PASS Runity 012: " + проверок + " проверок");
    }
}
#endif
