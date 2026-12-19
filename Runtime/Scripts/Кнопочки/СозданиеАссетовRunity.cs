#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Всё, что Runity создаёт в окне Project, лежит в одном месте: правый клик - Runity
internal static class СозданиеАссетовRunity
{
    static void Создать<T>(string имя) where T : ScriptableObject =>
        ProjectWindowUtil.CreateAsset(ScriptableObject.CreateInstance<T>(), имя + ".asset");

    [MenuItem("Assets/Create/Runity/Материалы/Материал", false, 44)]
    [MenuItem("Assets/Runity/Материалы/Создать материал", false, 40)]
    static void Материал() => Создать<Материал>("Новый материал");

    [MenuItem("Assets/Create/Runity/Материалы/Вода", false, 44)]
    [MenuItem("Assets/Runity/Материалы/Создать воду", false, 41)]
    static void МатериалВоды()
    {
        UnityEngine.Material образец = Resources.Load<UnityEngine.Material>("Runity/Вода");
        if (образец != null) ProjectWindowUtil.CreateAsset(new UnityEngine.Material(образец), "Вода.mat");
        else Debug.LogError("Runity: материал воды не найден.");
    }

    [MenuItem("Assets/Create/Runity/Материалы/Физический материал", false, 44)]
    [MenuItem("Assets/Runity/Материалы/Создать физический материал", false, 42)]
    static void ФизическийМатериал() => Создать<ФизическийМатериал>("Новый физический материал");

    [MenuItem("Assets/Create/Runity/Анимация/Кадровая анимация", false, 33)]
    [MenuItem("Assets/Runity/Анимация/Создать кадровую анимацию", false, 109)]
    static void КадроваяАнимация() => Создать<КадроваяАнимация>("Новая анимация");

    [MenuItem("Assets/Create/Runity/Игровые данные/Вещь", false, 55)]
    [MenuItem("Assets/Runity/Игровые данные/Создать вещь", false, 50)]
    static void Вещь() => Создать<Вещь>("Новая вещь");

    [MenuItem("Assets/Create/Runity/Игровые данные/Диалог", false, 55)]
    [MenuItem("Assets/Runity/Игровые данные/Создать диалог", false, 51)]
    static void Диалог() => Создать<Диалог>("Новый диалог");

    [MenuItem("Assets/Create/Runity/Игровые данные/Задание", false, 55)]
    [MenuItem("Assets/Runity/Игровые данные/Создать задание", false, 52)]
    static void Задание() => Создать<Задание>("Новое задание");

    [MenuItem("Assets/Create/Runity/Сцены/Список сцен", false, 22)]
    [MenuItem("Assets/Runity/Сцены/Создать список сцен", false, 31)]
    static void СписокСцен() => Создать<СписокСцен>("Список сцен");

    [MenuItem("Assets/Runity/Настройки/Графика", false, 130)]
    static void НастройкиГрафики() => global::НастройкиГрафики.ОткрытьВРедакторе();

    [MenuItem("Assets/Runity/Настройки/Проект", false, 131)]
    static void НастройкиПроекта() => global::НастройкиПроекта.ОткрытьВРедакторе();
}
#endif
