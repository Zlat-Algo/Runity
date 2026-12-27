using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Runity.ComponentSearch
{
    /// <summary>Единый выбор результата для мыши и клавиатуры.</summary>
    public sealed class ComponentResultSelection
    {
        public int Index { get; private set; } = -1;
        public void Reset(int count, bool hasQuery) => Index = count > 0 && hasQuery ? 0 : -1;
        public void Select(int index, int count) => Index = index >= 0 && index < count ? index : -1;

        public (bool moved, bool add) HandleKey(KeyCode key, int count)
        {
            if (count <= 0) { Index = -1; return (false, false); }
            if (key == KeyCode.DownArrow || key == KeyCode.UpArrow)
            {
                Index = Index < 0 ? (key == KeyCode.DownArrow ? 0 : count - 1) :
                    Mathf.Clamp(Index + (key == KeyCode.DownArrow ? 1 : -1), 0, count - 1);
                return (true, false);
            }
            return (false, Index >= 0 && Index < count && (key == KeyCode.Return || key == KeyCode.KeypadEnter));
        }
    }

    /// <summary>Добавление компонентов Runity к выбранным объектам сцены.</summary>
    public sealed class ComponentSearchWindow : EditorWindow
    {
        [SerializeField] string query = "";
        [SerializeField] Vector2 scroll;
        List<ComponentEntry> results;
        string notice = "";
        readonly ComponentResultSelection selection = new ComponentResultSelection();
        bool focusSearch;
        bool scrollToSelection;
        GUIStyle descriptionStyle;
        Rect[] rowRects = Array.Empty<Rect>();
        readonly HashSet<string> expandedCategories = new HashSet<string>();
        readonly HashSet<Type> expandedDescriptions = new HashSet<Type>();

        [MenuItem("Runity/Поиск компонентов", false, 100)]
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
            selection.Reset(results.Count, !string.IsNullOrWhiteSpace(query));
            rowRects = new Rect[results.Count];
            scroll = Vector2.zero;
        }

        static bool RowHit(EventType type, int button, Rect row, Vector2 position) =>
            type == EventType.MouseDown && button == 0 && row.Contains(position);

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
            var selection = new ComponentResultSelection();
            if (navigated) selection.Select(index, count);
            else selection.Reset(count, hasQuery);
            var action = selection.HandleKey(key, count);
            return (selection.Index, action.moved, action.add);
        }

        void OnGUI()
        {
            if (descriptionStyle == null)
                descriptionStyle = new GUIStyle(EditorStyles.wordWrappedLabel) { richText = false };
            if (results == null) RefreshResults();
            GameObject[] targets = SceneSelection();

            EditorGUILayout.LabelField("Поиск компонентов Runity", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Введите задачу или название, даже одну букву. Стрелки выбирают результат, Enter добавляет компонент.", EditorStyles.wordWrappedMiniLabel);
            // Обрабатываем клавиши до TextField, который может перехватить стрелки и Enter.
            Event current = Event.current;
            if (current.type == EventType.KeyDown)
            {
                var action = selection.HandleKey(current.keyCode, string.IsNullOrWhiteSpace(query) ? 0 : results.Count);
                if (action.moved)
                {
                    scrollToSelection = true;
                    current.Use();
                    Repaint();
                }
                else if (action.add && targets.Length > 0 && !EditorApplication.isCompiling)
                {
                    current.Use();
                    AddSelected(results[selection.Index], targets);
                }
            }
            EditorGUILayout.BeginHorizontal();
            GUI.SetNextControlName("ComponentQuery");
            EditorGUI.BeginChangeCheck();
            string next = EditorGUILayout.TextField(query, EditorStyles.toolbarSearchField);
            if (EditorGUI.EndChangeCheck())
            {
                query = next;
                notice = "";
                RefreshResults();
            }
            if (GUILayout.Button("Очистить", EditorStyles.miniButton, GUILayout.Width(68)))
            {
                query = "";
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
            // Keep the entire catalog available while presenting a compact overview.
            // Filtering still uses the same result indices for keyboard and mouse.
            bool overview = string.IsNullOrWhiteSpace(query);
            string category = null;
            bool categoryOpen = false;
            for (int i = 0; i < results.Count; i++)
            {
                ComponentEntry entry = results[i];
                if (overview && category != entry.Category)
                {
                    category = entry.Category;
                    var members = results.Where(e => e.Category == category).ToList();
                    string examples = string.Join(", ", members.Take(3).Select(e => e.Name));
                    categoryOpen = EditorGUILayout.Foldout(expandedCategories.Contains(category),
                        new GUIContent(category + " (" + members.Count + ")", examples), true);
                    if (categoryOpen) expandedCategories.Add(category);
                    else expandedCategories.Remove(category);
                    if (!categoryOpen)
                        EditorGUILayout.LabelField(examples, EditorStyles.wordWrappedMiniLabel);
                }
                if (overview && !categoryOpen) continue;
                Color background = GUI.backgroundColor;
                if (i == selection.Index) GUI.backgroundColor = new Color(.55f, .75f, 1f);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    GUI.backgroundColor = background;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(entry.Name, i == selection.Index ? EditorStyles.boldLabel : EditorStyles.label))
                        {
                            selection.Select(i, results.Count);
                            Repaint();
                        }
                        GUILayout.FlexibleSpace();
                        using (new EditorGUI.DisabledScope(targets.Length == 0 || EditorApplication.isCompiling))
                        {
                            if (GUILayout.Button("Добавить", EditorStyles.miniButton, GUILayout.Width(76)))
                            {
                                selection.Select(i, results.Count);
                                AddSelected(entry, targets);
                            }
                        }
                    }
                    EditorGUILayout.LabelField(entry.Description, descriptionStyle);
                    if (!string.IsNullOrEmpty(entry.Hint))
                    {
                        bool expanded = EditorGUILayout.Foldout(expandedDescriptions.Contains(entry.Type), "Пример", true);
                        if (expanded)
                        {
                            expandedDescriptions.Add(entry.Type);
                            EditorGUILayout.LabelField(entry.Hint, EditorStyles.wordWrappedMiniLabel);
                        }
                        else expandedDescriptions.Remove(entry.Type);
                    }
                }
                // GetLastRect is valid during Repaint. Mouse events use that same
                // layout, in the scroll view's local coordinates.
                if (Event.current.type == EventType.Repaint)
                    rowRects[i] = GUILayoutUtility.GetLastRect();
                if (RowHit(Event.current.type, Event.current.button, rowRects[i], Event.current.mousePosition))
                {
                    selection.Select(i, results.Count);
                    Event.current.Use();
                    Repaint();
                }
                if (scrollToSelection && i == selection.Index && Event.current.type == EventType.Repaint)
                {
                    GUI.ScrollTo(rowRects[i]);
                    scrollToSelection = false;
                }
            }
            EditorGUILayout.EndScrollView();
        }
    }

}
