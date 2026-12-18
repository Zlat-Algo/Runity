#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Готовые игровые объекты в меню Hierarchy - Runity - Готовые объекты: собраны из компонентов Runity и сразу работают
internal static class ГотовыеОбъекты
{
    static GameObject Создать(MenuCommand команда, string имя)
    {
        GameObject объект = new GameObject(имя);
        // Готовый объект кладётся в корень сцены, рядом с тем, по которому щёлкнули: внутри растянутой земли он растянулся бы вместе с ней
        if (команда.context is GameObject рядом) объект.transform.position = рядом.transform.position + Vector3.up;
        Undo.RegisterCreatedObjectUndo(объект, "Create " + имя);
        Selection.activeObject = объект;
        return объект;
    }

    static void Закончить(GameObject объект)
    {
        Selection.activeObject = объект;
        СвёрнутыеКомпоненты.Свернуть(объект);
    }

    // Добавляет в событие действие: объект и выбранный метод, как если бы их выбрали в инспекторе
    internal static void ДобавитьСобытие(Component компонент, string поле, GameObject объект, string действие)
    {
        SerializedObject данные = new SerializedObject(компонент);
        SerializedProperty список = данные.FindProperty(поле).FindPropertyRelative("события");
        список.arraySize++;
        SerializedProperty событие = список.GetArrayElementAtIndex(список.arraySize - 1);
        событие.FindPropertyRelative("объект").objectReferenceValue = объект;
        событие.FindPropertyRelative("компонент").stringValue = действие;
        данные.ApplyModifiedPropertiesWithoutUndo();
    }

    internal static void ДобавитьСобытиеПоИмени(Component компонент, string поле, string имя, string действие)
    {
        SerializedObject данные = new SerializedObject(компонент);
        SerializedProperty список = данные.FindProperty(поле).FindPropertyRelative("события");
        список.arraySize++;
        SerializedProperty событие = список.GetArrayElementAtIndex(список.arraySize - 1);
        событие.FindPropertyRelative("поИмени").boolValue = true;
        событие.FindPropertyRelative("имяОбъекта").stringValue = имя;
        событие.FindPropertyRelative("объект").objectReferenceValue = null;
        событие.FindPropertyRelative("компонент").stringValue = действие;
        данные.ApplyModifiedPropertiesWithoutUndo();
    }

    // Действие с тем, кого коснулись (его ещё нет на сцене): например, вылечить вошедшего
    internal static void ДобавитьСобытиеДругому(Component компонент, string поле, string действие, int число)
    {
        SerializedObject данные = new SerializedObject(компонент);
        SerializedProperty список = данные.FindProperty(поле).FindPropertyRelative("события");
        список.arraySize++;
        SerializedProperty событие = список.GetArrayElementAtIndex(список.arraySize - 1);
        событие.FindPropertyRelative("сДругим").boolValue = true;
        событие.FindPropertyRelative("объект").objectReferenceValue = null;
        событие.FindPropertyRelative("компонент").stringValue = действие;
        событие.FindPropertyRelative("_int").intValue = число;
        данные.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Внешность2D(GameObject объект, Color цвет, float размер)
    {
        объект.AddComponent<Спрайтер>();
        SpriteRenderer отрисовщик = объект.GetComponent<SpriteRenderer>();
        отрисовщик.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath("1c08e50202374ce42bca6cb30aa4bbbf"));
        отрисовщик.color = цвет;
        объект.transform.localScale = Vector3.one * размер;
    }

