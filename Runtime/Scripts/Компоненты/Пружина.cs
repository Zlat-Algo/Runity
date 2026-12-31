#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Соединяет объекты пружиной: она растягивается и тянет их обратно
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpringJoint))]
[AddComponentMenu("  Runity/Физика/Соединения/Пружина 3D", 512)]
public class Пружина : Соединение3D
{
    SpringJoint пружина => (SpringJoint)оригинальныйКомпонент;

    /// <summary>
    /// Насколько тугая пружина: чем больше, тем сильнее она тянет
    /// </summary>
    public Дробное жёсткость { get => пружина.spring; set => пружина.spring = value; }

    /// <summary>
    /// Насколько быстро успокаиваются колебания
    /// </summary>
    public Дробное затухание { get => пружина.damper; set => пружина.damper = value; }

    /// <summary>
    /// До какой длины пружина может сжаться, не сопротивляясь
    /// </summary>
    public Дробное минимальнаяДлина { get => пружина.minDistance; set => пружина.minDistance = value; }

    /// <summary>
    /// До какой длины пружина может растянуться, не сопротивляясь
    /// </summary>
    public Дробное максимальнаяДлина { get => пружина.maxDistance; set => пружина.maxDistance = value; }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Пружина))]
internal class ПружинаEditor : Соединение3DEditor<Пружина>
{
    protected override void Отрисовать()
    {

        ОсновноеЕсли(ЕстьВыбранный(x => (float)x.прочность > 0), nameof(Пружина.прочность));
        ОбщиеНастройки();

        Пробел();

        Синхрополе("Жёсткость (Н/м)", x => x.жёсткость,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Синхрополе("Демпфирование", x => x.затухание,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Текст("В пределах диапазона длин пружина не тянет тела друг к другу.");
        Синхрополе("Минимальная длина (м)", x => x.минимальнаяДлина,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Синхрополе("Максимальная длина (м)", x => x.максимальнаяДлина,
            (title, value) => EditorGUILayout.FloatField(title, value));

        if (ЕстьВыбранный(x => (float)x.максимальнаяДлина < (float)x.минимальнаяДлина))
            Текст("Максимальная длина меньше минимальной. Проверьте границы пружины.", MessageType.Warning);

        Пробел();

        ОбщиеСобытия();
    }
}
#endif
