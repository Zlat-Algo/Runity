#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Редактор Humanoid-клипов с временной шкалой и ручками в Scene.</summary>
public partial class РедакторАнимацийГуманоидов : EditorWindow
{
    enum Режим { Положение, Поворот, Сустав }
    struct Часть
    {
        public HumanBodyBones конец, начало, середина;
        public string имя;
        public bool конечность;
        public Часть(HumanBodyBones конец, string имя, HumanBodyBones начало = HumanBodyBones.LastBone,
            HumanBodyBones середина = HumanBodyBones.LastBone)
        {
            this.конец = конец; this.имя = имя; this.начало = начало; this.середина = середина;
            конечность = начало != HumanBodyBones.LastBone;
        }
    }
    static readonly Часть[] части =
    {
        new(HumanBodyBones.Hips, "Таз"),
        new(HumanBodyBones.Spine, "Корпус"),
        new(HumanBodyBones.Head, "Голова"),
        new(HumanBodyBones.LeftHand, "Левая кисть", HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm),
        new(HumanBodyBones.RightHand, "Правая кисть", HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm),
        new(HumanBodyBones.LeftFoot, "Левая стопа", HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg),
        new(HumanBodyBones.RightFoot, "Правая стопа", HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg)
        ,new(HumanBodyBones.LeftLowerArm, "Левый локоть"), new(HumanBodyBones.RightLowerArm, "Правый локоть")
        ,new(HumanBodyBones.LeftLowerLeg, "Левое колено"), new(HumanBodyBones.RightLowerLeg, "Правое колено")
        ,new(HumanBodyBones.LeftUpperArm, "Левое плечо"), new(HumanBodyBones.RightUpperArm, "Правое плечо")
    };
    static readonly string[] именаЧастей = части.Select(p => p.имя).ToArray();

    [SerializeField] Animator гуманоид;
    [SerializeField] AnimationClip источник;
    [SerializeField] float отступ = 1.5f;
    [SerializeField] int кадр, часть, выбранный = -1;
    [SerializeField] float масштаб = 8;
    [SerializeField] bool повторять = true, крепления, зеркалитьКорень;
    [SerializeField] Режим режим = Режим.Положение;
    [SerializeField] GameObject предмет;
    [SerializeField] HumanBodyBones костьПредмета = HumanBodyBones.RightHand;
    [SerializeField] bool сохранитьМир = true;
    [SerializeField] string поиск = "";
    [SerializeField] string копияId;
    РедактированиеКлипа документ;
    РедактированиеКлипа.БуферКадра буферКлюча;
    ПредпросмотрПозы preview;
    PreviewRenderUtility рендер;
    Vector3 центрКамеры;
    float расстояниеКамеры, азимут = 195, высота = 8;
    bool камераГотова, настройкиОткрыты;
    int действиеМыши, захваченнаяЧасть;
    Режим режимДоКомбинации;
    GameObject сеткаПола;
    Mesh сеткаМеш;
    Material сеткаМатериал;
    Vector2 началоМыши;
    НастройкиИКАнимации.Цель началоЦели;
    float[] буферПозы;
    Vector3 позицияБуфера;
    Quaternion поворотБуфера;
    НастройкиИКАнимации.Цель цель;
    bool цельГотова, тянем, пересобрать = true, обновить = true, играет;
    int[] ключи = Array.Empty<int>(), события = Array.Empty<int>();
    int буфер = -1, перетаскиваем = -1, назначение = -1, кадрНазначения;
    bool копияПеретаскивания;
    double стартВоспроизведения, стартКадра;
    Vector2 шкала, прокрутка;
    string сообщение = "";
    string ошибкаКопии = "";
    int версияКопии = -1, кадрКопии = -1;
    double сохранитьКадрПосле;

    [MenuItem("Runity/Редакторы/Редактор анимаций гуманоидов", false, 204)]
    public static void Открыть()
    {
        var window = GetWindow<РедакторАнимацийГуманоидов>("Анимации гуманоидов");
        window.ВыбратьПерсонажа(Selection.activeGameObject);
    }

    [MenuItem("GameObject/Runity/Редактировать анимацию", false, 49)]
    static void ОткрытьПерсонажа() => Открыть();

    [MenuItem("GameObject/Runity/Редактировать анимацию", true)]
    static bool МожноОткрытьПерсонажа() => НайтиAnimator(Selection.activeGameObject) != null;

    [MenuItem("CONTEXT/Animator/Редактировать анимацию")]
    static void ОткрытьAnimator(MenuCommand command)
    {
        var a = command.context as Animator;
        var w = GetWindow<РедакторАнимацийГуманоидов>("Анимации гуманоидов");
        w.ВыбратьПерсонажа(a != null ? a.gameObject : null);
    }

    [MenuItem("Assets/Runity/Анимация/Редактировать анимацию", false, -1439)]
    static void ОткрытьАнимацию() => ДействияRunity.ВыбратьЦель(
        о => о is AnimationClip, ОткрытьКлипИзМеню, Открыть);