    static void Внешность3D(GameObject объект, ФормаМодели форма, Color цвет, Vector3 размер)
    {
        объект.AddComponent<Моделлер>();
        GameObject образец = GameObject.CreatePrimitive(форма switch
        {
            ФормаМодели.Цилиндр => PrimitiveType.Cylinder,
            ФормаМодели.Капсула => PrimitiveType.Capsule,
            ФормаМодели.Сфера => PrimitiveType.Sphere,
            _ => PrimitiveType.Cube
        });
        объект.GetComponent<MeshFilter>().sharedMesh = образец.GetComponent<MeshFilter>().sharedMesh;
        // Общий материал не перекрашивается: у объекта свой
        Material материал = new Material(образец.GetComponent<MeshRenderer>().sharedMaterial) { color = цвет, name = объект.name };
        объект.GetComponent<MeshRenderer>().sharedMaterial = материал;
        Object.DestroyImmediate(образец);
        объект.transform.localScale = размер;
    }

    // Счётчик монет с надписью в углу экрана. Если он уже есть на сцене, берётся он
    static Счётчик СчётчикМонет()
    {
        foreach (Счётчик счётчик in Object.FindObjectsByType<Счётчик>(FindObjectsInactive.Include))
            if (счётчик.name == "Монеты") return счётчик;

        GameObject выделено = Selection.activeGameObject;
        Selection.activeObject = null;
        EditorApplication.ExecuteMenuItem("GameObject/Runity/Интерфейс/Элементы/Текст");
        GameObject надпись = Selection.activeGameObject;
        Selection.activeObject = выделено;
        if (надпись == null) return null;
        надпись.name = "Монеты";
        RectTransform область = (RectTransform)надпись.transform;
        область.anchorMin = область.anchorMax = область.pivot = new Vector2(0, 1);
        область.anchoredPosition = new Vector2(20, -20);
        область.sizeDelta = new Vector2(300, 50);
        if (надпись.TryGetComponent(out Text текст)) текст.fontSize = 32;
        Счётчик новый = надпись.AddComponent<Счётчик>();
        новый.текстДо = "Монеты: ";
        return новый;
    }

    static void Монета(MenuCommand команда, bool режим2D)
    {
        GameObject монета = Создать(команда, "Монета");
        if (режим2D)
        {
            Внешность2D(монета, new Color(1, 0.85f, 0.2f), 0.5f);
            монета.AddComponent<КоллайдерКруг2D>();
            монета.GetComponent<Collider2D>().isTrigger = true;
        }
        else
        {
            // Монета-диск стоит на ребре внутри объекта, а сам объект крутится вокруг вертикали - так видно, что она вращается
            GameObject диск = new GameObject("Модель");
            Undo.RegisterCreatedObjectUndo(диск, "Create Модель");
            диск.transform.SetParent(монета.transform, false);
            Внешность3D(диск, ФормаМодели.Цилиндр, new Color(1, 0.85f, 0.2f), new Vector3(0.6f, 0.05f, 0.6f));
            диск.transform.localRotation = Quaternion.Euler(90, 0, 0);
            монета.AddComponent<КоллайдерСфера>();
            монета.GetComponent<Collider>().isTrigger = true;
            монета.AddComponent<Вращение>();
        }
        Касание касание = монета.AddComponent<Касание>();
        касание.теги = new Теги("Player");
        касание.толькоОдинРаз = true;

        Счётчик счётчик = СчётчикМонет();
        // Счётчик ищется по имени во время игры: так монету можно сделать префабом и спавнить
        if (счётчик != null) ДобавитьСобытиеПоИмени(касание, "_приВходе", счётчик.name, "Счётчик/ Прибавить ()");
        ДобавитьСобытие(касание, "_приВходе", монета, "Объект/ Удалить ()");
        Закончить(монета);
    }

    [MenuItem("GameObject/Runity/2D/Игровые предметы/Монета", false, -40)]
    static void Монета2D(MenuCommand команда) => Монета(команда, true);

    [MenuItem("GameObject/Runity/3D/Игровые предметы/Монета", false, -40)]
    static void Монета3D(MenuCommand команда) => Монета(команда, false);

