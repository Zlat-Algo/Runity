#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Действия в меню редактора: выделение объектов, распаковка архивов и моделей, уборка пустых коллайдеров
/// </summary>
public static class ДействияRunity
{
    // Стандартное копирование обёртки Unity не переносит настройки её
    // Rigidbody2D. Копируем связанный компонент отдельной явной командой.
    static System.Type типСкопированногоОригинала;

    [MenuItem("CONTEXT/Component/Копировать настройки компонента Unity", false, 1010)]
    static void КопироватьОригинал(MenuCommand команда)
    {
        var оригинал = (команда.context as RunityComponent)?.оригинальныйКомпонент;
        if (оригинал != null && ComponentUtility.CopyComponent(оригинал))
            типСкопированногоОригинала = оригинал.GetType();
    }

    [MenuItem("CONTEXT/Component/Копировать настройки компонента Unity", true)]
    static bool МожноКопироватьОригинал(MenuCommand команда) =>
        (команда.context as RunityComponent)?.оригинальныйКомпонент != null;

    [MenuItem("CONTEXT/Component/Вставить настройки компонента Unity", false, 1011)]
    static void ВставитьОригинал(MenuCommand команда)
    {
        var оригинал = (команда.context as RunityComponent)?.оригинальныйКомпонент;
        if (оригинал == null || оригинал.GetType() != типСкопированногоОригинала) return;
        Undo.RecordObject(оригинал, "Вставить настройки компонента Unity");
        if (!ComponentUtility.PasteComponentValues(оригинал)) return;
        PrefabUtility.RecordPrefabInstancePropertyModifications(оригинал);
        EditorUtility.SetDirty(оригинал);
    }

    [MenuItem("CONTEXT/Component/Вставить настройки компонента Unity", true)]
    static bool МожноВставитьОригинал(MenuCommand команда)
    {
        var оригинал = (команда.context as RunityComponent)?.оригинальныйКомпонент;
        return оригинал != null && оригинал.GetType() == типСкопированногоОригинала;
    }

