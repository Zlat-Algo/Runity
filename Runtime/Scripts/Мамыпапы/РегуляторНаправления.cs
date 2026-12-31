#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Редактирование горизонтального направления в мировых координатах.</summary>
internal static class РегуляторНаправления
{
    public static Vector3 Поле(GUIContent подпись, Vector3 значение, float ширина, out bool изменено, System.Action<Rect> скорость = null)
    {
        изменено = false;
        var план = ПолитикаИнспектора.ПланСтроки(подпись, ширина, 150);
        float отступ = план.сверху ? план.высота + EditorGUIUtility.standardVerticalSpacing : 0;
        Rect область = EditorGUI.IndentedRect(EditorGUILayout.GetControlRect(false, 84 + отступ));
        if (план.сверху)
        {
            GUI.Label(new Rect(область.x, область.y, область.width, план.высота), подпись, EditorStyles.wordWrappedLabel);
            область.yMin += отступ;
        }
        else
        {
            GUI.Label(new Rect(область.x, область.y, план.колонка, EditorGUIUtility.singleLineHeight), подпись);
            область.xMin += план.колонка;
        }
        float размер = Mathf.Min(76, Mathf.Max(30, область.width * .48f));
        Rect круг = new Rect(область.x + 3, область.y + 3, размер, размер);
        Vector2 центр = круг.center;
        float радиус = размер * .42f;
        float угол = Mathf.Atan2(значение.x, значение.z) * Mathf.Rad2Deg;
        int id = GUIUtility.GetControlID(FocusType.Passive, круг);
        Event событие = Event.current;
        if (событие.type == EventType.MouseDown && событие.button == 0 && круг.Contains(событие.mousePosition) ||
            событие.type == EventType.MouseDrag && GUIUtility.hotControl == id)
        {
            Vector2 delta = событие.mousePosition - центр;
            if (delta.sqrMagnitude > 1)
            {
                угол = Mathf.Atan2(delta.x, -delta.y) * Mathf.Rad2Deg;
                изменено = true;
                GUI.changed = true;
            }
            GUIUtility.hotControl = id;
            событие.Use();
        }
        else if (событие.type == EventType.MouseUp && GUIUtility.hotControl == id)
        {
            GUIUtility.hotControl = 0;
            событие.Use();
        }
        Rect число = new Rect(круг.xMax + 22, область.y + 15, Mathf.Max(24, область.xMax - круг.xMax - 24), 18);
        EditorGUI.BeginChangeCheck();
        float введено = EditorGUI.FloatField(число, угол < 0 ? угол + 360 : угол);
        if (EditorGUI.EndChangeCheck()) { угол = введено; изменено = true; GUI.changed = true; }
        if (Event.current.type == EventType.Repaint)
        {
            Handles.BeginGUI();
            Color цвет = Handles.color;
            Handles.color = EditorGUIUtility.isProSkin ? Color.gray : Color.gray;
            Handles.DrawWireDisc(центр, Vector3.forward, радиус);
            Handles.DrawLine(центр + Vector2.left * радиус, центр + Vector2.right * радиус);
            Handles.DrawLine(центр + Vector2.up * радиус, центр + Vector2.down * радиус);
            Vector2 d = new Vector2(Mathf.Sin(угол * Mathf.Deg2Rad), -Mathf.Cos(угол * Mathf.Deg2Rad));
            Vector2 конец = центр + d * радиус * .85f;
            Vector2 бок = new Vector2(-d.y, d.x);
            Handles.color = new Color(.2f, .65f, .95f);
            Handles.DrawAAPolyLine(3, (Vector3)центр, (Vector3)конец);
            Handles.DrawAAPolyLine(3, (Vector3)(конец - d * 8 + бок * 5), (Vector3)конец, (Vector3)(конец - d * 8 - бок * 5));
            Handles.color = цвет;
            Handles.EndGUI();
            GUI.Label(new Rect(центр.x - 12, круг.y - 2, 28, 16), "+Z", EditorStyles.miniLabel);
            GUI.Label(new Rect(круг.xMax - 8, центр.y - 8, 24, 16), "+X", EditorStyles.miniLabel);
        }
        GUI.Label(new Rect(число.x, число.yMax + 2, число.width, 18),
            new GUIContent("Угол", "Угол поворота в градусах."), EditorStyles.miniLabel);
        скорость?.Invoke(new Rect(число.x, число.y + 38, число.width, 18));
        if (!изменено) return значение;
        float длина = new Vector2(значение.x, значение.z).magnitude;
        if (длина < .0001f) длина = 1;
        return new Vector3(Mathf.Sin(угол * Mathf.Deg2Rad) * длина, значение.y, Mathf.Cos(угол * Mathf.Deg2Rad) * длина);
    }
}
#endif