    static void Чекпоинт(MenuCommand команда, bool режим2D)
    {
        GameObject точка = Создать(команда, "Чекпоинт");
        if (режим2D)
        {
            точка.AddComponent<КоллайдерПрямоугольник2D>();
            BoxCollider2D коробка = точка.GetComponent<BoxCollider2D>();
            коробка.isTrigger = true;
            коробка.size = new Vector2(1, 2);
            коробка.offset = new Vector2(0, 1);
        }
        else
        {
            точка.AddComponent<КоллайдерКуб>();
            BoxCollider коробка = точка.GetComponent<BoxCollider>();
            коробка.isTrigger = true;
            коробка.size = new Vector3(2, 2, 2);
            коробка.center = new Vector3(0, 1, 0);
        }
        // Флажок, чтобы чекпоинт было видно в игре
        GameObject флажок = new GameObject("Флажок");
        Undo.RegisterCreatedObjectUndo(флажок, "Create Флажок");
        флажок.transform.SetParent(точка.transform, false);
        if (режим2D)
        {
            Внешность2D(флажок, new Color(0.3f, 0.9f, 0.4f), 1);
            флажок.transform.localScale = new Vector3(0.2f, 2, 1);
            флажок.transform.localPosition = new Vector3(0, 1, 0);
        }
        else
        {
            Внешность3D(флажок, ФормаМодели.Цилиндр, new Color(0.3f, 0.9f, 0.4f), new Vector3(0.1f, 1, 0.1f));
            флажок.transform.localPosition = new Vector3(0, 1, 0);
        }
        точка.AddComponent<Чекпоинт>();
        Закончить(точка);
    }

    [MenuItem("GameObject/Runity/2D/Уровень/Чекпоинт", false, -40)]
    static void Чекпоинт2D(MenuCommand команда) => Чекпоинт(команда, true);

    [MenuItem("GameObject/Runity/3D/Уровень/Чекпоинт", false, -40)]
    static void Чекпоинт3D(MenuCommand команда) => Чекпоинт(команда, false);

    static void Ловушка(MenuCommand команда, bool режим2D)
    {
        GameObject ловушка = Создать(команда, "Ловушка");
        if (режим2D)
        {
            Внешность2D(ловушка, new Color(0.9f, 0.2f, 0.2f), 1);
            ловушка.AddComponent<КоллайдерПрямоугольник2D>();
            ловушка.GetComponent<Collider2D>().isTrigger = true;
        }
        else
        {
            Внешность3D(ловушка, ФормаМодели.Куб, new Color(0.9f, 0.2f, 0.2f), new Vector3(1, 0.2f, 1));
            ловушка.AddComponent<КоллайдерКуб>();
            ловушка.GetComponent<Collider>().isTrigger = true;
        }
        // Зона здоровья сама добавляет Касание: пока игрок стоит в ловушке, он теряет здоровье
        ЗонаЗдоровья зона = ловушка.AddComponent<ЗонаЗдоровья>();
        зона.изменение = -1;
        ловушка.GetComponent<Касание>().теги = new Теги("Player");
        Закончить(ловушка);
    }

    [MenuItem("GameObject/Runity/2D/Опасности/Ловушка", false, -40)]
    static void Ловушка2D(MenuCommand команда) => Ловушка(команда, true);

    [MenuItem("GameObject/Runity/3D/Опасности/Ловушка", false, -40)]
    static void Ловушка3D(MenuCommand команда) => Ловушка(команда, false);

