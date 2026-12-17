#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

// Скопируйте этот файл и RunityStage007Fixture.cs в Runtime/Scripts
// отдельного проекта. Запуск — -batchmode -nographics -executeMethod Stage007Unity.Run
// без -quit. После проверок в Play Mode процесс завершится сам.
public static class Stage007Unity
{
    const BindingFlags Закрытые = BindingFlags.Instance | BindingFlags.NonPublic;
    const string ОжидаетПроверки = "Runity.Stage007.Навигация";
    const string ЧислоПроверок = "Runity.Stage007.Число";
    static int проверок;

    static void Проверить(bool условие, string описание)
    {
        if (!условие) throw new InvalidOperationException(описание);
        проверок++;
    }

    static void Поле(object цель, string имя, object значение)
        => цель.GetType().GetField(имя, Закрытые).SetValue(цель, значение);

    static void Вызвать(object цель, string имя)
        => цель.GetType().GetMethod(имя, Закрытые).Invoke(цель, null);

    static Событие Действие(RunityStage007Fixture цель, string метод)
    {
        foreach (var вариант in Событие.Варианты(цель.gameObject))
            if (вариант.владелец == цель && вариант.член.Name == метод)
                return new Событие
                {
                    объект = цель.gameObject, компонент = вариант.название,
                    компонентЦели = цель, сигнатура = Событие.Подпись(вариант),
                    типЦели = Событие.ИмяТипа(вариант.типЦели)
                };
        throw new InvalidOperationException("Действие не найдено: " + метод);
    }

    static События События(Событие действие)
        => new События { события = new List<Событие> { действие } };

    static void Объекты(GameObject корень)
    {
        Объект нетОбъекта = null, пустой = new Объект(null);
        Трансформация нетТрансформации = null, пустая = new Трансформация(null);
        Проверить(нетОбъекта == null && пустой == null && пустой == нетОбъекта, "Пустые объекты");
        Проверить(нетТрансформации == null && пустая == null && пустая == нетТрансформации, "Пустые трансформации");
        Проверить((GameObject)нетОбъекта == null && (UnityEngine.Object)пустой == null
            && (Transform)нетТрансформации == null, "Преобразование null");
        Проверить(пустой.GetHashCode() == 0 && пустая.GetHashCode() == 0
            && пустой.ToString() != null && пустая.ToString() != null, "Пустые значения");
        Проверить(пустой.Equals((object)null) && пустая.Equals((object)null), "Равенство пустых значений через object");
        Проверить(пустой.родитель == null && пустой.трансформация == null
            && пустая.объект == null && пустая.родитель == null, "Пустая иерархия");
        Проверить(!пустой.ПопробоватьНайтиКомпонент<Transform>(out var отсутствует) && отсутствует == null
            && !пустой.ПроверитьТег("Untagged"), "Поиск в пустом объекте");
        пустая.позиция = Vector3.one;
        пустой.родитель = null;

        Объект родитель = корень;
        GameObject ребёнокUnity = new GameObject("Ребёнок");
        Объект ребёнок = ребёнокUnity;
        ребёнок.родитель = родитель;
        Проверить(ребёнок.родитель == родитель && ребёнок.трансформация.родитель.объект == родитель, "Обход вверх");
        Проверить(родитель.родитель == null && родитель.трансформация.родитель == null, "Корень без родителя");
        ребёнок.трансформация.родитель = null;
        Проверить(ребёнок.родитель == null && ребёнокUnity.transform.parent == null, "Отсоединение");
        ребёнок.родитель = родитель;
        Трансформация трансформация = ребёнокUnity.transform;
        Проверить(ребёнок.Equals(new Объект(ребёнокUnity)) && трансформация == ребёнок.трансформация
            && ребёнок.GetHashCode() == ребёнокUnity.GetHashCode(), "Равенство живых объектов");
        Object.DestroyImmediate(ребёнокUnity);
        Проверить(ребёнок == null && трансформация == null && ребёнок.родитель == null
            && трансформация.родитель == null && (GameObject)ребёнок == null
            && (Transform)трансформация == null, "Уничтоженные объекты");
        Проверить(ребёнок != родитель && ребёнок.GetHashCode() == 0, "Уничтоженный объект не равен живому");
    }

