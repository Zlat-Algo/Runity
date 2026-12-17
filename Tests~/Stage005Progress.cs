using System;
using System.Collections.Generic;
using UnityEngine;

static class Stage005Progress
{
    static void Main()
    {
        PlayerPrefs.Seed("Runity.Игра.Первая", "старый JSON");
        PlayerPrefs.Seed("Runity.Игра.Вторая", "другой старый JSON");
        PlayerPrefs.Seed("Runity.Игра.", "безымянный слот");
        PlayerPrefs.Seed("монеты", 5);
        PlayerPrefs.Seed("громкость", 0.4f);
        PlayerPrefs.Seed("раскладка", "своя");
        PlayerPrefs.Seed("графика", "высокая");
        PlayerPrefs.Seed("рекорд", 100);
        PlayerPrefs.Seed("сторонний.ключ", "сторонние данные");
        DialogFlag();

        Сохранения.СброситьПрогрессНовойИгры(default, null);
        Check(PlayerPrefs.GetString("Runity.Игра.Первая") == "старый JSON" &&
            PlayerPrefs.GetString("Runity.Игра.") == "безымянный слот" &&
            PlayerPrefs.GetInt("монеты") == 5 && !PlayerPrefs.HasKey("Runity.Флажок.тест"), "Пустая настройка сохраняет слоты и произвольный прогресс");

        DialogFlag();
        string[] ключи = { "монеты", "монеты", "Runity.Игра.Вторая", null, "" };
        Сохранения.СброситьПрогрессНовойИгры("Первая", ключи);
        Сохранения.СброситьПрогрессНовойИгры("Первая", ключи);

        Check(!PlayerPrefs.HasKey("Runity.Игра.Первая") && !PlayerPrefs.HasKey("монеты") &&
            !PlayerPrefs.HasKey("Runity.Флажок.тест"), "Повторный сброс изменяет только выбранный прогресс");
        Check(PlayerPrefs.GetString("Runity.Игра.Вторая") == "другой старый JSON" &&
            PlayerPrefs.GetString("Runity.Игра.") == "безымянный слот", "Другие слоты сохраняются байт в байт");
        Check(PlayerPrefs.GetFloat("громкость") == 0.4f && PlayerPrefs.GetString("раскладка") == "своя" &&
            PlayerPrefs.GetString("графика") == "высокая" && PlayerPrefs.GetInt("рекорд") == 100 &&
            PlayerPrefs.GetString("сторонний.ключ") == "сторонние данные", "Настройки, рекорд и сторонний ключ сохраняются");
        Check(PlayerPrefs.Saves == 3 && PlayerPrefs.FullResets == 0, "Адресный сброс записывается без DeleteAll");
        string прогресс = Сохранения.КлючПрогресса("Монеты\nна уровне");
        string другой = Сохранения.КлючПрогресса("Задания");
        PlayerPrefs.SetInt(прогресс, 17);
        PlayerPrefs.SetInt(другой, 3);
        Check(Сохранения.КлючПрогресса("Монеты\nна уровне") == прогресс,
            "Ключи прогресса стабильны до сброса");
        // Даже повреждённый список не должен удалить чужой ключ.
        string список = PlayerPrefs.GetString("Runity.Прогресс.Ключи");
        PlayerPrefs.SetString("Runity.Прогресс.Ключи", список + "\n" +
            Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("громкость")) + "\n%%%");
        Сохранения.СброситьПрогрессНовойИгры(default, null);
        Check(!PlayerPrefs.HasKey(прогресс) && !PlayerPrefs.HasKey(другой), "Новый прогресс сбрасывается автоматически");
        Check(!Сохранения.МожноЧитатьСтарыйПрогресс && PlayerPrefs.GetFloat("громкость") == 0.4f &&
            PlayerPrefs.GetString("сторонний.ключ") == "сторонние данные", "Старые ключи и настройки защищены");
        Check(PlayerPrefs.GetString("Runity.Игра.Вторая") == "другой старый JSON", "Сброс прогресса не удаляет слоты");
        Сохранения.УдалитьВсё();
        Check(PlayerPrefs.FullResets == 1 && !PlayerPrefs.HasKey("сторонний.ключ"), "Явный полный сброс остаётся доступен");
    }

    static void DialogFlag() => PlayerPrefs.Seed("Runity.Флажок.тест", 1);

    static void Check(bool success, string scenario)
    {
        if (!success) throw new Exception(scenario);
        Console.WriteLine("PASS " + scenario);
    }
}

public readonly struct Строка
{
    readonly string value;
    Строка(string value) => this.value = value;
    public static implicit operator Строка(string value) => new Строка(value);
    public static implicit operator string(Строка value) => value.value;
}

public readonly struct Число
{
    readonly int value;
    Число(int value) => this.value = value;
    public static implicit operator Число(int value) => new Число(value);
    public static implicit operator int(Число value) => value.value;
}

public readonly struct Дробное
{
    readonly float value;
    Дробное(float value) => this.value = value;
    public static implicit operator Дробное(float value) => new Дробное(value);
    public static implicit operator float(Дробное value) => value.value;
}

public readonly struct Флажок
{
    readonly bool value;
    Флажок(bool value) => this.value = value;
    public static implicit operator Флажок(bool value) => new Флажок(value);
    public static implicit operator bool(Флажок value) => value.value;
}

static class Диалог
{
    public static void СброситьФлажки() => PlayerPrefs.DeleteKey("Runity.Флажок.тест");
}

namespace UnityEngine
{
    public class Object
    {
        public static void DontDestroyOnLoad(Object value) { }
    }

    public class MonoBehaviour : Object { }
    public enum HideFlags { HideInHierarchy }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public static class Application { public static bool isPlaying => false; }
    public static class Time { public static float unscaledTime => 0; }

    public class GameObject : Object
    {
        public GameObject(string name) { }
        public HideFlags hideFlags { get; set; }
        public T AddComponent<T>() where T : new() => new T();
    }

    public class AddComponentMenu : Attribute
    {
        public AddComponentMenu(string name) { }
    }

    public class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) { }
    }

    public static class PlayerPrefs
    {
        static readonly Dictionary<string, object> values = new Dictionary<string, object>();
        public static int Saves { get; private set; }
        public static int FullResets { get; private set; }

        public static void Seed(string key, object value) => values[key] = value;
        public static bool HasKey(string key) => values.ContainsKey(key);
        public static void SetInt(string key, int value) => Seed(key, value);
        public static void SetFloat(string key, float value) => Seed(key, value);
        public static void SetString(string key, string value) => Seed(key, value);
        public static int GetInt(string key, int fallback = 0) => Read(key, fallback);
        public static float GetFloat(string key, float fallback = 0) => Read(key, fallback);
        public static string GetString(string key, string fallback = "") => Read(key, fallback);
        static T Read<T>(string key, T fallback) => values.TryGetValue(key, out var stored) && stored is T value ? value : fallback;
        public static void DeleteKey(string key) => values.Remove(key);
        public static void DeleteAll() { values.Clear(); FullResets++; }
        public static void Save() => Saves++;
    }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene { }

    public static class SceneManager
    {
        public static event Action<Scene> sceneUnloaded { add { } remove { } }
    }
}