    [MenuItem("GameObject/Runity/2D/Персонажи/Враг", false, -40)]
    static void Враг2D(MenuCommand команда)
    {
        GameObject враг = Создать(команда, "Враг");
        Внешность2D(враг, new Color(0.6f, 0.2f, 0.8f), 1);
        враг.AddComponent<КоллайдерПрямоугольник2D>();
        ФизическоеТело2D тело = враг.AddComponent<ФизическоеТело2D>();
        тело.позволитьВращаться = false;
        Здоровье здоровье = враг.AddComponent<Здоровье>();
        здоровье.максимальное = 3;
        здоровье.текущее = 3;
        Брождение брождение = враг.AddComponent<Брождение>();
        брождение.режим2D = true;
        // Враг ходит по земле, а не летает к точкам в воздухе
        брождение.толькоПоГоризонтали = true;

        // Касаясь игрока, враг ранит его. Для этого у врага есть чуть больший невидимый триггер
        GameObject урон = new GameObject("Урон");
        Undo.RegisterCreatedObjectUndo(урон, "Create Урон");
        урон.transform.SetParent(враг.transform, false);
        урон.AddComponent<КоллайдерПрямоугольник2D>();
        BoxCollider2D зона = урон.GetComponent<BoxCollider2D>();
        зона.isTrigger = true;
        зона.size = new Vector2(1.2f, 1.2f);
        урон.AddComponent<ЗонаЗдоровья>().изменение = -1;
        урон.GetComponent<Касание>().теги = new Теги("Player");
        Закончить(враг);
    }

    [MenuItem("GameObject/Runity/3D/Персонажи/Враг", false, -40)]
    static void Враг3D(MenuCommand команда)
    {
        GameObject враг = Создать(команда, "Враг");
        GameObject тело = new GameObject("Модель");
        Undo.RegisterCreatedObjectUndo(тело, "Create Модель");
        тело.transform.SetParent(враг.transform, false);
        тело.transform.localPosition = new Vector3(0, 1, 0);
        Внешность3D(тело, ФормаМодели.Капсула, new Color(0.6f, 0.2f, 0.8f), Vector3.one);
        враг.AddComponent<КоллайдерКапсула>();
        CapsuleCollider капсула = враг.GetComponent<CapsuleCollider>();
        капсула.center = new Vector3(0, 1, 0);
        капсула.height = 2;
        капсула.radius = 0.5f;
        враг.AddComponent<ФизическоеТело>();
        враг.GetComponent<Rigidbody>().freezeRotation = true;
        Здоровье здоровье = враг.AddComponent<Здоровье>();
        здоровье.максимальное = 3;
        здоровье.текущее = 3;
        Брождение брождение = враг.AddComponent<Брождение>();
        брождение.режим2D = false;

        GameObject урон = new GameObject("Урон");
        Undo.RegisterCreatedObjectUndo(урон, "Create Урон");
        урон.transform.SetParent(враг.transform, false);
        урон.AddComponent<КоллайдерКуб>();
        BoxCollider зона = урон.GetComponent<BoxCollider>();
        зона.isTrigger = true;
        зона.center = new Vector3(0, 1, 0);
        зона.size = new Vector3(1.4f, 2.2f, 1.4f);
        урон.AddComponent<ЗонаЗдоровья>().изменение = -1;
        урон.GetComponent<Касание>().теги = new Теги("Player");
        Закончить(враг);
    }

    // Пуля - образец для Атакера: лежит на сцене спрятанной, а Атакер выпускает её копии.
    // Если при создании выделен объект с Атакером, пуля сразу ему назначается
    static void Пуля(MenuCommand команда, bool режим2D)
    {
        Атакер стрелок = (команда.context as GameObject)?.GetComponentInParent<Атакер>();
        GameObject пуля = new GameObject("Пуля");
        Undo.RegisterCreatedObjectUndo(пуля, "Create Пуля");
        if (режим2D)
        {
            Внешность2D(пуля, new Color(1, 0.9f, 0.3f), 0.2f);
            пуля.AddComponent<КоллайдерКруг2D>();
            пуля.GetComponent<Collider2D>().isTrigger = true;
            ФизическоеТело2D тело = пуля.AddComponent<ФизическоеТело2D>();
            пуля.GetComponent<Rigidbody2D>().gravityScale = 0;
        }
        else
        {
            Внешность3D(пуля, ФормаМодели.Сфера, new Color(1, 0.9f, 0.3f), Vector3.one * 0.15f);
            пуля.AddComponent<КоллайдерСфера>();
            пуля.GetComponent<Collider>().isTrigger = true;
            пуля.AddComponent<ФизическоеТело>();
            пуля.GetComponent<Rigidbody>().useGravity = false;
        }
        пуля.AddComponent<Снаряд>();
        if (стрелок != null)
        {
            Undo.RecordObject(стрелок, "Назначить пулю");
            стрелок.режим = РежимАтаки.Снарядами;
            стрелок.снаряд = пуля;
            пуля.transform.position = стрелок.transform.position + Vector3.up * 10;
        }
        else Debug.Log("Пуля создана. Укажите её в поле «Снаряд» у Атакера (режим «Снарядами»): в игре она спрячется, а вылетать будут её копии", пуля);
        Закончить(пуля);
    }

