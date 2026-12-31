#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Собирает список полей, методов и событий компонента. Описания берутся прямо из комментариев
/// в его коде, поэтому достаточно написать один раз summary над нужным полем или методом
/// </summary>
public static class Справка
{
    internal class Запись
    {
        public string имя;
        public string заголовок;
        public string описание;
        public Событие.РольКаталога роль;
    }

    internal class Раздел
    {
        public Type тип;
        public string описание;
        public List<Запись> поля = new List<Запись>();
        public List<Запись> методы = new List<Запись>();
        public List<Запись> события = new List<Запись>();

        public bool Подходит(string поиск) =>
            string.IsNullOrEmpty(поиск) ||
            тип.Name.IndexOf(поиск, StringComparison.OrdinalIgnoreCase) >= 0 ||
            поля.Concat(методы).Concat(события).Any(запись =>
                запись.заголовок.IndexOf(поиск, StringComparison.OrdinalIgnoreCase) >= 0 ||
                запись.описание.IndexOf(поиск, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    const string ключТипа = "#тип";

    static readonly Dictionary<Type, Раздел> кэш = new Dictionary<Type, Раздел>();
    static readonly Dictionary<Type, Dictionary<string, string>> кэшОписаний = new Dictionary<Type, Dictionary<string, string>>();
    static GUIStyle стильЗаголовка;
    static GUIStyle стильОписания;

    internal static Раздел Получить(Type тип)
    {
        if (кэш.TryGetValue(тип, out Раздел готовый)) return готовый;

        Раздел раздел = new Раздел { тип = тип };
        раздел.описание = Описания(тип).TryGetValue(ключТипа, out string описаниеТипа) ? описаниеТипа : "";

        foreach (Type текущий in ЦепочкаТипов(тип))
        {
            Dictionary<string, string> описания = Описания(текущий);
            const BindingFlags флаги = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

            foreach (PropertyInfo свойство in текущий.GetProperties(флаги))
            {
                if (свойство.Name == "main") continue;

                string описание = Описание(описания, свойство.Name, -1);
                var подпись = ПолитикаИнспектора.Подпись(тип, свойство.Name, ПодписиЛогикиСобытия.Имя(свойство.Name), описание);
                Запись запись = new Запись
                {
                    имя = свойство.Name,
                    роль = Событие.РольЧленаКаталога(свойство),
                    заголовок = $"{Название(свойство.PropertyType)} {подпись.text}{(свойство.GetSetMethod() == null ? " (только чтение)" : "")}",
                    описание = подпись.tooltip
                };

                bool этоСобытие = свойство.PropertyType == typeof(События) || typeof(UnityEventBase).IsAssignableFrom(свойство.PropertyType);
                (этоСобытие ? раздел.события : раздел.поля).Add(запись);
            }

            foreach (FieldInfo поле in текущий.GetFields(флаги))
            {
                string описание = ПолитикаИнспектора.Подсказка(тип, поле.Name, Описание(описания, поле.Name, -1));
                var подпись = ПолитикаИнспектора.Подпись(тип, поле.Name, ПодписиЛогикиСобытия.Имя(поле.Name), описание);
                var запись = new Запись
                {
                    имя = поле.Name,
                    роль = Событие.РольЧленаКаталога(поле),
                    заголовок = $"{Название(поле.FieldType)} {подпись.text}{(поле.IsInitOnly || поле.IsLiteral ? " (только чтение)" : "")}",
                    описание = подпись.tooltip
                };
                (поле.FieldType == typeof(События) || typeof(UnityEventBase).IsAssignableFrom(поле.FieldType)
                    ? раздел.события : раздел.поля).Add(запись);
            }

            foreach (MethodInfo метод in текущий.GetMethods(флаги).Where(м => !м.IsSpecialName))
            {
                ParameterInfo[] параметры = метод.GetParameters();
                string описание = Описание(описания, метод.Name, параметры.Length);
                раздел.методы.Add(new Запись
                {
                    имя = метод.Name,
                    роль = Событие.РольЧленаКаталога(метод),
                    заголовок = (метод.ReturnType == typeof(void) ? "" : Название(метод.ReturnType) + " ")
                        + ПолитикаИнспектора.СигнатураМетода(метод),
                    описание = ПолитикаИнспектора.Подсказка(тип, метод.Name, описание)
                });
            }
        }

        кэш[тип] = раздел;
        return раздел;
    }

    /// <summary>
    /// Описание поля, метода или события из комментария в коде. Используется для всплывающих подсказок
    /// </summary>
    internal static string Описание(Type тип, string имя)
    {
        Раздел раздел = Получить(тип);
        Запись запись = раздел.поля.Concat(раздел.события).Concat(раздел.методы).FirstOrDefault(з => з.имя == имя);
        return запись != null ? запись.описание : "";
    }

    // Сначала сам тип, потом родители-заготовки. Базовые классы Runity и Unity в справку не попадают
    static IEnumerable<Type> ЦепочкаТипов(Type тип)
    {
        for (Type текущий = тип;
             текущий != null && текущий != typeof(object) && текущий != typeof(RunityComponent) && текущий != typeof(Компонент) && текущий != typeof(MonoBehaviour) && текущий != typeof(ScriptableObject);
             текущий = текущий.BaseType)
        {
            yield return текущий;
        }
    }

    static string Описание(Dictionary<string, string> описания, string имя, int параметров)
    {
        if (параметров >= 0 && описания.TryGetValue($"{имя}/{параметров}", out string точное)) return точное;
        return описания.TryGetValue(имя, out string общее) ? общее : "";
    }

    internal static string Название(Type тип)
    {
        if (тип == typeof(float)) return "Дробное";
        if (тип == typeof(int)) return "Число";
        if (тип == typeof(bool)) return "Флажок";
        if (тип == typeof(string)) return "Строка";
        if (тип == typeof(Vector2)) return "Направление2D";
        if (тип == typeof(Vector3)) return "Направление3D";
        if (тип == typeof(Color)) return "Цвет";
        if (тип == typeof(GameObject)) return "Объект";
        if (тип == typeof(Sprite)) return "Спрайт";
        if (тип == typeof(Transform)) return "Трансформация";

        if (тип.IsGenericType)
        {
            string имя = тип.Name.Split('`')[0];
            if (имя == "List" || имя == "IReadOnlyList") имя = "Список";
            return $"{имя}<{string.Join(", ", тип.GetGenericArguments().Select(Название))}>";
        }

        return тип.Name;
    }

    #region Чтение комментариев из кода

    /// <summary>Краткое описание типа из комментария к его скрипту.</summary>
    public static string КраткоеОписание(Type тип, MonoScript скрипт)
    {
        return Описания(тип, скрипт).TryGetValue(ключТипа, out string описание) ? описание : "";
    }

    static Dictionary<string, string> Описания(Type тип) => Описания(тип, null);

    static Dictionary<string, string> Описания(Type тип, MonoScript готовыйСкрипт)
    {
        if (кэшОписаний.TryGetValue(тип, out Dictionary<string, string> готовые)) return готовые;

        Dictionary<string, string> описания = new Dictionary<string, string>();
        string файл = готовыйСкрипт == null ? НайтиФайл(тип) : null;

        // Путь Packages/... виртуальный для пакетов, установленных через UPM.
        // Читаем импортированный скрипт через Unity, в том числе при установке из Git.
        MonoScript скрипт = готовыйСкрипт != null ? готовыйСкрипт : файл == null ? null : AssetDatabase.LoadAssetAtPath<MonoScript>(файл);
        if (скрипт != null)
        {
            РазобратьФайл(скрипт.text.Split(new[] { '\r', '\n' }), тип.Name, описания);
        }

        кэшОписаний[тип] = описания;
        return описания;
    }

    static string НайтиФайл(Type тип)
    {
        foreach (string guid in AssetDatabase.FindAssets($"{тип.Name} t:MonoScript"))
        {
            string путь = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(путь) == тип.Name) return путь;
        }
        return null;
    }

    static void РазобратьФайл(string[] строки, string имяТипа, Dictionary<string, string> описания)
    {
        StringBuilder комментарий = new StringBuilder();

        foreach (string строка in строки)
        {
            string чистая = строка.Trim();

            if (чистая.StartsWith("///"))
            {
                комментарий.Append(чистая.Substring(3).Trim()).Append(' ');
                continue;
            }

            if (чистая.Length == 0 || чистая.StartsWith("[")) continue;

            if (комментарий.Length > 0)
            {
                string описание = ТекстКомментария(комментарий.ToString());
                ЗапомнитьОписание(чистая, описание, имяТипа, описания);
                комментарий.Clear();
            }
        }
    }

    static string ТекстКомментария(string комментарий)
    {
        Match совпадение = Regex.Match(комментарий, "<summary>(.*?)</summary>");
        string текст = совпадение.Success ? совпадение.Groups[1].Value : комментарий;
        // Ссылки в XML-комментариях тоже содержат полезные для поиска названия.
        текст = Regex.Replace(текст, @"<see\s+cref=""([^""]+)""\s*/>", м =>
        {
            string имя = м.Groups[1].Value;
            return имя.Substring(имя.LastIndexOf('.') + 1);
        });
        текст = Regex.Replace(текст, @"<paramref\s+name=""([^""]+)""\s*/>", м => м.Groups[1].Value);
        return System.Net.WebUtility.HtmlDecode(Regex.Replace(текст, "<[^>]+>", "")).Trim();
    }

    static void ЗапомнитьОписание(string объявление, string описание, string имяТипа, Dictionary<string, string> описания)
    {
        Match тип = Regex.Match(объявление, @"\b(class|struct|enum|interface)\s+(\w+)");
        if (тип.Success)
        {
            if (тип.Groups[2].Value == имяТипа) описания[ключТипа] = описание;
            return;
        }

        int конец = объявление.IndexOfAny(new[] { '(', '{', '=', ';' });
        string начало = (конец >= 0 ? объявление.Substring(0, конец) : объявление).Trim();
        if (начало.Length == 0) return;

        string имя = Regex.Replace(начало.Split(' ').Last(), "<.*", "").TrimStart('_');

        if (!описания.ContainsKey(имя)) описания[имя] = описание;

        if (конец >= 0 && объявление[конец] == '(')
        {
            int закрывающая = объявление.IndexOf(')', конец);
            string аргументы = закрывающая > 0 ? объявление.Substring(конец + 1, закрывающая - конец - 1).Trim() : "";
            int параметров = аргументы.Length == 0 ? 0 : аргументы.Count(символ => символ == ',') + 1;
            описания[$"{имя}/{параметров}"] = описание;
        }
    }

    #endregion

    #region Отрисовка

    static void ПодготовитьСтили()
    {
        if (стильЗаголовка != null) return;

        стильЗаголовка = new GUIStyle(EditorStyles.label) { wordWrap = true, fontStyle = FontStyle.Bold };
        стильОписания = new GUIStyle(EditorStyles.wordWrappedMiniLabel);
    }

    /// <summary>
    /// Рисует под компонентом всё, чего нет в инспекторе: поля, методы и события, доступные только из кода
    /// </summary>
    public static void ОтобразитьВИнспекторе(Type тип, ICollection<string> видимые)
    {
        Раздел раздел = Получить(тип);
        bool Скрыт(Запись запись) => !видимые.Contains(запись.имя);

        if (string.IsNullOrEmpty(раздел.описание) &&
            !раздел.поля.Concat(раздел.методы).Concat(раздел.события).Any(Скрыт)) return;

        string ключ = $"Runity.Справка.{тип.Name}";
        bool открыта = SessionState.GetBool(ключ, false);
        bool новое = EditorGUILayout.Foldout(открыта, new GUIContent("Справка", "Назначение компонента и возможности, доступные через события или из кода"), true);

        if (новое != открыта) SessionState.SetBool(ключ, новое);
        if (!новое) return;

        ПодготовитьСтили();
        if (!string.IsNullOrWhiteSpace(раздел.описание))
            EditorGUILayout.LabelField(раздел.описание, EditorStyles.wordWrappedLabel);
        ОтобразитьПоРолям(тип, раздел.поля.Concat(раздел.методы).Concat(раздел.события).Where(Скрыт), "Инспектор");
        EditorGUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        if (GUILayout.Button(new GUIContent("Полное описание", "Все свойства, методы и события этого компонента"), EditorStyles.linkLabel))
            ОкноСправки.ОткрытьТип(тип);
        EditorGUILayout.EndHorizontal();
    }

    internal static void ОтобразитьСодержимое(Раздел раздел)
    {
        ПодготовитьСтили();

        if (!string.IsNullOrEmpty(раздел.описание))
        {
            EditorGUILayout.LabelField(раздел.описание, EditorStyles.wordWrappedLabel);
        }

        if (typeof(Компонент).IsAssignableFrom(раздел.тип) || typeof(RunityComponent).IsAssignableFrom(раздел.тип))
            ОтобразитьПоРолям(раздел.тип, раздел.поля.Concat(раздел.методы).Concat(раздел.события), "Окно");
        else
        {
            ОтобразитьГруппу("Поля", раздел.поля);
            ОтобразитьГруппу("Методы", раздел.методы);
            ОтобразитьГруппу("События", раздел.события);
        }
    }

    static void ОтобразитьПоРолям(Type тип, IEnumerable<Запись> записи, string место)
    {
        var список = записи.ToList();
        foreach (var роль in new[] { Событие.РольКаталога.Действие, Событие.РольКаталога.Настройка,
            Событие.РольКаталога.Состояние, Событие.РольКаталога.Событие })
            ОтобразитьГруппу(Событие.НазваниеРоли(роль), список.Where(з => з.роль == роль));
        if (!список.Any(з => з.роль == Событие.РольКаталога.Технический)) return;
        string ключ = "Runity.Справка.API." + место + "." + тип.FullName;
        bool было = SessionState.GetBool(ключ, false);
        bool открыто = EditorGUILayout.Foldout(было, "Технический API", true);
        if (было != открыто) SessionState.SetBool(ключ, открыто);
        if (открыто) ОтобразитьГруппу("Технический API", список.Where(з => з.роль == Событие.РольКаталога.Технический));
    }

    static void ОтобразитьГруппу(string название, IEnumerable<Запись> отобранные)
    {
        List<Запись> записи = отобранные.ToList();
        if (записи.Count == 0) return;

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField(название, EditorStyles.boldLabel);

        foreach (Запись запись in записи)
        {
            EditorGUILayout.SelectableLabel(запись.заголовок, стильЗаголовка, GUILayout.Height(стильЗаголовка.CalcHeight(new GUIContent(запись.заголовок), EditorGUIUtility.currentViewWidth - 40)));

            if (!string.IsNullOrEmpty(запись.описание))
            {
                EditorGUILayout.LabelField(запись.описание, стильОписания);
            }

            // Отступ после каждой записи, чтобы соседние методы не сливались в один текст
            EditorGUILayout.Space(6);
        }
    }

    #endregion
}

/// <summary>
/// Окно со справкой по всем компонентам и инструментам Runity
/// </summary>
internal class ОкноСправки : EditorWindow
{
    static readonly Type[] инструменты =
    {
        typeof(Консоль), typeof(Время), typeof(Математика), typeof(Случайности), typeof(Мышка), typeof(Сохранения), typeof(ПоискОбъектов),
        typeof(Объект), typeof(Трансформация), typeof(Флажок), typeof(Число), typeof(Дробное), typeof(Строка)
    };

