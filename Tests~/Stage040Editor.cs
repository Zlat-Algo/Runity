#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class Stage040Editor
{
    const BindingFlags Флаги = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    const string Запуск = "Runity.Stage040.Play";
    static Stage040Editor() => EditorApplication.playModeStateChanged += ПриСменеРежима;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static void Guard() => Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"),
        "Запускайте только в проверочном проекте RunityTemp.");

    static object Поле(object obj, string name) => obj.GetType().GetField(name, Флаги).GetValue(obj);
    internal static Событие Действие(GameObject obj, Component owner, string name, params Type[] args)
    {
        var варианты = (IEnumerable)typeof(Событие).GetMethod("Варианты", Флаги).Invoke(null, new object[] { obj });
        object вариант = варианты.Cast<object>().Single(v => (Component)Поле(v, "владелец") == owner
            && ((MemberInfo)Поле(v, "член")).Name == name
            && (Поле(v, "член") is MethodInfo m ? m.GetParameters().Select(p => p.ParameterType).SequenceEqual(args) : args.Length == 0));
        string подпись = (string)typeof(Событие).GetMethod("Подпись", Флаги).Invoke(null, new[] { вариант });
        Type тип = (Type)Поле(вариант, "типЦели");
        string типЦели = (string)typeof(Событие).GetMethod("ИмяТипа", Флаги).Invoke(null, new object[] { тип });
        return new Событие { объект = obj, компонентЦели = owner, компонент = (string)Поле(вариант, "название"),
            сигнатура = подпись, типЦели = типЦели };
    }

    static УсловиеСобытия Источник(Component c, string member, СравнениеСобытия op, double value)
    {
        var условие = new УсловиеСобытия { сравнение = op };
        условие.левый.вид = ВидОперандаУсловия.Источник;
        условие.левый.источник.Назначить(c, member);
        условие.правый.вид = ВидОперандаУсловия.Число;
        условие.правый.число = value;
        return условие;
    }

    static УсловиеСобытия Ключ(Stage040Fixture образец)
    {
        var условие = new УсловиеСобытия();
        условие.левый.вид = ВидОперандаУсловия.Источник;
        условие.левый.источник.НазначитьДругой(образец, typeof(Stage040Fixture).GetField("ключ"));
        условие.правый.вид = ВидОперандаУсловия.Флажок;
        условие.правый.флажок = true;
        return условие;
    }

    static void Проверить(УсловиеСобытия c, GameObject other, bool expected)
    {
        Check(c.Проверить(other, out bool result, out string error), "Ошибка условия: " + error);
        Check(result == expected, "Неожиданный результат условия");
    }

    static События Список(params Событие[] events) => new События { события = new List<Событие>(events) };

    static void ИнвентарьИКлюч()
    {
        var player = new GameObject("Игрок с инвентарём");
        var door = new GameObject("Дверь");
        var key = ScriptableObject.CreateInstance<Вещь>(); key.name = "Ключ";
        var coin = ScriptableObject.CreateInstance<Вещь>(); coin.name = "Монета";
        try
        {
            var inventory = player.AddComponent<Инвентарь>();
            var check = player.AddComponent<ПроверкаПредмета>(); check.вещь = key;
            var state = door.AddComponent<Stage040Fixture>();
            var condition = new УсловиеСобытия();
            condition.левый.вид = ВидОперандаУсловия.Источник; condition.левый.источник.Назначить(check, "есть");
            condition.правый.вид = ВидОперандаУсловия.Флажок; condition.правый.флажок = true;
            var action = Действие(door, state, "Открыть"); action.логика = new ЛогикаСобытия { условие = condition };
            var enter = Список(action);
            enter.Вызвать(player); Check(state.вызовы == 0, "Нет ключа");
            inventory.Добавить(key, 1); inventory.Добавить(coin, 1);
            enter.Вызвать(player); Check(state.вызовы == 1, "Ключ остаётся после подбора другой вещи");
            inventory.Убрать(key, 1); enter.Вызвать(player); Check(state.вызовы == 1, "Ключ удалён");
            check.вещь = null;
            var inverse = new УсловиеСобытия { вид = ВидУсловияСобытия.Не, условия = new List<УсловиеСобытия> { condition } };
            Check(!inverse.Проверить(player, out _, out _), "Не настроенная вещь не считается отсутствующим ключом");
        }
        finally { Object.DestroyImmediate(player); Object.DestroyImmediate(door); Object.DestroyImmediate(key); Object.DestroyImmediate(coin); }
    }

    static void Сценарии(bool play)
    {
        var root = new GameObject("Stage040");
        try
        {
            var actor = new GameObject("Игрок"); actor.transform.SetParent(root.transform);
            var player = actor.AddComponent<Stage040Fixture>();
            var door = new GameObject("Дверь"); door.transform.SetParent(root.transform);
            var doorState = door.AddComponent<Stage040Fixture>();
            var reward = new GameObject("Награда"); reward.transform.SetParent(root.transform);
            var counter = reward.AddComponent<Счётчик>();
            var key = Ключ(player);
            var open = Действие(door, doorState, "Открыть");
            open.логика = new ЛогикаСобытия { условие = key };
            var enter = Список(open);
            enter.Вызвать(actor); Check(doorState.вызовы == 0, "Дверь без ключа");
            player.ключ = true;
            enter.Вызвать(actor); Check(doorState.вызовы == 1, "Дверь с ключом");

            var rewardAction = Действие(reward, counter, "Прибавить", typeof(Число));
            rewardAction._int = 10;
            rewardAction.логика = new ЛогикаСобытия { условие = new УсловиеСобытия {
                вид = ВидУсловияСобытия.И, условия = new List<УсловиеСобытия> { key, Источник(player, "уровень", СравнениеСобытия.БольшеИлиРавно, 2) } } };
            var grant = Список(rewardAction);
            player.уровень = 1; grant.Вызвать(actor); Check((int)counter.значение == 0, "Награда до выполнения условий");
            player.уровень = 2; grant.Вызвать(actor); Check((int)counter.значение == 10, "Награда после выполнения условий");

            var branch = new Событие { логика = new ЛогикаСобытия { условие = key, ветвление = true,
                далее = Список(Действие(door, doorState, "Открыть")),
                иначе = Список(Действие(door, doorState, "Получить", typeof(GameObject))) } };
            var receive = branch.логика.иначе.события[0];
            receive.аргументыИзИсточников = new List<ПривязкаАргументаСобытия> {
                new ПривязкаАргументаСобытия { режим = РежимАргументаСобытия.ОбъектСобытия } };
            branch.логика.иначе = Список(receive);
            branch.Вызвать(actor); Check(doorState.вызовы == 2, "Ветка если");
            player.ключ = false; branch.Вызвать(actor);
            Check(doorState.вызовы == 3 && doorState.переданный == actor, "Ветка иначе и аргумент события");

            var fromSource = Действие(door, doorState, "ПолучитьЧисло", typeof(Число));
            var binding = new ПривязкаАргументаСобытия { режим = РежимАргументаСобытия.ИзКомпонента };
            binding.источник.Назначить(player, "уровень");
            fromSource.аргументыИзИсточников = new List<ПривязкаАргументаСобытия> { binding };
            player.уровень = 7; fromSource.Вызвать(actor);
            Check(doorState.уровень == 7 && doorState.вызовы == 4, "Аргумент из компонента");
            binding.источник.НазначитьДругой(player, typeof(Stage040Fixture).GetField("уровень"));
            player.уровень = 8; fromSource.Вызвать(actor);
            Check(doorState.уровень == 8 && doorState.вызовы == 5, "Аргумент из участника");

            var threshold = Источник(counter, "значение", СравнениеСобытия.БольшеИлиРавно, 13);
            var activate = Действие(door, doorState, "Открыть");
            activate.логика = new ЛогикаСобытия { условие = threshold };
            if (play)
            {
                typeof(Счётчик).GetField("_приИзменении", Флаги).SetValue(counter, Список(activate));
                counter.Установить(12); Check(doorState.вызовы == 5, "Порог до достижения");
                counter.Установить(15); Check(doorState.вызовы == 6, "Порог при перескоке");
            }
            else { Проверить(threshold, null, false); counter.Установить(15); Проверить(threshold, null, true); }

            var never = new УсловиеСобытия { вид = ВидУсловияСобытия.Не, условия = new List<УсловиеСобытия> { Ключ(player) } };
            Проверить(never, actor, true);
            Check(!never.Проверить(null, out _, out _), "Ошибка контекста не должна превращаться в истину");
            var group = new УсловиеСобытия { вид = ВидУсловияСобытия.Или, условия = new List<УсловиеСобытия> { never, null } };
            Проверить(group, actor, true); // короткое замыкание
            group.условия[0] = group;
            Check(!group.Проверить(actor, out _, out _), "Цикл условий");
            var bad = new УсловиеСобытия(); bad.левый.вид = ВидОперандаУсловия.Источник;
            bad.левый.источник.Назначить(player, "Ошибка");
            Check(!bad.Проверить(actor, out _, out _), "Ошибка getter");
            var invalid = new Событие { логика = new ЛогикаСобытия { условие = bad, ветвление = true,
                иначе = Список(Действие(door, doorState, "Открыть")) } };
            int before = doorState.вызовы; invalid.Вызвать(actor);
            Check(doorState.вызовы == before, "При ошибке нельзя выполнять иначе");
            Check(УсловиеСобытия.Сравнить(3, 3.0, СравнениеСобытия.Равно, out bool eq, out _) && eq, "Числа");
            Check(УсловиеСобытия.Сравнить("Игрок", "Иг", СравнениеСобытия.НачинаетсяС, out eq, out _) && eq, "Строки");
            Check(!УсловиеСобытия.Сравнить(1, "1", СравнениеСобытия.Равно, out _, out _), "Типы");
            Check(УсловиеСобытия.Сравнить(actor, actor, СравнениеСобытия.Равно, out eq, out _) && eq, "Объекты");
            var pair = Источник(player, "уровень", СравнениеСобытия.Больше, 0);
            pair.правый.вид = ВидОперандаУсловия.Источник;
            pair.правый.источник.Назначить(doorState, "уровень");
            Проверить(pair, actor, false);
            doorState.уровень = 1; Проверить(pair, actor, true);
            var duplicate = actor.AddComponent<Stage040Fixture>();
            Check(!key.Проверить(actor, out _, out _), "Два компонента одного типа неоднозначны");
            Object.DestroyImmediate(duplicate);
            Проверить(key, actor, false);
            var derived = new GameObject("Наследник"); derived.transform.SetParent(root.transform);
            derived.AddComponent<Stage040Derived>().ключ = true;
            Проверить(key, derived, true);
            var old = Действие(door, doorState, "Открыть"); old.сигнатура = ""; old.типЦели = "";
            old.Вызвать(); Check(doorState.вызовы == before + 1, "Старая привязка");
        }
        finally { Object.DestroyImmediate(root); }
    }

    static void Сериализация()
    {
        string folder = "Assets/Stage040Generated_" + Guid.NewGuid().ToString("N");
        Check(!AssetDatabase.IsValidFolder(folder), "Папка уже существует");
        string guid = AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
        Check(!string.IsNullOrEmpty(guid), "Не удалось создать папку проверки");
        GameObject root = null, instance = null;
        try
        {
            root = new GameObject("Префаб");
            var source = root.AddComponent<Stage040Fixture>();
            var child = new GameObject("Дверь"); child.transform.SetParent(root.transform);
            var door = child.AddComponent<Stage040Fixture>();
            var condition = new УсловиеСобытия { вид = ВидУсловияСобытия.И, условия = new List<УсловиеСобытия> {
                Источник(source, "уровень", СравнениеСобытия.БольшеИлиРавно, 2),
                new УсловиеСобытия { вид = ВидУсловияСобытия.Не, условия = new List<УсловиеСобытия> { Ключ(source) } } } };
            var branch = new Событие { логика = new ЛогикаСобытия { ветвление = true, условие = condition,
                далее = Список(Действие(child, door, "Открыть")) } };
            source.события = Список(branch);
            string path = folder + "/Проверка.prefab";
            Check(PrefabUtility.SaveAsPrefabAsset(root, path) != null, "Сохранение префаба");
            Object.DestroyImmediate(root); root = null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var loaded = instance.GetComponent<Stage040Fixture>();
            var loadedDoor = instance.transform.GetChild(0).GetComponent<Stage040Fixture>();
            loaded.уровень = 2; loaded.ключ = false;
            var participant = new GameObject("Участник");
            try
            {
                var participantState = participant.AddComponent<Stage040Fixture>();
                loaded.события.Вызвать(participant);
                Check(loadedDoor.вызовы == 1, "Условие и действие после загрузки префаба");
                participantState.ключ = true;
                loaded.события.Вызвать(participant);
                Check(loadedDoor.вызовы == 1, "Вложенное условие после загрузки");
            }
            finally { Object.DestroyImmediate(participant); }
        }
        finally
        {
            if (root != null) Object.DestroyImmediate(root);
            if (instance != null) Object.DestroyImmediate(instance);
            if (AssetDatabase.IsValidFolder(folder)) AssetDatabase.DeleteAsset(folder);
        }
    }

    public static void Run() { Guard(); Сценарии(false); ИнвентарьИКлюч(); Сериализация(); Debug.Log("RUNITY_STAGE040_EDITOR_PASS"); }
    public static void RunPlay()
    {
        Guard(); SessionState.SetBool(Запуск, true); EditorApplication.EnterPlaymode();
    }
    static void ПриСменеРежима(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Запуск, false)) return;
        SessionState.EraseBool(Запуск);
        try { Guard(); Сценарии(true); Debug.Log("RUNITY_STAGE040_PLAY_PASS"); EditorApplication.Exit(0); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
#endif
