#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Как вращается объект
/// </summary>
public enum РежимВращения { Постоянно, НаУгол }

/// <summary>
/// Вращает объект в 2D или 3D: постоянно с заданной скоростью или плавно на нужный угол с повторами
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Движение/Вращение", 2)]
public class Вращение : ПлавноеИзменение
{
    [SerializeField] РежимВращения _режим;
    /// <summary>
    /// Постоянно - крутится без остановки. На угол - плавно поворачивается на указанный угол и может повторять это
    /// </summary>
    public РежимВращения режим { get => _режим; set => _режим = value; }

    [SerializeField] Флажок _режим2D = да;
    /// <summary>
    /// "Да" для 2D-игр: объект крутится вокруг оси Z, как стрелка часов
    /// </summary>
    public Флажок режим2D { get => _режим2D; set => _режим2D = value; }

    // Новый компонент сам выбирает 2D или 3D по объекту, на который его положили
    void Reset() => _режим2D = ПоискОбъектов.ПохожеНа2D(gameObject);

    [SerializeField] float _скорость = 45;
    /// <summary>
    /// Сколько градусов в секунду проходит объект в 2D. Отрицательная скорость крутит по часовой стрелке
    /// </summary>
    public float скорость { get => _скорость; set => _скорость = value; }

    [SerializeField] Направление3D _скорость3D = new Vector3(0, 90, 0);
    /// <summary>
    /// Сколько градусов в секунду объект проходит вокруг каждой оси в 3D
    /// </summary>
    public Направление3D скорость3D { get => _скорость3D; set => _скорость3D = value; }

    [SerializeField] float _угол = 90;
    /// <summary>
    /// На сколько градусов повернуться в 2D в режиме «На угол»
    /// </summary>
    public float угол { get => _угол; set => _угол = value; }

    [SerializeField] Направление3D _углы3D = new Vector3(0, 90, 0);
    /// <summary>
    /// На сколько градусов повернуться вокруг каждой оси в 3D в режиме «На угол»
    /// </summary>
    public Направление3D углы3D { get => _углы3D; set => _углы3D = value; }

    [SerializeField] Флажок _вокругСвоихОсей = да;
    /// <summary>
    /// Если "да", то объект крутится вокруг своих осей, наклоняясь вместе с ними. Если "нет", то вокруг осей мира
    /// </summary>
    public Флажок вокругСвоихОсей { get => _вокругСвоихОсей; set => _вокругСвоихОсей = value; }

    Quaternion начало;

    Vector3 углы => режим2D ? new Vector3(0, 0, угол) : (Vector3)углы3D;

    protected override bool бесконечное => режим == РежимВращения.Постоянно;

    protected override void ШагБесконечного(float секунд)
    {
        Vector3 шаг = режим2D ? new Vector3(0, 0, скорость) : (Vector3)скорость3D;
        transform.Rotate(шаг * секунд, вокругСвоихОсей ? Space.Self : Space.World);
    }

    protected override void ЗапомнитьНачало() => начало = transform.localRotation;

    protected override void Применить(float доля)
    {
        Quaternion поворот = Quaternion.Euler(углы * доля);
        transform.localRotation = вокругСвоихОсей ? начало * поворот : поворот * начало;
    }

    protected override void ПеренестиНачалоВКонец()
    {
        Quaternion поворот = Quaternion.Euler(углы);
        начало = вокругСвоихОсей ? начало * поворот : поворот * начало;
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Вращение))]
internal class ВращениеEditor : ПлавноеИзменениеEditor<Вращение>
{
    protected override void Отрисовать()
    {

        Поле("Режим", x => x.режим,
            (title, value) => (РежимВращения)ПолитикаИнспектора.ВыборЗначения(title, value));

        Поле("Режим 2D", x => x.режим2D,
            (title, value) => EditorGUILayout.Toggle(title, value));

        if (ЕстьВыбранный(x => x.режим == РежимВращения.Постоянно))
            Текст("Постоянное вращение использует скорость. Повторы и завершение относятся к повороту на угол.");
        bool поУглу = ЕстьВыбранный(x => x.режим != РежимВращения.Постоянно);
        if (ЕстьВыбранный(x => x.режим == РежимВращения.Постоянно && x.режим2D))
            ПолеДля(x => x.режим == РежимВращения.Постоянно && x.режим2D, "Скорость (°/с)", x => x.скорость, (title, value) => EditorGUILayout.FloatField(title, value));
        if (ЕстьВыбранный(x => x.режим == РежимВращения.Постоянно && !x.режим2D))
            ПолеДля(x => x.режим == РежимВращения.Постоянно && !x.режим2D, "Скорость по осям (°/с)", x => x.скорость3D, (title, value) => EditorGUILayout.Vector3Field(title, value));
        if (ЕстьВыбранный(x => x.режим != РежимВращения.Постоянно && x.режим2D))
            ПолеДля(x => x.режим != РежимВращения.Постоянно && x.режим2D, "Угол (°)", x => x.угол, (title, value) => EditorGUILayout.FloatField(title, value));
        if (ЕстьВыбранный(x => x.режим != РежимВращения.Постоянно && !x.режим2D))
            ПолеДля(x => x.режим != РежимВращения.Постоянно && !x.режим2D, "Углы по осям (°)", x => x.углы3D, (title, value) => EditorGUILayout.Vector3Field(title, value));
        ОсновноеЕсли(ЕстьВыбранный(x => !x.режим2D), nameof(Вращение.вокругСвоихОсей));
        if (ЕстьВыбранный(x => !x.режим2D))
            ПолеДля(x => !x.режим2D, "Вокруг своих осей", x => x.вокругСвоихОсей,
                (title, value) => EditorGUILayout.Toggle(title, value));
        Отметить(nameof(Вращение.скорость), nameof(Вращение.скорость3D), nameof(Вращение.угол),
            nameof(Вращение.углы3D), nameof(Вращение.вокругСвоихОсей));

        Пробел();

        if (поУглу) ДляВыбранных(x => x.режим != РежимВращения.Постоянно, () => ОбщиеНастройки(false));
        ОбщиеНастройкиЗапуска();

        Пробел();

        КнопкиЗапуска();
        ОбщиеСобытия();
    }
}
#endif
