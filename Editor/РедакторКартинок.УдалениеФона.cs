#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public partial class РедакторКартинок
{
    [MenuItem("Assets/Runity/Изображения/Убрать фон", false, -1498)]
    static void ОткрытьУдалениеДляВыбранной()
    {
        Object выбранное = Selection.activeObject;
        var окно = GetWindow<РедакторКартинок>("Редактор картинок");
        окно.minSize = new Vector2(380, 300);
        окно.ЗагрузитьАссет(выбранное);
        if (!окно.изменено && окно.открытыйОбъект == выбранное) окно.ОткрытьПредпросмотрФона();
    }

    [MenuItem("Assets/Runity/Изображения/Убрать фон", true)]
    static bool МожноУдалитьФон() => Selection.activeObject is Texture2D || Selection.activeObject is Sprite;

    enum ПодложкаФона { Шахматка, Чёрная, Светлая }

    bool предпросмотрФонаОткрыт, обновлениеФонаОжидается, показатьДоУдаления;
    ПодложкаФона подложкаФона;
    НастройкиФона настройкиУдаления = new НастройкиФона();
    Texture2D исходникУдаления, результатУдаления;
    Vector2 прокруткаУдаления;

    void ОткрытьПредпросмотрФона()
    {
        if (пиксели == null || рисуем) return;
        ЗакрытьПредпросмотрФона();
        ОстановитьПросмотр();
        настройкиУдаления = new НастройкиФона { обрезатьКрая = false };
        исходникУдаления = new Texture2D(ш, в, TextureFormat.RGBA32, false)
            { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
        исходникУдаления.SetPixels32(пиксели);
        исходникУдаления.Apply(false);
        предпросмотрФонаОткрыт = true;
        показатьДоУдаления = false;
        прокруткаУдаления = Vector2.zero;
        ОбновитьПредпросмотрФона();
    }

    void ЗакрытьПредпросмотрФона()
    {
        предпросмотрФонаОткрыт = false;
        обновлениеФонаОжидается = false;
        EditorApplication.delayCall -= ОбновитьПредпросмотрФона;
        if (исходникУдаления != null) DestroyImmediate(исходникУдаления);
        if (результатУдаления != null) DestroyImmediate(результатУдаления);
        исходникУдаления = результатУдаления = null;
    }

    void ОтложитьПредпросмотрФона()
    {
        if (обновлениеФонаОжидается) return;
        обновлениеФонаОжидается = true;
        EditorApplication.delayCall += ОбновитьПредпросмотрФона;
    }

    void ОбновитьПредпросмотрФона()
    {
        обновлениеФонаОжидается = false;
        if (!предпросмотрФонаОткрыт || исходникУдаления == null) return;
        if (результатУдаления != null) DestroyImmediate(результатУдаления);
        результатУдаления = null;
        настройкиУдаления.обрезатьКрая = false;
        результатУдаления = УдалениеФона.УбратьФон(исходникУдаления, настройкиУдаления);
        результатУдаления.hideFlags = HideFlags.HideAndDontSave;
        if (выделение != null)
        {
            Color32[] result = результатУдаления.GetPixels32();
            Color32[] source = исходникУдаления.GetPixels32();
            for (int i = 0; i < result.Length; i++)
                if (!Можно(i)) result[i] = source[i];
            результатУдаления.SetPixels32(result);
            результатУдаления.Apply(false);
        }
        Repaint();
    }

    void ПрименитьУдалениеФона()
    {
        if (результатУдаления == null || обновлениеФонаОжидается || пиксели == null) return;
        Color32[] result = результатУдаления.GetPixels32();
        if (result.Length != пиксели.Length) return;
        Запомнить();
        for (int i = 0; i < пиксели.Length; i++)
            if (Можно(i)) пиксели[i] = result[i];
        нужноОбновитьХолст = true;
        изменено = true;
        ЗакрытьПредпросмотрФона();
        Repaint();
    }

    void ПанельУдаленияФона()
    {
        if (исходникУдаления == null) { ЗакрытьПредпросмотрФона(); return; }
        GUILayout.BeginArea(new Rect(8, 8, Mathf.Max(1, position.width - 16), Mathf.Max(1, position.height - 16)));
        EditorGUILayout.LabelField("Удаление фона", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Текущий слой и кадр. Выделение ограничивает изменение.", EditorStyles.miniLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Toggle(!показатьДоУдаления, "Результат", EditorStyles.miniButtonLeft)) показатьДоУдаления = false;
            if (GUILayout.Toggle(показатьДоУдаления, "Исходник", EditorStyles.miniButtonRight)) показатьДоУдаления = true;
            GUILayout.FlexibleSpace();
            подложкаФона = (ПодложкаФона)EditorGUILayout.EnumPopup(подложкаФона, GUILayout.Width(100));
        }
        Texture2D view = показатьДоУдаления ? исходникУдаления : результатУдаления;
        float height = Mathf.Clamp(position.height * .40f, 85, 400);
        Rect space = GUILayoutUtility.GetRect(1, height, GUILayout.ExpandWidth(true));
        Rect image = space;
        float ratio = (float)ш / в;
        image.width = Mathf.Min(space.width, space.height * ratio);
        image.height = image.width / ratio;
        image.position = space.center - image.size / 2;
        if (Event.current.type == EventType.Repaint)
        {
            EditorGUI.DrawRect(space, new Color(.22f, .22f, .22f));
            if (подложкаФона == ПодложкаФона.Шахматка) УдалениеФона.Шахматка(image, 8);
            else EditorGUI.DrawRect(image, подложкаФона == ПодложкаФона.Чёрная ? Color.black : Color.white);
            if (view != null) GUI.DrawTexture(image, view, ScaleMode.StretchToFill, true);
        }
        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && image.Contains(e.mousePosition))
        {
            int x = Mathf.Clamp((int)((e.mousePosition.x - image.x) / image.width * ш), 0, ш - 1);
            int y = Mathf.Clamp((int)((image.yMax - e.mousePosition.y) / image.height * в), 0, в - 1);
            Color sample = исходникУдаления.GetPixel(x, y);
            if (настройкиУдаления.способ == СпособУдаленияФона.СнаружиОбводки)
                настройкиУдаления.цветОбводки = sample;
            else настройкиУдаления.цветаФона.Add(sample);
            e.Use();
            ОтложитьПредпросмотрФона();
        }
        прокруткаУдаления = EditorGUILayout.BeginScrollView(прокруткаУдаления);
        EditorGUI.BeginChangeCheck();
        настройкиУдаления.способ = (СпособУдаленияФона)EditorGUILayout.EnumPopup("Способ", настройкиУдаления.способ);
        if (настройкиУдаления.способ == СпособУдаленияФона.СнаружиОбводки)
        {
            настройкиУдаления.цветОбводки = EditorGUILayout.ColorField("Цвет обводки", настройкиУдаления.цветОбводки);
            настройкиУдаления.убратьОбводку = EditorGUILayout.Toggle("Убрать обводку", настройкиУдаления.убратьОбводку);
        }
        else
        {
            EditorGUILayout.HelpBox("Щёлкните по изображению, чтобы добавить цвет исходного фона. По умолчанию цвет берётся с краёв.", MessageType.Info);
            if (настройкиУдаления.цветаФона.Count > 0 && GUILayout.Button("Сбросить выбранные цвета"))
                настройкиУдаления.цветаФона.Clear();
            if (настройкиУдаления.способ == СпособУдаленияФона.ЦветФона)
                настройкиУдаления.толькоСнаружи = EditorGUILayout.Toggle("Только фон снаружи", настройкиУдаления.толькоСнаружи);
        }
        настройкиУдаления.допуск = EditorGUILayout.Slider("Допуск", настройкиУдаления.допуск, 0, .6f);
        настройкиУдаления.смягчение = EditorGUILayout.Slider("Смягчение краёв", настройкиУдаления.смягчение, 0, .3f);
        настройкиУдаления.сжатьКрай = EditorGUILayout.IntSlider("Ужать край", настройкиУдаления.сжатьКрай, 0, 6);
        настройкиУдаления.убратьОреол = EditorGUILayout.Toggle("Убрать ореол", настройкиУдаления.убратьОреол);
        настройкиУдаления.убратьПятна = EditorGUILayout.IntSlider("Убрать пятна до", настройкиУдаления.убратьПятна, 0, 2000);
        настройкиУдаления.заполнитьДыры = EditorGUILayout.IntSlider("Заполнить дыры до", настройкиУдаления.заполнитьДыры, 0, 5000);
        if (EditorGUI.EndChangeCheck()) ОтложитьПредпросмотрФона();
        EditorGUILayout.EndScrollView();
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Отмена")) ЗакрытьПредпросмотрФона();
            using (new EditorGUI.DisabledScope(обновлениеФонаОжидается || результатУдаления == null))
                if (GUILayout.Button("Применить")) ПрименитьУдалениеФона();
        }
        GUILayout.EndArea();
    }
}
#endif
