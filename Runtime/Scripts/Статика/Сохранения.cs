using UnityEngine;

/// <summary>
/// Запоминает значения между запусками игры. Каждое значение хранится под своим названием
/// </summary>
public static class Сохранения
{
    /// <summary>
    /// Сохраняет целое число под указанным названием
    /// </summary>
    public static void СохранитьЧисло(Строка название, Число значение)
    {
        PlayerPrefs.SetInt(название, значение);
        ЗаписатьПозже();
    }
    /// <summary>
    /// Сохраняет дробное число под указанным названием
    /// </summary>
    public static void СохранитьДробное(Строка название, Дробное значение)
    {
        PlayerPrefs.SetFloat(название, значение);
        ЗаписатьПозже();
    }

    /// <summary>
    /// Сохраняет текст под указанным названием
    /// </summary>
    public static void СохранитьСтроку(Строка название, Строка значение)
    {
        PlayerPrefs.SetString(название, значение);
        ЗаписатьПозже();
    }

    /// <summary>
    /// Сохраняет "да" или "нет" под указанным названием
    /// </summary>
    public static void СохранитьФлажок(Строка название, Флажок значение)
    {
        PlayerPrefs.SetInt(название, значение ? 1 : 0);
        ЗаписатьПозже();
    }

    /// <summary>
    /// Загружает целое число. Если его не сохраняли, вернёт значение по умолчанию
    /// </summary>
    public static Число ЗагрузитьЧисло(Строка название, Число поУмолчанию = default) => PlayerPrefs.GetInt(название, поУмолчанию);

    /// <summary>
    /// Загружает дробное число. Если его не сохраняли, вернёт значение по умолчанию
    /// </summary>
    public static Дробное ЗагрузитьДробное(Строка название, Дробное поУмолчанию = default) => PlayerPrefs.GetFloat(название, поУмолчанию);

    /// <summary>
    /// Загружает текст. Если его не сохраняли, вернёт пустую строку
    /// </summary>
    public static Строка ЗагрузитьСтроку(Строка название) => PlayerPrefs.GetString(название, "");

    /// <summary>
    /// Загружает "да" или "нет". Если значение не сохраняли, вернёт "нет"
    /// </summary>
    public static Флажок ЗагрузитьФлажок(Строка название) => PlayerPrefs.GetInt(название, 0) == 1;

    /// <summary>
    /// Даёт "да", если значение с таким названием уже сохранено
    /// </summary>
    public static Флажок Есть(Строка название) => PlayerPrefs.HasKey(название);