    static void Таймеры(GameObject корень, RunityStage007Fixture приёмник)
    {
        Таймер таймер = корень.AddComponent<Таймер>();
        приёмник.таймер = таймер;
        приёмник.вызовы = 0;
        Поле(таймер, "_приИстечении", События(Действие(приёмник, "Перезапустить")));
        int старых = 0;
        UnityEvent старое = new UnityEvent();
        старое.AddListener(() => старых++);
        Поле(таймер, "_старыеДействия", старое);
        таймер.повторять = false;
        таймер.длительность = 0;
        таймер.Запустить();
        Вызвать(таймер, "Update");
        Проверить(приёмник.вызовы == 1 && старых == 1 && таймер.идёт
            && (float)таймер.прошло == 0 && (float)таймер.длительность == 10, "Перезапуск одноразового из события");
        Вызвать(таймер, "Update");
        Проверить(приёмник.вызовы == 1 && таймер.идёт, "Новый отсчёт продолжает идти");

        таймер.повторять = true;
        таймер.ЗапуститьНа(0);
        Вызвать(таймер, "Update");
        Проверить(приёмник.вызовы == 2 && таймер.идёт && (float)таймер.прошло == 0
            && (float)таймер.длительность == 10, "Перезапуск повторяющегося из события");
        Поле(таймер, "_приИстечении", События(Действие(приёмник, "Остановить")));
        таймер.ЗапуститьНа(0);
        Вызвать(таймер, "Update");
        Вызвать(таймер, "Update");
        Проверить(!таймер.идёт && приёмник.вызовы == 3, "Остановка повторяющегося из события");
        Поле(таймер, "_приИстечении", default(События));
        таймер.ЗапуститьНа(0);
        Вызвать(таймер, "Update");
        Вызвать(таймер, "Update");
        Проверить(таймер.идёт && старых == 5, "Повтор без перезапуска");
        таймер.повторять = false;
        Вызвать(таймер, "Update");
        Вызвать(таймер, "Update");
        Проверить(!таймер.идёт && старых == 6, "Одноразовый без перезапуска");

        таймер.повторять = true;
        таймер.ЗапуститьНа(2);
        typeof(Таймер).GetProperty("прошло").SetValue(таймер, (Дробное)2.25f);
        Вызвать(таймер, "Срабатывание");
        Проверить(таймер.идёт && Mathf.Abs((float)таймер.прошло - 0.25f) < 0.001f,
            "Повтор переносит остаток времени в новый круг");
    }

    static Вещь СоздатьВещь(string путь, int максимум)
    {
        Вещь вещь = ScriptableObject.CreateInstance<Вещь>();
        вещь.максимумВЯчейке = максимум;
        AssetDatabase.CreateAsset(вещь, путь);
        return вещь;
    }

