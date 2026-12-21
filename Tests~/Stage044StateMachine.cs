#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Проверки машины состояний. Запускать в отдельном проекте RunityTemp.</summary>
public static class Stage044StateMachine
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static string TypeName(Type type) => type.Assembly.GetName().Name + ":" + type.FullName;

    // Та же подпись действия, которую сохраняет инспектор событий Runity.
    static Событие Action(Component target, string method, string text = "", Type parameterType = null)
    {
        Type type = target.GetType();
        MethodInfo member = parameterType == null
            ? type.GetMethod(method, BindingFlags.Instance | BindingFlags.Public)
            : type.GetMethod(method, BindingFlags.Instance | BindingFlags.Public, null, new[] { parameterType }, null);
        Check(member != null, "Не найден метод " + method);
        string signature = TypeName(type) + "|" + method + "|M|" +
            string.Join("|", member.GetParameters().Select(p => TypeName(p.ParameterType)));
        return new Событие
        {
            объект = target.gameObject,
            компонентЦели = target,
            компонент = method,
            типЦели = TypeName(type),
            сигнатура = signature,
            _string = text
        };
    }

    static События Actions(params Событие[] actions)
        => new События { события = new List<Событие>(actions) };

    static УсловиеСобытия Flag(Stage044Fixture fixture, string field, bool value = true)
    {
        var condition = new УсловиеСобытия();
        condition.левый.источник.Назначить(fixture, field);
        condition.правый.вид = ВидОперандаУсловия.Флажок;
        condition.правый.флажок = value;
        return condition;
    }

    static Stage044Fixture Create(GameObject root, params string[] names)
    {
        var child = new GameObject("Сценарий " + names[0]);
        child.transform.SetParent(root.transform);
        var fixture = child.AddComponent<Stage044Fixture>();
        fixture.машина = child.AddComponent<МашинаСостояний>();
        foreach (string name in names)
        {
            Check(fixture.машина.ДобавитьСостояние(name), "Не добавлено состояние " + name);
            var state = fixture.машина.НайтиСостояние(name);
            Check(state != null, "Не найдено состояние " + name);
            state.приВходе = Actions(Action(fixture, nameof(Stage044Fixture.Записать), "вход " + name));
            state.приВыходе = Actions(Action(fixture, nameof(Stage044Fixture.Записать), "выход " + name));
        }
        fixture.машина.начальноеСостояние = names[0];
        return fixture;
    }

    static void State(Stage044Fixture fixture, string name)
        => Check(fixture.машина.текущееСостояние == name,
            "Ожидалось «" + name + "», получено «" + fixture.машина.текущееСостояние + "».");

    static void Journal(Stage044Fixture fixture, params string[] entries)
        => Check(fixture.журнал.SequenceEqual(entries),
            "Неверный порядок событий: " + string.Join(", ", fixture.журнал));

    static void Enemy(GameObject root)
    {
        var f = Create(root, "Патруль", "Погоня", "Атака");
        var m = f.машина;
        Check(m.ДобавитьПереход("Патруль", "Погоня", "Вижу", Flag(f, nameof(f.флаг))), "Переход погони.");
        Check(m.ДобавитьПереход("Погоня", "Атака", "Близко", Flag(f, nameof(f.допуск))), "Переход атаки.");
        Check(m.ДобавитьПереход("Атака", "Патруль", "Потерял"), "Возврат в патруль.");
        Check(m.Запустить(), "Запуск противника.");
        State(f, "Патруль");
        m.ПослатьСигнал("Вижу");
        State(f, "Патруль");
        f.флаг = true;
        m.ПослатьСигнал("Вижу");
        State(f, "Погоня");
        m.ПослатьСигнал("Близко");
        State(f, "Погоня");
        f.допуск = true;
        m.ПослатьСигнал("Близко");
        State(f, "Атака");
        m.ПослатьСигнал("Потерял");
        State(f, "Патруль");
        Journal(f, "вход Патруль:Патруль", "выход Патруль:Патруль", "вход Погоня:Погоня",
            "выход Погоня:Погоня", "вход Атака:Атака", "выход Атака:Атака", "вход Патруль:Патруль");
    }

    static void Door(GameObject root)
    {
        var f = Create(root, "Закрыта", "Открыта");
        var m = f.машина;
        var unlocked = new УсловиеСобытия { вид = ВидУсловияСобытия.Не };
        unlocked.условия.Add(Flag(f, nameof(f.флаг)));
        Check(m.ДобавитьПереход("Закрыта", "Открыта", "Открыть", unlocked), "Переход двери.");
        Check(m.ДобавитьПереход("Открыта", "Закрыта", "Закрыть"), "Закрытие двери.");
        Check(m.Запустить(), "Запуск двери.");

        // Событие другого компонента вызывает публичное действие машины.
        var open = Actions(Action(m, nameof(МашинаСостояний.ПослатьСигнал), "Открыть"));
        f.флаг = true;
        open.ВызватьИз(f, "Открыть дверь");
        State(f, "Закрыта");
        f.флаг = false;
        open.ВызватьИз(f, "Открыть дверь");
        State(f, "Открыта");
        m.ПослатьСигнал("Закрыть");
        State(f, "Закрыта");
    }

    static void Mission(GameObject root)
    {
        var f = Create(root, "Начало", "Цель", "Завершено");
        var m = f.машина;
        Check(m.ДобавитьПереход("Начало", "Цель", null, Flag(f, nameof(f.флаг))), "Автопереход к цели.");
        Check(m.ДобавитьПереход("Цель", "Завершено", null, Flag(f, nameof(f.допуск))), "Автозавершение.");
        Check(m.Запустить(), "Запуск миссии.");
        m.ПроверитьПереходы();
        State(f, "Начало");
        f.флаг = true;
        m.ПроверитьПереходы();
        State(f, "Цель");
        f.допуск = true;
        m.ПроверитьПереходы();
        m.ПроверитьПереходы();
        State(f, "Завершено");
        Journal(f, "вход Начало:Начало", "выход Начало:Начало", "вход Цель:Цель",
            "выход Цель:Цель", "вход Завершено:Завершено");
    }

    static void Interface(GameObject root)
    {
        var f = Create(root, "Игра", "Пауза", "Настройки");
        var m = f.машина;
        m.начальноеСостояние = "Пауза";
        Check(m.Запустить(), "Запуск интерфейса.");
        State(f, "Пауза");
        Check(m.СменитьСостояние("Настройки"), "Прямое переключение.");
        State(f, "Настройки");
        Check(m.СменитьСостояние("Игра"), "Возврат в игру.");
        State(f, "Игра");
        int count = f.журнал.Count;
        m.СменитьСостояние("Игра");
        Check(f.журнал.Count == count, "Повторный выбор вызвал вход или выход.");
        Check(!m.СменитьСостояние("Нет такого состояния"), "Неизвестное состояние принято.");
        State(f, "Игра");
    }

    static void PriorityAndErrors(GameObject root)
    {
        var f = Create(root, "А", "Б", "В", "Г");
        var m = f.машина;
        Check(!m.ДобавитьСостояние("А"), "Дубликат имени принят.");
        Check(!m.ДобавитьПереход("А", "Нет", "Сигнал"), "Неизвестная цель принята.");
        Check(!m.ДобавитьПереход("Нет", "А", "Сигнал"), "Неизвестный источник принят.");
        Check(!m.ДобавитьПереход("А", "Б", null), "Автопереход без условия принят.");
        Check(m.ДобавитьПереход("А", "Б", "Выбор", null, 1), "Низкий приоритет.");
        Check(m.ДобавитьПереход("А", "В", "Выбор", Flag(f, nameof(f.флаг)), 2), "Высокий приоритет.");
        Check(m.ДобавитьПереход("А", "Г", "Выбор", Flag(f, nameof(f.допуск)), 2), "Равный приоритет.");
        Check(m.Запустить(), "Запуск проверки приоритетов.");
        f.флаг = true;
        f.допуск = true;
        m.ПослатьСигнал("Выбор");
        State(f, "А");
        f.допуск = false;
        m.ПослатьСигнал("Выбор");
        State(f, "В");

        var broken = Create(root, "А", "Б");
        var invalid = Flag(broken, nameof(broken.флаг));
        Check(broken.машина.ДобавитьПереход("А", "Б", "Ошибка", invalid), "Переход с условием.");
        Check(broken.машина.Запустить(), "Запуск проверки условия.");
        // Повреждённое условие не должно превращаться в разрешающий переход.
        invalid.левый = null;
        broken.машина.ПослатьСигнал("Ошибка");
        State(broken, "А");
    }

    static void Participant(GameObject root)
    {
        var f = Create(root, "Ожидание", "Доступ");
        var m = f.машина;
        var actor = new GameObject("Участник сигнала");
        actor.transform.SetParent(root.transform);
        var source = actor.AddComponent<Stage044Fixture>();
        source.допуск = true;
        var condition = new УсловиеСобытия();
        condition.левый.источник.НазначитьДругой(source, typeof(Stage044Fixture).GetField(nameof(source.допуск)));
        condition.правый.вид = ВидОперандаУсловия.Флажок;
        condition.правый.флажок = true;
        Check(m.ДобавитьПереход("Ожидание", "Доступ", "Проверка", condition), "Переход с участником.");
        Check(m.Запустить(), "Запуск проверки участника.");
        m.ПослатьСигнал("Проверка");
        State(f, "Ожидание");
        m.ПослатьСигнал("Проверка", actor);
        State(f, "Доступ");
    }

    static void Cycles(GameObject root)
    {
        var f = Create(root, "А", "Б", "В");
        var m = f.машина;
        // Вход в Б запрашивает В, вход в В пытается вернуться в А.
        var b = m.НайтиСостояние("Б");
        var c = m.НайтиСостояние("В");
        b.приВходе = Actions(Action(f, nameof(Stage044Fixture.Записать), "вход Б"),
            Action(f, nameof(Stage044Fixture.Запросить), "В"));
        c.приВходе = Actions(Action(f, nameof(Stage044Fixture.Записать), "вход В"),
            Action(f, nameof(Stage044Fixture.Запросить), "А"));
        Check(m.Запустить(), "Запуск цепи событий.");
        m.СменитьСостояние("Б");
        State(f, "В");
        Journal(f, "вход А:А", "выход А:А", "вход Б:Б", "выход Б:Б", "вход В:В");

        var auto = Create(root, "А", "Б");
        auto.флаг = true;
        Check(auto.машина.ДобавитьПереход("А", "Б", null, Flag(auto, nameof(auto.флаг))), "Авто А-Б.");
        Check(auto.машина.ДобавитьПереход("Б", "А", null, Flag(auto, nameof(auto.флаг))), "Авто Б-А.");
        Check(auto.машина.Запустить(), "Запуск автоцикла.");
        auto.машина.ПроверитьПереходы();
        State(auto, "Б");
        int count = auto.журнал.Count;
        for (int i = 0; i < 10; i++) auto.машина.ПроверитьПереходы();
        Check(auto.журнал.Count == count, "Автоцикл продолжился после блокировки.");
        Check(auto.машина.автопроверкаЗаблокирована, "Блокировка автоцикла не установлена.");
        auto.машина.ПослатьСигнал("Неизвестный");
        auto.машина.СменитьСостояние("Б");
        Check(auto.машина.автопроверкаЗаблокирована && auto.журнал.Count == count,
            "Пустой запрос снял блокировку автоцикла.");
        Check(auto.машина.СменитьСостояние("А"), "Внешний переход из остановленного цикла.");
        Check(!auto.машина.автопроверкаЗаблокирована, "Внешний переход не снял блокировку.");
        auto.машина.ПроверитьПереходы();
        State(auto, "Б");
        Check(auto.машина.автопроверкаЗаблокирована, "Повторный автоцикл не остановлен.");
        auto.флаг = false;
        auto.машина.ВозобновитьПроверку();
        auto.машина.ПроверитьПереходы();
        State(auto, "Б");
    }

    static void SerializationAndDiagnostics(GameObject root)
    {
        var f = Create(root, "А", "Б", "В");
        var m = f.машина;
        m.начальноеСостояние = "Б";
        Check(m.ДобавитьПереход("Б", "А", "Назад"), "Переход для проверки ссылок.");
        Check(m.ДобавитьПереход("А", "В", "Дальше", Flag(f, nameof(f.Проверяемый))),
            "Переход с источником для диагностики.");
        Check(ДиагностикаRunity.Поддерживает(m), "Машина не поддерживается диагностикой.");
        var problems = ДиагностикаRunity.Проверить(m);
        Check(!problems.Any(p => p.поле.StartsWith("_переходы.Array.data[0].условие", StringComparison.Ordinal)),
            "Неиспользуемое условие вызвало ошибку.");
        using (var data = new SerializedObject(m))
        {
            data.FindProperty("_переходы.Array.data[0].проверятьУсловие").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        Check(ДиагностикаRunity.Проверить(m).Any(p =>
            p.поле.StartsWith("_переходы.Array.data[0].условие", StringComparison.Ordinal)
            && p.важность == MessageType.Error), "Активное пустое условие осталось без диагностики.");
        using (var data = new SerializedObject(m))
        {
            data.FindProperty("_переходы.Array.data[0].проверятьУсловие").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        Check(f.чтения == 0, "Диагностика вызвала игровое свойство.");

        // Проверяем тот же способ доступа к участнику, который используют оба инспектора.
        Type eventDrawer = typeof(Событие).Assembly.GetType("СобытиеDrawer");
        Type sourceDrawer = typeof(ИсточникЗначения).Assembly.GetType("ИсточникЗначенияDrawer");
        var labelMethod = eventDrawer?.GetMethod("ПодписьДругого", BindingFlags.Static | BindingFlags.NonPublic);
        var sourceMethod = sourceDrawer?.GetMethod("ЕстьУчастник", BindingFlags.Static | BindingFlags.NonPublic);
        Check(labelMethod != null && sourceMethod != null, "Не найдены методы инспекторов участника.");
        using (var data = new SerializedObject(m))
        {
            var entry = data.FindProperty("_состояния.Array.data[0].приВходе.события.Array.data[0]");
            var condition = data.FindProperty("_переходы.Array.data[0].условие");
            var plain = data.FindProperty("_начальное");
            Check(entry != null && condition != null && plain != null, "Не найдены сериализованные поля.");
            Check((string)labelMethod.Invoke(null, new object[] { entry }) == "Участник сигнала",
                "Событие входа потеряло подпись участника.");
            Check((bool)sourceMethod.Invoke(null, new object[] { condition }),
                "Условие перехода не видит участника сигнала.");
            Check(labelMethod.Invoke(null, new object[] { plain }) == null
                && !(bool)sourceMethod.Invoke(null, new object[] { plain }),
                "Поле без участника ошибочно показывает участника.");

            var states = data.FindProperty("_состояния");
            string a = states.GetArrayElementAtIndex(0).FindPropertyRelative("_идентификатор").stringValue;
            string b = states.GetArrayElementAtIndex(1).FindPropertyRelative("_идентификатор").stringValue;
            Check(!string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) && a != b, "Идентификаторы не уникальны.");
            states.GetArrayElementAtIndex(0).FindPropertyRelative("имя").stringValue = "Шлюз";
            states.GetArrayElementAtIndex(1).FindPropertyRelative("имя").stringValue = "Дверь";
            states.MoveArrayElement(0, 2);
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        Check(m.начальноеСостояние == "Дверь", "Переименование изменило начальную ссылку.");
        Check(!ДиагностикаRunity.Проверить(m).Any(p => p.поле == "_состояния" && p.важность == MessageType.Error),
            "Корректная машина отмечена ошибкой.");

        // Восстанавливаем только изменённые ссылки на состояния.
        string initial, destination;
        using (var data = new SerializedObject(m))
        {
            initial = data.FindProperty("_начальное").stringValue;
            destination = data.FindProperty("_переходы.Array.data[0].куда").stringValue;
            data.FindProperty("_начальное").stringValue = "неверная ссылка";
            data.FindProperty("_переходы.Array.data[0].куда").stringValue = "неверная ссылка";
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        Check(ДиагностикаRunity.Проверить(m).Any(p => p.поле == "_состояния" && p.важность == MessageType.Error),
            "Диагностика не нашла повреждённые ссылки.");
        Check(!m.Запустить(), "Машина с повреждёнными ссылками запустилась.");
        using (var data = new SerializedObject(m))
        {
            data.FindProperty("_начальное").stringValue = initial;
            data.FindProperty("_переходы.Array.data[0].куда").stringValue = destination;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        Check(m.начальноеСостояние == "Дверь", "Начальное состояние не восстановлено.");
        Check(m.Запустить(), "Не удалось запустить восстановленную машину.");
        State(f, "Дверь");
        m.ПослатьСигнал("Назад");
        State(f, "Шлюз");
        Journal(f, "вход Б:Дверь", "выход Б:Дверь", "вход А:Шлюз");
    }

    static void SceneSerialization()
    {
        Scene scene = default;
        string folder = "Assets/Stage044Scene-" + Guid.NewGuid().ToString("N");
        string guid = AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
        Check(!string.IsNullOrEmpty(guid), "Не удалось создать папку сцены.");
        try
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Stage044SceneRoot");
            var f = Create(root, "А", "Б");
            var m = f.машина;
            f.флаг = true;
            m.начальноеСостояние = "Б";
            Check(m.ДобавитьПереход("Б", "А", "Назад", Flag(f, nameof(f.флаг))), "Переход сцены.");
            using (var data = new SerializedObject(m))
            {
                var states = data.FindProperty("_состояния");
                states.GetArrayElementAtIndex(0).FindPropertyRelative("имя").stringValue = "Шлюз";
                states.GetArrayElementAtIndex(1).FindPropertyRelative("имя").stringValue = "Дверь";
                states.MoveArrayElement(0, 1);
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            string path = folder + "/Machine.unity";
            Check(EditorSceneManager.SaveScene(scene, path), "Не удалось сохранить сцену.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene = default;
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var loadedRoot = scene.GetRootGameObjects().Single(go => go.name == "Stage044SceneRoot");
            var loaded = loadedRoot.GetComponentInChildren<Stage044Fixture>();
            Check(loaded != null && loaded.машина != null && loaded.флаг, "Ссылки сцены не восстановлены.");
            var restored = loaded.машина;
            Check(restored.начальноеСостояние == "Дверь" && restored.Запустить(), "Не восстановлена начальная ссылка.");
            restored.ПослатьСигнал("Назад");
            State(loaded, "Шлюз");
            Journal(loaded, "вход Б:Дверь", "выход Б:Дверь", "вход А:Шлюз");
        }
        finally
        {
            if (scene.IsValid() && scene.isLoaded)
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.GUIDToAssetPath(guid) == folder) AssetDatabase.DeleteAsset(folder);
        }
    }

    static void LinkerCollection(GameObject root)
    {
        var f = Create(root, "А", "Б");
        var m = f.машина;
        var state = m.НайтиСостояние("А");
        state.приВходе = Actions(Action(f, nameof(f.ПерегруженноеДействие), "", typeof(string)));
        state.приВыходе = Actions(Action(f, nameof(f.Запросить), "Б"));
        var condition = new УсловиеСобытия { вид = ВидУсловияСобытия.И };
        condition.условия.Add(Flag(f, nameof(f.флаг)));
        condition.условия.Add(Flag(f, nameof(f.Проверяемый)));
        var other = new УсловиеСобытия();
        other.левый.источник.НазначитьДругой(f, typeof(Stage044Fixture).GetField(nameof(f.допуск)));
        other.правый.вид = ВидОперандаУсловия.Флажок;
        other.правый.флажок = true;
        condition.условия.Add(other);
        Check(m.ДобавитьПереход("А", "Б", "Проверка", condition), "Не добавлено условие сборщика.");

        Type collector = typeof(Событие).Assembly.GetType("СохранениеИсточниковПередСборкой");
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var check = collector?.GetMethod("Проверить", flags, null, new[] { typeof(GameObject) }, null);
        var field = collector?.GetField("члены", flags);
        Check(check != null && field != null, "Не найден сборщик источников.");
        var members = field.GetValue(null) as HashSet<MemberInfo>;
        Check(members != null, "Не найден набор членов сборщика.");
        var saved = members.ToArray();
        try
        {
            members.Clear();
            check.Invoke(null, new object[] { f.gameObject });
            Type type = typeof(Stage044Fixture);
            Check(members.Contains(type.GetField(nameof(f.флаг))), "Не сохранено поле условия.");
            Check(members.Contains(type.GetProperty(nameof(f.Проверяемый))), "Не сохранено свойство условия.");
            Check(members.Contains(type.GetField(nameof(f.допуск))), "Не сохранено поле участника.");
            Check(members.Contains(type.GetMethod(nameof(f.ПерегруженноеДействие), new[] { typeof(string) })),
                "Не сохранён выбранный метод входа.");
            Check(!members.Contains(type.GetMethod(nameof(f.ПерегруженноеДействие), new[] { typeof(int) })),
                "Сохранена чужая перегрузка метода.");
            Check(members.Contains(type.GetMethod(nameof(f.Запросить), new[] { typeof(string) })),
                "Не сохранён метод выхода.");
            Check(f.чтения == 0, "Сборщик прочитал игровое свойство.");
        }
        finally
        {
            members.Clear();
            members.UnionWith(saved);
        }
    }

    static void CodeEvents(GameObject root)
    {
        var f = Create(root, "А", "Б", "В");
        var m = f.машина;
        var actor = new GameObject("Участник");
        actor.transform.SetParent(root.transform);
        var contexts = new List<GameObject>();
        var a = m.НайтиСостояние("А");
        var b = m.НайтиСостояние("Б");
        var c = m.НайтиСостояние("В");
        void Record(string label, GameObject other)
        {
            f.журнал.Add(label + ":" + m.текущееСостояние);
            contexts.Add(other);
        }
        a.Вход += other => Record("код вход А", other);
        a.Выход += other => Record("код выход А", other);
        b.Вход += other => { Record("код вход Б", other); m.СменитьСостояние("В"); };
        b.Выход += other => Record("код выход Б", other);
        c.Вход += other => { Record("код вход В", other); m.СменитьСостояние("А"); };
        Check(m.ДобавитьПереход("А", "Б", "Переход"), "Переход для событий C#.");
        Check(m.Запустить(), "Запуск событий C#.");
        m.ПослатьСигнал("Переход", actor);
        State(f, "В");
        Journal(f, "вход А:А", "код вход А:А", "выход А:А", "код выход А:А",
            "вход Б:Б", "код вход Б:Б", "выход Б:Б", "код выход Б:Б", "вход В:В", "код вход В:В");
        Check(contexts.Count == 5 && contexts[0] == null && contexts[1] == actor && contexts[2] == actor
            && contexts[3] == null && contexts[4] == null, "Неверный участник в событиях C#.");
        Check(m.автопроверкаЗаблокирована, "Вложенный возврат не остановил цикл.");
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Запускайте только в проверочном проекте RunityTemp.");
        SceneSerialization();
        var root = new GameObject("Stage044");
        try
        {
            Enemy(root);
            Door(root);
            Mission(root);
            Interface(root);
            PriorityAndErrors(root);
            Participant(root);
            Cycles(root);
            SerializationAndDiagnostics(root);
            LinkerCollection(root);
            CodeEvents(root);
            Debug.Log("STAGE044 PASS");
        }
        finally { Object.DestroyImmediate(root); }
    }
}
#endif
