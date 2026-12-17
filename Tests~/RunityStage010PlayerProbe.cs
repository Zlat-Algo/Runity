using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Скопируйте в Runtime/Scripts отдельного проверочного проекта вместе со Stage010Unity.cs.
public class RunityStage010PlayerProbe : RunityComponent
{
    public КнопкаИнтерфейса кнопка;
    public Счётчик счётчик;
    public static int вызовыСеттера;
    public int опасное { get => 0; set => вызовыСеттера++; }

    IEnumerator Start()
    {
        yield return null;
        string[] аргументы = Environment.GetCommandLineArgs();
        if (Array.IndexOf(аргументы, "-runity-network-role") >= 0)
        {
            SceneManager.LoadScene("Сетевая проверка");
            yield break;
        }
        int индекс = Array.IndexOf(аргументы, "-runity-smoke-result");
        if (индекс < 0 || индекс + 1 >= аргументы.Length) yield break;
        try
        {
            if (кнопка == null || счётчик == null || счётчик.значение != 0)
                throw new InvalidOperationException("Не восстановлены ссылки или начальное значение");
            кнопка.Нажать();
            if (счётчик.значение != 1) throw new InvalidOperationException("Событие кнопки не изменило счётчик");
            File.WriteAllText(аргументы[индекс + 1], "PASS Runity 010 Player");
            Application.Quit(0);
        }
        catch (Exception ошибка)
        {
            File.WriteAllText(аргументы[индекс + 1], "FAIL " + ошибка);
            Application.Quit(1);
        }
    }
}