    [MenuItem("GameObject/Runity/2D/Игровые предметы/Пуля", false, -40)]
    static void Пуля2D(MenuCommand команда) => Пуля(команда, true);

    [MenuItem("GameObject/Runity/3D/Игровые предметы/Пуля", false, -40)]
    static void Пуля3D(MenuCommand команда) => Пуля(команда, false);

    [MenuItem("GameObject/Runity/3D/Транспорт/Машина", false, -40)]
    static void Машина(MenuCommand команда)
    {
        GameObject машина = Создать(команда, "Машина");
        машина.tag = "Player";
        string путьМодели = AssetDatabase.GUIDToAssetPath("7ceee99a12434931bd90d716d64baf64");
        GameObject образец = AssetDatabase.LoadAssetAtPath<GameObject>(путьМодели);
        if (образец != null)
        {
            GameObject кузов = PrefabUtility.InstantiatePrefab(образец) as GameObject;
            if (кузов == null) кузов = Object.Instantiate(образец);
            Undo.RegisterCreatedObjectUndo(кузов, "Создать модель машины");
            кузов.name = "Кузов";
            кузов.transform.SetParent(машина.transform, false);
            кузов.transform.localPosition = new Vector3(0, 0.1f, 0);
            кузов.transform.localScale = Vector3.one * 1.1f;
        }
        else
        {
            GameObject кузов = new GameObject("Кузов");
            Undo.RegisterCreatedObjectUndo(кузов, "Создать кузов");
            кузов.transform.SetParent(машина.transform, false);
            кузов.transform.localPosition = new Vector3(0, 0.5f, 0);
            Внешность3D(кузов, ФормаМодели.Куб, new Color(0.9f, 0.25f, 0.2f), new Vector3(1.8f, 0.8f, 3.6f));
        }
        машина.AddComponent<КоллайдерКуб>();
        BoxCollider коробка = машина.GetComponent<BoxCollider>();
        коробка.center = new Vector3(0, 0.5f, 0);
        коробка.size = new Vector3(1.8f, 0.8f, 3.6f);
        машина.AddComponent<Машина>();
        Rigidbody тело = машина.GetComponent<Rigidbody>();
        тело.mass = 1000;
        тело.interpolation = RigidbodyInterpolation.Interpolate;
        тело.centerOfMass = new Vector3(0, 0.2f, 0);
        GameObject камера = new GameObject("Камера машины");
        Undo.RegisterCreatedObjectUndo(камера, "Камера машины");
        if (машина.transform.parent != null) Undo.SetTransformParent(камера.transform, машина.transform.parent, "Камера машины");
        Vector3 куда = машина.transform.position + Vector3.up;
        камера.transform.position = куда - машина.transform.forward * 7 + Vector3.up * 3;
        камера.transform.LookAt(куда);
        Камера вид = камера.AddComponent<Камера>();
        вид.перспектива = true;
        вид.постобработка = true;
        КамераВокругИгрока обзор = камера.AddComponent<КамераВокругИгрока>();
        обзор.цель = машина.transform;
        обзор.высотаВзгляда = 1;
        обзор.держатьсяПозадиЦели = true;
        обзор.спрятатьКурсор = false;
        обзор.расстояние = Vector3.Distance(камера.transform.position, куда);
        RunityCustomObjects.СделатьГлавнойКамерой(камера, false);
        Закончить(машина);
    }

