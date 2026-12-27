#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Физический объём в форме капсулы. Лучше всего подходит для персонажей
/// </summary>
[RequireComponent(typeof(CapsuleCollider))]
[AddComponentMenu("  Runity/Физика/Коллайдеры 3D/Капсула", 509)]
public class КоллайдерКапсула : Коллайдер3D
{
    CapsuleCollider капсула => (CapsuleCollider)оригинальныйКомпонент;

    /// <summary>
    /// Радиус капсулы
    /// </summary>
    public Дробное радиус { get => капсула.radius; set => капсула.radius = value; }

    /// <summary>
    /// Полная высота капсулы
    /// </summary>
    public Дробное высота { get => капсула.height; set => капсула.height = value; }

    /// <summary>Ось, вдоль которой вытянута капсула. 0 — X, 1 — Y, 2 — Z.</summary>
    public int ось { get => капсула.direction; set => капсула.direction = Mathf.Clamp(value, 0, 2); }

    /// <summary>
    /// Смещение капсулы относительно объекта
    /// </summary>
    public Направление3D центр { get => капсула.center; set => капсула.center = value; }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(КоллайдерКапсула))]
internal class КоллайдерКапсулаEditor : ИнспекторКоллайдера3D<КоллайдерКапсула>
{
    protected override void Отрисовать()
    {
        ОсновноеЕсли(true, nameof(КоллайдерКапсула.центр));

        Синхрополе("Твёрдый", x => x.твёрдый,
            (title, value) => EditorGUILayout.Toggle(title, value));

        // Отскок и трение можно задать прямо здесь, без физического материала
        Поле("Отскок", x => x.упругость, (title, value) => EditorGUILayout.FloatField(title, value));
        Поле("Трение", x => x.трение, (title, value) => EditorGUILayout.FloatField(title, value));

        Пробел();

        Синхрополе("Радиус", x => x.радиус,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Синхрополе("Высота", x => x.высота,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Синхрополе("Ось капсулы", x => x.ось, (title, value) =>
            EditorGUILayout.Popup(title, value, new[] { "X — вбок", "Y — вверх", "Z — вперёд" }));

        Синхрополе("Центр (м)", x => x.центр,
            (title, value) => EditorGUILayout.Vector3Field(title, value));
    }
}
#endif
