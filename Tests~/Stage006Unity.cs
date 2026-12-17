#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using RunityStage006;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Скопируйте этот файл и RunityStage006Fixture.cs в Runtime/Scripts пакета
// только в отдельном проверочном проекте. Запуск через меню или -executeMethod Stage006Unity.Run.
public static class Stage006Unity
{
    static int проверок;

    static void Проверить(bool условие, string описание)
    {
        if (!условие) throw new InvalidOperationException(описание);
        проверок++;
    }

    static Событие.Вариант Вариант(RunityStage006Fixture цель, string метод) =>
        Событие.Варианты(цель.gameObject).Single(в => в.владелец == цель && в.член.Name == метод);

    static Событие Прямая(RunityStage006Fixture цель, string метод)
    {
        Событие.Вариант вариант = Вариант(цель, метод);
        return new Событие
        {
            объект = цель.gameObject,
            компонент = вариант.название,
            компонентЦели = цель,
            сигнатура = Событие.Подпись(вариант),
            типЦели = Событие.ИмяТипа(вариант.типЦели)
        };
    }

    [MenuItem("Runity/Проверки/Этап 006 (пустой проект)")]
    public static void Run()
    {
        проверок = 0;
        Scene прежняя = SceneManager.GetActiveScene();
        bool пустаяБезИмени = SceneManager.sceneCount == 1 && string.IsNullOrEmpty(прежняя.path) && прежняя.rootCount == 0;
        if (string.IsNullOrEmpty(прежняя.path) && !пустаяБезИмени)
            throw new InvalidOperationException("Сохраните открытые сцены или запустите проверку в пустом проекте.");
        string имя = "__RunityStage006_" + Guid.NewGuid().ToString("N");
        string папка = "Assets/" + имя;
        AssetDatabase.CreateFolder("Assets", имя);
        Scene сцена = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, пустаяБезИмени ? NewSceneMode.Single : NewSceneMode.Additive);
        GameObject корень = null;
        Texture2D текстура = null;
        Sprite спрайт = null;
        try
        {
            SceneManager.SetActiveScene(сцена);
            корень = new GameObject(имя);
            var первый = корень.AddComponent<RunityStage006Fixture>();
            var второй = корень.AddComponent<RunityStage006Fixture>();
            var третий = корень.AddComponent<RunityStage006Fixture>();
            var объект = new GameObject("Аргумент");
            объект.transform.SetParent(корень.transform);
            текстура = new Texture2D(2, 2);
            спрайт = Sprite.Create(текстура, new Rect(0, 0, 2, 2), Vector2.zero);

            var объектВариант = Вариант(второй, "ПринятьОбъект");
            var спрайтВариант = Вариант(второй, "ПринятьСпрайт");
            Проверить(Событие.ВидноВСписке(объектВариант) && Событие.ВидноВСписке(спрайтВариант), "Типы Runity видны в списке");
            Проверить(Событие.ПолеДляТипа(typeof(Объект)) == Событие.ТипПоля._GameObject
                && Событие.ПолеДляТипа(typeof(Спрайт)) == Событие.ТипПоля._Sprite, "Общие поля типов");
            Событие действие = Прямая(второй, "ПринятьОбъект");
            действие._GameObject = объект;
            действие.Вызвать();
            Проверить(второй.вызовы == 1 && второй.полученныйОбъект == объект, "Передача Объект");
            Событие спрайтовое = Прямая(второй, "ПринятьСпрайт");
            спрайтовое._Sprite = спрайт;
            спрайтовое.Вызвать();
            Проверить(второй.полученныйСпрайт == спрайт, "Передача Спрайт");

            Событие старое = new Событие
            {
                объект = корень,
                компонент = Вариант(первый, "ПринятьОбъект").название.Replace("староеИмя", "новоеИмя"),
                _GameObject = объект
            };
            Проверить(!старое.ПопробоватьНайти(корень, false, out _, out string ошибка) && ошибка != null,
                "Старая привязка с одинаковыми компонентами неоднозначна");
            первый.событие = старое;
            var предупреждения = new List<string>();
            Проверить(!ОбновлениеПроекта.ПроверитьСобытия(первый, "тест", предупреждения, true)
                && предупреждения.Count == 1 && string.IsNullOrEmpty(первый.событие.сигнатура),
                "Перенос не меняет неоднозначную запись");
            Object.DestroyImmediate(первый);
            действие.Вызвать();
            Проверить(второй.вызовы == 3 && третий.вызовы == 0, "Удаление соседа сохраняет прямую ссылку");
            Object.DestroyImmediate(третий);
            Проверить(старое.ПопробоватьНайти(корень, false, out _, out _), "Старый ключ после переименования параметра");
            старое.Вызвать();
            Проверить(второй.вызовы == 4, "Выполнение старого ключа");

            Событие свойство = Прямая(второй, "ОбъектСвойство");
            свойство._GameObject = объект;
            свойство.Вызвать();
            Проверить((GameObject)второй.ОбъектСвойство == объект, "Присваивание свойства Объект");
            свойство = Прямая(второй, "СпрайтСвойство");
            свойство._Sprite = спрайт;
            свойство.Вызвать();
            Проверить((Sprite)второй.СпрайтСвойство == спрайт, "Присваивание свойства Спрайт");

            // Перенос сохраняет аргумент и записывает ссылку только для однозначной цели.
            второй.событие = старое;
            var замечания = new List<string>();
            Проверить(ОбновлениеПроекта.ПроверитьСобытия(второй, "тест", замечания, true), "Перенос старой привязки");
            Проверить(второй.событие.компонентЦели == второй && второй.событие._GameObject == объект
                && !string.IsNullOrEmpty(второй.событие.сигнатура), "Перенос сохраняет аргументы");

            var сериализация = new SerializedObject(второй);
            var поле = сериализация.FindProperty("событие");
            СобытиеDrawer.ОчиститьДействие(поле);
            сериализация.ApplyModifiedPropertiesWithoutUndo();
            Проверить(string.IsNullOrEmpty(второй.событие.компонент) && string.IsNullOrEmpty(второй.событие.сигнатура)
                && второй.событие.компонентЦели == null && второй.событие._GameObject == null, "Полная очистка действия");
            int до = второй.вызовы;
            второй.событие.Вызвать();
            Проверить(второй.вызовы == до, "Очищенное действие не вызывается");

            // Для динамической цели используется тип, ссылка на прямой объект игнорируется.
            Событие динамическое = действие;
            динамическое.компонентЦели = null;
            динамическое.объект = объект;
            динамическое.поИмени = true;
            динамическое.имяОбъекта = имя;
            второй.событие = динамическое;
            замечания.Clear();
            ОбновлениеПроекта.ПроверитьСобытия(второй, "тест", замечания);
            Проверить(замечания.Count == 0, "Проверка цели по имени игнорирует старый прямой объект");
            динамическое.Вызвать();
            Проверить(второй.вызовы == до + 1, "Вызов по имени");
            динамическое.поИмени = false;
            динамическое.сДругим = true;
            второй.событие = динамическое;
            замечания.Clear();
            ОбновлениеПроекта.ПроверитьСобытия(второй, "тест", замечания);
            Проверить(замечания.Count == 1 && замечания[0].Contains("участника"), "Отложенная проверка участника");
            динамическое.Вызвать(объект);
            Проверить(второй.вызовы == до + 2, "Участник касания находит компонент родителя");

            // Ссылка на удалённый компонент не должна переключиться на новый.
            Object.DestroyImmediate(второй);
            var замена = корень.AddComponent<RunityStage006Fixture>();
            Проверить(!действие.ПопробоватьНайти(корень, false, out _, out _), "Удалённая цель не заменяется");
            Проверить(замена.вызовы == 0, "Новый компонент не вызван");

            // Сохранение префаба и повторная загрузка проверяют ссылки Unity на компоненты.
            var сосед = корень.AddComponent<RunityStage006Fixture>();
            замена.событие = Прямая(сосед, "ПринятьОбъект");
            замена.событие._GameObject = объект;
            string префаб = папка + "/Проверка.prefab";
            PrefabUtility.SaveAsPrefabAsset(корень, префаб);
            GameObject копия = PrefabUtility.LoadPrefabContents(префаб);
            try
            {
                var компоненты = копия.GetComponents<RunityStage006Fixture>();
                Проверить(компоненты[0].событие.компонентЦели == компоненты[1], "Префаб сохраняет ссылку на компонент");
                компоненты[0].событие.Вызвать();
                Проверить(компоненты[1].вызовы == 1, "Вызов из загруженного префаба");
            }
            finally { PrefabUtility.UnloadPrefabContents(копия); }

            string путьСцены = папка + "/Проверка.unity";
            Проверить(EditorSceneManager.SaveScene(сцена, путьСцены), "Запись сцены");
            EditorSceneManager.CloseScene(сцена, true);
            сцена = EditorSceneManager.OpenScene(путьСцены, OpenSceneMode.Additive);
            var восстановленные = сцена.GetRootGameObjects().Single().GetComponents<RunityStage006Fixture>();
            Проверить(восстановленные[0].событие.компонентЦели == восстановленные[1], "Сцена сохраняет ссылку на компонент");
            var мульти = new SerializedObject(восстановленные.Cast<Object>().ToArray());
            Проверить(мульти.isEditingMultipleObjects, "Проверка режима нескольких объектов");
            Debug.Log($"PASS Runity 006: {проверок} проверок");
        }
        finally
        {
            if (прежняя.IsValid() && прежняя.isLoaded) SceneManager.SetActiveScene(прежняя);
            if (пустаяБезИмени) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            else if (сцена.IsValid() && сцена.isLoaded) EditorSceneManager.CloseScene(сцена, true);
            if (спрайт != null) Object.DestroyImmediate(спрайт);
            if (текстура != null) Object.DestroyImmediate(текстура);
            AssetDatabase.DeleteAsset(папка);
        }
    }
}
#endif
