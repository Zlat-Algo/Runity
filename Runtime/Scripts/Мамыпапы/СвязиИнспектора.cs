#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

// Связывает показанное свойство с его сериализованным полем или настройкой Unity.
// Читаем код доступа к свойству, не вызывая сеттеры и не создавая объектов.
internal static class СвязиИнспектора
{
    static readonly Dictionary<ushort, OpCode> коды = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(п => п.FieldType == typeof(OpCode))
        .Select(п => (OpCode)п.GetValue(null)).ToDictionary(к => unchecked((ushort)к.Value));
    static readonly Dictionary<(Type, string), MemberInfo[]> доступы = new();
    static readonly Dictionary<(Type, string), FieldInfo[]> чтенияПолей = new();
    static readonly Dictionary<(Type, string, Type, string), bool> совпадения = new();

    internal static MemberInfo[] Доступы(Type тип, string имя)
    {
        var ключ = (тип, имя);
        if (доступы.TryGetValue(ключ, out var готовые)) return готовые;
        var найденные = new List<MemberInfo>();
        PropertyInfo свойство = тип.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .FirstOrDefault(п => п.Name == имя && п.GetIndexParameters().Length == 0);
        if (свойство != null)
        {
            Прочитать(свойство.GetGetMethod(true), найденные);
            Прочитать(свойство.GetSetMethod(true), найденные);
        }
        return доступы[ключ] = найденные.Distinct().ToArray();
    }

    static void Прочитать(MethodInfo метод, List<MemberInfo> результат)
    {
        byte[] код = метод?.GetMethodBody()?.GetILAsByteArray();
        if (код == null) return;
        for (int i = 0; i < код.Length;)
        {
            ushort номер = код[i++];
            if (номер == 0xfe && i < код.Length) номер = (ushort)(0xfe00 | код[i++]);
            if (!коды.TryGetValue(номер, out OpCode команда)) break;
            int длина = команда.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => i + 4 <= код.Length ? 4 + 4 * BitConverter.ToInt32(код, i) : код.Length,
                _ => 4
            };
            if (длина < 0 || i + длина > код.Length) break;
            try
            {
                if (команда.OperandType == OperandType.InlineField && (команда == OpCodes.Ldfld || команда == OpCodes.Ldflda || команда == OpCodes.Stfld))
                    результат.Add(метод.Module.ResolveField(BitConverter.ToInt32(код, i)));
                if (команда.OperandType == OperandType.InlineMethod && (команда == OpCodes.Call || команда == OpCodes.Callvirt))
                    результат.Add(метод.Module.ResolveMethod(BitConverter.ToInt32(код, i)));
            }
            catch (Exception) { }
            i += длина;
        }
    }

    internal static string Нормализовать(string имя) =>
        (имя ?? "").TrimStart('_').ToLowerInvariant();

    internal static bool СвоёПоле(Type тип, string видимое, string поле)
    {
        var ключ = (тип, видимое);
        if (!чтенияПолей.TryGetValue(ключ, out FieldInfo[] поля))
        {
            var найденные = new List<MemberInfo>();
            var свойство = тип.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .FirstOrDefault(п => п.Name == видимое && п.GetIndexParameters().Length == 0);
            Прочитать(свойство?.GetGetMethod(true), найденные);
            // Изменения в сеттере могут затрагивать другие настройки, как при задании массы.
            поля = найденные.OfType<FieldInfo>()
                .Where(ф => !ф.IsStatic && ф.DeclaringType != null && ф.DeclaringType.IsAssignableFrom(тип)
                    && (ф.IsPublic || ф.IsDefined(typeof(SerializeField), true)) && !ф.IsNotSerialized).Distinct().ToArray();
            чтенияПолей[ключ] = поля;
        }
        // Если свойство использует несколько полей, их видимость задаёт сам инспектор.
        if (поля.Length == 1) return Нормализовать(поля[0].Name) == Нормализовать(поле);
        // Прямое сериализованное поле может быть показано без свойства-обёртки.
        // При нескольких полях связь неоднозначна, поэтому ничего не скрываем.
        bool естьСвойство = тип.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
            .Any(п => Нормализовать(п.Name) == Нормализовать(видимое));
        return поля.Length == 0 && !естьСвойство && Нормализовать(видимое) == Нормализовать(поле);
    }

    internal static bool НастройкаUnity(Type тип, string видимое, Type оригинал, string путь)
    {
        var ключ = (тип, видимое, оригинал, путь);
        if (совпадения.TryGetValue(ключ, out bool найдено)) return найдено;
        // Вложенные поля шрифта Unity хранит внутри m_FontData.
        if (путь.Contains(".") && !путь.StartsWith("m_FontData.", StringComparison.Ordinal))
            return совпадения[ключ] = false;
        string лист = путь.Substring(путь.LastIndexOf('.') + 1);
        string НормальнаяФорма(string имя) => (имя.StartsWith("m_", StringComparison.Ordinal) ? имя.Substring(2) : имя).ToLowerInvariant();
        string имяПути = НормальнаяФорма(лист);
        foreach (MethodInfo метод in Доступы(тип, видимое).OfType<MethodInfo>())
        {
            if (метод.DeclaringType == null || !метод.DeclaringType.IsAssignableFrom(оригинал)
                || !метод.Name.StartsWith("set_", StringComparison.Ordinal)) continue;
            if (НормальнаяФорма(метод.Name.Substring(4)) == имяПути) return совпадения[ключ] = true;
        }
        return совпадения[ключ] = false;
    }
}
#endif
