using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

// Копируется в Runtime/Scripts/Сеть отдельного проверочного пакета.
public class RunityStage010NetworkProbe : MonoBehaviour
{
    public Сеть сеть;
    public СетевойОбъект объект;
    public Счётчик счётчик;
    string роль, папка;
    int шаг;
    float срок, момент;

    void Start()
    {
        var args = Environment.GetCommandLineArgs();
        int r = Array.IndexOf(args, "-runity-network-role");
        int d = Array.IndexOf(args, "-runity-network-dir");
        if (r < 0 || d < 0 || r + 1 >= args.Length || d + 1 >= args.Length) { enabled = false; return; }
        роль = args[r + 1];
        папка = args[d + 1];
        срок = Time.realtimeSinceStartup + 90;
        сеть.порт = 18777;
        сеть.видноВПоиске = false;
        if (роль == "host") сеть.СоздатьИгру();
        else сеть.ПодключитьсяК("127.0.0.1");
    }

    bool Есть(string имя) => File.Exists(Path.Combine(папка, имя));
    void Записать(string имя, string текст = "ok") => File.WriteAllText(Path.Combine(папка, имя), текст);

    void Update()
    {
        try
        {
            if (Time.realtimeSinceStartup > срок) throw new TimeoutException("Сетевой тест");
            if (роль == "host") Хозяин();
            else Клиент();
        }
        catch (Exception ошибка)
        {
            Записать(роль + "-fail", ошибка.ToString());
            Application.Quit(1);
        }
    }

    void Хозяин()
    {
        if (шаг == 0 && Есть("client-request")) { момент = Time.realtimeSinceStartup + 2; шаг++; }
        else if (шаг == 1 && Time.realtimeSinceStartup >= момент)
        {
            if (счётчик.значение != 0) throw new Exception("Чужой клиент вызвал событие");
            объект.ВызватьУВсех(0);
            шаг++;
        }
        else if (шаг == 2 && счётчик.значение == 1 && Есть("client-reconnected"))
        {
            объект.ВызватьУВсех(0);
            шаг++;
        }
        else if (шаг == 3 && счётчик.значение == 2 && Есть("client-pass"))
        {
            Записать("host-pass");
            Application.Quit(0);
            шаг++;
        }
    }

    void Клиент()
    {
        if (шаг == 0 && сеть.оригинал.IsConnectedClient && объект != null && объект.оригинал.IsSpawned)
        {
            объект.ВызватьУВсех(0);
            Записать("client-request");
            шаг++;
        }
        else if (шаг == 1 && счётчик != null && счётчик.значение == 1)
        {
            сеть.Отключиться();
            момент = Time.realtimeSinceStartup + 1;
            шаг++;
        }
        else if (шаг == 2 && Time.realtimeSinceStartup >= момент && !сеть.оригинал.IsListening)
        {
            сеть.ПодключитьсяК("127.0.0.1");
            шаг++;
        }
        else if (шаг == 3 && сеть.оригинал.IsConnectedClient)
        {
            объект = FindAnyObjectByType<СетевойОбъект>();
            if (объект == null || !объект.оригинал.IsSpawned) return;
            счётчик = объект.GetComponent<Счётчик>();
            момент = (int)счётчик.значение;
            Записать("client-reconnected");
            шаг++;
        }
        else if (шаг == 4 && счётчик != null && (int)счётчик.значение == (int)момент + 1)
        {
            Записать("client-pass");
            Application.Quit(0);
            шаг++;
        }
    }
}

#if UNITY_EDITOR
public static class Stage010NetworkScene
{
    public static string Создать(string папка)
    {
        var сцена = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Камера", typeof(Camera));
        var сеть = new GameObject("Сеть").AddComponent<Сеть>();
        var объект = new GameObject("Сетевой объект").AddComponent<СетевойОбъект>();
        var счётчик = объект.gameObject.AddComponent<Счётчик>();
        объект.событияДляВсех.Add(new События
        {
            события = new List<Событие> { new Событие
            {
                объект = объект.gameObject, компонентЦели = счётчик, компонент = "Счётчик/ Прибавить ()"
            } }
        });
        var проба = new GameObject("Проверка сети").AddComponent<RunityStage010NetworkProbe>();
        проба.сеть = сеть;
        проба.объект = объект;
        проба.счётчик = счётчик;
        string путь = папка + "/Сетевая проверка.unity";
        if (!EditorSceneManager.SaveScene(сцена, путь)) throw new IOException("Не удалось сохранить сетевую сцену");
        return путь;
    }
}
#endif