    static void Инвентари(GameObject корень, RunityStage007Fixture приёмник, string папка)
    {
        AssetDatabase.CreateFolder(папка, "A");
        AssetDatabase.CreateFolder(папка, "B");
        string имя = "Вещь_" + Guid.NewGuid().ToString("N");
        Вещь а = СоздатьВещь(папка + "/A/" + имя + ".asset", 2);
        Вещь б = СоздатьВещь(папка + "/B/" + имя + ".asset", 3);
        Вещь единственная = СоздатьВещь(папка + "/Единственная_" + Guid.NewGuid().ToString("N") + ".asset", 5);
        Инвентарь инв = корень.AddComponent<Инвентарь>();
        int изменения = 0;
        инв.Изменился += () => изменения++;
        приёмник.вызовы = 0;
        Поле(инв, "_приИзменении", События(Действие(приёмник, "Отметить")));
        Проверить((int)инв.Добавить(а, 3) == 0 && (int)инв.Добавить(б, 3) == 0, "Добавление одноимённых ассетов");
        Проверить((int)инв.Количество(а) == 3 && (int)инв.Количество(б) == 3
            && инв.предметы.Count == 3, "Раздельные количества и лимиты");
        foreach (var запись in инв.предметы)
            Проверить(запись.количество <= запись.максимум, "Лимит стопки");
        Проверить(!инв.Убрать(а, 4) && (int)инв.Количество(б) == 3, "Нельзя списать другую вещь");
        Проверить((int)инв.Добавить((Строка)имя, 1) == 1 && !инв.Убрать((Строка)имя, 1)
            && (int)инв.Количество((Строка)имя) == 0, "Неоднозначное имя отклоняется");
        int до = изменения;
        string последнее = инв.последнийПредмет;
        Проверить(!инв.Есть(а, 0) && !инв.Есть(а, -1) && !инв.Есть((Строка)"нет", 0)
            && !инв.Убрать(а, 0) && !инв.Убрать((Строка)"нет", -2)
            && (int)инв.Добавить(а, -1) == 0 && (int)инв.Добавить((Строка)"нет", 0) == 0
            && изменения == до && приёмник.вызовы == до && (string)инв.последнийПредмет == последнее,
            "Неположительное количество не меняет инвентарь и не вызывает события");
        Проверить(инв.Убрать(а, 2) && (int)инв.Количество(а) == 1 && (int)инв.Количество(б) == 3,
            "Списание по ассету");
        Проверить((int)инв.Добавить((Строка)единственная.name, 2) == 0
            && (int)инв.Количество(единственная) == 2 && инв.Убрать((Строка)единственная.name, 1),
            "Строковый API для однозначного имени");
        Проверить(изменения == приёмник.вызовы, "Игровые события соответствуют изменениям");

        // Реальный формат старого снимка без поля номераВещей.
        Type типСнимка = typeof(Сохраняемый).GetNestedType("Снимок", BindingFlags.NonPublic);
        string json = "{\"вещи\":[\"" + единственная.name + "\",\"" + имя + "\",\"Без файла\"],\"количества\":[2,1,4]}";
        object снимок = JsonUtility.FromJson(json, типСнимка);
        var имена = (List<string>)типСнимка.GetField("вещи").GetValue(снимок);
        var количества = (List<int>)типСнимка.GetField("количества").GetValue(снимок);
        до = приёмник.вызовы;
        инв.ВосстановитьЯчейки(имена, количества, null);
        Проверить(инв.предметы[0].вещь == единственная && инв.предметы[1].вещь == null
            && инв.предметы[1].название == имя && (int)инв.Количество((Строка)"Без файла") == 4,
            "Старый снимок по имени сохраняет неоднозначные записи");
        Проверить(приёмник.вызовы == до && изменения == до + 1, "Загрузка обновляет UI без игровых событий");
        Проверить(инв.УточнитьВещь(1, б) && (int)инв.Количество(б) == 1
            && !инв.УточнитьВещь(1, а) && !инв.УточнитьВещь(2, а),
            "Явный выбор ассета для старой записи");
        инв.ВосстановитьЯчейки(new List<string> { имя, имя }, new List<int> { 1, 2 },
            new List<string> { КаталогВещей.Номер(а), КаталогВещей.Номер(б) });
        Проверить((int)инв.Количество(а) == 1 && (int)инв.Количество(б) == 2
            && инв.предметы[0].вещь == а && инв.предметы[1].вещь == б, "Снимок с номерами различает ассеты");
        инв.ВосстановитьЯчейки(new List<string> { имя, имя }, new List<int> { 1, 1 },
            new List<string> { КаталогВещей.Номер(а), КаталогВещей.Номер(а) });
        до = изменения;
        инв.Поменять(0, 1);
        Проверить(изменения == до, "Одинаковые стопки не вызывают событие перестановки");
        инв.Очистить();
        до = изменения;
        инв.Очистить();
        инв.Поменять(0, 0);
        Проверить(изменения == до, "Повторная очистка без события");
        инв.количествоЯчеек = 1;
        инв.Добавить(а, 2);
        до = изменения;
        Проверить((int)инв.Добавить(б, 1) == 1 && изменения == до, "Нет изменения при заполненном инвентаре");
    }

    static void ПроверитьСлучайности()
    {
        Random.State состояние = Random.state;
        try
        {
            Random.InitState(715);
            Проверить((int)Случайности.СлучайноеИзДиапазона(int.MaxValue, int.MaxValue) == int.MaxValue, "Равные границы");
            bool минимум = false, максимум = false;
            for (int i = 0; i < 200; i++)
            {
                int n = Случайности.СлучайноеИзДиапазона(int.MaxValue, int.MaxValue - 1);
                Проверить(n == int.MaxValue || n == int.MaxValue - 1, "Обратный диапазон у int.MaxValue");
                минимум |= n == int.MaxValue - 1;
                максимум |= n == int.MaxValue;
                int полный = Случайности.СлучайноеИзДиапазона(int.MaxValue, int.MinValue);
                Проверить(полный >= int.MinValue && полный <= int.MaxValue, "Полный диапазон int");
                float дробное = Случайности.СлучайноеИзДиапазона(3f, -2f);
                Проверить(дробное >= -2f && дробное <= 3f, "Обратный дробный диапазон");
            }
            Проверить(минимум && максимум, "Обе границы достижимы");
        }
        finally { Random.state = состояние; }
    }

