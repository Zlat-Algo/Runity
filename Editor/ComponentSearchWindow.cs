using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Runity.ComponentSearch
{
    /// <summary>Добавление компонентов Runity к выбранным объектам сцены.</summary>
    public sealed class ComponentSearchWindow : EditorWindow
    {
        [SerializeField] string query = "";
        [SerializeField] Vector2 scroll;
        List<ComponentEntry> results;
        string notice = "";
        int selected;
        bool focusSearch;
        bool keyboardSelection, scrollToSelection;
        GUIStyle descriptionStyle;

        [MenuItem("Runity/Редакторы/Поиск компонентов", false, 54)]
        [MenuItem("GameObject/Runity/Найти компонент…", false, 48)]
        public static void Open()
        {
            var window = GetWindow<ComponentSearchWindow>("Поиск компонентов");
            window.minSize = new Vector2(460, 280);
            window.focusSearch = true;
            window.Show();
            window.Focus();
            window.Repaint();
        }

        void OnEnable()
        {
            Selection.selectionChanged += SelectionChanged;
            results = null;
        }

        void OnDisable() => Selection.selectionChanged -= SelectionChanged;

        void SelectionChanged()
        {
            notice = "";
            Repaint();
        }

        void RefreshResults()
        {
            results = ComponentSearch.Find(ComponentCatalog.Entries, query);
            selected = Mathf.Clamp(selected, 0, Math.Max(0, results.Count - 1));
            scroll = Vector2.zero;
        }

        public static GameObject[] SceneSelection() => Selection.gameObjects
            .Where(go => go != null && !EditorUtility.IsPersistent(go) && go.scene.IsValid() && go.scene.isLoaded)
            .Distinct().ToArray();

        /// <summary>Добавляет компонент к объектам сцены с поддержкой Undo.</summary>
        public static (int added, int skipped, int failed) Add(Type type, IEnumerable<GameObject> targets)
        {
            if (type == null || !ComponentCatalog.Entries.Any(e => e.Type == type))
                throw new ArgumentException("Тип отсутствует в меню Runity.", nameof(type));
            int added = 0, skipped = 0, failed = 0;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Добавить " + type.Name);
            try
            {
                foreach (GameObject go in targets.Where(go => go != null).Distinct())
                {
                    if (EditorUtility.IsPersistent(go) || !go.scene.IsValid() || !go.scene.isLoaded ||
                        (Attribute.IsDefined(type, typeof(DisallowMultipleComponent), true) && go.GetComponent(type) != null))
                    {
                        skipped++;
                        continue;
                    }
                    try
                    {
                        if (Undo.AddComponent(go, type) != null) added++;
                        else failed++;
                    }
                    catch (Exception exception)
                    {
                        failed++;
                        Debug.LogException(exception, go);
                    }
                }
            }
            finally { Undo.CollapseUndoOperations(group); }
            return (added, skipped, failed);
        }

        void AddSelected(ComponentEntry entry, GameObject[] targets)
        {
            var result = Add(entry.Type, targets);
            notice = $"Добавлено: {result.added}. Пропущено: {result.skipped}. Ошибок: {result.failed}.";
            Repaint();
        }

        /// <summary>Определяет результат обработки стрелок и Enter.</summary>
        public static (int index, bool moved, bool add) KeyboardResult(KeyCode key, int index, int count, bool navigated, bool hasQuery)
        {
            if (count <= 0) return (0, false, false);
            index = Mathf.Clamp(index, 0, count - 1);
            if (key == KeyCode.DownArrow || key == KeyCode.UpArrow)
                return (Mathf.Clamp(index + (key == KeyCode.DownArrow ? 1 : -1), 0, count - 1), true, false);
            if ((key == KeyCode.Return || key == KeyCode.KeypadEnter) && (hasQuery || navigated))
                return (navigated ? index : 0, false, true);
            return (index, false, false);
        }

        void OnGUI()
        {
            if (descriptionStyle == null)
                descriptionStyle = new GUIStyle(EditorStyles.wordWrappedLabel) { richText = false };
            if (results == null) RefreshResults();
            GameObject[] targets = SceneSelection();

            EditorGUILayout.LabelField("Поиск компонентов Runity", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Введите задачу или название. Enter добавляет первый результат, ↑↓ выбирают другой.", EditorStyles.wordWrappedMiniLabel);
            // Обрабатываем клавиши до TextField, который может перехватить стрелки и Enter.
            Event current = Event.current;
            if (current.type == EventType.KeyDown)
            {
                var action = KeyboardResult(current.keyCode, selected, results.Count, keyboardSelection, !string.IsNullOrWhiteSpace(query));
                if (action.moved)
                {
                    selected = action.index;
                    keyboardSelection = true;
                    scrollToSelection = true;
                    current.Use();
                    Repaint();
                }
                else if (action.add && targets.Length > 0 && !EditorApplication.isCompiling)
                {
                    current.Use();
                    AddSelected(results[action.index], targets);
                    keyboardSelection = false;
                }
            }
            EditorGUILayout.BeginHorizontal();
            GUI.SetNextControlName("ComponentQuery");
            EditorGUI.BeginChangeCheck();
            string next = EditorGUILayout.TextField(query, EditorStyles.toolbarSearchField);
            if (EditorGUI.EndChangeCheck())
            {
                query = next;
                selected = 0;
                keyboardSelection = false;
                notice = "";
                RefreshResults();
            }
            if (GUILayout.Button("Очистить", EditorStyles.miniButton, GUILayout.Width(68)))
            {
                query = "";
                selected = 0;
                keyboardSelection = false;
                notice = "";
                RefreshResults();
                focusSearch = true;
            }
            EditorGUILayout.EndHorizontal();
            if (focusSearch)
            {
                EditorGUI.FocusTextInControl("ComponentQuery");
                focusSearch = false;
            }

            string targetLabel = targets.Length == 0 ? "Выберите объект в Hierarchy." :
                targets.Length == 1 ? "Объект: " + targets[0].name : "Выбрано объектов: " + targets.Length;
            EditorGUILayout.LabelField(targetLabel, EditorStyles.boldLabel);
            if (!string.IsNullOrEmpty(notice)) EditorGUILayout.HelpBox(notice, MessageType.Info);
            EditorGUILayout.LabelField($"Найдено: {results.Count}", EditorStyles.miniLabel);

            if (results.Count == 0)
            {
                EditorGUILayout.HelpBox("Ничего не найдено. Попробуйте другое описание или название.", MessageType.Info);
                return;
            }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            for (int i = 0; i < results.Count; i++)
            {
                ComponentEntry entry = results[i];
                Color background = GUI.backgroundColor;
                if (i == selected && keyboardSelection) GUI.backgroundColor = new Color(.55f, .75f, 1f);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    GUI.backgroundColor = background;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(entry.Name, i == selected ? EditorStyles.boldLabel : EditorStyles.label))
                        {
                            selected = i;
                            keyboardSelection = false;
                            Repaint();
                        }
                        GUILayout.FlexibleSpace();
                        using (new EditorGUI.DisabledScope(targets.Length == 0 || EditorApplication.isCompiling))
                        {
                            if (GUILayout.Button("Добавить", EditorStyles.miniButton, GUILayout.Width(76)))
                                AddSelected(entry, targets);
                        }
                    }
                    EditorGUILayout.LabelField(entry.Category + "  ·  " + entry.Type.Name, EditorStyles.miniLabel);
                    EditorGUILayout.LabelField(entry.Description, descriptionStyle);
                    if (!string.IsNullOrEmpty(entry.Hint))
                        EditorGUILayout.LabelField(entry.Hint, EditorStyles.wordWrappedMiniLabel);
                }
                if (scrollToSelection && i == selected && Event.current.type == EventType.Repaint)
                {
                    GUI.ScrollTo(GUILayoutUtility.GetLastRect());
                    scrollToSelection = false;
                }
            }
            EditorGUILayout.EndScrollView();
        }
    }

    // Быстрый вход рядом с обычными средствами инспектора GameObject.
    [InitializeOnLoad]
    static class ComponentSearchHeader
    {
        static ComponentSearchHeader() => UnityEditor.Editor.finishedDefaultHeaderGUI += Draw;

        static void Draw(UnityEditor.Editor editor)
        {
            if (editor == null || !(editor.target is GameObject go) || EditorUtility.IsPersistent(go)) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Поиск компонентов Runity", EditorStyles.miniButton)) ComponentSearchWindow.Open();
            }
        }
    }
}
