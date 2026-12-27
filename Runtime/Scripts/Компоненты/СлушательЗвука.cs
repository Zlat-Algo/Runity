#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// "Уши" игрока: объёмные звуки слышны так, как их слышал бы этот объект. Обычно висит на камере
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioListener))]
[AddComponentMenu("  Runity/Звук/Слушатель звука", 1001)]
public class СлушательЗвука : RunityComponent
{
    void Awake() => оригинальныйКомпонент = GetComponent<AudioListener>();
    void OnValidate() => Awake();
    /// <summary>
    /// Оригинальный компонент Unity
    /// </summary>
    public AudioListener оригинал => (AudioListener)оригинальныйКомпонент;

    /// <summary>
    /// Громкость всей игры: от 0 до 1
    /// </summary>
    public static Дробное громкостьИгры
    {
        get => AudioListener.volume;
        set => AudioListener.volume = Mathf.Clamp01(value);
    }

    /// <summary>
    /// Пока "да", все звуки игры стоят на паузе
    /// </summary>
    public static Флажок звукНаПаузе
    {
        get => AudioListener.pause;
        set => AudioListener.pause = value;
    }

    /// <summary>
    /// Меняет громкость всей игры. Удобно подключать к Слайдеру
    /// </summary>
    public void УстановитьГромкость(Дробное громкость) => громкостьИгры = громкость;

    /// <summary>
    /// Выключает звук, если он был, и включает, если его не было
    /// </summary>
    public void ПереключитьЗвук() => громкостьИгры = громкостьИгры > 0 ? 0 : 1;
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(СлушательЗвука))]
internal class СлушательЗвукаEditor : RunityEditor<СлушательЗвука>
{
    double проверено;
    int слушателей;

    protected override void Отрисовать()
    {
        if (EditorApplication.timeSinceStartup >= проверено)
        {
            слушателей = Object.FindObjectsByType<AudioListener>().Length;
            проверено = EditorApplication.timeSinceStartup + 1;
        }
        Текст("Громкость и пауза действуют на весь звук игры. Обычно активен один слушатель.", MessageType.Info);
        if (слушателей > 1)
            Текст("На сцене несколько активных слушателей звука. Оставьте одного.", MessageType.Warning);

        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            float громкость = СлушательЗвука.громкостьИгры;
            EditorGUI.BeginChangeCheck();
            громкость = EditorGUILayout.Slider("Громкость игры", громкость, 0, 1);
            bool пауза = СлушательЗвука.звукНаПаузе;
            пауза = EditorGUILayout.Toggle("Пауза звука", пауза);
            if (EditorGUI.EndChangeCheck())
            {
                СлушательЗвука.громкостьИгры = громкость;
                СлушательЗвука.звукНаПаузе = пауза;
            }
        }
        if (!Application.isPlaying) Текст("Глобальные значения меняются во время игры. Для сохранения пользовательской громкости используйте настройки игры.", MessageType.Info);
    }
}
#endif