    static void Лестница(MenuCommand команда, bool режим2D)
    {
        GameObject лестница = Создать(команда, "Лестница");
        if (режим2D)
        {
            Внешность2D(лестница, new Color(0.6f, 0.4f, 0.2f), 1);
            лестница.transform.localScale = new Vector3(0.8f, 4, 1);
            лестница.AddComponent<КоллайдерПрямоугольник2D>();
            лестница.GetComponent<Collider2D>().isTrigger = true;
        }
        else
        {
            GameObject доска = new GameObject("Модель");
            Undo.RegisterCreatedObjectUndo(доска, "Create Модель");
            доска.transform.SetParent(лестница.transform, false);
            доска.transform.localPosition = new Vector3(0, 2, 0);
            Внешность3D(доска, ФормаМодели.Куб, new Color(0.6f, 0.4f, 0.2f), new Vector3(1, 4, 0.1f));
            лестница.AddComponent<КоллайдерКуб>();
            BoxCollider коробка = лестница.GetComponent<BoxCollider>();
            коробка.isTrigger = true;
            коробка.center = new Vector3(0, 2, -0.3f);
            коробка.size = new Vector3(1.2f, 4.2f, 0.8f);
        }
        лестница.AddComponent<Лестница>();
        Закончить(лестница);
    }

    [MenuItem("GameObject/Runity/2D/Уровень/Лестница", false, -40)]
    static void Лестница2D(MenuCommand команда) => Лестница(команда, true);

    [MenuItem("GameObject/Runity/3D/Уровень/Лестница", false, -40)]
    static void Лестница3D(MenuCommand команда) => Лестница(команда, false);

    static void Земля(MenuCommand команда, bool режим2D)
    {
        GameObject земля = Создать(команда, "Земля");
        земля.transform.position -= Vector3.up;
        if (режим2D)
        {
            Внешность2D(земля, new Color(0.35f, 0.7f, 0.3f), 1);
            земля.transform.localScale = new Vector3(20, 1, 1);
            земля.AddComponent<КоллайдерПрямоугольник2D>();
        }
        else
        {
            Внешность3D(земля, ФормаМодели.Куб, new Color(0.35f, 0.7f, 0.3f), new Vector3(40, 1, 40));
            земля.AddComponent<КоллайдерКуб>();
        }
        Закончить(земля);
    }

    [MenuItem("GameObject/Runity/2D/Окружение/Земля", false, -41)]
    static void Земля2D(MenuCommand команда) => Земля(команда, true);

    [MenuItem("GameObject/Runity/3D/Окружение/Земля", false, -41)]
    static void Земля3D(MenuCommand команда) => Земля(команда, false);

    // Аптечка: лечит того, кто в неё вошёл, прячется и через несколько секунд появляется снова
    static void Аптечка(MenuCommand команда, bool режим2D)
    {
        GameObject аптечка = Создать(команда, "Аптечка");
        if (режим2D)
        {
            Внешность2D(аптечка, new Color(0.3f, 0.9f, 0.4f), 0.6f);
            аптечка.AddComponent<КоллайдерПрямоугольник2D>();
            аптечка.GetComponent<Collider2D>().isTrigger = true;
        }
        else
        {
            GameObject модель = new GameObject("Модель");
            Undo.RegisterCreatedObjectUndo(модель, "Create Модель");
            модель.transform.SetParent(аптечка.transform, false);
            Внешность3D(модель, ФормаМодели.Куб, new Color(0.3f, 0.9f, 0.4f), new Vector3(0.6f, 0.4f, 0.6f));
            аптечка.AddComponent<КоллайдерКуб>();
            аптечка.GetComponent<Collider>().isTrigger = true;
            аптечка.AddComponent<Вращение>();
        }
        // Аптечка лечит, только если здоровье неполное, и сама прячется на время паузы
        аптечка.AddComponent<Аптечка>();
        Закончить(аптечка);
    }

