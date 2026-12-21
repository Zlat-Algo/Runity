#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage041Editor
{
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static Событие Действие(Stage041Fixture f)
    {
        string тип = typeof(Stage041Fixture).Assembly.GetName().Name + ":" + typeof(Stage041Fixture).FullName;
        return new Событие { объект = f.gameObject, компонентЦели = f, компонент = "Открыть",
            сигнатура = тип + "|Открыть|M|", типЦели = тип };
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Только проверочный проект.");
        var root = new GameObject("Stage041");
        try
        {
            var f = root.AddComponent<Stage041Fixture>();
            f.источник.Назначить(f, "Опасное");
            var действие = Действие(f);
            действие.логика = new ЛогикаСобытия();
            действие.логика.условие.левый.источник.Назначить(f, "Готов");
            действие.логика.условие.правый.вид = ВидОперандаУсловия.Флажок;
            действие.логика.условие.правый.флажок = true;
            f.события = new События { события = new List<Событие> { действие } };
            var проблемы = ДиагностикаRunity.Проверить(f);
            Check(f.чтения == 0, "Статическая проверка вызвала getter.");
            Check(проблемы.Any(p => p.поле == "цель"), "Обязательная ссылка не найдена.");
            Check(!проблемы.Any(p => p.причина.Contains("действия события не найдены")), "Исправное действие помечено ошибкой.");
            var вывод = root.AddComponent<ВыводЗначения>();
            вывод.НазначитьИсточник(f, "Готов");
            Check(!ДиагностикаRunity.Проверить(вывод).Any(p => p.поле == "_объект" || p.поле == "_второйИсточник"
                || p.поле == "_источникЗначения"), "Необязательная или новая привязка помечена ошибкой.");
            вывод.формат = ФорматВыводаЗначения.ДваЗначения;
            Check(ДиагностикаRunity.Проверить(вывод).Any(p => p.поле == "_второйИсточник"), "Второй источник не проверен.");
            var наведение = root.AddComponent<Наведение>();
            наведение.наЧто = ЦельНаведения.Мышка;
            Check(!ДиагностикаRunity.Проверить(наведение).Any(p => p.поле == "_цель"), "Цель мыши ошибочно обязательна.");
            наведение.наЧто = ЦельНаведения.Замеченный;
            Check(ДиагностикаRunity.Проверить(наведение).Any(p => p.поле == "_наЧто"), "Не найдено отсутствие Поля зрения.");
            Check(f.чтения == 0, "Проверка режимов вызвала getter.");

            using (var so = new SerializedObject(f))
            {
                var p = so.FindProperty("события").FindPropertyRelative("события").GetArrayElementAtIndex(0);
                p.FindPropertyRelative("объект").objectReferenceValue = null;
                so.ApplyModifiedProperties();
            }
            проблемы = ДиагностикаRunity.Проверить(f);
            var исправление = проблемы.Single(p => p.МожноИсправить && p.причина.Contains("отсутствует объект"));
            Undo.IncrementCurrentGroup();
            исправление.Исправить();
            using (var so = new SerializedObject(f))
                Check(so.FindProperty("события").FindPropertyRelative("события").GetArrayElementAtIndex(0)
                    .FindPropertyRelative("объект").objectReferenceValue == root, "Исправление не восстановило ссылку.");
            Undo.PerformUndo();
            using (var so = new SerializedObject(f))
                Check(so.FindProperty("события").FindPropertyRelative("события").GetArrayElementAtIndex(0)
                    .FindPropertyRelative("объект").objectReferenceValue == null, "Undo не восстановил ссылку.");
            Undo.PerformRedo();

            ТрассаСобытий.Очистить();
            ТрассаСобытий.Включена = true;
            f.события.ВызватьИз(f, "Проверка");
            var записи = ТрассаСобытий.Снимок();
            Check(f.чтения == 1 && f.вызовы == 1, "Условие или действие вызвано неверное число раз.");
            Check(записи.Any(x => x.этап == "Условие") && записи.Any(x => x.этап == "Ветвь")
                && записи.Any(x => x.этап == "Выполнено") && записи.All(x => x.владелец == f), "Неполная трасса.");
            f.события.события[0].логика.условие.правый.флажок = false;
            f.события.ВызватьИз(f, "Проверка");
            Check(f.вызовы == 1 && ТрассаСобытий.Снимок().Any(x => x.этап == "Ветвь" && x.сообщение.Contains("ложно")),
                "Не записана причина пропуска.");
            for (int i = 0; i < 300; i++) f.события.ВызватьИз(f, "Проверка");
            Check(ТрассаСобытий.Снимок().Length == 256, "Журнал превысил предел.");
            ТрассаСобытий.Включена = false;
            int count = ТрассаСобытий.Снимок().Length;
            f.события.ВызватьИз(f, "Проверка");
            Check(ТрассаСобытий.Снимок().Length == count, "Выключенный журнал записывает события.");

            var check = root.AddComponent<ПроверкаПредмета>();
            Check(ДиагностикаRunity.Проверить(check).Count >= 2, "Не найдены обязательные данные механики.");
            var inactive = new GameObject("Выключенный"); inactive.transform.SetParent(root.transform); inactive.SetActive(false);
            inactive.AddComponent<ПроверкаПредмета>();
            Check(ДиагностикаСценRunity.Проверить().Any(p => p.компонент != null && p.компонент.gameObject == inactive),
                "Выключенный объект пропущен.");
            Debug.Log("STAGE041 PASS");
        }
        finally
        {
            ТрассаСобытий.Включена = false; ТрассаСобытий.Очистить();
            Object.DestroyImmediate(root);
        }
    }
}
#endif
