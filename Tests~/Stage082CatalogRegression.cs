#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class Stage082CatalogRegression
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    static MethodInfo Method(string name) => typeof(Событие).GetMethod(name, Flags);

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Use isolated validation project");
        int exit = 0;
        GameObject go = null;
        try
        {
            var entries = Runity.ComponentSearch.ComponentCatalog.Entries;
            var search = Runity.ComponentSearch.ComponentSearch.Find(entries, "восстановить здоровье");
            Check(search.Exists(e => e.Type == typeof(Аптечка)), "Component search alias missing");
            var policy = typeof(Событие).Assembly.GetType("ПолитикаИнспектора");
            var signature = policy.GetMethod("СигнатураМетода", Flags);
            var overloads = typeof(Stage081CatalogProbe).GetMethods().Where(m => m.Name == "Сделать").ToArray();
            Check(overloads.Length == 2 && (string)signature.Invoke(null, new object[] { overloads[0] }) !=
                (string)signature.Invoke(null, new object[] { overloads[1] }), "Overload labels must differ");
            Debug.Log("RUNITY_082_SEARCH_METADATA_PASS");
            Stage084InventoryCoverage.Run();
            Stage081SemanticCatalog.Run();
            Stage075EventTypes.Run();
            Stage074EventCache.Run();
            go = new GameObject("Catalog binding regression");
            var probe = go.AddComponent<Stage081CatalogProbe>();
            var variants = (IEnumerable)Method("Варианты").Invoke(null, new object[] { go });
            string field = null, method = null, state = null, enumMethod = null, mask = null, tagsMethod = null, legacyName = null, type = (string)Method("ИмяТипа").Invoke(null, new object[] { probe.GetType() });
            foreach (object variant in variants)
            {
                var member = (MemberInfo)variant.GetType().GetField("член", Flags).GetValue(variant);
                if (member is PropertyInfo && member.DeclaringType == typeof(Stage081CatalogBase) && member.Name == "НаследуемаяНастройка")
                    legacyName = (string)variant.GetType().GetField("название", Flags).GetValue(variant);
                if (member.DeclaringType != typeof(Stage081CatalogProbe)) continue;
                if (member.Name == "Поле") field = (string)Method("Подпись").Invoke(null, new[] { variant });
                if (member.Name == "Маска") mask = (string)Method("Подпись").Invoke(null, new[] { variant });
                if (member.Name == "Состояние")
                {
                    state = (string)Method("Подпись").Invoke(null, new[] { variant });
                    Check(!(bool)Method("ВидноВСписке").Invoke(null, new[] { variant }), "State should be in advanced actions");
                    Check((bool)Method("ВидноКакИсточник").Invoke(null, new object[] { member }), "State should be readable");
                }
                if (member.Name == "УстановитьМетки") tagsMethod = (string)Method("Подпись").Invoke(null, new[] { variant });
                if (member.Name == "УстановитьРежим") enumMethod = (string)Method("Подпись").Invoke(null, new[] { variant });
                if (member is MethodInfo m && m.Name == "Сделать" && m.GetParameters()[0].ParameterType == typeof(int))
                    method = (string)Method("Подпись").Invoke(null, new[] { variant });
            }
            Check(field != null && method != null, "Binding metadata missing");
            var set = new Событие { объект = go, компонентЦели = probe, типЦели = type, сигнатура = field, _int = 9 };
            set.Вызвать();
            Check(probe.Поле == 9, "Field assignment failed");
            Check(legacyName != null, "Legacy property missing");
            var legacy = new Событие { объект = go, компонент = legacyName, _int = 6 };
            legacy.Вызвать();
            Check(((Stage081CatalogBase)probe).НаследуемаяНастройка == 6 && probe.НаследуемаяНастройка == 0,
                "Legacy property was shadowed by a field");
            Check(mask != null, "Layer mask binding missing");
            var setMask = new Событие { объект = go, компонентЦели = probe, типЦели = type, сигнатура = mask, _int = 5 };
            setMask.Вызвать();
            Check(probe.Маска.value == 5, "Layer mask assignment failed");
            Check(state != null, "State binding missing");
            var oldState = new Событие { объект = go, компонентЦели = probe, типЦели = type, сигнатура = state, _int = 7 };
            oldState.Вызвать();
            Check(probe.Состояние == 7, "Existing state binding failed");
            Check(enumMethod != null, "Enum method missing");
            var setMode = new Событие { объект = go, компонентЦели = probe, типЦели = type, сигнатура = enumMethod, _int = (int)РежимФизическогоТела.Неподвижное };
            setMode.Вызвать();
            Check(probe.Режим == РежимФизическогоТела.Неподвижное, "Enum argument failed");
            Check(tagsMethod != null, "Source-only method missing");
            probe.ИсточникТегов = new Теги("Player");
            var source = new ИсточникЗначения();
            source.Назначить(probe, "ИсточникТегов");
            var setTags = new Событие { объект = go, компонентЦели = probe, типЦели = type, сигнатура = tagsMethod,
                аргументыИзИсточников = new System.Collections.Generic.List<ПривязкаАргументаСобытия> {
                    new ПривязкаАргументаСобытия { режим = РежимАргументаСобытия.ИзКомпонента, источник = source } } };
            setTags.Вызвать();
            Check(ReferenceEquals(probe.ПолученныеТеги, probe.ИсточникТегов), "Source-only argument failed");
            foreach (var pair in new[] { ("ИсходныйСписок", "ЦелевойСписок"), ("ИсходныйМассив", "ЦелевойМассив") })
            {
                var sourceProperty = probe.GetType().GetProperty(pair.Item1);
                var targetProperty = probe.GetType().GetProperty(pair.Item2);
                var binding = new ИсточникЗначения();
                binding.Назначить(probe, sourceProperty);
                string collectionSignature = null;
                foreach (object variant in variants)
                {
                    var member = (MemberInfo)variant.GetType().GetField("член", Flags).GetValue(variant);
                    if (Equals(member, targetProperty))
                        collectionSignature = (string)Method("Подпись").Invoke(null, new[] { variant });
                }
                Check(collectionSignature != null, "Collection target missing");
                var assign = new Событие { объект = go, компонентЦели = probe, типЦели = type, сигнатура = collectionSignature,
                    аргументыИзИсточников = new System.Collections.Generic.List<ПривязкаАргументаСобытия> {
                        new ПривязкаАргументаСобытия { режим = РежимАргументаСобытия.ИзКомпонента, источник = binding } } };
                assign.Вызвать();
                Check(ReferenceEquals(sourceProperty.GetValue(probe), targetProperty.GetValue(probe)), "Collection source assignment failed");
            }
            var call = new Событие { объект = go, компонентЦели = probe, типЦели = type, сигнатура = method, _int = 12 };
            call.Вызвать();
            Check(probe.ВызванноеЧисло == 12 && probe.ВызванныйТекст == null, "Overload binding failed");
            call.объект = null; call.компонентЦели = null; call.сДругим = true; call._int = 13;
            call.Вызвать(go);
            Check(probe.ВызванноеЧисло == 13, "Dynamic participant binding failed");
            Check(Stage081CatalogProbe.GetterCalls == 0, "Getter executed during catalog or binding");
            Debug.Log("RUNITY_082_BINDINGS_PASS");
        }
        catch (Exception e) { Debug.LogException(e); exit = 1; }
        finally { if (go != null) UnityEngine.Object.DestroyImmediate(go); }
        EditorApplication.Exit(exit);
    }
}
#endif
