#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class Stage014Saves
{
    const string КлючРежима = "Runity014Saves";
    const BindingFlags Статика = BindingFlags.Static | BindingFlags.NonPublic;
    const BindingFlags Поля = BindingFlags.Instance | BindingFlags.NonPublic;
    static Stage014Saves() => EditorApplication.playModeStateChanged += ПриСменеРежима;

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("Runity-012-Verification"))
            throw new InvalidOperationException("Нужен отдельный проверочный проект.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(КлючРежима, true);
        EditorApplication.isPlaying = true;
    }

    static object Вызвать(string имя, params object[] аргументы)
        => typeof(Сохраняемый).GetMethod(имя, Статика).Invoke(null, аргументы);

    static object Поле(object объект, string имя)
        => объект.GetType().GetField(имя).GetValue(объект);

    static void Проверить(bool условие, string описание)
    {
        if (!условие) throw new InvalidOperationException(описание);
    }

    static void Проверки()
    {
        string слот = "__Stage014_" + Guid.NewGuid().ToString("N");
        string ключ = "Runity.Игра." + слот;
        var объект = new GameObject("Проверка сохранений");
        try
        {
            var компонент = объект.AddComponent<Сохраняемый>();
            var инвентарь = объект.AddComponent<Инвентарь>();
            typeof(Сохраняемый).GetField("_номер", Поля).SetValue(компонент, "object-1");
            Scene сцена = SceneManager.GetActiveScene();
            Вызвать("ЗапомнитьОбъектыСцены", сцена, LoadSceneMode.Single);

            const string новаяВерсия = "{\"версия\":2,\"сцена\":\"Future\",\"объекты\":[]}";
            PlayerPrefs.SetString(ключ, новаяВерсия);
            Сохраняемый.ЗагрузитьИгру(слот);
            Проверить(!Сохраняемый.идётЗагрузка, "Будущая версия не запускает переход");
            Сохраняемый.СохранитьИгру(слот);
            Проверить(PlayerPrefs.GetString(ключ) == новаяВерсия, "Будущая версия защищена от перезаписи");
            Проверить(Вызвать("ПрочитатьСнимок", "{") == null, "Повреждённый JSON распознан");
            Проверить(Вызвать("ПрочитатьСнимок", "{\"сцена\":\"Old\",\"объекты\":[]}") != null,
                "Старый формат без номера читается");

            // Две записи одного объекта нельзя однозначно применить.
            const string дубли = "{\"версия\":1,\"сцена\":\"Test\",\"объекты\":[" +
                "{\"номер\":\"object-1\",\"включён\":true},{\"номер\":\"object-1\",\"включён\":false}]}";
            object снимок = Вызвать("ПрочитатьСнимок", дубли);
            Вызвать("Применить", снимок, сцена);
            PlayerPrefs.DeleteKey(ключ);
            Сохраняемый.СохранитьИгру(слот);
            object сохранено = Вызвать("ПрочитатьСнимок", PlayerPrefs.GetString(ключ));
            var записи = (IList)Поле(сохранено, "объекты");
            Проверить(записи.Count == 2, "Обе неоднозначные записи сохранены");
            Проверить((bool)Поле(записи[0], "включён") && !(bool)Поле(записи[1], "включён"),
                "Содержимое неоднозначных записей сохранено");

            var дубликат = new GameObject("Дубликат номера");
            try
            {
                var второй = дубликат.AddComponent<Сохраняемый>();
                typeof(Сохраняемый).GetField("_номер", Поля).SetValue(второй, "object-1");
                Вызвать("ЗапомнитьОбъектыСцены", сцена, LoadSceneMode.Single);
                const string прежнийСлот = "{\"версия\":1,\"сцена\":\"Keep\",\"объекты\":[]}";
                PlayerPrefs.SetString(ключ, прежнийСлот);
                Сохраняемый.СохранитьИгру(слот);
                Проверить(PlayerPrefs.GetString(ключ) == прежнийСлот, "Дубли номеров сцены не портят слот");
            }
            finally { UnityEngine.Object.DestroyImmediate(дубликат); }

            Вызвать("ЗапомнитьОбъектыСцены", сцена, LoadSceneMode.Single);
            const string сИнвентарём = "{\"версия\":1,\"сцена\":\"Test\",\"объекты\":[" +
                "{\"номер\":\"object-1\",\"включён\":true,\"сИнвентарём\":true}]}";
            object запрос = Вызвать("ПрочитатьСнимок", сИнвентарём);
            запрос.GetType().GetField("сцена").SetValue(запрос, сцена.name);
            var статика = BindingFlags.Static | BindingFlags.NonPublic;
            var ожидание = typeof(Сохраняемый).GetField("ожидающаяИгра", статика);
            var активная = typeof(Сохраняемый).GetField("активнаяЗагрузка", статика);
            var загрузка = typeof(Сохраняемый).GetProperty("идётЗагрузка");
            Action ошибкаПодписчика = () => throw new InvalidOperationException("Проверочная ошибка подписчика");
            инвентарь.Изменился += ошибкаПодписчика;
            try
            {
                ожидание.SetValue(null, запрос);
                активная.SetValue(null, запрос);
                загрузка.SetValue(null, true);
                Вызвать("ЗапомнитьОбъектыСцены", сцена, LoadSceneMode.Single);
                Проверить(!Сохраняемый.идётЗагрузка && активная.GetValue(null) == null,
                    "Ошибка восстановления освобождает загрузку");
            }
            finally { инвентарь.Изменился -= ошибкаПодписчика; }

            активная.SetValue(null, запрос);
            загрузка.SetValue(null, true);
            Вызвать("ЗавершитьЗагрузку", new object(), false);
            Проверить(Сохраняемый.идётЗагрузка, "Старый запрос не отменяет новый.");
            var помощник = new GameObject("Прерванная загрузка");
            var типПомощника = typeof(Сохраняемый).GetNestedType("ЗагрузкаИгры", BindingFlags.NonPublic);
            var компонентПомощника = помощник.AddComponent(типПомощника);
            типПомощника.GetField("запрос").SetValue(компонентПомощника, запрос);
            UnityEngine.Object.DestroyImmediate(помощник);
            Проверить(!Сохраняемый.идётЗагрузка, "Выгрузка помощника освобождает загрузку.");
        }
        finally
        {
            PlayerPrefs.DeleteKey(ключ);
            PlayerPrefs.Save();
            UnityEngine.Object.DestroyImmediate(объект);
        }
    }

    static void ПриСменеРежима(PlayModeStateChange режим)
    {
        if (!SessionState.GetBool(КлючРежима, false)) return;
        if (режим == PlayModeStateChange.EnteredPlayMode)
        {
            try
            {
                Проверки();
                Debug.Log("PASS Runity 014 saves");
                SessionState.SetInt(КлючРежима + "Result", 0);
            }
            catch (Exception ошибка)
            {
                Debug.LogException(ошибка);
                SessionState.SetInt(КлючРежима + "Result", 1);
            }
            EditorApplication.isPlaying = false;
        }
        else if (режим == PlayModeStateChange.EnteredEditMode)
        {
            int результат = SessionState.GetInt(КлючРежима + "Result", 1);
            SessionState.EraseBool(КлючРежима);
            EditorApplication.Exit(результат);
        }
    }
}
#endif