    // Unity передаёт статической команде всё выделение. При нескольких целях
    // выбор конкретного ассета остаётся за пользователем.
    public static void ВыбратьЦель(System.Func<Object, bool> подходит,
        System.Action<Object> открыть, System.Action создать = null)
    {
        Object[] выбранные = Selection.objects;
        bool Папка(Object объект) => объект != null && AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(объект));
        if (создать != null && (выбранные.Length == 0 || выбранные.Length == 1 && Папка(выбранные[0])))
        {
            создать();
            return;
        }
        if (выбранные.Length == 1 && подходит(выбранные[0]))
        {
            открыть(выбранные[0]);
            return;
        }
        var меню = new GenericMenu();
        bool естьПункты = создать != null;
        if (создать != null) меню.AddItem(new GUIContent("Создать"), false, () => создать());
        foreach (Object объект in выбранные.Where(подходит))
        {
            естьПункты = true;
            Object цель = объект;
            string путь = AssetDatabase.GetAssetPath(цель).Replace("/", " ∕ ");
            меню.AddItem(new GUIContent("Открыть/" + путь + " — " + цель.name), false, () => открыть(цель));
        }
        if (естьПункты) меню.ShowAsContext();
    }

    public static bool МожноСоздатьИлиОткрыть(System.Func<Object, bool> подходит) =>
        Selection.objects.Length == 0 || Selection.objects.Any(о => подходит(о) ||
            AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(о)));

    public static void ВыбратьПапкуИлиАссет(System.Action<string> создать,
        System.Func<Object, bool> подходит, System.Action<Object> открыть)
    {
        Object[] объекты = Selection.objects;
        if (объекты.Length == 0) { создать("Assets"); return; }
        bool Папка(Object о) => AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(о));
        if (объекты.Length == 1)
        {
            if (Папка(объекты[0])) создать(AssetDatabase.GetAssetPath(объекты[0]));
            else if (подходит(объекты[0])) открыть(объекты[0]);
            return;
        }
        var меню = new GenericMenu();
        bool естьПункты = false;
        foreach (Object объект in объекты)
        {
            Object цель = объект;
            string путь = AssetDatabase.GetAssetPath(цель);
            if (Папка(цель))
            {
                меню.AddItem(new GUIContent("Создать в/“" + путь.Replace("/", " ∕ ") + "”"), false, () => создать(путь));
                естьПункты = true;
            }
            else if (подходит(цель))
            {
                меню.AddItem(new GUIContent("Открыть/" + путь.Replace("/", " ∕ ")), false, () => открыть(цель));
                естьПункты = true;
            }
        }
        if (естьПункты) меню.ShowAsContext();
    }

    [MenuItem("CONTEXT/Component/Справка Runity", false, 1001)]
    static void СправкаКомпонента(MenuCommand команда)
    {
        if (команда.context is RunityComponent компонент)
            ОкноСправки.ОткрытьТип(компонент.GetType());
    }

    [MenuItem("CONTEXT/Component/Справка Runity", true)]
    static bool ЕстьСправкаКомпонента(MenuCommand команда) => команда.context is RunityComponent;

    #region Выделение

    // В меню шестерёнки (и по правому щелчку на заголовке) любого компонента
    [MenuItem("CONTEXT/Component/Выбрать все объекты с этим компонентом", false, 1000)]
    static void ВыбратьСЭтимКомпонентом(MenuCommand команда)
    {
        Selection.objects = ОбъектыСКомпонентом(команда.context.GetType()).Cast<Object>().ToArray();
    }

    /// <summary>
    /// Все объекты открытых сцен, на которых есть компонент этого типа
    /// </summary>
    public static List<GameObject> ОбъектыСКомпонентом(System.Type тип)
    {
        List<GameObject> найденные = new List<GameObject>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene сцена = SceneManager.GetSceneAt(i);
            if (!сцена.isLoaded) continue;
            foreach (GameObject корень in сцена.GetRootGameObjects())
                foreach (Component компонент in корень.GetComponentsInChildren(тип, true))
                    if (компонент.GetType() == тип && !найденные.Contains(компонент.gameObject)) найденные.Add(компонент.gameObject);
        }
        return найденные;
    }

    // В правом щелчке по выделенным объектам в окне Hierarchy - рядом с «Копировать», «Дублировать» и «Удалить», а не в меню создания объектов
    [InitializeOnLoadMethod]
    static void ДобавитьВМенюИерархии()
    {
        // Старое окно иерархии
        UnityEditor.SceneManagement.SceneHierarchyHooks.addItemsToGameObjectContextMenu += (меню, объект) =>
        {
            if (Selection.gameObjects.Length == 0) return;
            меню.AddSeparator("");
            меню.AddItem(new GUIContent("Выбрать всё внутри"), false, ВыбратьВсёВнутри);
        };

        // Новое окно иерархии (Unity 6.3 и новее) старое меню не вызывает, у него своё событие. Оно ищется по имени,
        // чтобы Runity собирался и в Unity 6.0, где такого окна нет
        System.Type окно = System.Type.GetType("Unity.Hierarchy.Editor.HierarchyWindow, UnityEditor.HierarchyModule");
        событиеМеню = окно?.GetEvent("PopulateContextMenu", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance);
        if (событиеМеню == null) return;
        обработчикМеню = System.Delegate.CreateDelegate(событиеМеню.EventHandlerType, typeof(ДействияRunity).GetMethod(nameof(МенюНовойИерархии), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic), false);
        if (обработчикМеню == null) return;
        if (событиеМеню.GetAddMethod().IsStatic) событиеМеню.AddEventHandler(null, обработчикМеню);
        else
        {
            типОкна = окно;
            EditorApplication.update += ПодключитьОкнаИерархии;
        }
    }

    static System.Reflection.EventInfo событиеМеню;
    static System.Delegate обработчикМеню;
    static System.Type типОкна;
    static readonly HashSet<Object> подключённыеОкна = new HashSet<Object>();
    static double следующаяПроверка;

    // Если событие у каждого окна своё - подключаемся к каждому открытому окну иерархии
    static void ПодключитьОкнаИерархии()
    {
        if (EditorApplication.timeSinceStartup < следующаяПроверка) return;
        следующаяПроверка = EditorApplication.timeSinceStartup + 1;
        foreach (Object найденное in Resources.FindObjectsOfTypeAll(типОкна))
        {
            if (!подключённыеОкна.Add(найденное)) continue;
            событиеМеню.AddEventHandler(найденное, обработчикМеню);
        }
        подключённыеОкна.RemoveWhere(о => о == null);
    }

    static void МенюНовойИерархии(object окно, object вид, object элемент, UnityEngine.UIElements.DropdownMenu меню)
    {
        if (элемент == null || Selection.gameObjects.Length == 0) return;
        меню.AppendSeparator();
        меню.AppendAction("Выбрать всё внутри", _ => ВыбратьВсёВнутри());
    }

    [MenuItem("Edit/Выбрать всё внутри", false, 150)]
    static void ВыбратьВсёВнутри() => Selection.objects = ВсёВнутри(Selection.gameObjects).Cast<Object>().ToArray();

    [MenuItem("Edit/Выбрать всё внутри", true)]
    static bool МожноВыбратьВсёВнутри() => Selection.gameObjects.Length > 0;

    /// <summary>
    /// Выбранные объекты вместе со всеми объектами внутри них
    /// </summary>
    public static List<GameObject> ВсёВнутри(IEnumerable<GameObject> объекты)
    {
        List<GameObject> все = new List<GameObject>();
        foreach (GameObject объект in объекты)
            foreach (Transform часть in объект.GetComponentsInChildren<Transform>(true))
                if (!все.Contains(часть.gameObject)) все.Add(часть.gameObject);
        return все;
    }

    #endregion

    #region Распаковка

    [MenuItem("Assets/Runity/Распаковать", false, -1286)]
    static void Распаковать()
    {
        foreach (Object выбранный in Selection.objects)
        {
            string путь = AssetDatabase.GetAssetPath(выбранный);
            if (РаспаковкаАрхивов.ЭтоАрхив(путь)) РаспаковкаАрхивов.Распаковать(путь);
            else if (РаспаковкаМодели.МожноРаспаковать(путь)) РаспаковкаМодели.Распаковать(путь);
        }
        AssetDatabase.Refresh();
    }

    [MenuItem("Assets/Runity/Распаковать", true)]
    static bool МожноРаспаковать() => Selection.objects.Any(о =>
    {
        string путь = AssetDatabase.GetAssetPath(о);
        return !string.IsNullOrEmpty(путь) && (РаспаковкаАрхивов.ЭтоАрхив(путь) || РаспаковкаМодели.МожноРаспаковать(путь));
    });

    #endregion

    #region Коллайдеры модели

    [MenuItem("CONTEXT/КоллайдерМодели/Удалить пустые коллайдеры модели")]
    static void УдалитьПустыеИзМеню() => УдалитьПустыеКоллайдерыМодели();

    /// <summary>
    /// Удаляет со всех открытых сцен Коллайдеры Модели, у которых не выбрана модель. Даёт, сколько удалено
    /// </summary>
    public static int УдалитьПустыеКоллайдерыМодели()
    {
        int удалено = 0;
        foreach (GameObject объект in ОбъектыСКомпонентом(typeof(КоллайдерМодели)))
        {
            MeshCollider коллайдер = объект.GetComponent<MeshCollider>();
            if (коллайдер == null || коллайдер.sharedMesh != null) continue;
            Undo.DestroyObjectImmediate(объект.GetComponent<КоллайдерМодели>());
            Undo.DestroyObjectImmediate(коллайдер);
            удалено++;
        }
        Debug.Log($"Удалено пустых Коллайдеров Модели: {удалено}");
        return удалено;
    }

    #endregion
}
#endif
