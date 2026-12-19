#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Всё, что Runity создаёт в окне Project, лежит в одном месте: правый клик - Runity
internal static class СозданиеАссетовRunity
{
    static void Создать<T>(string имя) where T : ScriptableObject =>
        ProjectWindowUtil.CreateAsset(ScriptableObject.CreateInstance<T>(), имя + ".asset");

    [MenuItem("Assets/Create/Runity/Материалы/Материал", false, 14)]
    [MenuItem("Assets/Runity/Материалы/Создать материал", false, -960)]
    static void Материал() => Создать<Материал>("Новый материал");

    [MenuItem("Assets/Create/Runity/Материалы/Вода", false, 14)]
    [MenuItem("Assets/Runity/Материалы/Создать воду", false, -959)]
    static void МатериалВоды()
    {
        UnityEngine.Material образец = Resources.Load<UnityEngine.Material>("Runity/Вода");
        if (образец != null) ProjectWindowUtil.CreateAsset(new UnityEngine.Material(образец), "Вода.mat");
        else Debug.LogError("Runity: материал воды не найден.");
    }

    [MenuItem("Assets/Create/Runity/Материалы/Физический материал", false, 14)]
    [MenuItem("Assets/Runity/Материалы/Создать физический материал", false, -958)]
    static void ФизическийМатериал() => Создать<ФизическийМатериал>("Новый физический материал");

    [MenuItem("Assets/Create/Runity/Анимация/Кадровая анимация", false, 13)]
    [MenuItem("Assets/Runity/Анимация/Создать кадровую анимацию", false, -891)]
    static void КадроваяАнимация() => Создать<КадроваяАнимация>("Новая анимация");

    [MenuItem("Assets/Create/Runity/Игровые данные/Вещь", false, 15)]
    [MenuItem("Assets/Runity/Игровые данные/Создать вещь", false, -950)]
    static void Вещь() => Создать<Вещь>("Новая вещь");

    [MenuItem("Assets/Create/Runity/Игровые данные/Диалог", false, 15)]
    [MenuItem("Assets/Runity/Игровые данные/Создать диалог", false, -949)]
    static void Диалог() => Создать<Диалог>("Новый диалог");

    [MenuItem("Assets/Create/Runity/Игровые данные/Задание", false, 15)]
    [MenuItem("Assets/Runity/Игровые данные/Создать задание", false, -948)]
    static void Задание() => Создать<Задание>("Новое задание");

    [MenuItem("Assets/Create/Runity/Сцены/Список сцен", false, 12)]
    [MenuItem("Assets/Runity/Сцены/Создать список сцен", false, -969)]
    static void СписокСцен() => Создать<СписокСцен>("Список сцен");

    [MenuItem("Assets/Runity/Настройки/Графика", false, -870)]
    static void НастройкиГрафики() => global::НастройкиГрафики.ОткрытьВРедакторе();

    [MenuItem("Assets/Runity/Настройки/Проект", false, -869)]
    static void НастройкиПроекта() => global::НастройкиПроекта.ОткрытьВРедакторе();
}
#endif