    /// <summary>
    /// Удаляет одно сохранённое значение
    /// </summary>
    public static void Удалить(Строка название)
    {
        PlayerPrefs.DeleteKey(название);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Удаляет все сохранения игры
    /// </summary>
    public static void УдалитьВсё()
    {
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Сразу записывает все сохранения на диск. Обычно это не нужно: Runity записывает их сам
    /// </summary>
    public static void ЗаписатьНаДиск()
    {
        нужноЗаписать = false;
        следующаяЗапись = Time.unscaledTime + 2;
        PlayerPrefs.Save();
    }

    const string ПрефиксПрогресса = "Runity.Прогресс.Данные.";
    const string СписокПрогресса = "Runity.Прогресс.Ключи";
    const string ЗапретСтарогоПрогресса = "Runity.Прогресс.НеЧитатьСтарое";

    /// <summary>
    /// Ключ игрового прогресса. Значения по этому ключу сбрасываются при новой игре.
    /// Для настроек используйте обычные методы сохранения с собственным именем.
    /// </summary>
    public static string КлючПрогресса(Строка название)
    {
        if (string.IsNullOrWhiteSpace(название)) throw new System.ArgumentException("Укажите имя прогресса");
        string ключ = ПрефиксПрогресса + (string)название;
        var ключи = ПрочитатьКлючиПрогресса();
        if (ключи.Add(ключ))
        {
            var строки = new System.Collections.Generic.List<string>();
            foreach (string к in ключи)
                строки.Add(System.Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(к)));
            PlayerPrefs.SetString(СписокПрогресса, string.Join("\n", строки));
            ЗаписатьПозже();
        }
        return ключ;
    }

    static System.Collections.Generic.HashSet<string> ПрочитатьКлючиПрогресса()
    {
        var ключи = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
        foreach (string строка in PlayerPrefs.GetString(СписокПрогресса, "").Split('\n'))
        {
            if (строка.Length == 0) continue;
            try
            {
                string ключ = System.Text.Encoding.UTF8.GetString(System.Convert.FromBase64String(строка));
                if (ключ.StartsWith(ПрефиксПрогресса, System.StringComparison.Ordinal)) ключи.Add(ключ);
            }
            catch (System.FormatException) { }
        }
        return ключи;
    }

    internal static bool МожноЧитатьСтарыйПрогресс => PlayerPrefs.GetInt(ЗапретСтарогоПрогресса, 0) == 0;

    static void СброситьЗаписанныйПрогресс()
    {
        foreach (string ключ in ПрочитатьКлючиПрогресса()) PlayerPrefs.DeleteKey(ключ);
        PlayerPrefs.DeleteKey(СписокПрогресса);
        // Старые ключи могут принадлежать настройкам или другим компонентам. Оставляем их на месте.
        PlayerPrefs.SetInt(ЗапретСтарогоПрогресса, 1);
    }

    internal const string ПрефиксСлота = "Runity.Игра.";

    internal static void СброситьПрогрессНовойИгры(Строка слот, System.Collections.Generic.IEnumerable<string> ключиПрогресса)
    {
        СброситьЗаписанныйПрогресс();
        if (!string.IsNullOrWhiteSpace(слот))
            PlayerPrefs.DeleteKey(ПрефиксСлота + (string)слот);

        if (ключиПрогресса != null)
            foreach (string ключ in ключиПрогресса)
                if (!string.IsNullOrWhiteSpace(ключ) && !ключ.StartsWith(ПрефиксСлота, System.StringComparison.Ordinal))
                    PlayerPrefs.DeleteKey(ключ);

        Диалог.СброситьФлажки();
        ЗаписатьНаДиск();
    }

    static bool нужноЗаписать;
    static float следующаяЗапись;

    // Запись на диск медленная: если сохранять каждый кадр, игра тормозит. Поэтому значение запоминается сразу,
    // а на диск попадает не чаще раза в 2 секунды и обязательно - при сворачивании, смене сцены и выходе из игры
    internal static void ЗаписатьПозже()
    {
        if (!Application.isPlaying) { PlayerPrefs.Save(); return; }
        нужноЗаписать = true;
        if (сторож == null)
        {
            GameObject объект = new GameObject("Runity: сохранения") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(объект);
            сторож = объект.AddComponent<СторожСохранений>();
        }
    }

    static СторожСохранений сторож;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Сбросить()
    {
        нужноЗаписать = false;
        следующаяЗапись = 0;
        сторож = null;
    }

    internal static void ЗаписатьЕслиНужно(bool сейчас)
    {
        if (!нужноЗаписать || (!сейчас && Time.unscaledTime < следующаяЗапись)) return;
        ЗаписатьНаДиск();
    }

    [AddComponentMenu("")]
    internal class СторожСохранений : MonoBehaviour
    {
        void Awake() => UnityEngine.SceneManagement.SceneManager.sceneUnloaded += ПриВыгрузке;
        void OnDestroy()
        {
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= ПриВыгрузке;
            ЗаписатьЕслиНужно(true);
        }
        void ПриВыгрузке(UnityEngine.SceneManagement.Scene сцена) => ЗаписатьЕслиНужно(true);
        void LateUpdate() => ЗаписатьЕслиНужно(false);
        void OnApplicationPause(bool пауза) { if (пауза) ЗаписатьЕслиНужно(true); }
        void OnApplicationFocus(bool фокус) { if (!фокус) ЗаписатьЕслиНужно(true); }
        void OnApplicationQuit() => ЗаписатьЕслиНужно(true);
    }
}
