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
        if (член == null && источник != null && источник.сДругим)
            член = ЧленИзПодписи(источник.ПодписьДляДиагностики);
        ДобавитьЧлен(член);
    }

    static void ДобавитьЧлен(MemberInfo член)
    {
        if (член == null) return;
        члены.Add(член);
        Type тип = член is PropertyInfo свойство ? свойство.PropertyType : (член as FieldInfo)?.FieldType;
        MethodInfo формат = тип?.GetMethod(nameof(ToString), Type.EmptyTypes);
        if (формат?.DeclaringType != null && формат.DeclaringType != typeof(object) && формат.DeclaringType != typeof(ValueType)
            && формат.DeclaringType.Assembly != typeof(object).Assembly
            && !формат.DeclaringType.Assembly.GetName().Name.StartsWith("Unity", StringComparison.Ordinal))
            члены.Add(формат);
    }

    // Подпись сохраняет объявляющий тип и точную сигнатуру выбранного члена.
    static MemberInfo ЧленИзПодписи(string подпись)
    {
        string[] части = (подпись ?? "").Split('|');
        if (части.Length < 3) return null;
        int разделитель = части[0].IndexOf(':');
        if (разделитель < 0) return null;
        Type тип;
        try { тип = Type.GetType(части[0].Substring(разделитель + 1) + ", " + части[0].Substring(0, разделитель)); }
        catch (Exception) { return null; }
        if (тип == null) return null;
        const BindingFlags флаги = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
            BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (MemberInfo член in тип.GetMember(части[1], флаги))
        {
            if (!(член is FieldInfo) && !(член is PropertyInfo) && !(член is MethodInfo)) continue;
            if (Событие.Подпись(new Событие.Вариант { член = член }) == подпись) return член;
        }
        return null;
    }

    static void ДобавитьУсловие(УсловиеСобытия условие, HashSet<УсловиеСобытия> путь, int глубина)
    {
        if (условие == null || глубина >= 16 || !путь.Add(условие)) return;
        try
        {
            if (условие.вид == ВидУсловияСобытия.Сравнение)
            {
                if (условие.левый?.вид == ВидОперандаУсловия.Источник) Добавить(условие.левый.источник);
                if (условие.правый?.вид == ВидОперандаУсловия.Источник) Добавить(условие.правый.источник);
            }
            else if (условие.условия != null)
                foreach (УсловиеСобытия вложенное in условие.условия) ДобавитьУсловие(вложенное, путь, глубина + 1);
        }
        finally { путь.Remove(условие); }
    }

    static void ДобавитьСобытия(События события, HashSet<ЛогикаСобытия> путь, int глубина)
    {
        if (события.события == null || глубина >= 32) return;
        foreach (Событие событие in события.события)
        {
            if (!string.IsNullOrEmpty(событие.сигнатура))
                ДобавитьЧлен(ЧленИзПодписи(событие.сигнатура));
            else if (событие.объект != null && !событие.сДругим && !событие.поИмени
                && событие.ПопробоватьНайти(событие.объект, false, out Событие.Вариант вариант, out _))
                ДобавитьЧлен(вариант.член);
            if (событие.аргументыИзИсточников != null)
                foreach (ПривязкаАргументаСобытия аргумент in событие.аргументыИзИсточников)
                    if (аргумент?.режим == РежимАргументаСобытия.ИзКомпонента) Добавить(аргумент.источник);
            ЛогикаСобытия логика = событие.логика;
            if (логика == null || !путь.Add(логика)) continue;
            try
            {
                ДобавитьУсловие(логика.условие, new HashSet<УсловиеСобытия>(), 0);
                if (логика.ветвление)
                {
                    ДобавитьСобытия(логика.далее, путь, глубина + 1);
                    ДобавитьСобытия(логика.иначе, путь, глубина + 1);
                }
            }
            finally { путь.Remove(логика); }
        }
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
        foreach (МашинаСостояний машина in объект.GetComponentsInChildren<МашинаСостояний>(true))
        {
            foreach (СостояниеМашины состояние in машина.Состояния)
            {
                if (состояние == null) continue;
                ДобавитьСобытия(состояние.приВходе, new HashSet<ЛогикаСобытия>(), 0);
                ДобавитьСобытия(состояние.приВыходе, new HashSet<ЛогикаСобытия>(), 0);
            }
            if (машина.Переходы == null) continue;
            foreach (ПереходМашины переход in машина.Переходы)
                if (переход != null && переход.проверятьУсловие)
                    ДобавитьУсловие(переход.условие, new HashSet<УсловиеСобытия>(), 0);
        }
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
