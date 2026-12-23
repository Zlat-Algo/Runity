#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

// Отдельные точки входа. Копировать три AuditEvents*.cs в тестовый проект вместе с Runity.
public static class AuditEventsRegression
{
    const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    static object Вариант(GameObject объект, Type тип, string имя, bool каталог)
    {
        MethodInfo список = typeof(Событие).GetMethod(каталог ? "ВариантыПоТипам" : "Варианты", Static);
        foreach (object вариант in (IEnumerable)список.Invoke(null, каталог ? null : new object[] { объект }))
        {
            Type t = вариант.GetType();
            var член = (MemberInfo)t.GetField("член").GetValue(вариант);
            var цель = (Type)t.GetField("типЦели").GetValue(вариант);
            if (цель == тип && член.Name == имя && член is MethodInfo m && m.GetParameters().Length == 0)
                return вариант;
        }
        throw new Exception("Не найдено действие " + тип.Name + "." + имя);
    }

    static Событие Действие(GameObject объект, string имя, bool динамическое = false)
    {
        object вариант = Вариант(объект, typeof(AuditEventsFixture), имя, динамическое);
        Type t = вариант.GetType();
        var подпись = typeof(Событие).GetMethod("Подпись", Static);
        var тип = typeof(Событие).GetMethod("ИмяТипа", Static);
        return new Событие
        {
            объект = динамическое ? null : объект,
            сДругим = динамическое,
            компонент = (string)t.GetField("название").GetValue(вариант),
            компонентЦели = динамическое ? null : объект.GetComponent<AuditEventsFixture>(),
            сигнатура = (string)подпись.Invoke(null, new[] { вариант }),
            типЦели = (string)тип.Invoke(null, new object[] { typeof(AuditEventsFixture) })
        };
    }

    public static void Reentry()
    {
        var go = new GameObject("Audit events reentry");
        try
        {
            var f = go.AddComponent<AuditEventsFixture>();
            f.действия = new События { события = new System.Collections.Generic.List<Событие> { Действие(go, nameof(f.Повторить)) } };
            f.действия.Вызвать();
            if (f.вызовы > 32) throw new Exception("Повторный вход обошёл предел глубины: " + f.вызовы);
        }
        finally { Object.DestroyImmediate(go); }
    }

    public static void Mutation()
    {
        var go = new GameObject("Audit events mutation");
        try
        {
            var f = go.AddComponent<AuditEventsFixture>();
            f.действия = new События { события = new System.Collections.Generic.List<Событие>
                { Действие(go, nameof(f.УдалитьПервое)), Действие(go, nameof(f.Записать)) } };
            f.действия.Вызвать();
            if (f.вызовы != 1) throw new Exception("Удаление текущего действия пропустило следующее.");
        }
        finally { Object.DestroyImmediate(go); }
    }

    public static void DynamicBase()
    {
        var go = new GameObject("Audit events inheritance");
        try
        {
            var f = go.AddComponent<AuditEventsDerived>();
            Действие(go, nameof(f.Записать), true).Вызвать(go);
            if (f.вызовы != 1) throw new Exception("Действие базового типа не найдено у наследника.");
        }
        finally { Object.DestroyImmediate(go); }
    }

    public static void Priority()
    {
        var go = new GameObject("Audit state priority");
        try
        {
            var машина = go.AddComponent<МашинаСостояний>();
            машина.ДобавитьСостояние("А");
            машина.ДобавитьСостояние("Б");
            машина.ДобавитьСостояние("В");
            var верно = new УсловиеСобытия();
            верно.левый.вид = верно.правый.вид = ВидОперандаУсловия.Флажок;
            верно.левый.флажок = верно.правый.флажок = true;
            машина.ДобавитьПереход("А", "Б", null, верно, 10);
            // У перехода с меньшим приоритетом отсутствует источник.
            машина.ДобавитьПереход("А", "В", null, new УсловиеСобытия(), 0);
            if (!машина.Запустить()) throw new Exception("Машина не запустилась.");
            машина.ПроверитьПереходы();
            if (машина.текущееСостояние != "Б")
                throw new Exception("Ошибка перехода с меньшим приоритетом заблокировала подходящий переход.");
        }
        finally { Object.DestroyImmediate(go); }
    }
}
#endif
