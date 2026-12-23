#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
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

    static События Список(params Событие[] события) => new События { события = new List<Событие>(события) };

    static void Проверить(bool условие, string сообщение)
    {
        if (!условие) throw new Exception(сообщение);
    }

    [Serializable]
    sealed class РезультатАудита { public string name, status, detail; }

    // Отдельный диагностический запуск сохраняет результаты и для дефектов вне текущего выпуска.
    public static void RunAudit()
    {
        Проверить(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Запускайте только в изолированном проекте RunityTemp.");
        string путь = Environment.GetEnvironmentVariable("RUNITY_RESULTS");
        Проверить(!string.IsNullOrEmpty(путь), "RUNITY_RESULTS is required.");
        int ошибки = 0;
        foreach (var тест in new (string имя, Action запуск)[] {
            ("audit-event-reentry", Reentry), ("audit-event-mutation", Mutation),
            ("audit-event-dynamic-base", DynamicBase), ("audit-state-priority", Priority) })
        {
            var результат = new РезультатАудита { name = тест.имя, status = "PASS", detail = "" };
            var журнальныеОшибки = new List<string>();
            void ПроверитьЖурнал(string текст, string стек, LogType тип)
            {
                if (тип == LogType.Error || тип == LogType.Exception || тип == LogType.Assert)
                    журнальныеОшибки.Add(текст + "\n" + стек);
            }
            Application.logMessageReceived += ПроверитьЖурнал;
            try { тест.запуск(); }
            catch (Exception e) { результат.status = "FAIL"; результат.detail = e.ToString(); }
            finally { Application.logMessageReceived -= ПроверитьЖурнал; }
            if (журнальныеОшибки.Count != 0)
            {
                результат.status = "FAIL";
                результат.detail += "\n" + string.Join("\n", журнальныеОшибки);
            }
            if (результат.status == "FAIL") ошибки++;
            File.AppendAllText(путь, JsonUtility.ToJson(результат) + "\n");
            Debug.Log("Runity event audit " + результат.name + " " + результат.status);
        }
        Debug.Log("RUNITY_EVENT_AUDIT_COMPLETE");
        EditorApplication.Exit(ошибки == 0 ? 0 : 1);
    }

    // Проверяет повторный вход через обычные публичные вызовы, а не только через ветви логики.
    public static void Guard()
    {
        var go = new GameObject("Audit events synchronous guard");
        var сообщения = new List<(string текст, LogType тип)>();
        void ЗаписатьЛог(string текст, string стек, LogType тип) => сообщения.Add((текст, тип));
        Application.logMessageReceived += ЗаписатьЛог;
        try
        {
            var f = go.AddComponent<AuditEventsFixture>();
            var повторить = Действие(go, nameof(f.Повторить));
            var а = Действие(go, nameof(f.ПереходА));
            var б = Действие(go, nameof(f.ПереходБ));
            var начать = Действие(go, nameof(f.Начать));
            var продолжить = Действие(go, nameof(f.Продолжить));
            var записать = Действие(go, nameof(f.Записать));
            var бросить = Действие(go, nameof(f.Бросить));

            bool Предупреждение(string действие) => сообщения.Exists(м => м.тип == LogType.Warning
                && м.текст.Contains("Слишком глубокий синхронный вызов события") && м.текст.Contains(действие));

            f.действия = Список(повторить);
            f.действия.Вызвать();
            Проверить(f.вызовы == 64 && Предупреждение(nameof(f.Повторить)),
                "Прямой цикл не остановлен с указанием действия: " + f.вызовы);

            сообщения.Clear();
            f.вызовы = 0;
            f.действия = Список(а);
            f.вторые = Список(б);
            f.действия.Вызвать();
            Проверить(f.вызовы == 64 && Предупреждение(nameof(f.ПереходА)),
                "Косвенный цикл не остановлен с указанием действия: " + f.вызовы);

            // После полного выхода разрешена новая цепочка вплоть до предела.
            сообщения.Clear();
            f.вызовы = 0;
            f.предел = 64;
            f.действия = Список(повторить);
            f.действия.Вызвать();
            Проверить(f.вызовы == 64 && !Предупреждение(nameof(f.Повторить)),
                "Состояние защиты сохранилось после цикла.");

            // Обычная вложенность и последовательные вызовы независимы друг от друга.
            f.вызовы = 0;
            f.действия = Список(начать, записать);
            f.вторые = Список(продолжить);
            f.третьи = Список(записать);
            for (int i = 0; i < 100; i++) f.действия.Вызвать();
            Проверить(f.вызовы == 400, "Вложенные или последовательные вызовы были пропущены.");

            сообщения.Clear();
            Список(бросить).Вызвать();
            int исключения = сообщения.FindAll(м => м.тип == LogType.Exception
                && м.текст.Contains("InvalidOperationException: AuditEventsGuard expected exception")).Count;
            Проверить(исключения == 1, "Исключение действия не зарегистрировано ровно один раз.");

            // Исключение внутри действия не должно оставлять активный вызов.
            сообщения.Clear();
            f.вызовы = 0;
            f.действия = Список(повторить);
            f.действия.Вызвать();
            Проверить(f.вызовы == 64 && !Предупреждение(nameof(f.Повторить)),
                "Состояние защиты сохранилось после исключения.");
        }
        finally
        {
            Application.logMessageReceived -= ЗаписатьЛог;
            Object.DestroyImmediate(go);
        }
    }

    public static void Reentry()
    {
        var go = new GameObject("Audit events reentry");
        try
        {
            var f = go.AddComponent<AuditEventsFixture>();
            f.действия = new События { события = new System.Collections.Generic.List<Событие> { Действие(go, nameof(f.Повторить)) } };
            f.действия.Вызвать();
            if (f.вызовы != 64) throw new Exception("Повторный вход не остановлен на пределе: " + f.вызовы);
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
            var действие = Действие(go, nameof(f.Записать), true);
            действие.Вызвать(go);
            if (f.вызовы != 1) throw new Exception("Действие базового типа не найдено у наследника.");
            var второй = go.AddComponent<AuditEventsOtherDerived>();
            действие.Вызвать(go);
            if (f.вызовы != 1 || второй.вызовы != 0)
                throw new Exception("Кэш скрыл неоднозначность между наследниками.");
            Object.DestroyImmediate(второй);
            действие.Вызвать(go);
            if (f.вызовы != 2) throw new Exception("Привязка не восстановилась после удаления компонента.");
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