    static void ОткрытьКлипИзМеню(UnityEngine.Object объект)
    {
        var clip = объект as AnimationClip;
        if (clip == null) return;
        var w = GetWindow<РедакторАнимацийГуманоидов>("Анимации гуманоидов");
        if (w.источник != clip && !w.РазрешитьСмену()) return;
        if (w.источник != clip) w.ОткрытьКлип(clip);
        w.АвтоПерсонаж(clip);
    }

    [MenuItem("Assets/Runity/Анимация/Редактировать анимацию", true)]
    static bool МожноОткрытьАнимацию() => Selection.objects.Length == 0 || Selection.objects.Any(
        о => о is AnimationClip || AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(о)));

    static Animator НайтиAnimator(GameObject obj)
    {
        if (obj == null) return null;
        return obj.GetComponentsInParent<Animator>(true).Concat(obj.GetComponentsInChildren<Animator>(true))
            .FirstOrDefault(a => a.avatar != null && a.avatar.isValid && a.avatar.isHuman);
    }

    void ВыбратьПерсонажа(GameObject obj)
    {
        var a = НайтиAnimator(obj);
        if (a == null || EditorUtility.IsPersistent(a)) return;
        if (гуманоид != a) { ЗакрытьПросмотр(); гуманоид = a; }
        if (документ == null) Новая();
        Repaint();
    }

    void АвтоПерсонаж(AnimationClip clip)
    {
        var selected = НайтиAnimator(Selection.activeGameObject);
        if (selected != null && !EditorUtility.IsPersistent(selected)) { ВыбратьПерсонажа(selected.gameObject); return; }
        var all = Resources.FindObjectsOfTypeAll<Animator>().Where(a => !EditorUtility.IsPersistent(a) &&
            a.gameObject.scene.IsValid() && !EditorSceneManager.IsPreviewScene(a.gameObject.scene) &&
            (a.gameObject.hideFlags & HideFlags.DontSave) == 0 && a.avatar != null && a.avatar.isValid && a.avatar.isHuman).ToArray();
        var matching = all.Where(a => a.runtimeAnimatorController != null &&
            a.runtimeAnimatorController.animationClips.Contains(clip)).ToArray();
        if (matching.Length == 1) { ЗакрытьПросмотр(); гуманоид = matching[0]; }
        else if (matching.Length == 0 && all.Length == 1) { ЗакрытьПросмотр(); гуманоид = all[0]; }
        else if (!Подходит) гуманоид = null;
    }

    [MenuItem("Runity/Обслуживание/Восстановить анимацию", false, 604)]
    static void ВыбратьКопию()
    {
        var menu = new GenericMenu();
        var records = ВосстановлениеАнимаций.Список().OrderByDescending(r => r.время).ToArray();
        if (records.Length == 0) { EditorUtility.DisplayDialog("Восстановление анимаций", "Рабочих копий нет.", "ОК"); return; }
        foreach (var r in records)
        {
            var record = r;
            menu.AddItem(new GUIContent((r.имя ?? "Анимация").Replace("/", "∕") + " · " + r.id.Substring(0, 8)), false, () =>
            {
                var existing = Resources.FindObjectsOfTypeAll<РедакторАнимацийГуманоидов>().FirstOrDefault(w => w.копияId == record.id);
                if (existing != null) { existing.Show(); existing.Focus(); return; }
                var window = CreateWindow<РедакторАнимацийГуманоидов>("Анимации гуманоидов");
                window.ВосстановитьКопию(record);
            });
        }
        menu.ShowAsContext();
    }

    void ВосстановитьКопию(ВосстановлениеАнимаций.Запись record)
    {
        try
        {
            var restored = ВосстановлениеАнимаций.Восстановить(record);
            ЗакрытьПросмотр(); документ?.Dispose(); документ = restored;
            копияId = record.id; источник = документ.Исходный; кадр = Mathf.Max(0, record.кадр);
            выбранный = буфер = -1; буферКлюча = null; версияКопии = документ.Версия; кадрКопии = кадр;
            ОбновитьСписок();
        }
        catch (Exception e)
        {
            ошибкаКопии = "Не удалось восстановить рабочую копию. " + e.Message;
            копияId = ""; // Повреждённая запись остаётся на диске для диагностики.
            Debug.LogWarning("Runity: " + ошибкаКопии);
        }
    }

    void СохранитьКопию()
    {
        if (документ == null || !документ.Изменён) return;
        if (версияКопии == документ.Версия && кадрКопии == кадр) return;
        if (string.IsNullOrEmpty(копияId)) копияId = ВосстановлениеАнимаций.НовыйId();
        try
        {
            if (версияКопии == документ.Версия)
                ВосстановлениеАнимаций.ОбновитьКадр(копияId, кадр);
            else ВосстановлениеАнимаций.Записать(копияId, документ, кадр);
            версияКопии = документ.Версия; кадрКопии = кадр; ошибкаКопии = "";
        }
        catch (Exception e)
        {
            ошибкаКопии = "Не удалось обновить рабочую копию. Сохраните клип вручную. " + e.Message;
            Debug.LogWarning("Runity: " + ошибкаКопии);
        }
    }

    void УдалитьКопию()
    {
        try { ВосстановлениеАнимаций.Удалить(копияId); }
        catch (Exception e) { Debug.LogWarning("Runity: " + e.Message); }
        копияId = ""; версияКопии = кадрКопии = -1; ошибкаКопии = "";
    }

    void ПередПерезагрузкой() { СохранитьКопию(); ЗакрытьПросмотр(); }

    protected virtual void OnEnable()
    {
        wantsMouseMove = true;
        saveChangesMessage = "В редакторе анимаций есть несохранённые изменения.";
        if (документ == null && !string.IsNullOrEmpty(копияId))
        {
            try
            {
                var record = ВосстановлениеАнимаций.Прочитать(копияId);
                if (record != null) ВосстановитьКопию(record);
                else копияId = "";
            }
            catch (Exception e) { копияId = ""; ошибкаКопии = e.Message; Debug.LogWarning("Runity: " + e.Message); }
        }
        if (документ == null && источник != null) ОткрытьКлип(источник);
        EditorApplication.update += ОбновитьВремя;
        EditorApplication.playModeStateChanged += РежимИгры;
        EditorSceneManager.sceneSaving += ПередСохранениемСцены;
        AssemblyReloadEvents.beforeAssemblyReload += ПередПерезагрузкой;
    }

    protected virtual void OnDisable()
    {
        EditorApplication.update -= ОбновитьВремя;
        EditorApplication.playModeStateChanged -= РежимИгры;
        EditorSceneManager.sceneSaving -= ПередСохранениемСцены;
        AssemblyReloadEvents.beforeAssemblyReload -= ПередПерезагрузкой;
        СохранитьКопию();
        играет = false;
        ЗакрытьПросмотр();
        документ?.Dispose(); документ = null;
    }

    void ПередСохранениемСцены(Scene _, string __) => ЗакрытьПросмотр();
    void РежимИгры(PlayModeStateChange _) { играет = false; ЗакрытьПросмотр(); Repaint(); }
    void ЗакрытьПросмотр()
    {
        preview?.Dispose(); preview = null;
        if (сеткаПола != null) DestroyImmediate(сеткаПола);
        if (сеткаМеш != null) DestroyImmediate(сеткаМеш);
        if (сеткаМатериал != null) DestroyImmediate(сеткаМатериал);
        сеткаПола = null; сеткаМеш = null; сеткаМатериал = null;
        рендер?.Cleanup(); рендер = null; камераГотова = false; действиеМыши = 0;
        if (комбинацияПоворота) { режим = режимДоКомбинации; комбинацияПоворота = false; }
        цельГотова = тянем = false; пересобрать = обновить = true;
        SceneView.RepaintAll();
    }
    bool Подходит => гуманоид != null && !EditorUtility.IsPersistent(гуманоид) &&
        гуманоид.gameObject.scene.IsValid() && гуманоид.avatar != null && гуманоид.avatar.isValid && гуманоид.avatar.isHuman;
    int Конец => Mathf.Max(документ != null ? Mathf.CeilToInt(документ.Частота) : 30,
        Mathf.Max(документ != null ? документ.ПоследнийКадр : 0, кадр));

    void ОткрытьКлип(AnimationClip clip)
    {
        ЗакрытьПросмотр();
        документ?.Dispose();
        источник = clip;
        документ = new РедактированиеКлипа(clip);
        кадр = 0; выбранный = буфер = -1; буферКлюча = null; шкала = Vector2.zero; играет = false;
        ОбновитьСписок();
    }

    void ОбновитьСписок()
    {
        ключи = документ?.КлючевыеКадры() ?? Array.Empty<int>();
        события = документ != null ? AnimationUtility.GetAnimationEvents(документ.Клип).Select(e => документ.Кадр(e.time)).Distinct().ToArray() : Array.Empty<int>();
        hasUnsavedChanges = документ != null && документ.Изменён;
        if (hasUnsavedChanges) СохранитьКопию();
        else if (!string.IsNullOrEmpty(копияId)) УдалитьКопию();
        пересобрать = обновить = true; цельГотова = false;
        Repaint(); SceneView.RepaintAll();
    }

    bool РазрешитьСмену()
    {
        if (документ == null || !документ.Изменён) return true;
        int answer = EditorUtility.DisplayDialogComplex("Несохранённая анимация", "Сохранить изменения перед сменой клипа?",
            "Сохранить как", "Отбросить", "Отмена");
        if (answer == 1) { УдалитьКопию(); return true; }
        return answer == 0 && СохранитьКак();
    }

    bool СохранитьКак()
    {
        if (документ == null) return false;
        string path = EditorUtility.SaveFilePanelInProject("Сохранить анимацию", документ.Клип.name, "anim", "Выберите новый клип в Assets.");
        if (string.IsNullOrEmpty(path)) return false;
        try {
            if (!ПодготовитьКСохранению()) return false;
            источник = документ.СохранитьКак(path); УдалитьКопию(); ОбновитьСписок(); Selection.activeObject = источник; return true;
        }
        catch (Exception e) { EditorUtility.DisplayDialog("Не удалось сохранить", e.Message, "ОК"); return false; }
    }

    public override void SaveChanges()
    {
        if (!СохранитьКак()) throw new OperationCanceledException("Сохранение отменено.");
        base.SaveChanges();
    }
    public override void DiscardChanges()
    {
        УдалитьКопию();
        ОткрытьКлип(источник);
        base.DiscardChanges();
    }

    void СохранитьВИсходный()
    {
        if (документ == null || !документ.МожноЗаписатьВИсходный) return;
        if (!EditorUtility.DisplayDialog("Сохранить в исходный клип?", "Изменения будут записаны в выбранный файл .anim.", "Сохранить", "Отмена")) return;
        try { if (!ПодготовитьКСохранению()) return; документ.СохранитьВИсходный(); источник = документ.Исходный; УдалитьКопию(); ОбновитьСписок(); }
        catch (Exception e) { EditorUtility.DisplayDialog("Не удалось сохранить", e.Message, "ОК"); }
    }

    void ПодготовитьПросмотр()
    {
        if (!Подходит || документ == null || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (preview != null) ЗакрытьПросмотр();
            return;
        }
        if (preview == null)
        {
            preview = new ПредпросмотрПозы(гуманоид, отступ);
            рендер = new PreviewRenderUtility();
            рендер.AddSingleGO(preview.Корень.gameObject);
            СоздатьСеткуПола();
            пересобрать = обновить = true;
        }
        if (пересобрать)
        {
            preview.УстановитьКлип(документ.Клип.empty ? null : документ.Клип);
            пересобрать = false; обновить = true;
        }
        if (обновить)
        {
            preview.Сэмплировать(документ.Время(кадр));
            if (тянем) ПрименитьЦель();
            обновить = false;
        }
    }

    bool комбинацияПоворота;

    void СоздатьСеткуПола()
    {
        Shader shader = Shader.Find("Unlit/Color");
        if (shader == null) return;
        Transform foot = preview.Кость(HumanBodyBones.LeftFoot);
        float size = Mathf.Max(.1f, preview.МасштабЧеловека) * .25f;
        Vector3 origin = preview.Корень.position;
        origin.y = foot != null ? foot.position.y - .015f : origin.y;
        сеткаПола = new GameObject("Runity: сетка пола") { hideFlags = HideFlags.HideAndDontSave };
        сеткаПола.transform.position = origin;
        сеткаМеш = new Mesh { hideFlags = HideFlags.HideAndDontSave };
        var points = new Vector3[21 * 4];
        var indices = new int[points.Length];
        for (int i = 0; i <= 20; i++)
        {
            float p = (i - 10) * size, extent = 10 * size;
            points[i * 4] = new Vector3(-extent, 0, p);
            points[i * 4 + 1] = new Vector3(extent, 0, p);
            points[i * 4 + 2] = new Vector3(p, 0, -extent);
            points[i * 4 + 3] = new Vector3(p, 0, extent);
        }
        for (int i = 0; i < indices.Length; i++) indices[i] = i;
        сеткаМеш.vertices = points;
        сеткаМеш.SetIndices(indices, MeshTopology.Lines, 0);
        сеткаПола.AddComponent<MeshFilter>().sharedMesh = сеткаМеш;
        сеткаМатериал = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, color = new Color(.32f, .35f, .39f) };
        сеткаПола.AddComponent<MeshRenderer>().sharedMaterial = сеткаМатериал;
        рендер.AddSingleGO(сеткаПола);
    }

    void Перейти(int frame)
    {
        кадр = Mathf.Max(0, frame); обновить = true; цельГотова = тянем = false;
        сохранитьКадрПосле = EditorApplication.timeSinceStartup + .4;
        Repaint(); SceneView.RepaintAll();
    }

    void ИзменитьСписок()
    {
        обновить = пересобрать = true;
        ОбновитьСписок();
    }

    void Отмена(bool redo)
    {
        if (документ == null) return;
        играет = false; тянем = false;
        ЗакрытьПросмотр();
        if (redo) документ.Повторить(); else документ.Отменить();
        ИзменитьСписок();
    }

    void ОбновитьВремя()
    {
        if (!играет && документ != null && документ.Изменён && кадрКопии != кадр &&
            EditorApplication.timeSinceStartup >= сохранитьКадрПосле)
        {
            сохранитьКадрПосле = EditorApplication.timeSinceStartup + 2;
            СохранитьКопию();
        }
        if (!играет || документ == null) return;
        double frame = стартКадра + (EditorApplication.timeSinceStartup - стартВоспроизведения) * документ.Частота;
        int end = Mathf.Max(1, документ.ПоследнийКадр);
        if (frame > end)
        {
            if (повторять) { стартКадра = 0; стартВоспроизведения = EditorApplication.timeSinceStartup; frame = 0; }
            else { играет = false; frame = end; }
        }
        if ((int)frame != кадр) Перейти((int)frame);
    }

    void Запустить()
    {
        играет = !играет;
        if (играет)
        {
            if (документ == null) { играет = false; return; }
            if (кадр >= документ.ПоследнийКадр) Перейти(0);
            стартКадра = кадр; стартВоспроизведения = EditorApplication.timeSinceStartup;
        }
        Repaint();
    }

    void Новая()
    {
        if (!Подходит || !РазрешитьСмену()) return;
        ОткрытьКлип(null);
        ПодготовитьПросмотр();
        if (preview == null) return;
        var p = preview.ПолнаяПоза();
        var root = КореньИзПозы(p);
        документ.ЗаписатьПозу(0, p.muscles);
        документ.ЗаписатьКорень(0, root.pos, root.rot, true, true);
        int end = Mathf.RoundToInt(документ.Частота);
        документ.ЗаписатьПозу(end, p.muscles);
        документ.ЗаписатьКорень(end, root.pos, root.rot, true, true);
        ИзменитьСписок();
    }

    (Vector3 pos, Quaternion rot) КореньИзПозы(HumanPose p)
    {
        Transform root = preview.Корень;
        float scale = Mathf.Max(.00001f, preview.МасштабЧеловека);
        return (Quaternion.Inverse(root.rotation) * (p.bodyPosition - root.position / scale),
            Quaternion.Inverse(root.rotation) * p.bodyRotation);
    }

    // Цели хранятся в координатах корня, нормированных по масштабу Humanoid.
    Vector3 Внутрь(Vector3 world) => preview.Корень.InverseTransformPoint(world) / Mathf.Max(.00001f, preview.МасштабЧеловека);
    Vector3 Наружу(Vector3 local) => preview.Корень.TransformPoint(local * Mathf.Max(.00001f, preview.МасштабЧеловека));

    void ПодготовитьЦель()
    {
        if (цельГотова || preview == null) return;
        Часть part = части[часть];
        Transform bone = preview.Кость(part.конец);
        if (bone == null) return;
        Transform root = preview.Корень;
        цель = new НастройкиИКАнимации.Цель { конец = part.конец, положение = Внутрь(bone.position),
            поворот = Quaternion.Inverse(root.rotation) * bone.rotation, вес = 1 };
        if (part.конечность)
        {
            Transform a = preview.Кость(part.начало), b = preview.Кость(part.середина);
            if (a == null || b == null) return;
            Vector3 axis = (bone.position - a.position).normalized;
            Vector3 side = Vector3.ProjectOnPlane(b.position - a.position, axis);
            if (side.sqrMagnitude < .000001f) side = root.forward;
            цель.подсказка = Внутрь(b.position + side.normalized * Vector3.Distance(a.position, b.position));
        }
        var stored = документ.ИК.ключи.Find(k => k.кадр == кадр);
        if (stored != null)
            foreach (var g in stored.цели) if (g.конец == part.конец) { цель = g; break; }
        цельГотова = true;
    }

    void ПрименитьЦель()
    {
        if (preview == null || !цельГотова) return;
        Часть part = части[часть];
        Transform root = preview.Корень, bone = preview.Кость(part.конец);
        if (bone == null) return;
        Vector3 p = Наружу(цель.положение);
        Quaternion q = root.rotation * цель.поворот;
        if (part.конечность)
            ГуманоиднаяИК.Решить(preview.Кость(part.начало), preview.Кость(part.середина), bone,
                p, Наружу(цель.подсказка), q, цель.вес);
        else if (part.конец != HumanBodyBones.Hips)
            preview.ПовернутьКость(part.конец, Quaternion.Slerp(bone.rotation, q, цель.вес));
        else
        {
            if (part.конец == HumanBodyBones.Hips) bone.position = Vector3.Lerp(bone.position, p, цель.вес);
            bone.rotation = Quaternion.Slerp(bone.rotation, q, цель.вес);
        }
    }

    void ЗаписатьЦель()
    {
        if (preview == null || !цельГотова) return;
        bool priorReady = !документ.КлючиБезЗапекания().Contains(кадр);
        // Записываем именно позу, показанную при перетаскивании.
        // Для полей настроек, где перетаскивания нет, вычисляем её ниже.
        bool изПеретаскивания = тянем;
        if (изПеретаскивания) ПодготовитьПросмотр();
        HumanPose показанная = изПеретаскивания ? preview.ПолнаяПоза() : default;
        тянем = false;
        preview.Сэмплировать(документ.Время(кадр));
        HumanPose beforePose = preview.ПолнаяПоза();
        var beforeRoot = КореньИзПозы(beforePose);
        if (!изПеретаскивания) ПрименитьЦель();
        HumanPose after = изПеретаскивания ? показанная : preview.ПолнаяПоза();
        // Записываем изменённые мышцы, сохраняя независимые кривые частичной позы.
        документ.ЗаписатьПозу(кадр, after.muscles, beforePose.muscles, цель);
        if (цель.конец == HumanBodyBones.Hips)
        {
            var root = КореньИзПозы(after);
            документ.ЗаписатьКорень(кадр, root.pos, root.rot, режим == Режим.Положение, режим == Режим.Поворот,
                beforeRoot.pos, beforeRoot.rot);
        }
        // Остальные цели кадра могли зависеть от изменённого таза или корпуса.
        if (priorReady && МожноЗапечь(new[] { кадр }))
        {
            try { ЗапечьКадры(new[] { кадр }, Array.Empty<int>()); }
            catch (Exception e) { сообщение = "Не удалось запечь IK. " + e.Message; }
        }
        выбранный = кадр; ИзменитьСписок();
    }

    // После переноса цель задана относительно корня уже в новом кадре.
    // Запекаем её в обычные кривые, которые воспроизводит Animator.
    bool МожноЗапечь(int[] frames)
    {
        if (frames.Length == 0) return true;
        return МожноЗапечьЦели(документ.ИК.ключи.Where(k => frames.Contains(k.кадр)).SelectMany(k => k.цели));
    }

    bool МожноЗапечьЦели(IEnumerable<НастройкиИКАнимации.Цель> goals)
    {
        var list = goals.Where(g => g.вес > 0).ToArray();
        if (list.Length == 0) return true;
        if (!Подходит) { сообщение = "Выберите Humanoid Animator для запекания целей IK."; return false; }
        ПодготовитьПросмотр();
        if (preview == null) return false;
        foreach (var g in list)
        {
            int index = Array.FindIndex(части, p => p.конец == g.конец);
            if (index < 0 || preview.Кость(g.конец) == null ||
                части[index].конечность && (preview.Кость(части[index].начало) == null || preview.Кость(части[index].середина) == null))
            { сообщение = "Для одной из целей IK недоступна цепочка костей."; return false; }
        }
        return true;
    }

    int[] КадрыЦелей(params int[] frames) => документ.ИК.ключи
        .Where(k => frames.Contains(k.кадр) && k.цели.Count > 0).Select(k => k.кадр).Distinct().ToArray();

    void ЗапечьКадры(int[] frames, int[] дробныеБезЗапекания = null)
    {
        var poses = new List<(int frame, float[] muscles, Vector3 pos, Quaternion rot, Vector3 basePos, Quaternion baseRot, bool hips)>();
        var changed = new bool[HumanTrait.MuscleCount];
        foreach (int frame in frames.Distinct().OrderBy(f => f))
        {
            var key = документ.ИК.ключи.Find(k => k.кадр == frame);
            if (key == null || !key.цели.Any(g => g.вес > 0)) continue;
            preview.УстановитьКлип(документ.Клип);
            preview.Сэмплировать(документ.Время(frame));
            HumanPose before = preview.ПолнаяПоза();
            var beforeRoot = КореньИзПозы(before);
            bool hips = false;
            foreach (var g in key.цели.OrderBy(g => Array.FindIndex(части, p => p.конец == g.конец)))
            {
                if (g.вес <= 0) continue;
                // Дробный вес уже учтён в перенесённой позе. Повторное смешивание изменило бы её.
                if (g.вес < 1 && дробныеБезЗапекания != null && !дробныеБезЗапекания.Contains(frame)) continue;
                Часть part = части.First(p => p.конец == g.конец);
                Transform root = preview.Корень, bone = preview.Кость(g.конец);
                Vector3 pos = Наружу(g.положение);
                Quaternion rot = root.rotation * g.поворот;
                if (part.конечность)
                {
                    if (!ГуманоиднаяИК.Решить(preview.Кость(part.начало), preview.Кость(part.середина),
                        bone, pos, Наружу(g.подсказка), rot, g.вес))
                        throw new InvalidOperationException("Не удалось решить цепочку IK.");
                }
                else if (g.конец == HumanBodyBones.Hips)
                {
                    hips = true;
                    bone.position = Vector3.Lerp(bone.position, pos, g.вес);
                    bone.rotation = Quaternion.Slerp(bone.rotation, rot, g.вес);
                }
                else preview.ПовернутьКость(g.конец, Quaternion.Slerp(bone.rotation, rot, g.вес));
            }
            HumanPose after = preview.ПолнаяПоза();
            for (int i = 0; i < changed.Length; i++)
                changed[i] |= Mathf.Abs(after.muscles[i] - before.muscles[i]) >= .0005f;
            var rootPose = hips ? КореньИзПозы(after) : beforeRoot;
            poses.Add((frame, after.muscles, rootPose.pos, rootPose.rot, beforeRoot.pos, beforeRoot.rot, hips));
        }
        // Все позы вычислены на одной исходной версии. Ключи изменённых мышц
        // закрепляют результат каждого кадра при последующей интерполяции.
        bool rootChanged = poses.Any(p => p.hips);
        foreach (var p in poses)
        {
            var filter = (float[])p.muscles.Clone();
            for (int i = 0; i < filter.Length; i++) if (changed[i]) filter[i] += 1;
            документ.ЗаписатьПозу(p.frame, p.muscles, filter, null, false);
            if (rootChanged)
                документ.ЗаписатьКорень(p.frame, p.pos, p.rot, true, true, p.basePos, p.baseRot);
        }
        foreach (int frame in frames.Distinct())
            документ.ОтметитьЗапечённым(frame);
        пересобрать = обновить = true;
    }

    // У старых дробных целей исходная поза для смешивания неизвестна.
    bool ВыбратьДолю(bool unknown, out bool apply)
    {
        apply = false;
        if (!unknown) return true;
        int answer = EditorUtility.DisplayDialogComplex("Дробный вес IK",
            "Для целей без отметки запекания неизвестно, учтён ли вес в текущей позе.",
            "Запечь заново", "Сохранить текущую долю", "Отмена");
        apply = answer == 0;
        return answer != 2;
    }

    bool ВыбратьДоли(int[] frames, out int[] apply)
    {
        var fractional = документ.ИК.ключи.Where(k => frames.Contains(k.кадр) &&
            k.цели.Any(g => g.вес > 0 && g.вес < 1)).Select(k => k.кадр).Distinct().ToArray();
        if (!ВыбратьДолю(fractional.Length > 0, out bool bake)) { apply = Array.Empty<int>(); return false; }
        apply = bake ? fractional : Array.Empty<int>();
        return true;
    }

    bool ПодготовитьКСохранению()
    {
        int[] frames = документ.КлючиБезЗапекания();
        if (frames.Length == 0) return true;
        if (!МожноЗапечь(frames))
        {
            EditorUtility.DisplayDialog("Цели IK не запечены", сообщение, "ОК");
            return false;
        }
        if (!ВыбратьДоли(frames, out int[] fractional)) return false;
        документ.НачатьИзменение();
        try { ЗапечьКадры(frames, fractional); ИзменитьСписок(); return true; }
        catch
        {
            документ.Отменить(); ИзменитьСписок(); throw;
        }
    }

    void ЗаписатьКлюч()
    {
        ПодготовитьПросмотр();
        if (preview == null) return;
        HumanPose p = preview.ПолнаяПоза();
        preview.Сэмплировать(документ.Время(кадр));
        float[] before = preview.Мышцы();
        preview.Применить(ref p);
        документ.ЗаписатьПолнуюПозу(кадр, p.muscles, before);
        // Полная ручная поза заменяет прежние цели этого кадра.
        документ.ИК.ключи.RemoveAll(k => k.кадр == кадр);
        выбранный = кадр; ИзменитьСписок();
    }

    void Отразить()
    {
        ПодготовитьПросмотр();
        if (preview == null) return;
        HumanPose p = preview.ПолнаяПоза();
        var root = КореньИзПозы(p);
        var originalRoot = КореньИзПозы(p);
        preview.Сэмплировать(документ.Время(кадр));
        float[] before = preview.Мышцы();
        preview.Применить(ref p);
        root.pos.x *= -1;
        root.rot = new Quaternion(root.rot.x, -root.rot.y, -root.rot.z, root.rot.w);
        документ.ЗаписатьПолнуюПозу(кадр, РедактированиеКлипа.Зеркало(p.muscles), before);
        if (зеркалитьКорень) документ.ЗаписатьКорень(кадр, root.pos, root.rot, true, true, originalRoot.pos, originalRoot.rot);
        var k = документ.ИК.ключи.Find(x => x.кадр == кадр);
        if (k != null) for (int i = 0; i < k.цели.Count; i++) k.цели[i] = РедактированиеКлипа.Зеркало(k.цели[i]);
        выбранный = кадр; ИзменитьСписок();
    }

    void Перенести(int from, int to, bool copy)
    {
        играет = false;
        if (документ == null) return;
        if (from != to && ключи.Contains(to) && !EditorUtility.DisplayDialog("Кадр занят",
            copy ? "Заменить ключи целевого кадра копией?" : "Поменять местами ключи двух кадров?",
            copy ? "Заменить" : "Поменять", "Отмена")) return;
        int[] goals = КадрыЦелей(copy ? new[] { from } : new[] { from, to });
        if (!МожноЗапечь(goals)) return;
        var unbaked = new HashSet<int>(документ.КлючиБезЗапекания());
        int[] affected = (copy ? new[] { from } : new[] { from, to }).Where(unbaked.Contains).ToArray();
        if (!ВыбратьДоли(affected, out int[] apply)) return;
        var fractional = new List<int>();
        if (apply.Contains(from)) fractional.Add(to);
        if (!copy && apply.Contains(to)) fractional.Add(from);
        if (документ.ПеренестиКадр(from, to, copy))
        {
            try { if (goals.Length > 0) ЗапечьКадры(copy ? new[] { to } : new[] { from, to }, fractional.ToArray()); }
            catch (Exception e) { документ.Отменить(); ИзменитьСписок(); сообщение = "Не удалось запечь IK. " + e.Message; return; }
            выбранный = to; кадрНазначения = to; Перейти(to); ИзменитьСписок(); сообщение = "";
        }
        else сообщение = "Выберите свободный кадр и существующий ключ.";
    }

    void Удалить()
    {
        if (документ == null || !документ.УдалитьКадр(выбранный)) return;
        выбранный = -1; ИзменитьСписок(); сообщение = "";
    }

    void Копировать()
    {
        if (документ == null) return;
        буферКлюча = документ.КопироватьКадр(выбранный);
        буфер = буферКлюча != null ? выбранный : -1;
    }

    // Все способы вставки используют одну проверку, включая кадры только с IK.
    Func<string, string, bool> подтверждениеВставки;
    bool РазрешитьПерезапись(int frame)
    {
        if (документ == null) return false;
        bool occupied = документ.КлючевыеКадры().Contains(frame) ||
            документ.ИК.ключи.Any(k => k.кадр == frame && k.цели.Count > 0);
        if (!occupied) return true;
        const string message = "Заменить существующие ключи и цели IK этого кадра?";
        return подтверждениеВставки != null ? подтверждениеВставки("Кадр занят", message) :
            EditorUtility.DisplayDialog("Кадр занят", message, "Заменить", "Отмена");
    }

    void Вставить()
    {
        if (документ == null || буферКлюча == null) return;
        if (!РазрешитьПерезапись(кадр)) return;
        if (буферКлюча.ик != null && !МожноЗапечьЦели(буферКлюча.ик.цели)) return;
        bool unknownFraction = буферКлюча.безЗапекания && буферКлюча.ик != null &&
            буферКлюча.ик.цели.Any(g => g.вес > 0 && g.вес < 1);
        if (!ВыбратьДолю(unknownFraction, out bool applyFraction)) return;
        играет = false;
        if (документ.ВставитьКадр(буферКлюча, кадр))
        {
            try { if (буферКлюча.ик != null) ЗапечьКадры(new[] { кадр }, applyFraction ? new[] { кадр } : Array.Empty<int>()); }
            catch (Exception e) { документ.Отменить(); ИзменитьСписок(); сообщение = "Не удалось запечь IK. " + e.Message; return; }
            выбранный = кадр; кадрНазначения = кадр; ИзменитьСписок();
        }
    }

    void ГорячиеКлавиши()
    {
        Event e = Event.current;
        if (e == null || e.type != EventType.KeyDown || EditorGUIUtility.editingTextField || документ == null) return;
        bool окно = focusedWindow == this;
        if (!окно) return;
        bool ctrl = e.control || e.command;
        if (ctrl && e.keyCode == KeyCode.Z && (e.shift ? документ.МожноПовторить : документ.МожноОтменить)) { Отмена(e.shift); e.Use(); }
        else if (ctrl && e.keyCode == KeyCode.Y && документ.МожноПовторить) { Отмена(true); e.Use(); }
        else if (ctrl && e.keyCode == KeyCode.C && выбранный >= 0) { Копировать(); e.Use(); }
        else if (ctrl && e.keyCode == KeyCode.V && буферКлюча != null) { Вставить(); e.Use(); }
        else if (окно && выбранный >= 0 && (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace)) { Удалить(); e.Use(); }
        else if (окно && e.keyCode == KeyCode.Space) { Запустить(); e.Use(); }
    }

    protected virtual void OnGUI()
    {
        НарисоватьРабочееМесто();
    }

    void НарисоватьКрепления()
    {
        крепления = EditorGUILayout.Foldout(крепления, "Крепления предметов", true);
        if (!крепления) return;
        предмет = (GameObject)EditorGUILayout.ObjectField("Предмет", предмет, typeof(GameObject), true);
        сохранитьМир = EditorGUILayout.Toggle("Сохранить мировое положение", сохранитьМир);
        поиск = EditorGUILayout.TextField("Поиск части тела", поиск);
        прокрутка = EditorGUILayout.BeginScrollView(прокрутка, GUILayout.MaxHeight(130));
        foreach (HumanBodyBones b in ГуманоидныеКости.Все)
        {
            string label = ГуманоидныеКости.Название(b);
            if (label.IndexOf(поиск, StringComparison.OrdinalIgnoreCase) < 0 || ГуманоидныеКости.Найти(гуманоид, b) == null) continue;
            if (GUILayout.Toggle(костьПредмета == b, label, "Button")) костьПредмета = b;
        }
        EditorGUILayout.EndScrollView();
        Transform target = ГуманоидныеКости.Найти(гуманоид, костьПредмета);
        using (new EditorGUI.DisabledScope(предмет == null || EditorUtility.IsPersistent(предмет) || target == null ||
            (предмет != null && target != null && (target == предмет.transform || target.IsChildOf(предмет.transform)))))
        {
            if (GUILayout.Button("Прикрепить к выбранной части"))
            {
                Transform item = предмет.transform;
                Vector3 pos = сохранитьМир ? target.InverseTransformPoint(item.position) : Vector3.zero;
                Quaternion rot = сохранитьМир ? Quaternion.Inverse(target.rotation) * item.rotation : Quaternion.identity;
                var binding = предмет.GetComponent<КреплениеКГуманоиду>();
                if (binding == null) binding = Undo.AddComponent<КреплениеКГуманоиду>(предмет);
                Undo.RecordObject(binding, "Крепление к гуманоиду");
                binding.гуманоид = гуманоид; binding.часть = костьПредмета; binding.смещение = pos; binding.поворот = rot.eulerAngles;
                Undo.SetTransformParent(item, target, "Крепление к гуманоиду");
                Undo.RecordObject(item, "Смещение крепления"); binding.Прикрепить();
                PrefabUtility.RecordPrefabInstancePropertyModifications(binding);
                PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            }
        }
    }
}
#endif
