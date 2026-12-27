#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Намертво скрепляет два физических объекта, но позволяет соединению порваться от сильного удара
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(FixedJoint))]
[AddComponentMenu("  Runity/Физика/Соединения/Жёсткое соединение 3D", 516)]
public class ЖёсткоеСоединение : Соединение3D
{
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(ЖёсткоеСоединение))]
internal class ЖёсткоеСоединениеEditor : Соединение3DEditor<ЖёсткоеСоединение>
{
    protected override void Отрисовать()
    {

        ОсновноеЕсли(true, nameof(ЖёсткоеСоединение.прочность));
        ОбщиеНастройки();

        Пробел();

        ОбщиеСобытия();
    }
}
#endif
