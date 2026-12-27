#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Подключается после заголовка стандартного инспектора, сохраняя редакторы компонентов.
[InitializeOnLoad]
internal static class ИнспекторДиагностикиRunity
{
    static readonly Dictionary<Component, List<ПроблемаRunity>> кэш = new();
    static ИнспекторДиагностикиRunity()
    {
        Editor.finishedDefaultHeaderGUI += Нарисовать;
        Undo.postprocessModifications += Изменения;
        Undo.undoRedoPerformed += Очистить;
        EditorApplication.hierarchyChanged += Очистить;
        EditorApplication.projectChanged += Очистить;
        EditorApplication.playModeStateChanged += _ => Очистить();
    }

    static UndoPropertyModification[] Изменения(UndoPropertyModification[] изменения) { Очистить(); return изменения; }
    internal static void Очистить() => кэш.Clear();

    static void Нарисовать(Editor редактор)
    {
        if (редактор == null || !(редактор.target is Component c) || !ДиагностикаRunity.Поддерживает(c)) return;
        foreach (Object цель in редактор.targets)
        {
            if (!(цель is Component компонент) || !ДиагностикаRunity.Поддерживает(компонент)) continue;
            if (!кэш.TryGetValue(компонент, out var проблемы))
            {
                if (кэш.Count >= 256) кэш.Clear();
                кэш[компонент] = проблемы = ДиагностикаRunity.Проверить(компонент);
            }
            if (!проблемы.Any(p => p.взаимодействие != КатегорияВзаимодействия.СовместнаяРабота)) continue;
            if (редактор.targets.Length > 1) EditorGUILayout.LabelField(компонент.name, EditorStyles.boldLabel);
            foreach (var проблема in проблемы)
                if (проблема.взаимодействие != КатегорияВзаимодействия.СовместнаяРабота) НарисоватьПроблему(проблема);
        }
    }

    internal static void НарисоватьПроблему(ПроблемаRunity проблема)
    {
        string категория = проблема.взаимодействие switch
        {
            КатегорияВзаимодействия.ВозможныйКонфликт => "Возможный конфликт\n",
            КатегорияВзаимодействия.Несовместимость => "Несовместимость\n",
            КатегорияВзаимодействия.СовместнаяРабота => "Совместная работа\n",
            _ => ""
        };
        EditorGUILayout.HelpBox(категория + проблема.причина + "\nЧто произойдёт: " + проблема.последствия
            + "\nКак исправить: " + проблема.исправление, проблема.важность);
        if (проблема.МожноИсправить && GUILayout.Button("Исправить с Undo"))
        {
            Undo.IncrementCurrentGroup();
            int группа = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Исправить настройку Runity");
            try { проблема.Исправить(); }
            finally { Undo.CollapseUndoOperations(группа); Очистить(); }
            GUIUtility.ExitGUI();
        }
    }
}

/// <summary>Проверяет загруженные сцены, включая выключенные объекты.</summary>
public static class ДиагностикаСценRunity
{
    public static IEnumerable<Scene> Сцены()
    {
        var stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null) { yield return stage.scene; yield break; }
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene сцена = SceneManager.GetSceneAt(i);
            if (сцена.IsValid() && сцена.isLoaded && !EditorSceneManager.IsPreviewScene(сцена)) yield return сцена;
        }
    }

    public static List<ПроблемаRunity> Проверить()
    {
        var результат = new List<ПроблемаRunity>();
        foreach (Scene сцена in Сцены())
            foreach (GameObject корень in сцена.GetRootGameObjects())
                foreach (Transform часть in корень.GetComponentsInChildren<Transform>(true))
                {
                    if ((часть.gameObject.hideFlags & HideFlags.DontSaveInEditor) != 0) continue;
                    int пропущено = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(часть.gameObject);
                    if (пропущено > 0)
                        результат.Add(new ПроблемаRunity(часть.transform, "", "На объекте отсутствуют скрипты: " + пропущено + ".",
                            "Поведение этих компонентов недоступно.", "Проверьте ссылки на скрипты в инспекторе Unity.",
                            MessageType.Error, null));
                    foreach (Component c in часть.GetComponents<Component>())
                        if (ДиагностикаRunity.Поддерживает(c)) результат.AddRange(ДиагностикаRunity.Проверить(c));
                }
        return результат;
    }
}

internal sealed class ОкноДиагностикиRunity : EditorWindow
{
    List<ПроблемаRunity> проблемы;
    Vector2 прокрутка;
    int вкладка;
    double следующийКадр;
    bool былаПроверка, обновлениеЗапланировано;
    static readonly string[] вкладки = { "Сцены", "События во время игры" };

    [MenuItem("Runity/Диагностика/Проверить сцену", false, 500)]
    public static void Открыть()
    {
        var окно = GetWindow<ОкноДиагностикиRunity>("Диагностика Runity");
        окно.minSize = new Vector2(460, 300);
        окно.Проверить();
    }