    [MenuItem("GameObject/Runity/2D/Игровые предметы/Аптечка", false, -40)]
    static void Аптечка2D(MenuCommand команда) => Аптечка(команда, true);

    [MenuItem("GameObject/Runity/3D/Игровые предметы/Аптечка", false, -40)]
    static void Аптечка3D(MenuCommand команда) => Аптечка(команда, false);

    // Вода: полупрозрачный объём, в котором физические тела всплывают и качаются на волнах
    [MenuItem("GameObject/Runity/3D/Окружение/Вода", false, -40)]
    static void Вода3D(MenuCommand команда)
    {
        GameObject вода = Создать(команда, "Вода");
        Внешность3D(вода, ФормаМодели.Куб, new Color(0.2f, 0.5f, 0.9f, 0.5f), new Vector3(20, 4, 20));
        Material материал = вода.GetComponent<MeshRenderer>().sharedMaterial;
        Material образец = Resources.Load<Material>("Runity/Вода");
        if (образец != null)
        {
            вода.GetComponent<MeshRenderer>().sharedMaterial = образец;
            Object.DestroyImmediate(материал);
            материал = null;
        }
        // Прозрачность в URP: тип поверхности «прозрачная»
        if (материал != null)
        {
        материал.SetFloat("_Surface", 1);
        материал.SetFloat("_Smoothness", 0.9f);
        материал.SetFloat("_Blend", 0);
        материал.SetOverrideTag("RenderType", "Transparent");
        материал.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        материал.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        материал.SetFloat("_ZWrite", 0);
        материал.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        материал.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        вода.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        вода.AddComponent<КоллайдерКуб>();
        вода.GetComponent<Collider>().isTrigger = true;
        вода.AddComponent<Вода>();
        Закончить(вода);
    }

    // Вода 2D: в ней физические тела всплывают (эффектор плавучести Unity)
    [MenuItem("GameObject/Runity/2D/Окружение/Вода", false, -40)]
    static void Вода2DОбъект(MenuCommand команда)
    {
        GameObject вода = Создать(команда, "Вода");
        Внешность2D(вода, new Color(0.2f, 0.5f, 0.9f, 0.5f), 1);
        вода.transform.localScale = new Vector3(10, 4, 1);
        вода.AddComponent<КоллайдерПрямоугольник2D>();
        вода.GetComponent<Collider2D>().isTrigger = true;
        вода.AddComponent<Вода2D>();
        Закончить(вода);
    }

    [MenuItem("GameObject/Runity/Интерфейс/Элементы/Прицел", false, 19)]
    static void Прицел(MenuCommand команда)
    {
        GameObject выделено = Selection.activeGameObject;
        EditorApplication.ExecuteMenuItem("GameObject/Runity/Интерфейс/Элементы/Картинка");
        GameObject прицел = Selection.activeGameObject;
        if (прицел == null || прицел == выделено) return;
        прицел.name = "Прицел";
        RectTransform область = (RectTransform)прицел.transform;
        область.anchorMin = область.anchorMax = область.pivot = new Vector2(0.5f, 0.5f);
        область.anchoredPosition = Vector2.zero;
        область.sizeDelta = new Vector2(8, 8);
        if (прицел.TryGetComponent(out Image картинка))
        {
            картинка.color = new Color(1, 1, 1, 0.9f);
            // Прицел не должен перехватывать клики мыши
            картинка.raycastTarget = false;
        }
        Закончить(прицел);
    }
}
#endif
