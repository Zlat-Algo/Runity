#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.UnityLinker;
using UnityEngine;
using UnityEngine.SceneManagement;

// Сохраняет выбранные через инспектор поля и свойства при удалении кода,
// в том числе у пользовательских компонентов в сборках IL2CPP.
internal sealed class СохранениеИсточниковПередСборкой : IPreprocessBuildWithReport, IProcessSceneWithReport, IUnityLinkerProcessor
{
    static readonly HashSet<MemberInfo> члены = new();
    public int callbackOrder => 0;
    public void OnPreprocessBuild(BuildReport report)
    {
        члены.Clear();
        // Unity может использовать кэш уже обработанной сцены при повторной сборке.
        foreach (var запись in EditorBuildSettings.scenes)
        {
            if (!запись.enabled || string.IsNullOrEmpty(запись.path)) continue;
            Scene сцена = EditorSceneManager.OpenPreviewScene(запись.path);
            try { ПроверитьСцену(сцена); }
            finally { EditorSceneManager.ClosePreviewScene(сцена); }
        }
    }

    static void Добавить(ИсточникЗначения источник)
    {
        MemberInfo член = источник?.НайтиЧлен();
        if (член == null) return;
        члены.Add(член);
        Type тип = член is PropertyInfo свойство ? свойство.PropertyType : (член as FieldInfo)?.FieldType;
        MethodInfo формат = тип?.GetMethod(nameof(ToString), Type.EmptyTypes);
        if (формат?.DeclaringType != null && формат.DeclaringType != typeof(object) && формат.DeclaringType != typeof(ValueType)
            && формат.DeclaringType.Assembly != typeof(object).Assembly
            && !формат.DeclaringType.Assembly.GetName().Name.StartsWith("Unity", StringComparison.Ordinal))
            члены.Add(формат);
    }

    static void Проверить(GameObject объект)
    {
        foreach (var вывод in объект.GetComponentsInChildren<ВыводЗначения>(true))
        {
            Добавить(вывод.источник);
            if (вывод.формат == ФорматВыводаЗначения.ДваЗначения) Добавить(вывод.второйИсточник);
            if (вывод.источник != null && !вывод.источник.выбран && вывод.объект != null)
                foreach (var вариант in ВыводЗначения.Варианты(вывод.объект))
                    if (вариант.название == (string)вывод.поле) { члены.Add(вариант.член); break; }
        }
        foreach (var картинка in объект.GetComponentsInChildren<Картинка>(true)) Добавить(картинка.значениеИз);
    }

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null) return;
        ПроверитьСцену(scene);
    }

    static void ПроверитьСцену(Scene scene)
    {
        foreach (GameObject корень in scene.GetRootGameObjects()) Проверить(корень);
    }

    public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data)
    {
        // Префабы могут загружаться из Resources или создаваться из других префабов.
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab != null) Проверить(prefab);
        }
        var linker = new XElement("linker",
            члены.GroupBy(ч => ч.DeclaringType.Assembly.GetName().Name).Select(сборка =>
                new XElement("assembly", new XAttribute("fullname", сборка.Key), new XAttribute("ignoreIfMissing", "1"),
                    сборка.GroupBy(ч => ч.DeclaringType.IsGenericType ? ч.DeclaringType.GetGenericTypeDefinition() : ч.DeclaringType).Select(тип =>
                        new XElement("type", new XAttribute("fullname", тип.Key.FullName.Replace('+', '/')),
                            тип.Select(ч => new XElement(ч is PropertyInfo ? "property" : ч is MethodInfo ? "method" : "field",
                                new XAttribute("name", ч.Name))))))));
        // Library служит кэшем сборки Unity и не изменяет Assets.
        string папка = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "Runity"));
        Directory.CreateDirectory(папка);
        string путь = Path.Combine(папка, "value-sources-link.xml");
        new XDocument(linker).Save(путь);
        return путь;
    }
}
#endif