    void OnEnable()
    {
        EditorApplication.hierarchyChanged += Устарело;
        Undo.undoRedoPerformed += Устарело;
        Undo.postprocessModifications += Изменения;
        EditorApplication.projectChanged += Устарело;
        EditorApplication.playModeStateChanged += РежимИгры;
        EditorApplication.update += Обновить;
    }
    void OnDisable()
    {
        EditorApplication.hierarchyChanged -= Устарело;
        Undo.undoRedoPerformed -= Устарело;
        Undo.postprocessModifications -= Изменения;
        EditorApplication.projectChanged -= Устарело;
        EditorApplication.delayCall -= ОбновитьСписок;
        EditorApplication.playModeStateChanged -= РежимИгры;
        EditorApplication.update -= Обновить;
        if (ТрассаСобытий.Включена) ТрассаСобытий.Включена = false;
    }
    void РежимИгры(PlayModeStateChange состояние)
    {
        if (состояние == PlayModeStateChange.ExitingPlayMode || состояние == PlayModeStateChange.EnteredEditMode)
            ТрассаСобытий.Включена = false;
        Устарело();
    }
    UndoPropertyModification[] Изменения(UndoPropertyModification[] изменения) { Устарело(); return изменения; }
    void Устарело()
    {
        проблемы = null;
        if (былаПроверка && !обновлениеЗапланировано)
        {
            обновлениеЗапланировано = true;
            EditorApplication.delayCall += ОбновитьСписок;
        }
        Repaint();
    }
    void ОбновитьСписок()
    {
        обновлениеЗапланировано = false;
        if (this != null) Проверить();
    }
    void Обновить()
    {
        if (!Application.isPlaying || вкладка != 1 || EditorApplication.timeSinceStartup < следующийКадр) return;
        следующийКадр = EditorApplication.timeSinceStartup + 0.25;
        Repaint();
    }
    void Проверить() { былаПроверка = true; проблемы = ДиагностикаСценRunity.Проверить(); Repaint(); }

    void OnGUI()
    {
        вкладка = GUILayout.Toolbar(вкладка, вкладки);
        if (вкладка == 1) { РисоватьТрассу(); return; }
        EditorGUILayout.HelpBox("Проверяются загруженные сцены и выключенные объекты. В режиме редактирования префаба проверяется открытый префаб.", MessageType.None);
        if (GUILayout.Button("Проверить сцены")) Проверить();
        if (проблемы == null) { EditorGUILayout.LabelField("Запустите проверку, чтобы обновить список."); return; }
        if (проблемы.Count == 0) { EditorGUILayout.HelpBox("Проблем не найдено.", MessageType.Info); return; }
        EditorGUILayout.LabelField("Результаты проверки: " + проблемы.Count, EditorStyles.boldLabel);
        прокрутка = EditorGUILayout.BeginScrollView(прокрутка);
        foreach (var проблема in проблемы)
        {
            if (проблема.компонент == null) continue;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            if (GUILayout.Button(проблема.компонент.name + " / " + проблема.компонент.GetType().Name, EditorStyles.linkLabel))
                Перейти(проблема.компонент);
            if (!string.IsNullOrEmpty(проблема.поле)) EditorGUILayout.LabelField(проблема.поле, EditorStyles.miniLabel);
            ИнспекторДиагностикиRunity.НарисоватьПроблему(проблема);
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndScrollView();
    }

    static void Перейти(Object объект)
    {
        if (объект == null) return;
        Selection.activeObject = объект;
        EditorGUIUtility.PingObject(объект);
    }

    void РисоватьТрассу()
    {
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Запустите игру и включите журнал, чтобы увидеть вызовы, условия и выбранные ветви.", MessageType.Info);
            return;
        }
        ТрассаСобытий.Включена = EditorGUILayout.Toggle("Записывать события", ТрассаСобытий.Включена);
        if (GUILayout.Button("Очистить журнал")) ТрассаСобытий.Очистить();
        EditorGUILayout.HelpBox("Журнал хранит последние 256 записей. Отключите запись, чтобы остановить обновление данных.", MessageType.None);
        var записи = ТрассаСобытий.Снимок();
        прокрутка = EditorGUILayout.BeginScrollView(прокрутка);
        for (int i = записи.Length - 1; i >= 0; i--)
        {
            var запись = записи[i];
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"Кадр {запись.кадр} · {запись.этап}", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(запись.событие ?? "", EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField(запись.сообщение ?? "", EditorStyles.wordWrappedLabel);
            if (запись.владелец != null && GUILayout.Button("Выбрать объект", EditorStyles.linkLabel)) Перейти(запись.владелец);
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndScrollView();
    }
}
#endif
