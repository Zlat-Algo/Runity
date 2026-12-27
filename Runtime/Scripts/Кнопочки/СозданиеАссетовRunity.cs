#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Всё, что Runity создаёт в окне Project, лежит в одном месте: правый клик - Runity
internal static class СозданиеАссетовRunity
{
    static void Создать<T>(string имя) where T : ScriptableObject =>
        ProjectWindowUtil.CreateAsset(ScriptableObject.CreateInstance<T>(), имя + ".asset");

    [MenuItem("Assets/Create/Runity/Материалы/Материал", false, 14)]
    static void Материал() => Создать<Материал>("Новый материал");

    [MenuItem("Assets/Runity/Материалы/Материал", false, -1470)]
    static void МатериалИзКонтекста() => ДействияRunity.ВыбратьЦель(
        о => о is Texture2D || о is Sprite, МатериалИзКартинки, Материал);

    [MenuItem("Assets/Runity/Материалы/Материал", true)]
    static bool МожноСоздатьМатериал() => Selection.objects.Length == 0 || System.Linq.Enumerable.Any(Selection.objects,
        о => о is Texture2D || о is Sprite || AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(о)));

    static void МатериалИзКартинки(UnityEngine.Object выбранное)
    {
        Texture2D текстура = выбранное switch
        {
            Texture2D картинка => картинка,
            Sprite спрайт => AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GetAssetPath(спрайт)) ?? спрайт.texture,
            _ => null
        };
        var материал = ScriptableObject.CreateInstance<global::Материал>();
        материал.текстура = текстура;
        string имя = выбранное is Sprite спрайтВыбора ? спрайтВыбора.name : текстура != null ? текстура.name : null;
        ProjectWindowUtil.CreateAsset(материал, имя != null ? имя + " — материал.asset" : "Новый материал.asset");
    }

    [MenuItem("Assets/Runity/Материалы/Вода", false, -1469)]
    [MenuItem("Assets/Create/Runity/Материалы/Вода", false, 14)]
    static void МатериалВоды()
    {
        UnityEngine.Material образец = Resources.Load<UnityEngine.Material>("Runity/Вода");
        if (образец != null) ProjectWindowUtil.CreateAsset(new UnityEngine.Material(образец), "Вода.mat");
        else Debug.LogError("Runity: материал воды не найден.");
    }

    [MenuItem("Assets/Runity/Материалы/Физический материал", false, -1468)]
    [MenuItem("Assets/Create/Runity/Материалы/Физический материал", false, 14)]
    static void ФизическийМатериал() => Создать<ФизическийМатериал>("Новый физический материал");

    [MenuItem("Assets/Runity/Анимация/Кадровая анимация", false, -1440)]
    [MenuItem("Assets/Create/Runity/Анимация/Кадровая анимация", false, 13)]
    static void КадроваяАнимация() => Создать<КадроваяАнимация>("Новая анимация");

    [MenuItem("Assets/Runity/Игровые данные/Вещь", false, -1380)]
    [MenuItem("Assets/Create/Runity/Игровые данные/Вещь", false, 15)]
    static void Вещь() => Создать<Вещь>("Новая вещь");

    [MenuItem("Assets/Runity/Игровые данные/Диалог", false, -1379)]
    [MenuItem("Assets/Create/Runity/Игровые данные/Диалог", false, 15)]
    static void Диалог() => Создать<Диалог>("Новый диалог");

    [MenuItem("Assets/Runity/Игровые данные/Задание", false, -1378)]
    [MenuItem("Assets/Create/Runity/Игровые данные/Задание", false, 15)]
    static void Задание() => Создать<Задание>("Новое задание");

    [MenuItem("Assets/Runity/Сцены/Список сцен", false, -1349)]
    [MenuItem("Assets/Create/Runity/Сцены/Список сцен", false, 12)]
    static void СписокСцен() => Создать<СписокСцен>("Список сцен");

    [MenuItem("Assets/Runity/Настройки/Графика", false, -1000)]
    static void НастройкиГрафики() => global::НастройкиГрафики.ОткрытьВРедакторе();

    [MenuItem("Assets/Runity/Настройки/Проект", false, -1000)]
    static void НастройкиПроекта() => global::НастройкиПроекта.ОткрытьВРедакторе();
}
#endif
