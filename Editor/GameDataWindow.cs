using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Runity.GameData.Editor
{
    public sealed class GameDataWindow : EditorWindow
    {
        sealed class Row
        {
            public ScriptableObject asset;
            public string key, path, search;
            public bool editable;
            public readonly Dictionary<string, object> values = new();
            public readonly Dictionary<string, string> texts = new();
        }

        sealed class Column
        {
            public string path, label;
            public SerializedPropertyType kind;
            public Type fieldType;
            public float width = 145;
        }

        enum Scope { Все, Доступные, СПроблемами }
        const float RowHeight = 24, HeaderHeight = 23, NameWidth = 210, TypeWidth = 145;
        const string NameColumn = "@name", TypeColumn = "@type";
        [SerializeField] string typeName = "", folder = "Assets", query = "", filterText = "";
        [SerializeField] string filterField = "", sortField = NameColumn;
        [SerializeField] bool ascending = true;
        [SerializeField] Scope scope;
        [SerializeField] Vector2 tableScroll, inspectorScroll;
        [SerializeField] float inspectorHeight = 230;
        [SerializeField] string bulkField = "", renameText = "";
        [SerializeField] bool renaming;

        List<Type> types = new();
        Type type;
        List<Row> rows = new(), visible = new();
        List<Column> columns = new();
        readonly HashSet<string> selection = new();
        readonly HashSet<string> shown = new();
        readonly Dictionary<string, List<ПроблемаИгровыхДанных>> diagnostics = new();
        bool diagnosticsComplete, refreshPending;
        double refreshAt;
        List<Column> commonColumns;
        bool selectionChanged = true;
        string anchor, message = "", columnsType = "";
        UnityEditor.Editor inspector;
        Object inspected;
        object bulkValue;
        string bulkValueField;

        [MenuItem("Runity/Редакторы/Редактор игровых данных", false, 203)]
        public static void Open()
        {
            var window = GetWindow<GameDataWindow>("Игровые данные");
            window.minSize = new Vector2(510, 420);
            window.Show();
        }

        void OnEnable()
        {
            types = GameDataStore.FindTypes();
            type = types.FirstOrDefault(t => t.AssemblyQualifiedName == typeName);
            if (!AssetDatabase.IsValidFolder(folder)) folder = "Assets";
            EditorApplication.projectChanged += ScheduleRefresh;
            Undo.undoRedoPerformed += ScheduleRefresh;
            Undo.postprocessModifications += OnModifications;
            EditorApplication.playModeStateChanged += OnPlayMode;
            Refresh();
        }

        void OnDisable()
        {
            EditorApplication.projectChanged -= ScheduleRefresh;
            Undo.undoRedoPerformed -= ScheduleRefresh;
            Undo.postprocessModifications -= OnModifications;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.delayCall -= Refresh;
            EditorApplication.update -= RefreshWhenReady;
            ReleaseInspector();
        }

        void OnPlayMode(PlayModeStateChange _) => ScheduleRefresh();
        UndoPropertyModification[] OnModifications(UndoPropertyModification[] changes)
        {
            if (changes.Any(c => c.currentValue?.target is ScriptableObject a && EditorUtility.IsPersistent(a)))
                ScheduleRefresh();
            return changes;
        }

        void ScheduleRefresh()
        {
            refreshAt = EditorApplication.timeSinceStartup + 0.25;
            if (refreshPending) return;
            refreshPending = true;
            EditorApplication.update += RefreshWhenReady;
        }

        void RefreshWhenReady()
        {
            if (EditorApplication.timeSinceStartup >= refreshAt) Refresh();
        }

        static string Key(ScriptableObject a)
        {
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(a, out string guid, out long id)) return guid + ":" + id;
            return a.GetEntityId().ToString();
        }

        static string Display(object value)
        {
            if (value is Object obj) return obj != null ? obj.name : "";
            if (value is bool b) return b ? "Да" : "Нет";
            return Convert.ToString(value, CultureInfo.CurrentCulture) ?? "";
        }

        void Refresh()
        {
            EditorApplication.delayCall -= Refresh;
            EditorApplication.update -= RefreshWhenReady;
            refreshPending = false;
            if (this == null) return;
            rows.Clear();
            selectionChanged = true;
            diagnostics.Clear();
            diagnosticsComplete = false;
            foreach (var a in GameDataStore.FindAssets(type, new[] { folder }))
            {
                var row = new Row { asset = a, key = Key(a), path = AssetDatabase.GetAssetPath(a), editable = GameDataStore.IsEditable(a) };
                var search = new StringBuilder(a.name).Append(' ').Append(row.path).Append(' ').Append(a.GetType().Name);
                using var so = new SerializedObject(a);
                var p = so.GetIterator();
                bool enter = true;
                while (p.NextVisible(enter))
                {
                    enter = false;
                    if (!GameDataStore.IsCell(p)) continue;
                    object value = GameDataStore.ReadValue(p);
                    row.values[p.propertyPath] = value;
                    string text = Display(value);
                    if (p.propertyType == SerializedPropertyType.Enum && p.enumValueIndex >= 0 &&
                        p.enumValueIndex < p.enumDisplayNames.Length) text = p.enumDisplayNames[p.enumValueIndex];
                    row.texts[p.propertyPath] = text;
                    search.Append(' ').Append(p.displayName).Append(' ').Append(text);
                }
                row.search = search.ToString();
                rows.Add(row);
            }
            selection.IntersectWith(rows.Select(r => r.key));
            BuildColumns();
            if (scope == Scope.СПроблемами) RunDiagnostics(rows, false);
            Filter();
            UpdateInspector();
            Repaint();
        }

        void BuildColumns()
        {
            columns.Clear();
            string current = type?.AssemblyQualifiedName ?? "";
            bool changed = columnsType != current;
            if (changed) shown.Clear();
            if (type == null || rows.Count == 0) { columnsType = type == null ? current : "\0"; return; }
            columnsType = current;
            using var so = new SerializedObject(rows[0].asset);
            var p = so.GetIterator();
            bool enter = true;
            while (p.NextVisible(enter))
            {
                enter = false;
                if (!GameDataStore.IsCell(p)) continue;
                var field = GameDataStore.Field(type, p.propertyPath);
                if (field == null || field.IsDefined(typeof(СкрытьAttribute), true)) continue;
                var col = new Column { path = p.propertyPath, label = p.displayName, kind = p.propertyType, fieldType = field.FieldType };
                columns.Add(col);
                if (changed && shown.Count < 3) shown.Add(col.path);
            }
            shown.IntersectWith(columns.Select(c => c.path));
            if (!columns.Any(c => c.path == filterField)) filterField = "";
            if (!columns.Any(c => c.path == bulkField)) bulkField = "";
            if (sortField != NameColumn && sortField != TypeColumn && !columns.Any(c => c.path == sortField)) sortField = NameColumn;
        }

        static int Compare(object a, object b)
        {
            if (a == null || b == null) return a == null ? b == null ? 0 : -1 : 1;
            if (a is IComparable ca && a.GetType() == b.GetType() && !(a is string)) return ca.CompareTo(b);
            return StringComparer.CurrentCultureIgnoreCase.Compare(Display(a), Display(b));
        }

        void Filter()
        {
            IEnumerable<Row> result = rows.Where(r => (scope != Scope.Доступные || r.editable) &&
                (scope != Scope.СПроблемами || diagnostics.TryGetValue(r.key, out var issues) && issues.Count > 0) &&
                (string.IsNullOrWhiteSpace(query) || r.search.IndexOf(query.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0) &&
                (string.IsNullOrEmpty(filterField) || string.IsNullOrWhiteSpace(filterText) ||
                    r.texts.TryGetValue(filterField, out var v) && v.IndexOf(filterText.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0));
            object Value(Row r) => sortField == NameColumn ? r.asset.name :
                sortField == TypeColumn ? r.asset.GetType().Name : r.values.TryGetValue(sortField, out var v) ? v : null;
            var comparer = Comparer<object>.Create(Compare);
            visible = (ascending ? result.OrderBy(Value, comparer) : result.OrderByDescending(Value, comparer))
                .ThenBy(r => r.path, StringComparer.Ordinal).ThenBy(r => r.key, StringComparer.Ordinal).ToList();
            int previous = selection.Count;
            selection.IntersectWith(visible.Select(r => r.key));
            if (selection.Count != previous)
            {
                selectionChanged = true;
                bulkValueField = null;
                anchor = null;
                UpdateInspector();
            }
            tableScroll.y = 0;
        }

        void RunDiagnostics(IEnumerable<Row> source, bool showMessage)
        {
            var list = source.ToList();
            bool cancelled = false;
            int count = 0;
            try
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (list.Count > 100 && i % 20 == 0 &&
                        EditorUtility.DisplayCancelableProgressBar("Диагностика игровых данных", list[i].asset.name, (float)i / list.Count))
                    { cancelled = true; break; }
                    var issues = ДиагностикаRunity.ПроверитьДанные(list[i].asset);
                    diagnostics[list[i].key] = issues;
                    count += issues.Count;
                }
            }
            finally { if (list.Count > 100) EditorUtility.ClearProgressBar(); }
            diagnosticsComplete = !cancelled && rows.All(r => diagnostics.ContainsKey(r.key));
            if (showMessage) message = cancelled ? "Проверка остановлена. Повторите её для полного результата." :
                "Проверено записей: " + list.Count + ". Сообщений: " + count + ".";
        }

        void ReleaseInspector()
        {
            if (inspector != null) DestroyImmediate(inspector);
            inspector = null;
            inspected = null;
        }

        List<Row> SelectedRows() => rows.Where(r => selection.Contains(r.key)).ToList();
        void UpdateInspector()
        {
            var selected = SelectedRows();
            Object target = selected.Count == 1 ? selected[0].asset : null;
            if (inspected == target) return;
            ReleaseInspector();
            inspected = target;
            if (target != null) inspector = UnityEditor.Editor.CreateEditor(target);
            inspectorScroll = Vector2.zero;
            renaming = false;
        }

        void Select(Row row, bool toggle, bool range)
        {
            selectionChanged = true;
            bulkValueField = null;
            if (range && anchor != null)
            {
                int a = visible.FindIndex(r => r.key == anchor), b = visible.IndexOf(row);
                if (!toggle) selection.Clear();
                if (a >= 0 && b >= 0)
                    for (int i = Math.Min(a, b); i <= Math.Max(a, b); i++) selection.Add(visible[i].key);
                else selection.Add(row.key);
            }
            else
            {
                if (!toggle) selection.Clear();
                if (toggle && selection.Contains(row.key)) selection.Remove(row.key); else selection.Add(row.key);
                anchor = row.key;
            }
            UpdateInspector();
            Repaint();
        }

        void ChangeType(Type next)
        {
            type = next; typeName = type?.AssemblyQualifiedName ?? "";
            selection.Clear(); anchor = null; filterField = filterText = bulkField = "";
            sortField = NameColumn; ascending = true; columnsType = "\0";
            Refresh();
        }

        void Later(Action action)
        {
            EditorApplication.delayCall += () =>
            {
                if (this == null) return;
                try { action(); }
                catch (Exception e) { message = e.Message; Debug.LogWarning("Runity: " + e.Message); }
                ScheduleRefresh(); Repaint();
            };
        }

        void SelectAsset(ScriptableObject a)
        {
            if (a == null) return;
            selectionChanged = true;
            bulkValueField = null;
            selection.Clear(); selection.Add(Key(a)); anchor = Key(a);
            query = filterText = ""; filterField = ""; scope = Scope.Все;
            if (type != null && a.GetType() != type)
            { type = a.GetType(); typeName = type.AssemblyQualifiedName; columnsType = "\0"; }
            string path = AssetDatabase.GetAssetPath(a);
            if (folder != "Assets" && !path.StartsWith(folder + "/", StringComparison.Ordinal)) folder = "Assets";
            Refresh();
            int index = visible.FindIndex(r => r.key == anchor);
            if (index >= 0) tableScroll.y = Math.Max(0, index * RowHeight - RowHeight);
        }

        void TypePopup(Action<Type> chosen, bool includeAll)
        {
            PopupWindow.Show(GUILayoutUtility.GetLastRect(), new TypePicker(types, includeAll, chosen));
        }

        void OnGUI()
        {
            DrawToolbar();
            DrawFilters();
            var selected = SelectedRows();
            DrawTable();
            DrawSelection(selected);
            if (!string.IsNullOrEmpty(message))
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    GUILayout.Label(message, EditorStyles.wordWrappedMiniLabel);
                    if (GUILayout.Button("×", EditorStyles.miniButton, GUILayout.Width(22))) message = "";
                }
            }
        }

        void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button(type == null ? "Все типы ▾" : type.Name + " ▾", EditorStyles.toolbarDropDown, GUILayout.MinWidth(110)))
                    TypePopup(ChangeType, true);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("Папка ▾", folder), EditorStyles.toolbarDropDown))
                {
                    var menu = new GenericMenu();
                    menu.AddItem(new GUIContent("Все Assets"), folder == "Assets", () => { folder = "Assets"; ScheduleRefresh(); });
                    string selected = AssetDatabase.GetAssetPath(Selection.activeObject);
                    if (AssetDatabase.IsValidFolder(selected))
                        menu.AddItem(new GUIContent("Папка из Project: " + selected), folder == selected, () => { folder = selected; ScheduleRefresh(); });
                    else menu.AddDisabledItem(new GUIContent("Выберите папку в Project"));
                    menu.ShowAsContext();
                }
                GUILayout.Label(folder, EditorStyles.miniLabel, GUILayout.MaxWidth(190));
                if (GUILayout.Button("↻", EditorStyles.toolbarButton, GUILayout.Width(28))) ScheduleRefresh();
                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                    if (GUILayout.Button("Создать ▾", EditorStyles.toolbarDropDown))
                    {
                        if (type == null) TypePopup(CreateAsset, false); else CreateAsset(type);
                    }
            }
        }

        void CreateAsset(Type t)
        {
            string path = EditorUtility.SaveFilePanelInProject("Создать игровую запись", "Новая запись", "asset", "Выберите имя и папку", folder);
            if (string.IsNullOrEmpty(path)) return;
            Later(() => SelectAsset(GameDataStore.Create(t, path)));
        }

        void DrawFilters()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Поиск", GUILayout.Width(40));
                string next = EditorGUILayout.TextField(query);
                if (next != query) { query = next; Filter(); }
                if (GUILayout.Button("×", EditorStyles.miniButton, GUILayout.Width(22)) && query.Length > 0) { query = ""; Filter(); GUI.FocusControl(null); }
                var nextScope = (Scope)EditorGUILayout.EnumPopup(scope, GUILayout.Width(125));
                if (nextScope != scope)
                {
                    scope = nextScope;
                    if (scope == Scope.СПроблемами && !diagnosticsComplete) RunDiagnostics(rows, true);
                    Filter();
                }
            }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                using (new EditorGUI.DisabledScope(type == null || columns.Count == 0))
                {
                    if (GUILayout.Button("Столбцы ▾", EditorStyles.toolbarDropDown)) ColumnMenu();
                    string label = string.IsNullOrEmpty(filterField) ? "Поле фильтра" : columns.FirstOrDefault(c => c.path == filterField)?.label ?? "Поле фильтра";
                    if (GUILayout.Button(label + " ▾", EditorStyles.toolbarDropDown)) FieldMenu(false);
                }
                if (!string.IsNullOrEmpty(filterField))
                {
                    string next = GUILayout.TextField(filterText, EditorStyles.toolbarTextField, GUILayout.MinWidth(60));
                    if (next != filterText) { filterText = next; Filter(); }
                }
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Проверить список", EditorStyles.toolbarButton))
                { RunDiagnostics(visible, true); if (scope == Scope.СПроблемами) Filter(); }
                using (new EditorGUI.DisabledScope(visible.Count == 0))
                    if (GUILayout.Button("Выбрать все", EditorStyles.toolbarButton))
                    {
                        selection.Clear();
                        foreach (var row in visible) selection.Add(row.key);
                        selectionChanged = true; bulkValueField = null; anchor = null; UpdateInspector();
                    }
                GUILayout.Label(visible.Count + " / " + rows.Count, EditorStyles.miniLabel);
            }
        }

        void ColumnMenu()
        {
            var menu = new GenericMenu();
            foreach (var c in columns)
                menu.AddItem(new GUIContent(c.label), shown.Contains(c.path), () =>
                { if (!shown.Remove(c.path)) shown.Add(c.path); Repaint(); });
            menu.ShowAsContext();
        }

        void FieldMenu(bool bulk)
        {
            var menu = new GenericMenu();
            if (!bulk) menu.AddItem(new GUIContent("Без фильтра"), string.IsNullOrEmpty(filterField), () =>
            { filterField = filterText = ""; Filter(); Repaint(); });
            foreach (var c in columns)
                menu.AddItem(new GUIContent(c.label), (bulk ? bulkField : filterField) == c.path, () =>
                {
                    if (bulk) { bulkField = c.path; bulkValueField = null; }
                    else { filterField = c.path; filterText = ""; Filter(); }
                    Repaint();
                });
            menu.ShowAsContext();
        }

        void Sort(string field)
        {
            if (sortField == field) ascending = !ascending;
            else { sortField = field; ascending = true; }
            Filter();
        }

        void Header(Rect r, string label, string field)
        {
            if (GUI.Button(r, label + (sortField == field ? ascending ? " ▲" : " ▼" : ""), EditorStyles.toolbarButton)) Sort(field);
        }

        void DrawTable()
        {
            var active = columns.Where(c => shown.Contains(c.path)).ToList();
            float width = NameWidth + (type == null ? TypeWidth : 0) + active.Sum(c => c.width);
            Rect header = GUILayoutUtility.GetRect(0, HeaderHeight, GUILayout.ExpandWidth(true));
            GUI.BeginGroup(header);
            float x = -tableScroll.x;
            Header(new Rect(x, 0, NameWidth, HeaderHeight), "Название", NameColumn); x += NameWidth;
            if (type == null) { Header(new Rect(x, 0, TypeWidth, HeaderHeight), "Тип", TypeColumn); x += TypeWidth; }
            foreach (var c in active) { Header(new Rect(x, 0, c.width, HeaderHeight), c.label, c.path); x += c.width; }
            GUI.EndGroup();

            Rect view = GUILayoutUtility.GetRect(0, 100, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            float contentWidth = Math.Max(width, view.width - 18);
            tableScroll = GUI.BeginScrollView(view, tableScroll, new Rect(0, 0, contentWidth, Math.Max(visible.Count * RowHeight, view.height - 16)));
            int first = Math.Max(0, (int)(tableScroll.y / RowHeight));
            int last = Math.Min(visible.Count, first + (int)(view.height / RowHeight) + 2);
            for (int i = first; i < last; i++)
            {
                Row row = visible[i];
                Rect line = new Rect(0, i * RowHeight, contentWidth, RowHeight);
                if (Event.current.type == EventType.Repaint)
                    EditorGUI.DrawRect(line, selection.Contains(row.key) ? new Color(0.20f, 0.39f, 0.59f, 0.65f) :
                        i % 2 == 0 ? new Color(0.5f, 0.5f, 0.5f, 0.07f) : Color.clear);
                Rect name = new Rect(5, line.y + 2, NameWidth - 8, RowHeight - 4);
                if (GUI.Button(name, new GUIContent((diagnostics.TryGetValue(row.key, out var d) && d.Count > 0 ? "⚠ " : "") + row.asset.name, row.path), EditorStyles.label))
                {
                    var e = Event.current;
                    Select(row, e.control || e.command, e.shift);
                    if (e.clickCount == 2) { Selection.activeObject = row.asset; EditorGUIUtility.PingObject(row.asset); }
                }
                x = NameWidth;
                if (type == null)
                { GUI.Label(new Rect(x + 3, line.y + 3, TypeWidth - 6, 18), row.asset.GetType().Name, EditorStyles.miniLabel); x += TypeWidth; }
                if (active.Count == 0) continue;
                using var so = new SerializedObject(row.asset);
                foreach (var c in active)
                {
                    var p = so.FindProperty(c.path);
                    if (p != null)
                    {
                        Rect cell = new Rect(x + 3, line.y + 2, c.width - 6, RowHeight - 4);
                        var f = GameDataStore.Field(row.asset.GetType(), c.path);
                        bool writable = row.editable && f != null && !f.IsDefined(typeof(ТолькоДляЧтенияAttribute), true);
                        using (new EditorGUI.DisabledScope(!writable))
                        {
                            EditorGUI.BeginChangeCheck();
                            object value = DrawCell(cell, p.propertyType, GameDataStore.ReadValue(p), c.fieldType, p);
                            if (EditorGUI.EndChangeCheck())
                            {
                                try { GameDataStore.SetValues(new[] { row.asset }, c.path, value); ScheduleRefresh(); }
                                catch (Exception e) { message = e.Message; }
                            }
                        }
                    }
                    x += c.width;
                }
            }
            GUI.EndScrollView();
            if (visible.Count == 0 && Event.current.type == EventType.Repaint)
                GUI.Label(new Rect(view.x + 12, view.y + 12, view.width - 24, 40),
                    rows.Count == 0 ? "Записей нет. Выберите тип или создайте ассет." : "По заданным условиям записей нет.", EditorStyles.wordWrappedLabel);
        }

        static object DrawCell(Rect r, SerializedPropertyType kind, object value, Type fieldType, SerializedProperty property = null)
        {
            switch (kind)
            {
                case SerializedPropertyType.Integer:
                    long number = value is long n ? n : Convert.ToInt64(value ?? 0);
                    string text = EditorGUI.DelayedTextField(r, number.ToString(CultureInfo.InvariantCulture));
                    return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed) ? parsed : number;
                case SerializedPropertyType.Float: return EditorGUI.DelayedDoubleField(r, value is double d ? d : Convert.ToDouble(value ?? 0));
                case SerializedPropertyType.Boolean: return EditorGUI.Toggle(r, value is bool b && b);
                case SerializedPropertyType.String: return EditorGUI.DelayedTextField(r, value as string ?? "");
                case SerializedPropertyType.ObjectReference: return EditorGUI.ObjectField(r, value as Object, fieldType ?? typeof(Object), false);
                case SerializedPropertyType.Enum:
                    string[] names = property?.enumDisplayNames ?? (fieldType != null && fieldType.IsEnum ? Enum.GetNames(fieldType) : Array.Empty<string>());
                    return names.Length == 0 ? 0 : EditorGUI.Popup(r, Mathf.Clamp(value is int i ? i : 0, 0, names.Length - 1), names);
                default: return value;
            }
        }

        List<Column> CommonColumns(List<Row> selected)
        {
            var result = new List<Column>();
            if (selected.Count < 2) return result;
            using var first = new SerializedObject(selected[0].asset);
            var p = first.GetIterator();
            bool enter = true;
            while (p.NextVisible(enter))
            {
                enter = false;
                if (!GameDataStore.IsCell(p)) continue;
                var f = GameDataStore.Field(selected[0].asset.GetType(), p.propertyPath);
                if (f == null || f.IsDefined(typeof(ТолькоДляЧтенияAttribute), true) ||
                    f.IsDefined(typeof(СкрытьAttribute), true)) continue;
                bool common = true;
                foreach (var row in selected.Skip(1))
                {
                    var other = GameDataStore.Field(row.asset.GetType(), p.propertyPath);
                    if (other == null || other.FieldType != f.FieldType || other.DeclaringType != f.DeclaringType ||
                        other.IsDefined(typeof(ТолькоДляЧтенияAttribute), true) || other.IsDefined(typeof(СкрытьAttribute), true) ||
                        other.IsDefined(typeof(HideInInspector), true)) { common = false; break; }
                }
                if (common) result.Add(new Column { path = p.propertyPath, label = p.displayName, kind = p.propertyType, fieldType = f.FieldType });
            }
            return result;
        }

        void DrawSelection(List<Row> selected)
        {
            if (selected.Count == 0)
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    GUILayout.Label("Выберите запись для просмотра и редактирования.", EditorStyles.miniLabel);
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(visible.Count == 0))
                        if (GUILayout.Button("Выбрать все", EditorStyles.miniButton))
                        { foreach (var visibleRow in visible) selection.Add(visibleRow.key); selectionChanged = true; bulkValueField = null; UpdateInspector(); }
                }
                return;
            }
            Rect grip = GUILayoutUtility.GetRect(0, 6, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(grip, new Color(0.5f, 0.5f, 0.5f, 0.28f));
            EditorGUIUtility.AddCursorRect(grip, MouseCursor.ResizeVertical);
            int gripId = GUIUtility.GetControlID(FocusType.Passive);
            if (Event.current.type == EventType.MouseDown && grip.Contains(Event.current.mousePosition))
            { GUIUtility.hotControl = gripId; Event.current.Use(); }
            else if (GUIUtility.hotControl == gripId && Event.current.type == EventType.MouseDrag)
            { inspectorHeight = Mathf.Clamp(inspectorHeight - Event.current.delta.y, 100, Math.Max(100, position.height - 230)); Event.current.Use(); Repaint(); }
            else if (GUIUtility.hotControl == gripId && Event.current.type == EventType.MouseUp)
            { GUIUtility.hotControl = 0; Event.current.Use(); }

            if (selected.Count > 1)
            {
                DrawBulk(selected);
                return;
            }
            Row row = selected[0];
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(row.asset.name, EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("В Project", EditorStyles.toolbarButton))
                { Selection.activeObject = row.asset; EditorGUIUtility.PingObject(row.asset); }
                using (new EditorGUI.DisabledScope(!row.editable || !GameDataStore.IsStandalone(row.asset)))
                {
                    if (GUILayout.Button("Имя", EditorStyles.toolbarButton)) { renaming = !renaming; renameText = row.asset.name; }
                    if (GUILayout.Button("Дублировать", EditorStyles.toolbarButton))
                        Later(() => SelectAsset(GameDataStore.Duplicate(row.asset)));
                }
                if (GUILayout.Button("Проверить", EditorStyles.toolbarButton))
                { RunDiagnostics(new[] { row }, true); Repaint(); }
            }
            if (renaming)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    renameText = EditorGUILayout.TextField("Новое имя", renameText);
                    using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(renameText)))
                        if (GUILayout.Button("Переименовать", GUILayout.Width(110)))
                        {
                            string n = renameText; renaming = false;
                            Later(() => { GameDataStore.Rename(row.asset, n); SelectAsset(row.asset); });
                        }
                    if (GUILayout.Button("Отмена", GUILayout.Width(65))) renaming = false;
                }
            }
            inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll,
                GUILayout.Height(Mathf.Clamp(inspectorHeight, 100, Math.Max(100, position.height - 200))));
            if (diagnostics.TryGetValue(row.key, out var issues))
            {
                if (issues.Count == 0) EditorGUILayout.HelpBox("Проблем не найдено.", MessageType.Info);
                foreach (var issue in issues)
                    EditorGUILayout.HelpBox((string.IsNullOrEmpty(issue.поле) ? "" : issue.поле + "\n") +
                        issue.причина + "\n" + issue.исправление, issue.важность);
            }
            if (!row.editable) EditorGUILayout.HelpBox("Ассет доступен только для чтения.", MessageType.Info);
            if (inspector != null && inspected == row.asset)
            {
                using (new EditorGUI.DisabledScope(!row.editable))
                {
                    EditorGUI.BeginChangeCheck();
                    inspector.OnInspectorGUI();
                    if (EditorGUI.EndChangeCheck()) ScheduleRefresh();
                }
            }
            EditorGUILayout.EndScrollView();
        }

        void DrawBulk(List<Row> selected)
        {
            if (selectionChanged || commonColumns == null)
            { commonColumns = CommonColumns(selected); selectionChanged = false; }
            var common = commonColumns;
            if (!common.Any(c => c.path == bulkField)) { bulkField = ""; bulkValueField = null; }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Выбрано: " + selected.Count, EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Снять выбор", EditorStyles.toolbarButton))
                { selection.Clear(); selectionChanged = true; bulkValueField = null; UpdateInspector(); }
            }
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("Массовое редактирование", EditorStyles.boldLabel);
                if (common.Count == 0) { EditorGUILayout.LabelField("Общих редактируемых полей нет."); return; }
                Column col = common.FirstOrDefault(c => c.path == bulkField);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button((col?.label ?? "Выберите поле") + " ▾", EditorStyles.popup, GUILayout.Width(160)))
                    {
                        var menu = new GenericMenu();
                        foreach (var c in common)
                            menu.AddItem(new GUIContent(c.label), c.path == bulkField, () =>
                            { bulkField = c.path; bulkValueField = null; Repaint(); });
                        menu.ShowAsContext();
                    }
                    if (col == null) return;
                    using var data = new SerializedObject(selected[0].asset);
                    var p = data.FindProperty(col.path);
                    if (p == null) return;
                    if (bulkValueField != col.path)
                    { bulkValue = GameDataStore.ReadValue(p); bulkValueField = col.path; }
                    Rect r = GUILayoutUtility.GetRect(50, EditorGUIUtility.singleLineHeight, GUILayout.ExpandWidth(true));
                    bulkValue = DrawCell(r, col.kind, bulkValue, col.fieldType, p);
                    using (new EditorGUI.DisabledScope(selected.Any(s => !s.editable)))
                        if (GUILayout.Button("Применить", GUILayout.Width(90)))
                        {
                            try
                            {
                                int n = GameDataStore.SetValues(selected.Select(s => s.asset).ToList(), col.path, bulkValue);
                                message = "Изменено записей: " + n + ".";
                                ScheduleRefresh();
                            }
                            catch (Exception e) { message = e.Message; }
                        }
                }
                EditorGUILayout.LabelField("Поле будет установлено у всех выбранных записей.", EditorStyles.wordWrappedMiniLabel);
                if (selected.Any(s => !s.editable))
                    EditorGUILayout.HelpBox("В выборке есть ассеты только для чтения.", MessageType.Info);
            }
        }
    }

    internal sealed class TypePicker : PopupWindowContent
    {
        readonly List<Type> types;
        readonly bool includeAll;
        readonly Action<Type> chosen;
        string search = "";
        Vector2 scroll;
        bool focus = true;

        internal TypePicker(List<Type> types, bool includeAll, Action<Type> chosen)
        { this.types = types; this.includeAll = includeAll; this.chosen = chosen; }
        public override Vector2 GetWindowSize() => new Vector2(365, 420);
        public override void OnGUI(Rect rect)
        {
            using (new EditorGUILayout.VerticalScope())
            {
                GUI.SetNextControlName("typeSearch");
                search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
                if (focus) { EditorGUI.FocusTextInControl("typeSearch"); focus = false; }
                scroll = EditorGUILayout.BeginScrollView(scroll);
                if (includeAll && string.IsNullOrWhiteSpace(search) && GUILayout.Button("Все типы", EditorStyles.label))
                    Choose(null);
                foreach (var t in types)
                {
                    if (!string.IsNullOrWhiteSpace(search) &&
                        (t.FullName ?? t.Name).IndexOf(search.Trim(), StringComparison.CurrentCultureIgnoreCase) < 0) continue;
                    if (GUILayout.Button(new GUIContent(t.Name, t.FullName + " · " + t.Assembly.GetName().Name), EditorStyles.label))
                        Choose(t);
                }
                EditorGUILayout.EndScrollView();
            }
        }
        void Choose(Type t) { editorWindow.Close(); chosen(t); GUIUtility.ExitGUI(); }
    }
}
