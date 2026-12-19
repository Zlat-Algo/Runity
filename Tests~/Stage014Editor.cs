#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Stage014Editor
{
    const BindingFlags Экземпляр = BindingFlags.Instance | BindingFlags.NonPublic;
    const BindingFlags Статика = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

    static void Проверить(bool условие, string сообщение)
    {
        if (!условие) throw new InvalidOperationException(сообщение);
    }

    static object Поле(object объект, string имя) => объект.GetType().GetField(имя, Экземпляр).GetValue(объект);
    static void Поле(object объект, string имя, object значение) => объект.GetType().GetField(имя, Экземпляр).SetValue(объект, значение);
    static void Вызвать(object объект, string имя, params object[] аргументы) => объект.GetType().GetMethod(имя, Экземпляр).Invoke(объект, аргументы);

    // Проверка создаёт и закрывает сцены. Запускать только в отдельном проекте.
    public static void Run()
    {
        if (!Application.isBatchMode || !(Application.dataPath.Contains("Runity-014-Verification") ||
            Application.dataPath.Contains("Runity-013-Verification") ||
            Application.dataPath.Contains("Runity-012-Verification-20261218")))
            throw new InvalidOperationException("Нужен отдельный проект проверки этапа 014.");

        ПроверитьКартинку();
        ПроверитьСцены();
        Debug.Log("PASS Runity 014 Editor: выделение, история, пути сохранения и создание объектов в сценах");
    }

    static void ПроверитьКартинку()
    {
        var тип = typeof(РедакторКартинок);
        var можно = тип.GetMethod("МожноПерезаписать", Статика);
        Проверить((bool)можно.Invoke(null, new object[] { "Assets/Картинки/тест.png" }), "PNG в проекте");
        foreach (string путь in new[] { null, "Packages/com.example/тест.png", "Assets/../тест.png", "Assets/тест.psd" })
            Проверить(!(bool)можно.Invoke(null, new object[] { путь }), "Запрет перезаписи " + путь);

        var рамка = (RectInt)тип.GetMethod("РамкаВыделения", Статика).Invoke(null,
            new object[] { new Vector2(1.9f, 2.9f), new Vector2(3.1f, 4.1f) });
        Проверить(рамка == new RectInt(1, 2, 3, 3), "Дробные границы выделения");
        var обратная = (RectInt)тип.GetMethod("РамкаВыделения", Статика).Invoke(null,
            new object[] { new Vector2(3.1f, 4.1f), new Vector2(1.9f, 2.9f) });
        Проверить(рамка == обратная, "Обратное направление выделения");

        var окно = ScriptableObject.CreateInstance<РедакторКартинок>();
        try
        {
            окно.Новая(4, 3);
            Вызвать(окно, "ОбратитьВыделение");
            var маска = (bool[])Поле(окно, "выделение");
            Проверить(маска.Length == 12 && Array.TrueForAll(маска, x => !x), "Обращение всей картинки");
            Вызвать(окно, "ОбратитьВыделение");
            Проверить(Array.TrueForAll((bool[])Поле(окно, "выделение"), x => x), "Повторное обращение");
            Вызвать(окно, "СнятьВыделение");
            Поле(окно, "режимВыделения", 2);
            Поле(окно, "выделениеДоДействия", null);
            var вырез = new bool[12];
            вырез[4] = true;
            Вызвать(окно, "ПрименитьВыделение", вырез);
            маска = (bool[])Поле(окно, "выделение");
            Проверить(!маска[4] && маска[3] && маска[5], "Вычитание из всей картинки");

            Вызвать(окно, "ИзменитьРазмер", 2, 2, false);
            Вызвать(окно, "Отменить");
            Проверить((int)Поле(окно, "ш") == 4 && (int)Поле(окно, "в") == 3 &&
                !((bool[])Поле(окно, "выделение"))[4], "Отмена размера восстанавливает выделение");
            Вызвать(окно, "Повторить");
            Проверить((int)Поле(окно, "ш") == 2 && (int)Поле(окно, "в") == 2, "Повтор изменения размера");
            окно.Новая(2, 2);
            Вызвать(окно, "Отменить");
            Проверить((int)Поле(окно, "ш") == 2, "История очищена для новой картинки");

            // Имитируем сохранённую картинку без обращения к файловой системе.
            тип.GetProperty("изменено", Экземпляр).SetValue(окно, false);
            Вызвать(окно, "УдалитьВыделенное");
            Проверить(окно.hasUnsavedChanges, "Изменение отмечено перед закрытием");
            Вызвать(окно, "Отменить");
            Проверить(!окно.hasUnsavedChanges, "Отмена до сохранённого состояния");
            Вызвать(окно, "Повторить");
            Проверить(окно.hasUnsavedChanges, "Повтор после сохранения");
            тип.GetProperty("изменено", Экземпляр).SetValue(окно, false);
            Вызвать(окно, "Отменить");
            Проверить(окно.hasUnsavedChanges, "Отмена после сохранения");
            Вызвать(окно, "Повторить");
            Проверить(!окно.hasUnsavedChanges, "Повтор до сохранённого состояния");

            // Этап 016: карандаш имеет отдельный размер; буфер сохраняет маску и историю.
            окно.Новая(4, 3);
            Вызвать(окно, "ВыбратьИнструмент", ИнструментКартинки.Карандаш);
            Проверить((float)Поле(окно, "размер") == 1, "Карандаш начинает с одного пикселя");
            Поле(окно, "размер", 3f);
            Вызвать(окно, "ВыбратьИнструмент", ИнструментКартинки.Кисть);
            Проверить((float)Поле(окно, "размер") == 8, "У кисти собственный размер");
            Вызвать(окно, "ВыбратьИнструмент", ИнструментКартинки.Карандаш);
            Проверить((float)Поле(окно, "размер") == 3, "Размер карандаша сохранён");
            Color32 красный = new Color32(255, 0, 0, 255);
            var точки = (Color32[])Поле(окно, "пиксели");
            точки[5] = красный;
            точки[6] = new Color32(0, 255, 0, 255);
            var выбор = new bool[12]; выбор[5] = true;
            Поле(окно, "выделение", выбор);
            Вызвать(окно, "Вырезать");
            Проверить(((Color32[])Поле(окно, "пиксели"))[5].a == 0 &&
                ((Color32[])Поле(окно, "пиксели"))[6].g == 255, "Вырезано только выделенное");
            Вызвать(окно, "Вставить");
            Проверить(((Color32[])Поле(окно, "пиксели"))[5].Equals(красный), "Вставка в исходную позицию");
            Вызвать(окно, "Отменить");
            Проверить(((Color32[])Поле(окно, "пиксели"))[5].a == 0, "Отмена вставки");
            Вызвать(окно, "Повторить");
            Проверить(((Color32[])Поле(окно, "пиксели"))[5].Equals(красный), "Повтор вставки");
            окно.Новая(8, 8);
            Вызвать(окно, "Вставить");
            Проверить(((Color32[])Поле(окно, "пиксели"))[3 * 8 + 3].Equals(красный), "Вставка на другой холст по центру");
            var масштаб = тип.GetMethod("СледующийМасштаб", Статика);
            Проверить((float)масштаб.Invoke(null, new object[] { 1f, true }) == 2f &&
                (float)масштаб.Invoke(null, new object[] { 2f, false }) == 1f, "Целые ступени приближения");
        }
        finally { UnityEngine.Object.DestroyImmediate(окно); }
    }

    static void ПроверитьСцены()
    {
        string путь = "Assets/__Runity014Editor_" + Guid.NewGuid().ToString("N") + ".unity";
        Scene первая = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Проверить(EditorSceneManager.SaveScene(первая, путь), "Сохранение первой проверочной сцены");
        var холст = new GameObject("Чужой холст", typeof(RectTransform), typeof(Canvas));
        EditorSceneManager.MarkSceneDirty(первая);
        Проверить(EditorSceneManager.SaveScene(первая), "Сохранение холста");
        Scene вторая = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            var контекст = new GameObject("Выбранный UI", typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(контекст, вторая);
            контекст.transform.position = new Vector3(3, 4, 5);
            var объект = new GameObject("Объект");
            typeof(RunityCustomObjects).GetMethod("РазместитьВИерархии", Статика).Invoke(null, new object[] { объект, контекст });
            Проверить(объект.scene == вторая && объект.transform.parent == контекст.transform && объект.transform.localPosition == Vector3.zero,
                "Объект становится дочерним выбранному UI в нужной сцене");

            var создать = typeof(RunityCustomObjects).GetMethod("СоздатьКнопку", Статика);
            создать.Invoke(null, new object[] { new MenuCommand(контекст) });
            var кнопка = Selection.activeGameObject;
            var холстКнопки = кнопка.GetComponentInParent<Canvas>();
            Проверить(кнопка.scene == вторая && холстКнопки != null && холстКнопки.gameObject != холст,
                "Кнопка не попадает на холст другой сцены");
        }
        finally
        {
            EditorSceneManager.CloseScene(вторая, true);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(путь);
        }
    }
}
#endif
