#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Всё, что Runity создаёт в окне Project, лежит в одном месте: правый клик - Runity
internal static class СозданиеАссетовRunity
{
    static void Создать<T>(string имя) where T : ScriptableObject =>
        ProjectWindowUtil.CreateAsset(ScriptableObject.CreateInstance<T>(), имя + ".asset");

    [MenuItem("Assets/Create/Runity/Материалы/Материал", false, 44)]
    [MenuItem("Assets/Runity/Создать/Материалы/Материал", false, 44)]
    static void Материал() => Создать<Материал>("Новый материал");

    [MenuItem("Assets/Create/Runity/Материалы/Вода", false, 44)]
    [MenuItem("Assets/Runity/Создать/Материалы/Вода", false, 44)]
    static void МатериалВоды()
    {
        UnityEngine.Material образец = Resources.Load<UnityEngine.Material>("Runity/Вода");
        if (образец != null) ProjectWindowUtil.CreateAsset(new UnityEngine.Material(образец), "Вода.mat");
        else Debug.LogError("Runity: материал воды не найден.");
    }

    [MenuItem("Assets/Create/Runity/Материалы/Физический материал", false, 44)]
    [MenuItem("Assets/Runity/Создать/Материалы/Физический материал", false, 44)]
    static void ФизическийМатериал() => Создать<ФизическийМатериал>("Новый физический материал");

    [MenuItem("Assets/Create/Runity/Анимация/Кадровая анимация", false, 33)]
    [MenuItem("Assets/Runity/Создать/Кадровая анимация", false, 33)]
    static void КадроваяАнимация() => Создать<КадроваяАнимация>("Новая анимация");

    [MenuItem("Assets/Create/Runity/Игровые данные/Вещь", false, 55)]
    [MenuItem("Assets/Runity/Создать/Игровые данные/Вещь", false, 55)]
    static void Вещь() => Создать<Вещь>("Новая вещь");

    [MenuItem("Assets/Create/Runity/Игровые данные/Диалог", false, 55)]
    [MenuItem("Assets/Runity/Создать/Игровые данные/Диалог", false, 55)]
    static void Диалог() => Создать<Диалог>("Новый диалог");

    [MenuItem("Assets/Create/Runity/Игровые данные/Задание", false, 55)]
    [MenuItem("Assets/Runity/Создать/Игровые данные/Задание", false, 55)]
    static void Задание() => Создать<Задание>("Новое задание");

    [MenuItem("Assets/Create/Runity/Сцены/Список сцен", false, 22)]
    [MenuItem("Assets/Runity/Создать/Сцены/Список сцен", false, 22)]
    static void СписокСцен() => Создать<СписокСцен>("Список сцен");

    [MenuItem("Assets/Runity/Действия/Настройки/Графика", false, 144)]
    static void НастройкиГрафики() => global::НастройкиГрафики.ОткрытьВРедакторе();

    [MenuItem("Assets/Runity/Действия/Настройки/Проект", false, 144)]
    static void НастройкиПроекта() => global::НастройкиПроекта.ОткрытьВРедакторе();
}
#endif