    static void Навигация()
    {
        GameObject объект = new GameObject("Агент");
        объект.SetActive(false);
        объект.transform.position = new Vector3(100, 0, 0);
        NavMeshDataInstance карта = default;
        NavMeshData данные = null;
        GameObject цель = new GameObject("Цель");
        try
        {
            var агент = объект.AddComponent<НавигационныйАгент>();
            Вызвать(агент, "Awake");
            агент.оригинал.enabled = false;
            агент.ИдтиВТочку(new Vector3(2, 0, 2));
            Проверить(агент.ожидаетПути && (Vector3)агент.точкаНазначения == new Vector3(2, 0, 2), "Точка ожидает NavMesh");
            агент.Остановиться();
            Проверить(!агент.ожидаетПути, "Остановка отменяет ожидание");
            агент.ПродолжитьПреследование();
            Проверить(агент.ожидаетПути, "Продолжение восстанавливает ожидание");
            агент.ИдтиК(цель.transform);
            Проверить(агент.ожидаетПути && агент.цель == цель.transform, "Цель заменяет точку");
            агент.ИдтиВТочку(new Vector3(3, 0, 3));
            Проверить(агент.цель == null && агент.ожидаетПути, "Точка заменяет цель");

            var источники = new List<NavMeshBuildSource> { new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box, size = new Vector3(20, 1, 20),
                transform = Matrix4x4.TRS(new Vector3(0, -0.5f, 0), Quaternion.identity, Vector3.one),
                area = 0
            } };
            данные = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(агент.оригинал.agentTypeID),
                источники, new Bounds(Vector3.zero, new Vector3(30, 10, 30)), Vector3.zero, Quaternion.identity);
            Проверить(данные != null, "Построение NavMesh");
            карта = NavMesh.AddNavMeshData(данные);
            агент.оригинал.enabled = false;
            объект.transform.position = Vector3.zero;
            агент.оригинал.enabled = true;
            объект.SetActive(true);
            Проверить(агент.оригинал.isOnNavMesh, "Агент на NavMesh");
            Вызвать(агент, "FixedUpdate");
            Проверить(!агент.ожидаетПути && (Vector3)агент.точкаНазначения == new Vector3(3, 0, 3),
                "Ожидающая точка передана агенту");
            цель.transform.position = new Vector3(1, 0, 1);
            агент.ИдтиК(цель.transform);
            Вызвать(агент, "FixedUpdate");
            Проверить(!агент.ожидаетПути && агент.цель == цель.transform, "Цель передана агенту");
            агент.цель = null;
            Проверить(!агент.ожидаетПути, "Очистка цели");
        }
        finally
        {
            Object.DestroyImmediate(объект);
            Object.DestroyImmediate(цель);
            if (карта.valid) карта.Remove();
            if (данные != null) Object.DestroyImmediate(данные);
        }
    }

    [InitializeOnLoadMethod]
    static void ПодключитьПроверкуНавигации()
    {
        EditorApplication.playModeStateChanged -= ПриСменеРежима;
        EditorApplication.playModeStateChanged += ПриСменеРежима;
    }

    static void ПриСменеРежима(PlayModeStateChange режим)
    {
        if (режим != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(ОжидаетПроверки, false)) return;
        SessionState.EraseBool(ОжидаетПроверки);
        проверок = SessionState.GetInt(ЧислоПроверок, 0);
        try
        {
            Навигация();
            Debug.Log($"PASS Runity 007: {проверок} проверок");
            if (Application.isBatchMode) EditorApplication.Exit(0);
            else EditorApplication.ExitPlaymode();
        }
        catch (Exception ошибка)
        {
            Debug.LogException(ошибка);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            else EditorApplication.ExitPlaymode();
        }
    }

    [MenuItem("Runity/Проверки/Этап 007 (пустой проект)")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Запустите проверку в режиме редактирования.");
        var текущая = SceneManager.GetActiveScene();
        if (SceneManager.sceneCount != 1 || текущая.rootCount != 0 || текущая.isDirty)
            throw new InvalidOperationException("Запустите проверку в пустом проверочном проекте.");
        проверок = 0;
        string имя = "__RunityStage007_" + Guid.NewGuid().ToString("N");
        string папка = "Assets/" + имя;
        AssetDatabase.CreateFolder("Assets", имя);
        GameObject корень = new GameObject(имя);
        try
        {
            Объекты(корень);
            var приёмник = корень.AddComponent<RunityStage007Fixture>();
            Таймеры(корень, приёмник);
            Инвентари(корень, приёмник, папка);
            ПроверитьСлучайности();
        }
        finally
        {
            Object.DestroyImmediate(корень);
            AssetDatabase.DeleteAsset(папка);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
        SessionState.SetInt(ЧислоПроверок, проверок);
        SessionState.SetBool(ОжидаетПроверки, true);
        EditorApplication.EnterPlaymode();
    }
}
#endif
