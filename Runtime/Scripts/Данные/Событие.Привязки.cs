using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Component = UnityEngine.Component;

public partial struct Событие
{
    // Один список используется инспектором и исполнителем.
    internal enum ТипПоля { Нет, _string, _int, _bool, _float, _Color, _Object, _Vector2, _Vector3, _Sprite, _GameObject, _Transform }

    internal static ТипПоля ПолеДляТипа(Type тип)
    {
        if (тип == typeof(string) || тип == typeof(Строка)) return ТипПоля._string;
        if (тип == typeof(int) || тип == typeof(Число) || тип == typeof(LayerMask) || тип != null && тип.IsEnum && Enum.GetUnderlyingType(тип) == typeof(int))
            return ТипПоля._int;
        if (тип == typeof(bool) || тип == typeof(Флажок)) return ТипПоля._bool;
        if (тип == typeof(float) || тип == typeof(Дробное)) return ТипПоля._float;
        if (тип == typeof(Color) || тип == typeof(Цвет)) return ТипПоля._Color;
        if (тип == typeof(Vector2) || тип == typeof(Направление2D)) return ТипПоля._Vector2;
        if (тип == typeof(Vector3) || тип == typeof(Направление3D)) return ТипПоля._Vector3;
        if (тип == typeof(Sprite) || тип == typeof(Спрайт)) return ТипПоля._Sprite;
        if (тип == typeof(GameObject) || тип == typeof(Объект)) return ТипПоля._GameObject;
        if (тип == typeof(Transform) || тип == typeof(Трансформация)) return ТипПоля._Transform;
        if (typeof(UnityEngine.Object).IsAssignableFrom(тип)) return ТипПоля._Object;
        return ТипПоля.Нет;
    }

    object ЗначениеДляТипа(Type тип, int номер)
    {
        ТипПоля поле = ПолеДляТипа(тип);
        if (поле == ТипПоля.Нет || номер < 0 || номер >= 5)
            throw new NotSupportedException($"Тип или номер аргумента не поддерживается: {тип.Name}, {номер}");
        string имя = поле.ToString() + (номер == 0 ? "" : номер.ToString());
        FieldInfo данные = typeof(Событие).GetField(имя, BindingFlags.Instance | BindingFlags.Public);
        object значение = данные.GetValue(this);
        if (поле == ТипПоля._Object && значение != null && !тип.IsInstanceOfType(значение))
            throw new ArgumentException($"Для аргумента {номер + 1} нужен объект типа {тип.Name}");
        if (тип.IsEnum) return Enum.ToObject(тип, (int)значение);
        if (тип == typeof(LayerMask)) return (LayerMask)(int)значение;
        return ПреобразоватьВТипRunity(значение, тип);
    }

    // Имена параметров и версии сборок не входят в подпись.
    internal static string ИмяТипа(Type тип) => тип.Assembly.GetName().Name + ":" + тип.FullName;

    internal static string Подпись(Вариант вариант)
    {
        MemberInfo член = вариант.член;
        string начало = ИмяТипа(член.DeclaringType) + "|" + член.Name + "|";
        if (член is PropertyInfo свойство) return начало + "P|" + ИмяТипа(свойство.PropertyType);
        if (член is FieldInfo поле) return начало + "F|" + ИмяТипа(поле.FieldType);
        if (член is MethodInfo метод)
            return начало + "M|" + string.Join("|", метод.GetParameters().Select(п => ИмяТипа(п.ParameterType)));
        return "";
    }

    // В старом ключе после типа параметра записывалось его имя.
    internal static string БезИменПараметров(string имя)
    {
        if (string.IsNullOrEmpty(имя) || !имя.EndsWith(")")) return имя;
        int начало = имя.LastIndexOf('(');
        if (начало < 0) return имя;
        string[] параметры = имя.Substring(начало + 1, имя.Length - начало - 2).Split(',');
        for (int i = 0; i < параметры.Length; i++)
        {
            string параметр = параметры[i].Trim();
            int пробел = параметр.LastIndexOf(' ');
            параметры[i] = пробел < 0 ? параметр : параметр.Substring(0, пробел);
        }
        return имя.Substring(0, начало + 1) + string.Join(",", параметры) + ")";
    }

    static bool СовместимыйТип(Type тип, string имя)
    {
        for (; тип != null; тип = тип.BaseType)
            if (имя == ИмяТипа(тип)) return true;
        return false;
    }

