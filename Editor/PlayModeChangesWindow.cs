using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Runity.PlayModeChanges.Editor
{
    /// <summary>Просмотр и ручной выбор изменений сцены после остановки игры.</summary>
    public sealed class PlayModeChangesWindow : EditorWindow
    {
        sealed class Group
        {
            public string Key, ObjectName, ComponentName, SceneName;
            public readonly List<PlayModeChange> Fields = new();
        }

        const int GroupsPerPage = 60;
        static readonly string[] Filters = { "Все", "Трансформации", "Компоненты" };
        [SerializeField] string search = "", objectFilter = "";
        [SerializeField] int filter;
        [SerializeField] Vector2 scroll;
        [SerializeField] int page;
        readonly HashSet<string> selected = new();
        readonly HashSet<string> folded = new();
        readonly HashSet<string> details = new();
        List<PlayModeChange> fields = new();
        List<Group> groups = new();
        bool dirty = true;
        string notice = "";

        [MenuItem("Runity/Редакторы/Изменения Play Mode", false, 53)]
        public static void Open()
        {
            var window = GetWindow<PlayModeChangesWindow>("Изменения Play Mode");
            window.minSize = new Vector2(460, 300);
            window.objectFilter = "";
            if (PlayModeChanges.IsPlaying) PlayModeChanges.Refresh();
            window.Reload();
            window.Show();
        }

        internal static void OpenFor(GameObject target)
        {
            Open();
            var window = GetWindow<PlayModeChangesWindow>();
            window.search = "";
            window.objectFilter = target != null ? GlobalObjectId.GetGlobalObjectIdSlow(target).ToString() : "";
            window.Invalidate();
        }

        void OnEnable()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            // После перезагрузки домена ядро может восстановить снимок позднее.
            EditorApplication.delayCall += Reload;
        }

        void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.delayCall -= Reload;
        }

        void OnPlayMode(PlayModeStateChange state)
        {
            selected.Clear();
            folded.Clear();
            details.Clear();
            notice = "";
            EditorApplication.delayCall -= Reload;
            EditorApplication.delayCall += Reload;
        }

        void Reload()
        {
            if (this == null) return;
            fields = PlayModeChanges.Changes?.ToList() ?? new List<PlayModeChange>();
            selected.Clear();
            Invalidate();
        }

        void Invalidate()
        {
            dirty = true;
            page = 0;
            scroll = Vector2.zero;
            Repaint();
        }

        static bool Matches(PlayModeChange field, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            bool Has(string value) => (value ?? "").IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
            return Has(field.ObjectName) || Has(field.SceneName) || Has(field.ComponentName) ||
                Has(field.Label) || Has(field.PropertyPath) || Has(field.Before) || Has(field.After);
        }

        void BuildGroups()
        {
            string query = (search ?? "").Trim();
            IEnumerable<PlayModeChange> shown = fields.Where(f =>
                (string.IsNullOrEmpty(objectFilter) || f.ObjectId == objectFilter) &&
                (filter == 0 || (filter == 1) == f.IsTransform) && Matches(f, query));
            groups = shown.GroupBy(f => f.ComponentId).Select(g =>
            {
                var first = g.First();
                var group = new Group
                {
                    Key = g.Key, ObjectName = first.ObjectName, ComponentName = first.ComponentName,
                    SceneName = first.SceneName
                };
                group.Fields.AddRange(g);
                return group;
            }).OrderBy(g => g.SceneName, StringComparer.CurrentCultureIgnoreCase)
              .ThenBy(g => g.ObjectName, StringComparer.CurrentCultureIgnoreCase)
              .ThenBy(g => g.ComponentName, StringComparer.CurrentCultureIgnoreCase)
              .ThenBy(g => g.Key, StringComparer.Ordinal).ToList();
            dirty = false;
        }

        void OnGUI()
        {
            DrawToolbar();
            if (dirty && Event.current.type == EventType.Layout) BuildGroups();

            bool playing = PlayModeChanges.IsPlaying;
            EditorGUILayout.HelpBox(playing
                ? "Измените настройки в игре и обновите список. После остановки выберите, что сохранить."
                : "Отметьте нужные поля. Игровое состояние попадёт в сцену только при явном выборе.", MessageType.Info);
            if (!string.IsNullOrEmpty(PlayModeChanges.Status))
                EditorGUILayout.LabelField(PlayModeChanges.Status, EditorStyles.wordWrappedMiniLabel);
            if (!string.IsNullOrEmpty(notice))
                EditorGUILayout.LabelField(notice, EditorStyles.wordWrappedMiniLabel);

            if (fields.Count == 0)
                EditorGUILayout.LabelField(PlayModeChanges.HasSnapshot ? "Изменений пока нет." :
                    "Запустите игру, чтобы получить исходное состояние.", EditorStyles.wordWrappedLabel);
            else if (groups.Count == 0)
                EditorGUILayout.LabelField("По выбранному фильтру ничего не найдено.", EditorStyles.wordWrappedLabel);

            int pages = Math.Max(1, (groups.Count + GroupsPerPage - 1) / GroupsPerPage);
            page = Mathf.Clamp(page, 0, pages - 1);
            if (pages > 1)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(page == 0))
                        if (GUILayout.Button("‹", EditorStyles.miniButtonLeft, GUILayout.Width(28))) { page--; scroll = Vector2.zero; }
                    GUILayout.Label($"{page + 1} / {pages}", EditorStyles.centeredGreyMiniLabel, GUILayout.Width(65));
                    using (new EditorGUI.DisabledScope(page == pages - 1))
                        if (GUILayout.Button("›", EditorStyles.miniButtonRight, GUILayout.Width(28))) { page++; scroll = Vector2.zero; }
                    GUILayout.FlexibleSpace();
                }
            }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var group in groups.Skip(page * GroupsPerPage).Take(GroupsPerPage)) DrawGroup(group, playing);
            EditorGUILayout.EndScrollView();
            DrawFooter(playing);
        }

        void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUI.BeginChangeCheck();
                string nextSearch = GUILayout.TextField(search ?? "", EditorStyles.toolbarSearchField, GUILayout.MinWidth(80));
                int nextFilter = EditorGUILayout.Popup(filter, Filters, EditorStyles.toolbarPopup, GUILayout.Width(115));
                if (EditorGUI.EndChangeCheck())
                {
                    search = nextSearch;
                    filter = nextFilter;
                    Invalidate();
                }
                using (new EditorGUI.DisabledScope(!PlayModeChanges.IsPlaying || EditorApplication.isCompiling))
                    if (GUILayout.Button("Обновить", EditorStyles.toolbarButton))
                    {
                        PlayModeChanges.Refresh();
                        notice = "";
                        Reload();
                    }
            }
            if (!string.IsNullOrEmpty(objectFilter))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("Показан выбранный объект", EditorStyles.miniLabel);
                    if (GUILayout.Button("Все объекты", EditorStyles.miniButton)) { objectFilter = ""; Invalidate(); }
                }
            }
        }

        void DrawGroup(Group group, bool playing)
        {
            int available = group.Fields.Count(f => string.IsNullOrEmpty(f.Problem));
            int checkedCount = group.Fields.Count(f => selected.Contains(f.Id));
            bool open = !folded.Contains(group.Key);
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                using (new EditorGUI.DisabledScope(playing || available == 0))
                {
                    bool oldMixed = EditorGUI.showMixedValue;
                    EditorGUI.showMixedValue = checkedCount > 0 && checkedCount < available;
                    bool check = GUILayout.Toggle(checkedCount == available && available > 0,
                        new GUIContent("", "Выбрать доступные поля этого компонента в текущем фильтре"), GUILayout.Width(17));
                    EditorGUI.showMixedValue = oldMixed;
                    if (check != (checkedCount == available && available > 0))
                        foreach (var field in group.Fields)
                            if (string.IsNullOrEmpty(field.Problem))
                            {
                                if (check) selected.Add(field.Id); else selected.Remove(field.Id);
                            }
                }
                var title = $"{group.SceneName} / {group.ObjectName} / {group.ComponentName}";
                bool expanded = EditorGUILayout.Foldout(open, new GUIContent(title, title), true, EditorStyles.foldoutHeader);
                if (expanded != open)
                {
                    if (expanded) folded.Remove(group.Key); else folded.Add(group.Key);
                }
                GUILayout.FlexibleSpace();
                GUILayout.Label(checkedCount > 0 ? $"{checkedCount}/{available}" : $"{group.Fields.Count}", EditorStyles.miniLabel);
            }
            if (!expandedGroup(group.Key)) return;
            EditorGUI.indentLevel++;
            foreach (var field in group.Fields) DrawField(field, playing);
            EditorGUI.indentLevel--;
        }

        bool expandedGroup(string key) => !folded.Contains(key);

        static string Preview(string value)
        {
            string line = (value ?? "").Split('\n')[0];
            return line.Length > 55 ? line.Substring(0, 55) + "…" : line;
        }

        void DrawValue(string title, string value)
        {
            EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
            var content = new GUIContent(value ?? "");
            float height = EditorStyles.wordWrappedLabel.CalcHeight(content, Mathf.Max(150, position.width - 55));
            EditorGUILayout.SelectableLabel(content.text, EditorStyles.wordWrappedLabel, GUILayout.Height(Mathf.Max(22, height)));
        }

        void DrawField(PlayModeChange field, bool playing)
        {
            bool available = string.IsNullOrEmpty(field.Problem);
            bool isSelected = selected.Contains(field.Id);
            bool expanded = details.Contains(field.Id);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(playing || !available))
                {
                    bool next = GUILayout.Toggle(isSelected, GUIContent.none, GUILayout.Width(18));
                    if (next != isSelected)
                    {
                        if (next) selected.Add(field.Id); else selected.Remove(field.Id);
                    }
                }
                bool nextExpanded = EditorGUILayout.Foldout(expanded,
                    new GUIContent(field.Label, field.PropertyPath), true);
                if (nextExpanded != expanded)
                {
                    if (nextExpanded) details.Add(field.Id); else details.Remove(field.Id);
                }
                GUILayout.Label(new GUIContent(Preview(field.Before), "До игры\n" + field.Before), EditorStyles.miniLabel, GUILayout.MinWidth(35));
                GUILayout.Label("→", EditorStyles.centeredGreyMiniLabel, GUILayout.Width(16));
                GUILayout.Label(new GUIContent(Preview(field.After), "После игры\n" + field.After), EditorStyles.miniLabel, GUILayout.MinWidth(35));
            }
            if (expanded)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.LabelField(field.PropertyPath, EditorStyles.miniLabel);
                DrawValue("До игры", field.Before);
                DrawValue("После игры", field.After);
                EditorGUI.indentLevel--;
            }
            if (field.Original?.IsArray == true && field.Modified?.IsArray == true && available)
                EditorGUILayout.LabelField("Будет перенесён весь массив с его элементами.", EditorStyles.wordWrappedMiniLabel);
            if (!available)
                EditorGUILayout.LabelField(field.Problem, EditorStyles.wordWrappedMiniLabel);
        }

        void DrawFooter(bool playing)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label($"Выбрано {selected.Count}", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(selected.Count == 0))
                    if (GUILayout.Button("Снять выбор", EditorStyles.toolbarButton)) selected.Clear();
                using (new EditorGUI.DisabledScope(playing || !PlayModeChanges.HasSnapshot))
                    if (GUILayout.Button("Забыть снимок", EditorStyles.toolbarButton) &&
                        EditorUtility.DisplayDialog("Забыть снимок?", "Несохранённые изменения больше не будут доступны в этом окне.", "Забыть", "Отмена"))
                    {
                        PlayModeChanges.Clear();
                        notice = "Снимок удалён.";
                        Reload();
                    }
                using (new EditorGUI.DisabledScope(playing || selected.Count == 0 || EditorApplication.isCompiling))
                    if (GUILayout.Button("Сохранить выбранное", EditorStyles.toolbarButton))
                    {
                        var chosen = fields.Where(f => selected.Contains(f.Id) && string.IsNullOrEmpty(f.Problem)).ToList();
                        notice = PlayModeChanges.Apply(chosen);
                        Reload();
                    }
            }
        }
    }

    [InitializeOnLoad]
    static class PlayModeChangesHeader
    {
        static PlayModeChangesHeader() => UnityEditor.Editor.finishedDefaultHeaderGUI += Draw;

        static void Draw(UnityEditor.Editor editor)
        {
            if (!PlayModeChanges.IsPlaying || editor == null || !(editor.target is GameObject go) ||
                EditorUtility.IsPersistent(go) || Selection.gameObjects.Length != 1 || Selection.activeGameObject != go) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("Изменения Play Mode", "Открыть изменения и найти выбранный объект"),
                    EditorStyles.miniButton)) PlayModeChangesWindow.OpenFor(go);
            }
        }
    }
}