    string поиск = "";
    Type выбранныйТип;
    Vector2 прокрутка;
    readonly HashSet<Type> открытые = new HashSet<Type>();
    List<Справка.Раздел> компоненты;
    List<Справка.Раздел> статика;

    [MenuItem("Runity/Справка", false, 700)]
    static void Открыть()
    {
        GetWindow<ОкноСправки>("Справка Runity");
    }

    internal static void ОткрытьТип(Type тип)
    {
        ОкноСправки окно = GetWindow<ОкноСправки>("Справка Runity");
        окно.выбранныйТип = тип;
        окно.поиск = тип.Name;
        окно.прокрутка = Vector2.zero;
        окно.открытые.Add(тип);
        окно.Repaint();
        окно.Show();
    }

    void Собрать()
    {
        компоненты = TypeCache.GetTypesDerivedFrom<RunityComponent>()
            .Where(тип => !тип.IsAbstract)
            .OrderBy(тип => тип.Name)
            .Select(Справка.Получить)
            .ToList();

        статика = инструменты.Select(Справка.Получить).ToList();
    }

    void OnGUI()
    {
        if (компоненты == null) Собрать();

        string новыйПоиск = EditorGUILayout.TextField("Поиск", поиск);
        if (новыйПоиск != поиск) выбранныйТип = null;
        поиск = новыйПоиск;
        EditorGUILayout.Space();

        прокрутка = EditorGUILayout.BeginScrollView(прокрутка);

        ОтобразитьСписок("Компоненты", компоненты);
        EditorGUILayout.Space();
        ОтобразитьСписок("Инструменты для кода", статика);

        EditorGUILayout.EndScrollView();
    }

    void ОтобразитьСписок(string название, List<Справка.Раздел> разделы)
    {
        EditorGUILayout.LabelField(название, EditorStyles.boldLabel);

        foreach (Справка.Раздел раздел in разделы.Where(р => выбранныйТип != null ? р.тип == выбранныйТип : р.Подходит(поиск)))
        {
            bool открыт = открытые.Contains(раздел.тип) || !string.IsNullOrEmpty(поиск);
            bool новое = EditorGUILayout.Foldout(открыт, раздел.тип.Name, true);

            if (новое) открытые.Add(раздел.тип);
            else открытые.Remove(раздел.тип);

            if (новое)
            {
                EditorGUI.indentLevel++;
                Справка.ОтобразитьСодержимое(раздел);
                EditorGUI.indentLevel--;
                EditorGUILayout.Space();
            }
        }
    }
}
#endif
