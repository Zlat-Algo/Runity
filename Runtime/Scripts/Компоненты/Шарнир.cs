#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Соединяет объекты так, что они вращаются вокруг одной оси: дверь, маятник, колесо
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(HingeJoint))]
[AddComponentMenu("  Runity/Физика/Соединения/Шарнир 3D", 514)]
public class Шарнир : Соединение3D
{
    HingeJoint шарнир => (HingeJoint)оригинальныйКомпонент;

    /// <summary>
    /// Вокруг какой оси вращается объект. Для двери это (0, 1, 0)
    /// </summary>
    public Направление3D ось { get => шарнир.axis; set => шарнир.axis = value; }

    /// <summary>
    /// Если "да", то шарнир сам крутится, как колесо машины
    /// </summary>
    public Флажок мотор { get => шарнир.useMotor; set => шарнир.useMotor = value; }

    /// <summary>
    /// Скорость вращения мотора в градусах в секунду
    /// </summary>
    public Дробное скоростьМотора
    {
        get => шарнир.motor.targetVelocity;
        set { JointMotor м = шарнир.motor; м.targetVelocity = value; шарнир.motor = м; }
    }

    /// <summary>
    /// Насколько сильный мотор: чем больше, тем тяжелее груз он может крутить
    /// </summary>
    public Дробное силаМотора
    {
        get => шарнир.motor.force;
        set { JointMotor м = шарнир.motor; м.force = value; шарнир.motor = м; }
    }

    /// <summary>
    /// Если "да", то поворот ограничен минимальным и максимальным углом. Подходит для дверей
    /// </summary>
    public Флажок ограничитьУгол { get => шарнир.useLimits; set => шарнир.useLimits = value; }

    /// <summary>
    /// На сколько градусов можно повернуть в одну сторону
    /// </summary>
    public Дробное минимальныйУгол
    {
        get => шарнир.limits.min;
        set { JointLimits п = шарнир.limits; п.min = value; шарнир.limits = п; }
    }

    /// <summary>
    /// На сколько градусов можно повернуть в другую сторону
    /// </summary>
    public Дробное максимальныйУгол
    {
        get => шарнир.limits.max;
        set { JointLimits п = шарнир.limits; п.max = value; шарнир.limits = п; }
    }

    /// <summary>
    /// Текущий угол поворота шарнира
    /// </summary>
    public Дробное текущийУгол => шарнир.angle;
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Шарнир))]
internal class ШарнирEditor : Соединение3DEditor<Шарнир>
{
    protected override void Отрисовать()
    {

        ОсновноеЕсли(ЕстьВыбранный(x => (float)x.прочность > 0), nameof(Шарнир.прочность));
        ОбщиеНастройки();

        Синхрополе("Ось", x => x.ось,
            (title, value) => EditorGUILayout.Vector3Field(title, value));

        Пробел();

        ОсновноеЕсли(true, nameof(Шарнир.мотор), nameof(Шарнир.ограничитьУгол));
        Синхрополе("Мотор", x => x.мотор,
            (title, value) => EditorGUILayout.Toggle(title, value));

        ОсновноеЕсли(ЕстьВыбранный(x => x.мотор), nameof(Шарнир.скоростьМотора), nameof(Шарнир.силаМотора));
        if (ЕстьВыбранный(x => x.мотор))
        {
            СинхрополеДля(x => x.мотор, "Скорость мотора (°/с)", x => x.скоростьМотора,
                (title, value) => EditorGUILayout.FloatField(title, value));

            СинхрополеДля(x => x.мотор, "Момент мотора (Н·м)", x => x.силаМотора,
                (title, value) => EditorGUILayout.FloatField(title, value));
        }

        Синхрополе("Ограничить угол", x => x.ограничитьУгол,
            (title, value) => EditorGUILayout.Toggle(title, value));

        ОсновноеЕсли(ЕстьВыбранный(x => x.ограничитьУгол), nameof(Шарнир.минимальныйУгол), nameof(Шарнир.максимальныйУгол));
        if (ЕстьВыбранный(x => x.ограничитьУгол))
        {
            СинхрополеДля(x => x.ограничитьУгол, "Минимальный угол (°)", x => x.минимальныйУгол,
                (title, value) => EditorGUILayout.FloatField(title, value));

            СинхрополеДля(x => x.ограничитьУгол, "Максимальный угол (°)", x => x.максимальныйУгол,
                (title, value) => EditorGUILayout.FloatField(title, value));
        }

        if (ЕстьВыбранный(x => x.ограничитьУгол && (float)x.минимальныйУгол > (float)x.максимальныйУгол))
            Текст("Минимальный угол превышает максимальный. Исправьте границы ограничения.", MessageType.Warning);

        if (Application.isPlaying && targets.Length == 1 && компонент.оригинал is HingeJoint шарнир)
            EditorGUILayout.LabelField("Текущий угол", шарнир.angle.ToString("0.##") + "°");

        Пробел();

        ОбщиеСобытия();
    }
}
#endif
