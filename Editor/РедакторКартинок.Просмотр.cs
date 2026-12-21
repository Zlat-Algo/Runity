#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public partial class РедакторКартинок
{
    bool предпросмотрИграет, повторПросмотра, вписатьПросмотр = true;
    int кадрПредпросмотра = -1, последнийКадрРедактирования = -1;
    double следующийКадрПросмотра;
    float масштабПросмотра = 1;
    Vector2 сдвигПросмотра;
    Texture2D текстураПросмотра;
    long ревизияПросмотра = long.MinValue;
    int показанныйКадр = -1;
    object проектПросмотра;
    РежимРедактораИзображений режимПросмотра;
    bool высотаПросмотра;

    void ОсвободитьПросмотр()
    {
        if (текстураПросмотра != null) DestroyImmediate(текстураПросмотра);
        текстураПросмотра = null; ревизияПросмотра = long.MinValue;
    }
    void ПереключитьПросмотр()
    {
        if (кадрыПроекта.Count == 0) return;
        предпросмотрИграет = !предпросмотрИграет;
        if (предпросмотрИграет)
        {
            кадрПредпросмотра = Mathf.Clamp(кадр, 0, кадрыПроекта.Count - 1);
            следующийКадрПросмотра = EditorApplication.timeSinceStartup + ВремяКадраПроекта(кадрПредпросмотра);
        }
        else кадрПредпросмотра = -1;
        Repaint();
    }
    void ОбновитьПросмотрНезависимо()
    {
        if (!предпросмотрИграет) return;
        if (!показыватьПредпросмотр || кадрыПроекта.Count == 0 || кадрПредпросмотра >= кадрыПроекта.Count)
        { предпросмотрИграет = false; кадрПредпросмотра = -1; return; }
        double now = EditorApplication.timeSinceStartup;
        if (now < следующийКадрПросмотра) return;
        // После задержки редактора ограничиваем догоняющий цикл одним полным проходом.
        int steps = 0;
        do
        {
            кадрПредпросмотра = (кадрПредпросмотра + 1) % кадрыПроекта.Count;
            следующийКадрПросмотра += ВремяКадраПроекта(кадрПредпросмотра);
        } while (следующийКадрПросмотра <= now && ++steps < кадрыПроекта.Count);
        if (следующийКадрПросмотра <= now) следующийКадрПросмотра = now + ВремяКадраПроекта(кадрПредпросмотра);
        Repaint();
    }
    Texture2D ОбновитьТекстуруПросмотра(int frame)
    {
        if (текстураПросмотра == null || текстураПросмотра.width != ш || текстураПросмотра.height != в)
        {
            ОсвободитьПросмотр();
            текстураПросмотра = new Texture2D(ш, в, TextureFormat.RGBA32, false)
                { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        }
        if (ревизияПросмотра != ревизия || показанныйКадр != frame || проектПросмотра != слои ||
            режимПросмотра != режимКартинки || высотаПросмотра != просмотрНормалейИзВысот)
        {
            текстураПросмотра.SetPixels32(ПикселиДляЭкспорта(frame));
            текстураПросмотра.Apply(false);
            ревизияПросмотра = ревизия; показанныйКадр = frame; проектПросмотра = слои;
            режимПросмотра = режимКартинки; высотаПросмотра = просмотрНормалейИзВысот;
        }
        return текстураПросмотра;
    }
    void ПанельПредпросмотра(Rect r)
    {
        if (пиксели == null || кадрыПроекта.Count == 0 || r.height < 45) return;
        if (последнийКадрРедактирования != кадр)
        { последнийКадрРедактирования = кадр; if (!предпросмотрИграет) кадрПредпросмотра = -1; }
        int frame = предпросмотрИграет && кадрПредпросмотра >= 0 ? Mathf.Clamp(кадрПредпросмотра, 0, кадрыПроекта.Count - 1) : кадр;
        Rect row = new Rect(r.x + 4, r.y + 3, r.width - 8, 21);
        if (GUI.Button(СледующийЭлемент(ref row, 29), new GUIContent(предпросмотрИграет ? "Ⅱ" : "▶", "Воспроизвести или остановить предпросмотр"), EditorStyles.miniButton))
            ПереключитьПросмотр();
        if (GUI.Button(СледующийЭлемент(ref row, 55), new GUIContent("Вписать", "Вписать изображение в предпросмотр"), EditorStyles.miniButton))
        { вписатьПросмотр = true; сдвигПросмотра = Vector2.zero; СохранитьРабочееМесто(); }
        if (GUI.Button(СледующийЭлемент(ref row, 34), new GUIContent("1:1", "Масштаб предпросмотра 100%"), EditorStyles.miniButton))
        { вписатьПросмотр = false; масштабПросмотра = 1; сдвигПросмотра = Vector2.zero; СохранитьРабочееМесто(); }
        bool tiles = GUI.Toggle(СледующийЭлемент(ref row, 51), повторПросмотра, new GUIContent("Плитки", "Бесшовное повторение"), EditorStyles.miniButton);
        if (tiles != повторПросмотра) { повторПросмотра = tiles; СохранитьРабочееМесто(); }
        if (row.width >= 35) GUI.Label(row, $"{frame + 1}/{кадрыПроекта.Count}", EditorStyles.miniLabel);
        Rect view = new Rect(r.x + 4, r.y + 28, Mathf.Max(1, r.width - 8), Mathf.Max(1, r.height - 32));
        if (view.height < 10) return;
        float scale = вписатьПросмотр ? Mathf.Max(.001f, Mathf.Min(view.width / (ш * (повторПросмотра ? 3 : 1)), view.height / (в * (повторПросмотра ? 3 : 1)))) : масштабПросмотра;
        Event e = Event.current;
        int id = GUIUtility.GetControlID(FocusType.Passive, view);
        if (e.type == EventType.ScrollWheel && view.Contains(e.mousePosition))
        {
            float next = СледующийМасштаб(scale, e.delta.y < 0);
            сдвигПросмотра -= (e.mousePosition - (view.center + сдвигПросмотра)) * (next / scale - 1);
            масштабПросмотра = next; вписатьПросмотр = false; СохранитьРабочееМесто(); e.Use(); Repaint();
        }
        else if (e.type == EventType.MouseDown && view.Contains(e.mousePosition) && (e.button == 1 || e.button == 2))
        { GUIUtility.hotControl = id; e.Use(); }
        else if (GUIUtility.hotControl == id && e.type == EventType.MouseDrag)
        { сдвигПросмотра += e.delta; вписатьПросмотр = false; масштабПросмотра = scale; e.Use(); Repaint(); }
        else if (GUIUtility.hotControl == id && e.type == EventType.MouseUp)
        { GUIUtility.hotControl = 0; СохранитьРабочееМесто(); e.Use(); }
        if (e.type != EventType.Repaint) return;
        GUI.BeginClip(view);
        УдалениеФона.Шахматка(new Rect(0, 0, view.width, view.height), 8);
        Texture2D texture = ОбновитьТекстуруПросмотра(frame);
        float w = ш * scale, h = в * scale;
        Rect tile = new Rect(view.width / 2 - w / 2 + сдвигПросмотра.x, view.height / 2 - h / 2 + сдвигПросмотра.y, w, h);
        if (повторПросмотра)
        {
            Rect uv = new Rect(-tile.x / w, (tile.y + h - view.height) / h, view.width / w, view.height / h);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, view.width, view.height), texture, uv, true);
        }
        else GUI.DrawTexture(tile, texture, ScaleMode.StretchToFill, true);
        GUI.EndClip();
    }
}
#endif
