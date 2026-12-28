#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Объект следует за курсором мыши
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("  Runity/Управление/Курсор", 1203)]
public class Курсор : RunityComponent
{
    protected override void OnEnable() { }
    protected override void OnDisable() { }

    /// <summary>
    /// Двигается ли объект за курсором влево и вправо
    /// </summary>
    [SerializeField] Флажок _следуетПоОсиX = да;
    public Флажок следуетПоОсиX { get => _следуетПоОсиX; set => _следуетПоОсиX = value; }

    /// <summary>
    /// Двигается ли объект за курсором вверх и вниз
    /// </summary>
    [SerializeField] Флажок _следуетПоОсиY = да;
    public Флажок следуетПоОсиY { get => _следуетПоОсиY; set => _следуетПоОсиY = value; }

    /*[SerializeField] Дробное _скорость;
    public Дробное скорость { get => _скорость; set => _скорость = value; }*/

    private void Update()
    {
        if (следуетПоОсиX)
        {
            весьОбъект.трансформация.позицияX = Мышка.позицияВМире2D.x;
        }
        if (следуетПоОсиY)
        {
            весьОбъект.трансформация.позицияY = Мышка.позицияВМире2D.y;
        }
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Курсор))]
internal class КурсорEditor : RunityEditor<Курсор>
{
    protected override void Отрисовать()
    {
        Текст("Объект следует за позицией мыши в мире. Видимость системного курсора настраивается отдельно.", MessageType.Info);
        EditorGUILayout.LabelField("Оси следования", EditorStyles.boldLabel);
        Поле("Следует по оси X", x => x.следуетПоОсиX,
            (title, value) => EditorGUILayout.Toggle(title, value));

        Поле("Следует по оси Y", x => x.следуетПоОсиY,
            (title, value) => EditorGUILayout.Toggle(title, value));
    }
}
#endif
