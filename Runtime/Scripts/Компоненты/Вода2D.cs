#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Зона с водой: лёгкие объекты всплывают, тяжёлые тонут, а течение может их сносить
/// </summary>
[RequireComponent(typeof(BuoyancyEffector2D))]
[AddComponentMenu("  Runity/Окружение/Вода 2D", 800)]
public class Вода2D : Эффектор2D
{
    protected override bool нуженНетвёрдыйКоллайдер => true;
    BuoyancyEffector2D вода => (BuoyancyEffector2D)оригинальныйКомпонент;

    /// <summary>
    /// На какой высоте поверхность воды, относительно центра объекта
    /// </summary>
    public Дробное уровеньПоверхности { get => вода.surfaceLevel; set => вода.surfaceLevel = value; }

    /// <summary>
    /// Плотность воды: чем больше, тем лучше всплывают объекты
    /// </summary>
    public Дробное плотность { get => вода.density; set => вода.density = value; }

    /// <summary>
    /// Сила течения
    /// </summary>
    public Дробное течение { get => вода.flowMagnitude; set => вода.flowMagnitude = value; }

    /// <summary>
    /// Куда направлено течение, в градусах: 0 - вправо, 180 - влево
    /// </summary>
    public Дробное уголТечения { get => вода.flowAngle; set => вода.flowAngle = value; }

    void OnDrawGizmosSelected()
    {
        float left = -1, right = 1;
        Collider2D shape = GetComponent<Collider2D>();
        if (shape != null)
        {
            Bounds bounds = shape.bounds;
            left = float.PositiveInfinity;
            right = float.NegativeInfinity;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                {
                    Vector3 corner = bounds.center + new Vector3(x * bounds.extents.x, y * bounds.extents.y, 0);
                    float localX = transform.InverseTransformPoint(corner).x;
                    left = Mathf.Min(left, localX);
                    right = Mathf.Max(right, localX);
                }
        }
        Matrix4x4 matrix = Gizmos.matrix;
        Color color = Gizmos.color;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.2f, 0.75f, 1, 1);
        Gizmos.DrawLine(new Vector3(left, уровеньПоверхности, 0), new Vector3(right, уровеньПоверхности, 0));
        Gizmos.matrix = matrix;
        Gizmos.color = color;
    }
}

#if UNITY_EDITOR
[CanEditMultipleObjects]
[CustomEditor(typeof(Вода2D))]
internal class Вода2DEditor : Эффектор2DEditor<Вода2D>
{
    protected override void Отрисовать()
    {

        ПроверитьКоллайдер();

        ОсновноеЕсли(true, nameof(Вода2D.плотность), nameof(Вода2D.течение), nameof(Вода2D.уголТечения));
        Синхрополе("Уровень поверхности (м)", x => x.уровеньПоверхности,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Синхрополе("Плотность", x => x.плотность,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Синхрополе("Течение", x => x.течение,
            (title, value) => EditorGUILayout.FloatField(title, value));

        Синхрополе("Угол течения", x => x.уголТечения,
            (title, value) => EditorGUILayout.Slider(title, value, 0, 360));

        ОбщиеНастройки();
    }
}
#endif
