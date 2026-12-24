#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public partial class РедакторАнимацийГуманоидов
{
    bool тянемШкалу;
    void НарисоватьРабочееМесто()
    {
        ГорячиеКлавиши();
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if (GUILayout.Button(Подходит ? гуманоид.name + " ▾" : "Персонаж ▾", EditorStyles.toolbarDropDown))
                МенюПерсонажей();
            if (GUILayout.Button(источник != null ? источник.name + " ▾" : "Клип ▾", EditorStyles.toolbarDropDown))
                МенюКлипа();
            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(документ == null || !документ.Изменён))
                if (GUILayout.Button("Сохранить", EditorStyles.toolbarButton))
                {
                    if (документ.МожноЗаписатьВИсходный) СохранитьВИсходный(); else СохранитьКак();
                }
            if (GUILayout.Button("⚙", EditorStyles.toolbarButton, GUILayout.Width(28))) настройкиОткрыты = !настройкиОткрыты;
        }
        if (настройкиОткрыты)
        {
            var a = (Animator)EditorGUILayout.ObjectField("Персонаж", гуманоид, typeof(Animator), true);
            if (a != гуманоид) { ЗакрытьПросмотр(); гуманоид = a; }
            var c = (AnimationClip)EditorGUILayout.ObjectField("Клип", источник, typeof(AnimationClip), false);
            if (c != источник && РазрешитьСмену()) ОткрытьКлип(c);
            if (документ != null)
            {
                using (new EditorGUI.DisabledScope(!документ.МожноЗаписатьВИсходный || !документ.Изменён))
                    if (GUILayout.Button("Записать в исходный клип")) СохранитьВИсходный();
                if (GUILayout.Button("Сохранить копию…")) СохранитьКак();
            }
            зеркалитьКорень = EditorGUILayout.ToggleLeft("Отражать положение и поворот корня", зеркалитьКорень);
            if (Подходит && документ != null && preview != null)
            {
                ПодготовитьЦель();
                if (цельГотова)
                {
                    Vector3 pos = цель.положение, pole = цель.подсказка, angles = цель.поворот.eulerAngles;
                    EditorGUI.BeginChangeCheck();
                    if (режим == Режим.Положение) pos = EditorGUILayout.Vector3Field("Положение", pos);
                    else if (режим == Режим.Сустав) pole = EditorGUILayout.Vector3Field("Направление сустава", pole);
                    else angles = EditorGUILayout.Vector3Field("Поворот", angles);
                    if (EditorGUI.EndChangeCheck())
                    {
                        цель.положение = pos; цель.подсказка = pole; цель.поворот = Quaternion.Euler(angles);
                        ЗаписатьЦель();
                    }
                }
            }
            НарисоватьКрепления();
        }
        if (!string.IsNullOrEmpty(ошибкаКопии)) EditorGUILayout.HelpBox(ошибкаКопии, MessageType.Warning);
        if (!Подходит || документ == null)
        {
            GUILayout.FlexibleSpace();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                using (new EditorGUILayout.VerticalScope(GUILayout.MaxWidth(340)))
                {
                    GUILayout.Label("Редактор поз", EditorStyles.boldLabel);
                    GUILayout.Label(!Подходит ? "Выберите персонажа в сцене." : "Создайте анимацию или откройте клип.", EditorStyles.wordWrappedLabel);
                    if (!Подходит && GUILayout.Button("Выбрать персонажа")) МенюПерсонажей();
                    using (new EditorGUI.DisabledScope(!Подходит))
                        if (GUILayout.Button("Новая анимация")) Новая();
                    if (GUILayout.Button("Открыть клип…")) МенюКлипа();
                }
                GUILayout.FlexibleSpace();
            }
            GUILayout.FlexibleSpace();
            return;
        }
        if (источник != null && !источник.humanMotion)
        {
            EditorGUILayout.HelpBox("Выберите Humanoid-клип.", MessageType.Warning);
            return;
        }
        ПодготовитьПросмотр();
        if (preview == null || рендер == null) return;
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if (GUILayout.Button("Сдвиг", режим == Режим.Положение ? EditorStyles.toolbarButton : EditorStyles.miniButton))
            { if (части[часть].конец != HumanBodyBones.Hips && !части[часть].конечность) ВыбратьЧасть(3); режим = Режим.Положение; цельГотова = false; }
            if (GUILayout.Button("Поворот", EditorStyles.toolbarButton)) { режим = Режим.Поворот; цельГотова = false; }
            if (части[часть].конечность && GUILayout.Button("Сустав", EditorStyles.toolbarButton))
            { режим = Режим.Сустав; цельГотова = false; }
            GUILayout.Label(части[часть].имя, EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Вписать", EditorStyles.toolbarButton)) { камераГотова = false; Repaint(); }
        }
        Rect area = GUILayoutUtility.GetRect(1, 10000, 110, 10000, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        if (area.width > 2 && area.height > 2) НарисоватьПерсонажа(area);
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if (GUILayout.Button(играет ? "Ⅱ" : "▶", EditorStyles.toolbarButton, GUILayout.Width(30))) Запустить();
            if (GUILayout.Button("‹", EditorStyles.toolbarButton, GUILayout.Width(24))) { играет = false; Перейти(кадр - 1); }
            if (GUILayout.Button("›", EditorStyles.toolbarButton, GUILayout.Width(24))) { играет = false; Перейти(кадр + 1); }
            повторять = GUILayout.Toggle(повторять, "Цикл", EditorStyles.toolbarButton);
            GUILayout.Label("Кадр", EditorStyles.miniLabel);
            int f = EditorGUILayout.IntField(кадр, GUILayout.Width(42));
            if (f != кадр) { играет = false; Перейти(Mathf.Clamp(f, 0, 100000)); }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("−", EditorStyles.toolbarButton)) масштаб = Mathf.Max(2, масштаб / 1.4f);
            if (GUILayout.Button("+", EditorStyles.toolbarButton)) масштаб = Mathf.Min(20, масштаб * 1.4f);
        }
        КомпактнаяШкала();
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Записать позу")) ЗаписатьКлюч();
            if (GUILayout.Button("Копировать позу")) СкопироватьПозу();
            using (new EditorGUI.DisabledScope(буферПозы == null))
                if (GUILayout.Button("Вставить позу")) ВставитьПозу();
            if (GUILayout.Button("Отразить")) Отразить();
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(!документ.МожноОтменить))
                if (GUILayout.Button(new GUIContent("↶", "Отменить (Ctrl+Z)"), EditorStyles.miniButtonLeft, GUILayout.Width(30))) Отмена(false);
            using (new EditorGUI.DisabledScope(!документ.МожноПовторить))
                if (GUILayout.Button(new GUIContent("↷", "Повторить (Ctrl+Y)"), EditorStyles.miniButtonRight, GUILayout.Width(30))) Отмена(true);
            using (new EditorGUI.DisabledScope(выбранный < 0))
                if (GUILayout.Button("Удалить ключ")) Удалить();
            GUILayout.Label(документ.Изменён ? "Изменено" : "", EditorStyles.miniLabel);
        }
        if (!string.IsNullOrEmpty(сообщение)) EditorGUILayout.HelpBox(сообщение, MessageType.Warning);
    }

    void МенюПерсонажей()
    {
        var m = new GenericMenu();
        var list = Resources.FindObjectsOfTypeAll<Animator>().Where(a => !EditorUtility.IsPersistent(a) &&
            a.gameObject.scene.IsValid() && !UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(a.gameObject.scene) &&
            (a.gameObject.hideFlags & HideFlags.DontSave) == 0 &&
            a.avatar != null && a.avatar.isValid && a.avatar.isHuman).ToArray();
        foreach (var a in list)
        {
            var item = a;
            m.AddItem(new GUIContent(a.gameObject.scene.name + "/" + a.name), a == гуманоид, () =>
            { ВыбратьПерсонажа(item.gameObject); Repaint(); });
        }
        m.AddSeparator("");
        m.AddItem(new GUIContent("Выбрать из выделения"), false, () => ВыбратьПерсонажа(Selection.activeGameObject));
        m.AddItem(new GUIContent("Указать вручную"), false, () => { настройкиОткрыты = true; Repaint(); });
        m.ShowAsContext();
    }

    void МенюКлипа()
    {
        var m = new GenericMenu();
        using (new EditorGUI.DisabledScope(!Подходит))
            if (Подходит) m.AddItem(new GUIContent("Новая анимация"), false, () => { Новая(); Repaint(); });
            else m.AddDisabledItem(new GUIContent("Новая анимация"));
        m.AddItem(new GUIContent("Выбрать клип…"), false, () => { настройкиОткрыты = true; Repaint(); });
        m.AddItem(new GUIContent("Восстановить рабочую копию…"), false, ВыбратьКопию);
        m.ShowAsContext();
    }

    void СкопироватьПозу()
    {
        ПодготовитьПросмотр();
        if (preview == null) return;
        var p = preview.ПолнаяПоза();
        буферПозы = (float[])p.muscles.Clone();
        var r = КореньИзПозы(p);
        позицияБуфера = r.pos; поворотБуфера = r.rot;
    }

    void ВставитьПозу()
    {
        if (буферПозы == null || preview == null) return;
        if (!РазрешитьПерезапись(кадр)) return;
        играет = false;
        ПодготовитьПросмотр();
        var before = preview.ПолнаяПоза();
        var root = КореньИзПозы(before);
        preview.Сэмплировать(документ.Время(кадр));
        var baseMuscles = preview.Мышцы();
        документ.ЗаписатьПолнуюПозу(кадр, буферПозы, baseMuscles);
        документ.ЗаписатьКорень(кадр, позицияБуфера, поворотБуфера, true, true, root.pos, root.rot);
        документ.ИК.ключи.RemoveAll(k => k.кадр == кадр);
        выбранный = кадр; ИзменитьСписок();
    }

    void ВыбратьЧасть(int index)
    {
        if (часть == index) return;
        часть = index;
        Часть p = части[index];
        if (!p.конечность && p.конец != HumanBodyBones.Hips) режим = Режим.Поворот;
        else if (режим == Режим.Сустав && !p.конечность) режим = Режим.Положение;
        else if (p.конечность && режим != Режим.Сустав) режим = Режим.Положение;
        цельГотова = false;
    }

    Vector2 НаЭкране(Camera camera, Rect area, Vector3 world)
    {
        Vector3 p = camera.WorldToViewportPoint(world);
        return new Vector2(area.x + p.x * area.width, area.y + (1 - p.y) * area.height);
    }

    void НарисоватьПерсонажа(Rect area)
    {
        Camera camera = рендер.camera;
        if (!камераГотова)
        {
            Transform head = preview.Кость(HumanBodyBones.Head), foot = preview.Кость(HumanBodyBones.LeftFoot);
            Vector3 top = head != null ? head.position : preview.Корень.position + Vector3.up;
            Vector3 bottom = foot != null ? foot.position : preview.Корень.position;
            центрКамеры = (top + bottom) * .5f;
            расстояниеКамеры = Mathf.Max(.5f, Vector3.Distance(top, bottom) * 2.2f);
            азимут = 195; высота = 8; камераГотова = true;
        }
        Quaternion rotation = preview.Корень.rotation * Quaternion.Euler(высота, азимут, 0);
        camera.transform.SetPositionAndRotation(центрКамеры - rotation * Vector3.forward * расстояниеКамеры, rotation);
        camera.fieldOfView = 35; camera.nearClipPlane = .01f; camera.farClipPlane = 10000;
        camera.clearFlags = CameraClearFlags.Color; camera.backgroundColor = new Color(.13f, .15f, .18f);
        camera.aspect = area.width / area.height;
        Event e = Event.current;
        int id = GUIUtility.GetControlID(FocusType.Passive, area);
        int hit = -1; float distance = 15;
        for (int i = 0; i < части.Length; i++)
        {
            Transform b = preview.Кость(части[i].конец);
            if (b == null) continue;
            float d = Vector2.Distance(НаЭкране(camera, area, b.position), e.mousePosition);
            if (d < distance) { distance = d; hit = i; }
        }
        if (e.type == EventType.ScrollWheel && area.Contains(e.mousePosition))
        { расстояниеКамеры = Mathf.Clamp(расстояниеКамеры * Mathf.Exp(e.delta.y * .04f), .1f, 1000); e.Use(); Repaint(); }
        if (e.type == EventType.MouseDown && GUIUtility.hotControl == id &&
            ((действиеМыши == 1 && e.button == 1) || (действиеМыши == 2 && e.button == 0)))
        {
            if (действиеМыши == 2 && hit >= 0) ВыбратьЧасть(hit);
            играет = false;
            режимДоКомбинации = режим;
            режим = Режим.Поворот;
            комбинацияПоворота = true;
            цельГотова = false;
            ПодготовитьЦель();
            началоЦели = цель;
            захваченнаяЧасть = часть;
            началоМыши = e.mousePosition;
            действиеМыши = 1;
            e.Use(); Repaint();
        }
        else if (e.type == EventType.MouseDown && area.Contains(e.mousePosition) && (e.button == 0 || e.button == 1 || e.button == 2))
        {
            действиеМыши = e.button == 2 ? 3 : e.button == 1 || e.alt ? 2 : hit >= 0 ? 1 : 0;
            if (действиеМыши != 0)
            {
                началоМыши = e.mousePosition; GUIUtility.hotControl = id;
                if (действиеМыши == 1)
                {
                    играет = false;
                    ВыбратьЧасть(hit);
                    захваченнаяЧасть = hit; цельГотова = false;
                    ПодготовитьЦель(); началоЦели = цель;
                }
                e.Use(); Repaint();
            }
        }
        else if (GUIUtility.hotControl == id && e.type == EventType.MouseDrag)
        {
            Vector2 delta = e.mousePosition - началоМыши;
            if (действиеМыши == 2) { азимут += e.delta.x * .5f; высота = Mathf.Clamp(высота + e.delta.y * .5f, -85, 85); }
            else if (действиеМыши == 3)
                центрКамеры += (-camera.transform.right * e.delta.x + camera.transform.up * e.delta.y) * расстояниеКамеры / Mathf.Max(100, area.height);
            else if (действиеМыши == 1 && цельГотова)
            {
                часть = захваченнаяЧасть; цель = началоЦели;
                if (режим == Режим.Поворот)
                {
                    Quaternion root = preview.Корень.rotation;
                    Quaternion q = Quaternion.AngleAxis(delta.x * .6f, camera.transform.up) *
                        Quaternion.AngleAxis(delta.y * .6f, camera.transform.right) * root * началоЦели.поворот;
                    цель.поворот = Quaternion.Inverse(root) * q;
                }
                else if (режим == Режим.Сустав)
                {
                    float units = 2 * расстояниеКамеры * Mathf.Tan(17.5f * Mathf.Deg2Rad) / Mathf.Max(1, area.height);
                    Vector3 world = Наружу(началоЦели.подсказка) +
                        (camera.transform.right * delta.x - camera.transform.up * delta.y) * units;
                    цель.подсказка = Внутрь(world);
                }
                else
                {
                    float units = 2 * расстояниеКамеры * Mathf.Tan(17.5f * Mathf.Deg2Rad) / Mathf.Max(1, area.height);
                    Vector3 world = Наружу(началоЦели.положение) +
                        (camera.transform.right * delta.x - camera.transform.up * delta.y) * units;
                    цель.положение = Внутрь(world);
                }
                тянем = true; обновить = true; ПодготовитьПросмотр();
            }
            e.Use(); Repaint();
        }
        else if (GUIUtility.hotControl == id && e.type == EventType.MouseUp)
        {
            GUIUtility.hotControl = 0;
            if (действиеМыши == 1 && тянем) ЗаписатьЦель();
            if (комбинацияПоворота) { режим = режимДоКомбинации; комбинацияПоворота = false; цельГотова = false; }
            действиеМыши = 0; e.Use(); Repaint();
        }
        if (e.type != EventType.Repaint) return;
        рендер.BeginPreview(area, GUIStyle.none);
        рендер.Render(true, false);
        GUI.DrawTexture(area, рендер.EndPreview(), ScaleMode.StretchToFill);
        Handles.BeginGUI();
        for (int i = 0; i < части.Length; i++)
        {
            Transform b = preview.Кость(части[i].конец);
            if (b == null || camera.WorldToViewportPoint(b.position).z <= 0) continue;
            Vector2 p = НаЭкране(camera, area, b.position);
            Handles.color = i == часть ? new Color(1, .72f, .22f) : new Color(.25f, .75f, 1, .9f);
            Handles.DrawSolidDisc(new Vector3(p.x, p.y, 0), Vector3.forward, i == часть || i == hit ? 7 : 5);
        }
        Handles.color = Color.white;
        Handles.EndGUI();
        if (hit >= 0) GUI.Label(new Rect(e.mousePosition.x + 12, e.mousePosition.y + 8, 130, 20), части[hit].имя, EditorStyles.whiteMiniLabel);
        GUI.Label(new Rect(area.x + 8, area.yMax - 20, area.width - 16, 18),
            "ЛКМ — точка · ПКМ — обзор · ЛКМ + ПКМ — поворот · колесо — масштаб", EditorStyles.whiteMiniLabel);
    }

    void КомпактнаяШкала()
    {
        float width = Mathf.Max(position.width - 25, 30 + Конец * масштаб);
        шкала = EditorGUILayout.BeginScrollView(шкала, true, false, GUILayout.Height(65));
        Rect r = GUILayoutUtility.GetRect(width, 42, GUILayout.Width(width), GUILayout.Height(42));
        float X(int f) => r.x + 12 + f * масштаб;
        int first = Mathf.Max(0, Mathf.FloorToInt(шкала.x / масштаб) - 2);
        int last = Mathf.Min(Конец + 1, Mathf.CeilToInt((шкала.x + position.width) / масштаб) + 2);
        Event e = Event.current;
        if (e.type == EventType.Repaint)
        {
            EditorGUI.DrawRect(r, new Color(.15f, .17f, .19f));
            int step = масштаб >= 12 ? 5 : масштаб >= 5 ? 10 : 30;
            for (int i = first; i <= last; i++)
            {
                if (i % step == 0) { GUI.Label(new Rect(X(i) + 2, r.y, 45, 16), i.ToString(), EditorStyles.miniLabel); }
                if (i % step == 0 || масштаб >= 8) EditorGUI.DrawRect(new Rect(X(i), r.y + 16, 1, 5), Color.gray);
            }
            foreach (int k in ключи)
            {
                Vector2 c = new Vector2(X(k), r.y + 31);
                Matrix4x4 old = GUI.matrix; GUIUtility.RotateAroundPivot(45, c);
                EditorGUI.DrawRect(new Rect(c.x - 4, c.y - 4, 8, 8), k == выбранный ? Color.yellow : Color.cyan);
                GUI.matrix = old;
            }
            foreach (int k in события) EditorGUI.DrawRect(new Rect(X(k) - 2, r.y + 14, 4, 4), Color.red);
            EditorGUI.DrawRect(new Rect(X(перетаскиваем >= 0 ? назначение : кадр), r.y, 2, r.height), new Color(1, .5f, .2f));
        }
        int id = GUIUtility.GetControlID(FocusType.Passive, r);
        int frame = Mathf.Clamp(Mathf.RoundToInt((e.mousePosition.x - r.x - 12) / масштаб), 0, Конец);
        if (e.type == EventType.MouseDown && e.button == 1 && r.Contains(e.mousePosition))
        {
            int hit = ключи.Where(k => Mathf.Abs(X(k) - e.mousePosition.x) < 8)
                .OrderBy(k => Mathf.Abs(X(k) - e.mousePosition.x)).DefaultIfEmpty(-1).First();
            играет = false; выбранный = hit; Перейти(hit >= 0 ? hit : frame);
            var menu = new GenericMenu();
            if (hit >= 0)
            {
                menu.AddItem(new GUIContent("Копировать ключ"), false, Копировать);
                menu.AddItem(new GUIContent("Удалить ключ"), false, Удалить);
            }
            if (буферКлюча != null) menu.AddItem(new GUIContent("Вставить ключ"), false, Вставить);
            else menu.AddDisabledItem(new GUIContent("Вставить ключ"));
            menu.ShowAsContext(); e.Use();
        }
        else if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
        {
            int hit = e.mousePosition.y > r.y + 21 ? ключи.Where(k => Mathf.Abs(X(k) - e.mousePosition.x) < 8)
                .OrderBy(k => Mathf.Abs(X(k) - e.mousePosition.x)).DefaultIfEmpty(-1).First() : -1;
            играет = false; выбранный = hit; Перейти(hit >= 0 ? hit : frame);
            if (hit >= 0) { перетаскиваем = назначение = hit; копияПеретаскивания = e.alt || e.control || e.command; GUIUtility.hotControl = id; }
            else { тянемШкалу = true; GUIUtility.hotControl = id; }
            e.Use();
        }
        else if (GUIUtility.hotControl == id && e.type == EventType.MouseDrag)
        {
            if (тянемШкалу) Перейти(frame);
            else назначение = frame;
            e.Use(); Repaint();
        }
        else if (GUIUtility.hotControl == id && e.type == EventType.MouseUp)
        {
            if (тянемШкалу)
            {
                тянемШкалу = false; GUIUtility.hotControl = 0;
                Перейти(frame); e.Use(); EditorGUILayout.EndScrollView(); return;
            }
            GUIUtility.hotControl = 0; int from = перетаскиваем, to = назначение; перетаскиваем = назначение = -1;
            if (from != to) Перенести(from, to, копияПеретаскивания);
            e.Use();
        }
        EditorGUILayout.EndScrollView();
    }
}
#endif
