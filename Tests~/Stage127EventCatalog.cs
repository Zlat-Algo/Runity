#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

public static class Stage127EventCatalog
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static MethodInfo Method(string name, params Type[] args) =>
        typeof(Событие).GetMethod(name, Flags, null, args, null) ?? throw new Exception(name);
    static string Safe(object value) => (value?.ToString() ?? "").Replace("|", "∣").Replace("\n", " ");

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new Exception("Use an isolated validation project.");
        var type = typeof(Событие);
        var variant = type.GetNestedType("Вариант", Flags);
        var variants = Method("ВариантыТипа", typeof(string), typeof(object), typeof(Type), typeof(Component), typeof(Type));
        var primary = Method("ВидноВСписке", variant);
        var available = Method("МожноВыбратьРасширенно", variant);
        var role = Method("РольЧленаКаталога", typeof(MemberInfo));
        var readable = Method("ЧитаемыеЧлены", typeof(Type));
        var visible = Method("ВидноКакИсточник", typeof(MemberInfo));
        var compatible = Method("МожноПривязать", typeof(Type), typeof(Type));
        var memberField = variant.GetField("член", Flags);
        var cases = new[] {
            ("Лечение", typeof(Здоровье), typeof(Здоровье), typeof(Число)),
            ("Движение", typeof(Персонаж), typeof(Персонаж), typeof(Направление3D)),
            ("Текст", typeof(Текст), typeof(Текст), typeof(Строка)),
            ("Здоровье на экране", typeof(ВыводЗначения), typeof(Здоровье), typeof(Дробное)),
            ("Анимация", typeof(Аниматор), typeof(Текст), typeof(Строка)),
            ("Состояния", typeof(МашинаСостояний), typeof(Текст), typeof(string))
        };
        var text = new StringBuilder("# Каталог действий и источников\n\n");
        text.AppendLine("Метаданные Unity без вызова игровых getter. Источники ограничены указанным типом компонента. Совместимость проверена для типа одного аргумента сценария.\n");
        foreach (var (title, target, source, argument) in cases)
        {
            text.AppendLine("## " + title + "\n");
            text.AppendLine("Получатель `" + target.Name + "`, источник `" + source.Name + "`, тип аргумента `" + argument.Name + "`.\n");
            text.AppendLine("| Действие или настройка | Роль | Видимость |\n|---|---|---|");
            foreach (object v in (IEnumerable)variants.Invoke(null, new object[] { target.Name, null, target, null, target }))
            {
                if (!(bool)available.Invoke(null, new[] { v })) continue;
                var member = (MemberInfo)memberField.GetValue(v);
                text.AppendLine("| `" + Safe(member) + "` | " + Safe(role.Invoke(null, new object[] { member })) +
                    " | " + ((bool)primary.Invoke(null, new[] { v }) ? "Основная" : "Расширенная") + " |");
            }
            text.AppendLine("\n| Совместимый источник | Тип |\n|---|---|");
            foreach (MemberInfo member in (IEnumerable)readable.Invoke(null, new object[] { source }))
            {
                if (!(bool)visible.Invoke(null, new object[] { member })) continue;
                Type value = member is PropertyInfo p ? p.PropertyType : member is FieldInfo f ? f.FieldType : null;
                if (value == null || !(bool)compatible.Invoke(null, new object[] { value, argument })) continue;
                text.AppendLine("| `" + Safe(member.Name) + "` | `" + Safe(value.Name) + "` |");
            }
            text.AppendLine();
        }
        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../event-catalog.md"));
        File.WriteAllText(path, text.ToString().TrimEnd() + Environment.NewLine, Encoding.UTF8);
        Debug.Log("PASS Stage127EventCatalog " + path);
    }
}
#endif
