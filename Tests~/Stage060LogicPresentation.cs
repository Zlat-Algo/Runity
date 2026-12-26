#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class Stage060LogicPresentation
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }

    static Событие Action(Stage060Probe probe, string name)
    {
        var type = typeof(Событие);
        var variants = (IEnumerable)type.GetMethod("Варианты", Flags).Invoke(null, new object[] { probe.gameObject });
        foreach (object variant in variants)
        {
            var t = variant.GetType();
            if ((Component)t.GetField("владелец", Flags).GetValue(variant) != probe ||
                ((MemberInfo)t.GetField("член", Flags).GetValue(variant)).Name != name) continue;
            Type target = (Type)t.GetField("типЦели", Flags).GetValue(variant);
            return new Событие { объект = probe.gameObject, компонентЦели = probe,
                компонент = (string)t.GetField("название", Flags).GetValue(variant),
                сигнатура = (string)type.GetMethod("Подпись", Flags).Invoke(null, new[] { variant }),
                типЦели = (string)type.GetMethod("ИмяТипа", Flags).Invoke(null, new object[] { target }) };
        }
        throw new Exception("Missing action: " + name);
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Use a validation project.");
        var go = new GameObject("Stage060 target");
        try
        {
            var probe = go.AddComponent<Stage060Probe>();
            var source = new ИсточникЗначения();
            source.Назначить(probe, "ОпасноеЧтение");
            var condition = new УсловиеСобытия();
            condition.левый.вид = ВидОперандаУсловия.Источник;
            condition.левый.источник = source;
            condition.правый.число = 5;
            condition.сравнение = СравнениеСобытия.Больше;
            var group = new УсловиеСобытия { вид = ВидУсловияСобытия.Или, условия = new List<УсловиеСобытия> {
                new УсловиеСобытия { вид = ВидУсловияСобытия.Не, условия = new List<УсловиеСобытия> { condition } },
                new УсловиеСобытия { левый = new ОперандУсловияСобытия { вид = ВидОперандаУсловия.Число, число = 1 },
                    правый = new ОперандУсловияСобытия { вид = ВидОперандаУсловия.Число, число = 2 } } } };
            var first = Action(probe, "Записать");
            first.аргументыИзИсточников = new List<ПривязкаАргументаСобытия> {
                new ПривязкаАргументаСобытия { режим = РежимАргументаСобытия.ИзКомпонента, источник = source } };
            first.логика = new ЛогикаСобытия { ветвление = true, условие = group,
                далее = new События { события = new List<Событие> { Action(probe, "Завершить") } },
                иначе = new События { события = new List<Событие> { Action(probe, "Записать") } } };
            var second = Action(probe, "Принять");
            second.аргументыИзИсточников = new List<ПривязкаАргументаСобытия> {
                new ПривязкаАргументаСобытия { режим = РежимАргументаСобытия.ОбъектСобытия } };
            var longAction = Action(probe, "ВыполнитьОченьДлинноеДействиеДляПроверкиОтображенияНазвания");
            probe.события = new События { события = new List<Событие> { first, second, longAction } };
            Stage060Probe.reads = Stage060Probe.calls = Stage060Probe.attributes = 0;
            using var data = new SerializedObject(probe);
            var item = data.FindProperty("события").FindPropertyRelative("события").GetArrayElementAtIndex(0);
            var type = typeof(Событие).Assembly.GetType("ПодписиЛогикиСобытия");
            var summary = type.GetMethod("СводкаСобытия", Flags, null, new[] { typeof(SerializedProperty) }, null);
            string text = (string)summary.Invoke(null, new object[] { item });
            Check(text.Contains("Если — иначе") && text.Contains("Не ") && text.Contains("Опасное чтение"),
                "Condition summary: " + text);
            Check(text.Contains("Тогда ") && text.Contains("Иначе ") && text.Length < 400,
                "Branch summary should remain compact: " + text);
            Check(Stage060Probe.reads == 0 && Stage060Probe.calls == 0, "Presentation executed user code.");
            var groupProperty = item.FindPropertyRelative("логика").FindPropertyRelative("условие");
            var comparison = groupProperty.FindPropertyRelative("условия").GetArrayElementAtIndex(1);
            var drawer = typeof(Событие).Assembly.GetType("УсловиеСобытияDrawer");
            var compactHeight = drawer.GetMethod("ВысотаКомпактногоПриШирине", Flags);
            float height = (float)compactHeight.Invoke(null, new object[] { comparison, 1000f });
            Check(height <= 3 * (EditorGUIUtility.singleLineHeight + 2) + 0.1f,
                "A simple comparison should fit in at most three rows: " + height);
            float narrowHeight = (float)compactHeight.Invoke(null, new object[] { comparison, 280f });
            Check(Mathf.Approximately(narrowHeight - height, 2 * (EditorGUIUtility.singleLineHeight + 2)),
                "Narrow comparison should reserve two additional rows.");
            string comparisonPath = comparison.propertyPath;
            Undo.IncrementCurrentGroup();
            drawer.GetMethod("Обернуть", Flags).Invoke(null, new object[] {
                new UnityEngine.Object[] { probe }, comparisonPath, ВидУсловияСобытия.И, true });
            data.Update();
            var wrapped = data.FindProperty(comparisonPath);
            Check(wrapped.FindPropertyRelative("вид").enumValueIndex == (int)ВидУсловияСобытия.И
                && wrapped.FindPropertyRelative("условия").arraySize == 2, "AND did not wrap the condition.");
            Check(wrapped.FindPropertyRelative("условия").GetArrayElementAtIndex(0)
                .FindPropertyRelative("левый").FindPropertyRelative("число").doubleValue == 1,
                "Wrapping lost the original operand.");
            Undo.PerformUndo();
            data.Update();
            Check(text.Contains("\n") && !text.Contains("нет действий"), "Summary should separate branches: " + text);
            var secondItem = data.FindProperty("события").FindPropertyRelative("события").GetArrayElementAtIndex(1);
            secondItem.FindPropertyRelative("логика").managedReferenceValue = new ЛогикаСобытия { ветвление = true };
            string incomplete = (string)summary.Invoke(null, new object[] { secondItem });
            Check(!incomplete.Contains("нет действий"), "Empty branches should stay out of the summary: " + incomplete);
            data.Update();
            summary.Invoke(null, new object[] {
                data.FindProperty("события").FindPropertyRelative("события").GetArrayElementAtIndex(1) });
            Check(Stage060Probe.attributes == 0, "Presentation constructed a user attribute.");
            string longText = (string)summary.Invoke(null, new object[] {
                data.FindProperty("события").FindPropertyRelative("события").GetArrayElementAtIndex(2) });
            Check(longText.Contains("проверки отображения названия"), "Long action name was lost: " + longText);
            item.FindPropertyRelative("компонентЦели").objectReferenceValue = null;
            text = (string)summary.Invoke(null, new object[] { item });
            Check(text.Contains("недоступно") || text.Contains("неоднозначна") || text.Contains("удалён"), "Broken binding hidden: " + text);
            Check(Stage060Probe.reads == 0 && Stage060Probe.calls == 0, "Validation executed user code.");
            data.Update();
            var list = data.FindProperty("события").FindPropertyRelative("события");
            int count = list.arraySize;
            Undo.IncrementCurrentGroup();
            typeof(Событие).Assembly.GetType("СобытияDrawer").GetMethod("Добавить", Flags)
                .Invoke(null, new object[] { list });
            data.ApplyModifiedProperties();
            Check(probe.события.события.Count == count + 1, "Add did not persist.");
            Undo.PerformUndo();
            Check(probe.события.события.Count == count, "Undo did not restore the list.");
            Undo.PerformRedo();
            Check(probe.события.события.Count == count + 1, "Redo did not restore the list.");
            Debug.Log("RUNITY_STAGE060_PRESENTATION_PASS");
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }
}
#endif
