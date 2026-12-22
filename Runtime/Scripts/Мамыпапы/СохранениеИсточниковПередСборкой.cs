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
            && !Событие.СистемнаяСборка(формат.DeclaringType.Assembly))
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
            // Старые динамические привязки могли хранить только название действия.
            else if ((событие.сДругим || событие.поИмени) && !string.IsNullOrEmpty(событие.компонент))
            {
                foreach (var вариант in Событие.ВариантыПоТипам())
                    if (событие.Подходит(вариант, true)) ДобавитьЧлен(вариант.член);
            }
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

    // Unity сохраняет поля компонентов и ScriptableObject, включая вложенные списки и SerializeReference.
    // Обходим их по тем же правилам, чтобы находить события за пределами компонентов Runity.
    sealed class СравнениеСсылок : IEqualityComparer<object>
    {
        public new bool Equals(object a, object b) => ReferenceEquals(a, b);
        public int GetHashCode(object value) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value);
    }

    static void ПроверитьДанные(object данные, HashSet<object> посещённые, bool корень = false)
    {
        if (данные == null) return;
        if (данные is ИсточникЗначения источник) { Добавить(источник); return; }
        if (данные is События события) { ДобавитьСобытия(события, new HashSet<ЛогикаСобытия>(), 0); return; }
        if (данные is Событие событие)
        {
            ДобавитьСобытия(new События { события = new List<Событие> { событие } }, new HashSet<ЛогикаСобытия>(), 0);
            return;
        }
        if (данные is УсловиеСобытия условие) { ДобавитьУсловие(условие, new HashSet<УсловиеСобытия>(), 0); return; }

        Type тип = данные.GetType();
        if (тип.IsPrimitive || тип.IsEnum || тип == typeof(string) || тип == typeof(decimal)) return;
        // Ссылки на сцены и компоненты обрабатываются отдельно. Связанные данные могут быть ScriptableObject.
        if (данные is UnityEngine.Object unity && (unity == null || (!корень && !(unity is ScriptableObject)))) return;
        if (!тип.IsValueType && !посещённые.Add(данные)) return;
        if (данные is System.Collections.IList список)
        {
            foreach (object элемент in список) ПроверитьДанные(элемент, посещённые);
            return;
        }
        if (!корень && !(данные is ScriptableObject))
        {
            if (!тип.IsDefined(typeof(SerializableAttribute), false)) return;
            if (тип.Namespace != null && (тип.Namespace.StartsWith("UnityEngine", StringComparison.Ordinal)
                || тип.Namespace.StartsWith("System", StringComparison.Ordinal))) return;
        }
        const BindingFlags флаги = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        for (Type текущий = тип; текущий != null && текущий != typeof(object)
            && текущий != typeof(MonoBehaviour) && текущий != typeof(ScriptableObject)
            && текущий != typeof(Behaviour) && текущий != typeof(Component)
            && текущий != typeof(UnityEngine.Object); текущий = текущий.BaseType)
        {
            foreach (FieldInfo поле in текущий.GetFields(флаги))
            {
                if (поле.IsStatic || поле.IsInitOnly || поле.IsNotSerialized) continue;
                if (!поле.IsPublic && !поле.IsDefined(typeof(SerializeField), true)
                    && !поле.IsDefined(typeof(SerializeReference), true)) continue;
                ПроверитьДанные(поле.GetValue(данные), посещённые);
            }
        }
    }

    static void ПроверитьОбъект(UnityEngine.Object объект)
    {
        if (объект == null) return;
        // Старое поле вывода хранит имя члена вместо ИсточникЗначения.
        if (объект is ВыводЗначения вывод && вывод.источник != null && !вывод.источник.выбран && вывод.объект != null)
            foreach (var вариант in ВыводЗначения.Варианты(вывод.объект))
                if (вариант.название == (string)вывод.поле) { ДобавитьЧлен(вариант.член); break; }
        ПроверитьДанные(объект, new HashSet<object>(new СравнениеСсылок()), true);
    }

    static void Проверить(GameObject объект)
    {
        foreach (var компонент in объект.GetComponentsInChildren<MonoBehaviour>(true)) ПроверитьОбъект(компонент);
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

    // Имена типов в link.xml используют формат Mono.Cecil, включая вложенные типы.
    static string ИмяДляЛинкера(Type тип)
    {
        if (тип.IsByRef) return ИмяДляЛинкера(тип.GetElementType()) + "&";
        if (тип.IsPointer) return ИмяДляЛинкера(тип.GetElementType()) + "*";
        if (тип.IsArray) return ИмяДляЛинкера(тип.GetElementType()) + "[" + new string(',', тип.GetArrayRank() - 1) + "]";
        if (тип.IsGenericParameter) return тип.Name;
        if (тип.IsGenericType && !тип.IsGenericTypeDefinition)
            return тип.GetGenericTypeDefinition().FullName.Replace('+', '/') + "<" +
                string.Join(",", тип.GetGenericArguments().Select(ИмяДляЛинкера)) + ">";
        return тип.FullName.Replace('+', '/');
    }

    static XElement ЧленДляЛинкера(MemberInfo член)
    {
        if (член is MethodInfo метод)
        {
            // Для члена закрытого обобщённого типа линкер читает сигнатуру определения.
            if (метод.DeclaringType.IsGenericType && !метод.DeclaringType.IsGenericTypeDefinition)
            {
                var определение = метод.DeclaringType.GetGenericTypeDefinition();
                const BindingFlags флаги = BindingFlags.Public | BindingFlags.NonPublic |
                    BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
                метод = определение.GetMethods(флаги).Single(m => m.MetadataToken == метод.MetadataToken);
            }
            string параметры = string.Join(",", метод.GetParameters().Select(p => ИмяДляЛинкера(p.ParameterType)));
            string сигнатура = ИмяДляЛинкера(метод.ReturnType) + " " + метод.Name + "(" + параметры + ")";
            return new XElement("method", new XAttribute("signature", сигнатура));
        }
        return new XElement(член is PropertyInfo ? "property" : "field", new XAttribute("name", член.Name));
    }

    static XElement СоздатьLinkXml(IEnumerable<MemberInfo> набор)
    {
        return new XElement("linker",
            набор.Where(ч => ч?.DeclaringType != null).Distinct()
                .GroupBy(ч => ч.DeclaringType.Assembly.GetName().Name).Select(сборка =>
                new XElement("assembly", new XAttribute("fullname", сборка.Key), new XAttribute("ignoreIfMissing", "1"),
                    сборка.GroupBy(ч => ч.DeclaringType.IsGenericType ? ч.DeclaringType.GetGenericTypeDefinition() : ч.DeclaringType).Select(тип =>
                        new XElement("type", new XAttribute("fullname", ИмяДляЛинкера(тип.Key)),
                            тип.Select(ЧленДляЛинкера).GroupBy(x => x.ToString(SaveOptions.DisableFormatting)).Select(g => g.First()))))));
    }

    public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data)
    {
        // Префабы могут загружаться из Resources или создаваться из других префабов.
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab != null) Проверить(prefab);
        }
        // Данные могут храниться в отдельных ресурсах, включая Resources и подресурсы.
        foreach (string path in AssetDatabase.FindAssets("t:ScriptableObject").Select(AssetDatabase.GUIDToAssetPath).Distinct())
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path).OfType<ScriptableObject>()) ПроверитьОбъект(asset);
        var linker = СоздатьLinkXml(члены);
        // Library служит кэшем сборки Unity и не изменяет Assets.
        string папка = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "Runity"));
        Directory.CreateDirectory(папка);
        string путь = Path.Combine(папка, "value-sources-link.xml");
        new XDocument(linker).Save(путь);
        return путь;
    }
}
#endif