    internal bool Подходит(Вариант вариант, bool динамическая)
    {
        if (!string.IsNullOrEmpty(сигнатура))
        {
            if (сигнатура != Подпись(вариант)) return false;
            if (типЦели != ИмяТипа(вариант.типЦели))
            {
                if (!динамическая) return false;
                Type родитель = вариант.типЦели?.BaseType;
                while (родитель != null && типЦели != ИмяТипа(родитель)) родитель = родитель.BaseType;
                if (родитель == null) return false;
            }
            if (динамическая) return true;
            if (вариант.типЦели == typeof(ДействияОбъекта)) return true;
            return компонентЦели != null && вариант.владелец == компонентЦели;
        }
        // Старые записи без сигнатуры создавались до поддержки полей.
        // Новое поле не должно перехватить привязку одноимённого свойства.
        if (вариант.член is FieldInfo) return false;
        return !string.IsNullOrEmpty(компонент) && БезИменПараметров(компонент) == БезИменПараметров(вариант.название);
    }

#if UNITY_EDITOR
    internal bool НайтиВыборКаталога(IEnumerable<Вариант> варианты, out Вариант выбор)
    {
        var совпадения = new List<Вариант>();
        foreach (Вариант вариант in варианты)
            if (Подходит(вариант, true)) совпадения.Add(вариант);
        if (!string.IsNullOrEmpty(сигнатура))
        {
            string выбранныйТип = типЦели;
            var точные = совпадения.Where(в => ИмяТипа(в.типЦели) == выбранныйТип).ToList();
            if (точные.Count > 0) совпадения = точные;
        }
        совпадения = СвернутьНаследование(совпадения);
        выбор = совпадения.Count == 1 ? совпадения[0] : default;
        return совпадения.Count == 1;
    }

    internal bool ЕстьВДинамическомКаталоге() => НайтиВыборКаталога(ВариантыПоТипам(), out _);

    // У старой записи без подписи будущий объект может быть неизвестен.
    // Проверяем только раздел каталога, который удалось установить.
    internal bool ПроверитьСтароеДинамическоеДействие(out bool доступно)
    {
        доступно = false;
        if (!string.IsNullOrEmpty(сигнатура) || string.IsNullOrEmpty(компонент)) return false;
        int разделитель = компонент.LastIndexOf('/');
        if (разделитель < 0) return false;
        string раздел = компонент.Substring(0, разделитель);
        var разделы = ВариантыПоТипам().Where(в => в.название.LastIndexOf('/') >= 0 &&
            в.название.Substring(0, в.название.LastIndexOf('/')) == раздел).ToList();
        if (разделы.Count == 0) return false;
        Событие событие = this;
        доступно = разделы.GroupBy(в => в.типЦели)
            .Any(группа => событие.НайтиВыборКаталога(группа, out _));
        return true;
    }
#endif

    List<Вариант> СвернутьНаследование(List<Вариант> совпадения)
    {
        if (!string.IsNullOrEmpty(сигнатура)) return совпадения;
        // Старые имена не содержат объявляющего типа.
        return совпадения.Where(кандидат => !совпадения.Any(другой =>
            ReferenceEquals(кандидат.цель, другой.цель) && кандидат.типЦели == другой.типЦели
            && кандидат.член.DeclaringType != другой.член.DeclaringType
            && кандидат.член.DeclaringType.IsAssignableFrom(другой.член.DeclaringType)
            && ОдинаковыйЧлен(кандидат.член, другой.член))).ToList();
    }

    internal bool ПопробоватьНайти(GameObject объект, bool динамическая, out Вариант действие, out string ошибка,
        IEnumerable<Вариант> варианты = null)
    {
        действие = default;
        ошибка = null;
        if (объект == null) return false;
        if (!динамическая && !string.IsNullOrEmpty(сигнатура)
            && типЦели != ИмяТипа(typeof(ДействияОбъекта))
            && (компонентЦели == null || компонентЦели.gameObject != объект))
        {
            ошибка = "Компонент выбранного действия удалён или принадлежит другому объекту. Выберите действие заново.";
            return false;
        }

        var совпадения = new List<Вариант>();
        foreach (Вариант вариант in варианты ?? Варианты(объект))
        {
            if (!Подходит(вариант, динамическая)) continue;
            совпадения.Add(вариант);
        }
        совпадения = СвернутьНаследование(совпадения);
        int найдено = совпадения.Count;
        if (найдено == 0) return false;
        действие = совпадения[0];

        // Старый номер компонента не доказывает его личность после удаления соседей.
        // Для динамической цели тип также должен встречаться ровно один раз.
        bool нуженПодсчёт = динамическая || string.IsNullOrEmpty(сигнатура);
        if (нуженПодсчёт && действие.владелец != null)
        {
            Type тип = действие.типЦели;
            int компонентов = объект.GetComponents<Component>().Count(к => к != null && к.GetType() == тип);
            if (компонентов > 1) найдено = Math.Max(найдено, 2);
        }
        if (найдено == 1) return true;
        действие = default;
        ошибка = "Привязка неоднозначна: найдено несколько подходящих компонентов или действий. Выберите конкретный компонент в инспекторе.";
        return false;
    }

    static bool ОдинаковыйЧлен(MemberInfo первый, MemberInfo второй)
    {
        if (первый.Name != второй.Name) return false;
        if (первый is MethodInfo a && второй is MethodInfo b)
            return a.GetParameters().Select(p => p.ParameterType).SequenceEqual(b.GetParameters().Select(p => p.ParameterType));
        if (первый is PropertyInfo x && второй is PropertyInfo y)
            return x.GetIndexParameters().Select(p => p.ParameterType).SequenceEqual(y.GetIndexParameters().Select(p => p.ParameterType));
        return false;
    }
}
