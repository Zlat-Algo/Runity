using System;
using System.Collections;
using UnityEngine;

// Копируется в Runtime отдельного проверочного проекта вместе со Stage014PlayerBuild.cs.
public class RunityStage014PlayerProbe : MonoBehaviour
{
#if !UNITY_EDITOR
    static RunityStage014PlayerProbe экземпляр;
    string слот;
    bool загружено;

    void Awake()
    {
        if (экземпляр != null) { Destroy(gameObject); return; }
        экземпляр = this;
        DontDestroyOnLoad(gameObject);
    }

    void Отметить() => загружено = true;

    void Завершить(bool успешно, string сообщение)
    {
        Сохраняемый.играЗагружена -= Отметить;
        if (слот != null) PlayerPrefs.DeleteKey("Runity.Игра." + слот);
        PlayerPrefs.Save();
        if (успешно) Debug.Log("PASS Runity 014 player");
        else Debug.LogError("FAIL Runity 014 player: " + сообщение);
        Application.Quit(успешно ? 0 : 1);
    }

    IEnumerator Start()
    {
        if (экземпляр != this) yield break;
        yield return null;
        слот = "__Stage014Player_" + Guid.NewGuid().ToString("N");
        var счётчик = FindAnyObjectByType<Счётчик>();
        if (счётчик == null) { Завершить(false, "Нет счётчика."); yield break; }
        счётчик.Установить(42);
        Сохраняемый.СохранитьИгру(слот);
        if (!PlayerPrefs.HasKey("Runity.Игра." + слот)) { Завершить(false, "Нет сохранения."); yield break; }
        счётчик.Установить(99);
        Сохраняемый.играЗагружена += Отметить;
        Сохраняемый.ЗагрузитьИгру(слот);
        float срок = Time.realtimeSinceStartup + 30;
        while (!загружено && Time.realtimeSinceStartup < срок) yield return null;
        счётчик = FindAnyObjectByType<Счётчик>();
        bool верно = загружено && !Сохраняемый.идётЗагрузка && счётчик != null && (int)счётчик.значение == 42;
        Завершить(верно, "Сцена или значение счётчика не восстановлены.");
    }
#endif
}
