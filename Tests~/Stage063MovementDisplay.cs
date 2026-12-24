#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Stage063MovementDisplay
{
    static void Check(bool value, string message)
    {
        if (!value) throw new Exception("Stage063: " + message);
    }

    public static void Run()
    {
        var go = new GameObject("Stage063 movement");
        var other = new GameObject("Stage063 source");
        go.SetActive(false);
        other.SetActive(false);
        try
        {
            var movement = go.AddComponent<Передвижение3D>();
            var car = other.AddComponent<Машина>();
            var owner1 = go.AddComponent<Бег>();
            var owner2 = other.AddComponent<Бег>();
            movement.скорость = 5;
            movement.УстановитьДобавку(owner1, 2);
            movement.УстановитьДобавку(owner2, 3);
            Check(movement.скорость == 5 && movement.целеваяСкорость == 10, "independent modifiers");
            movement.скорость = 8;
            movement.УстановитьДобавку(owner1, 4);
            Check(movement.целеваяСкорость == 15, "base and modifier changes");
            movement.УдалитьДобавку(owner1);
            Check(movement.целеваяСкорость == 11, "remove only one modifier");
            movement.УдалитьДобавку(owner2);
            Check(movement.целеваяСкорость == 8, "remove remaining modifier");
            car.УстановитьДобавку(owner1, 5);
            float carBase = car.максимальнаяСкорость;
            Check(Mathf.Approximately(car.целеваяСкорость, carBase + 5), "car target");
            car.УдалитьДобавку(owner1);
            Check(Mathf.Approximately(car.целеваяСкорость, carBase), "car removal");

            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var input = typeof(Управление).GetField("_ускорениеУдерживается", BindingFlags.Static | BindingFlags.NonPublic);
            object savedInput = input.GetValue(null);
            var updateRun = typeof(Бег).GetMethod("Update", hidden);
            var disableRun = typeof(Бег).GetMethod("OnDisable", hidden);
            try
            {
                typeof(Бег).GetMethod("Awake", hidden).Invoke(owner1, null);
                input.SetValue(null, new Флажок(true));
                owner1.увеличениеСкорости = 0;
                updateRun.Invoke(owner1, null);
                Check((bool)typeof(Бег).GetField("бежит", hidden).GetValue(owner1), "zero bonus starts once");
                owner1.увеличениеСкорости = 3;
                updateRun.Invoke(owner1, null);
                Check(movement.целеваяСкорость == 11, "changed run bonus");
                movement.скорость = 9;
                Check(movement.целеваяСкорость == 12, "changed base while running");
                disableRun.Invoke(owner1, null);
                Check(movement.целеваяСкорость == 9, "disabled run releases modifier");
            }
            finally { input.SetValue(null, savedInput); }
            movement.скорость = 8;
            var display = go.AddComponent<ВыводЗначения>();
            display.НазначитьИсточник(movement, "скорость");
            display.формат = ФорматВыводаЗначения.Проценты;
            display.максимумПоУмолчанию = 16;
            var update = typeof(ВыводЗначения).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            void Refresh() => update.Invoke(display, null);
            Refresh();
            Check((string)display.выведено == "50%", "default maximum");
            display.второйИсточник.Назначить(movement, "скорость");
            Refresh();
            Check((string)display.выведено == "100%", "selected maximum");
            display.второйИсточник.Очистить();
            display.максимумПоУмолчанию = 0;
            Refresh();
            Check((string)display.выведено == (string)display.еслиНедоступно, "zero maximum");
            var signature = typeof(ИсточникЗначения).GetField("_сигнатура", BindingFlags.Instance | BindingFlags.NonPublic);
            signature.SetValue(display.второйИсточник, "broken");
            display.максимумПоУмолчанию = 16;
            Refresh();
            Check((string)display.выведено == (string)display.еслиНедоступно, "broken binding must not use default");
            display.второйИсточник.Очистить();
            display.формат = ФорматВыводаЗначения.ДваЗначения;
            Refresh();
            Check((string)display.выведено == "8 / 16", "default second value");
            Debug.Log("STAGE063 MOVEMENT DISPLAY PASS");
        }
        finally { Object.DestroyImmediate(go); Object.DestroyImmediate(other); }
    }
}
#endif
