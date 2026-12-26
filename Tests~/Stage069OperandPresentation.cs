#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class Stage069OperandPresentation
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Use a validation project.");
        Type drawer = typeof(Событие).Assembly.GetType("УсловиеСобытияDrawer");
        var kind = drawer.GetMethod("ВидКонстанты", Flags);
        foreach (var pair in new[] {
            (type: typeof(int), kind: ВидОперандаУсловия.Число),
            (type: typeof(float), kind: ВидОперандаУсловия.Число),
            (type: typeof(bool), kind: ВидОперандаУсловия.Флажок),
            (type: typeof(string), kind: ВидОперандаУсловия.Текст),
            (type: typeof(Vector2), kind: ВидОперандаУсловия.Направление2D),
            (type: typeof(Vector3), kind: ВидОперандаУсловия.Направление3D),
            (type: typeof(Transform), kind: ВидОперандаУсловия.Объект),
            (type: typeof(RigidbodyInterpolation), kind: ВидОперандаУсловия.Перечисление) })
            Check((ВидОперандаУсловия?)kind.Invoke(null, new object[] { pair.type }) == pair.kind,
                "Incorrect constant kind for " + pair.type);
        Check(kind.Invoke(null, new object[] { null }) == null, "Unknown type must remain selectable.");
        Check(УсловиеСобытия.Сравнить(1, 1.0, СравнениеСобытия.Равно, out bool equal, out _) && equal,
            "Numeric conversion differs from runtime.");
        Check(!УсловиеСобытия.Сравнить(1, Vector2.zero, СравнениеСобытия.Равно, out _, out _),
            "Numbers and vectors must be incompatible.");

        var owner = new GameObject("Stage069");
        try
        {
            var probe = owner.AddComponent<Stage060Probe>();
            var body = owner.AddComponent<Rigidbody>();
            var factory = drawer.GetMethod("СоздатьСравнение", Flags);
            var condition = (УсловиеСобытия)factory.Invoke(null, null);
            probe.события = new События { события = new System.Collections.Generic.List<Событие> {
                new Событие { логика = new ЛогикаСобытия { условие = condition } } } };
            using var data = new SerializedObject(probe);
            string path = data.FindProperty("события").FindPropertyRelative("события").GetArrayElementAtIndex(0)
                .FindPropertyRelative("логика").FindPropertyRelative("условие").propertyPath;
            var infer = drawer.GetMethod("ПодобратьПервоеЗначение", Flags);
            infer.Invoke(null, new object[] { data.FindProperty(path) });
            condition.левый.источник.Назначить(body, "useGravity");
            data.Update();
            infer.Invoke(null, new object[] { data.FindProperty(path) });
            var right = data.FindProperty(path).FindPropertyRelative("правый").FindPropertyRelative("вид");
            Check(right.enumValueIndex == (int)ВидОперандаУсловия.Флажок, "First binding did not infer a bool.");
            data.ApplyModifiedProperties();
            var leftSource = data.FindProperty(path).FindPropertyRelative("левый").FindPropertyRelative("источник");
            var vectorSource = new ИсточникЗначения();
            vectorSource.Назначить(owner.transform, "position");
            var signature = typeof(ИсточникЗначения).GetProperty("ПодписьДляДиагностики", Flags).GetValue(vectorSource);
            leftSource.FindPropertyRelative("_объект").objectReferenceValue = owner;
            leftSource.FindPropertyRelative("_компонент").objectReferenceValue = owner.transform;
            leftSource.FindPropertyRelative("_сигнатура").stringValue = (string)signature;
            data.ApplyModifiedProperties();
            infer.Invoke(null, new object[] { data.FindProperty(path) });
            Check(data.FindProperty(path).FindPropertyRelative("правый").FindPropertyRelative("вид").enumValueIndex
                == (int)ВидОперандаУсловия.Флажок, "Changing left silently altered a configured right.");
            var error = drawer.GetMethod("ОшибкаСравнения", Flags).Invoke(null, new object[] { data.FindProperty(path) }) as string;
            Check(error != null && error.Contains("несовместимы"), "Legacy mismatch must remain diagnosed.");
            // A saved numeric zero can be intentional, even if its left source was empty.
            condition.левый.источник.Очистить();
            condition.правый.вид = ВидОперандаУсловия.Число;
            condition.правый.число = 0;
            data.Update();
            condition.левый.источник.Назначить(body, "useGravity");
            data.Update();
            infer.Invoke(null, new object[] { data.FindProperty(path) });
            Check(data.FindProperty(path).FindPropertyRelative("правый").FindPropertyRelative("вид").enumValueIndex
                == (int)ВидОперандаУсловия.Число, "Configured zero must remain unchanged.");
            var variants = (IEnumerable)typeof(Событие).GetMethod("ВариантыЧтения", Flags).Invoke(null, new object[] { owner });
            var accepts = drawer.GetMethod("ПодходитИсточник", Flags);
            bool boolFound = false, vectorFound = false;
            foreach (object variant in variants)
            {
                var member = (MemberInfo)variant.GetType().GetField("член", Flags).GetValue(variant);
                if (member.Name == "useGravity")
                {
                    boolFound = (bool)accepts.Invoke(null, new object[] { variant, typeof(bool) });
                    Check(!(bool)accepts.Invoke(null, new object[] { variant, typeof(Vector3) }), "Wrong source type accepted.");
                }
                if (member.Name == "position") vectorFound = (bool)accepts.Invoke(null, new object[] { variant, typeof(Vector3) });
            }
            Check(boolFound && vectorFound, "Compatible sources missing.");
            var height = drawer.GetMethod("ВысотаКомпактногоПриШирине", Flags);
            float narrow = (float)height.Invoke(null, new object[] { data.FindProperty(path), 180f, false });
            float wide = (float)height.Invoke(null, new object[] { data.FindProperty(path), 600f, false });
            Check(narrow > wide, "Narrow comparison must reserve additional rows.");
            Debug.Log("RUNITY_STAGE069_OPERAND_PRESENTATION_PASS");
        }
        finally { UnityEngine.Object.DestroyImmediate(owner); }
    }
}
#endif
