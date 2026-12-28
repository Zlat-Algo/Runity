#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Copy into Assets/Editor of an isolated Unity project. Run with -executeMethod
// VisualReview127.Run. This draws the actual registered Inspector into a
// RenderTexture during a Repaint, following Stage028Visual.
public sealed class VisualReview127 : EditorWindow
{
    [Serializable] public sealed class Row
    {
        public string component, inspector, state, theme, commit, file, error;
        public int width, height;
        public float windowWidth, windowHeight;
        public bool nativeWidthVerified;
        public float pixelsPerPoint, viewWidth;
        public double layoutMedianMs, layoutP95Ms, repaintMedianMs, repaintP95Ms, layoutBytes, repaintBytes;
        public int layoutSamples, repaintSamples;
        public double[] layoutRawMs, repaintRawMs;
        public bool allocationSupported;
    }
    static readonly List<Row> rows = new List<Row>();
    static readonly Queue<(string type, int width, string state)> jobs = new Queue<(string, int, string)>();
    static VisualReview127 host;
    static GameObject root;
    static Editor editor;
    static RenderTexture target;
    static Row current;
    static string output, hash;
    static double ready, deadline;
    static float measuredViewWidth;
    static int resizeAttempts;
    static bool NativeWidth => Environment.GetEnvironmentVariable("RUNITY_VISUAL_NATIVE_WIDTH") == "1";
    static bool done;
    static string error;
    static Dictionary<Component, string> beforeDraw;
    static readonly List<double> layouts = new List<double>(), repaints = new List<double>();
    static long layoutBytes, repaintBytes;
    static int layoutWarmup, repaintWarmup;
    const int TimingWarmup = 30;
    static bool? allocationSupported;
    static bool AllocationSupported()
    {
        if (allocationSupported.HasValue) return allocationSupported.Value;
        long start = GC.GetAllocatedBytesForCurrentThread();
        var probe = new byte[4096];
        bool supported = GC.GetAllocatedBytesForCurrentThread() - start >= 4096;
        GC.KeepAlive(probe);
        allocationSupported = supported;
        return supported;
    }
    static bool Timing => Environment.GetEnvironmentVariable("RUNITY_VISUAL_TIMING") == "1";
    static double Percentile(List<double> values, double fraction)
    {
        var sorted = values.OrderBy(x => x).ToArray();
        return sorted.Length == 0 ? 0 : sorted[Mathf.Clamp(Mathf.CeilToInt(sorted.Length * (float)fraction) - 1, 0, sorted.Length - 1)];
    }
    static bool changedTheme, hadTheme;
    static int previousTheme;
    static readonly string[] complex = {
        "Персонаж", "Здоровье", "МашинаСостояний", "ФизическоеТело2D",
        "ВыводЗначения", "Интерфейс", "Картинка", "ФизическоеТело", "Сеть", "Сохраняемый", "Расположение", "ВыпадающийСписок", "ЭффектыЭкрана"
    };

    // Batch setup for a fresh editor launch. Unity's native theme switch can
    // reload the GUI domain, so theme selection precedes the capture process.
    public static void SetLight() => EditorPrefs.SetInt("UserSkin", 0);

    // Persist the original preference across GUI domain reloads and failed captures.
    // The launcher can call RestoreThemeFromBackup in a separate editor process.
    public static void RestoreThemeFromBackup()
    {
        string path = Environment.GetEnvironmentVariable("RUNITY_VISUAL_THEME_BACKUP");
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        var saved = File.ReadAllText(path).Split(':');
        if (saved.Length != 2 || (saved[0] != "0" && saved[0] != "1") || !int.TryParse(saved[1], out int value))
            throw new Exception("Invalid theme backup.");
        if (saved[0] == "1") EditorPrefs.SetInt("UserSkin", value);
        else EditorPrefs.DeleteKey("UserSkin");
        File.Delete(path);
    }

    public static void SetScale125()
    {
        string path = Environment.GetEnvironmentVariable("RUNITY_VISUAL_SCALE_BACKUP");
        if (string.IsNullOrEmpty(path) || File.Exists(path))
            throw new Exception("A new scale backup path is required.");
        const string key = "CustomEditorUIScale";
        File.WriteAllText(path, (EditorPrefs.HasKey(key) ? "1" : "0") + ":" + EditorPrefs.GetInt(key, 0));
        EditorPrefs.SetInt(key, 125);
    }

    public static void RestoreScale()
    {
        string path = Environment.GetEnvironmentVariable("RUNITY_VISUAL_SCALE_BACKUP");
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        var saved = File.ReadAllText(path).Split(':');
        const string key = "CustomEditorUIScale";
        if (saved[0] == "1") EditorPrefs.SetInt(key, int.Parse(saved[1]));
        else EditorPrefs.DeleteKey(key);
        File.Delete(path);
    }

    static double startupReady;
    [InitializeOnLoadMethod]
    static void ScheduleCapture()
    {
        if (Environment.GetEnvironmentVariable("RUNITY_VISUAL_AUTOSTART") != "1") return;
        startupReady = EditorApplication.timeSinceStartup + 10;
        EditorApplication.update += StartWhenReady;
    }

    static void StartWhenReady()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.timeSinceStartup < startupReady) return;
        EditorApplication.update -= StartWhenReady;
        Run();
    }

    public static void Run()
    {
        Debug.Log("RUNITY_STAGE6B_VISUAL_START");
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RUNITY_STAGE6B_BENCH_OUT")))
        {
            Type bench = Type.GetType("Stage6BPerformance, Assembly-CSharp-Editor", true);
            bench.GetMethod("Run").Invoke(null, null);
        }
        if (!Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/Stage6BValidation/"))
            throw new Exception("Use the isolated visual review project.");
        output = Environment.GetEnvironmentVariable("RUNITY_VISUAL_OUT");
        hash = Environment.GetEnvironmentVariable("RUNITY_VISUAL_HASH");
        string types = Environment.GetEnvironmentVariable("RUNITY_VISUAL_TYPES");
        if (Timing && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RUNITY_VISUAL_RUN_ID")))
            throw new Exception("Set RUNITY_VISUAL_RUN_ID for independent timing series.");
        if (string.IsNullOrEmpty(output) || string.IsNullOrEmpty(hash) || !File.Exists(types))
            throw new Exception("Set RUNITY_VISUAL_OUT, RUNITY_VISUAL_HASH and RUNITY_VISUAL_TYPES.");
        Directory.CreateDirectory(output);
        string checkpoint = Path.Combine(output, "capture.json");
        if (File.Exists(checkpoint))
        {
            Manifest saved = JsonUtility.FromJson<Manifest>(File.ReadAllText(checkpoint));
            if (saved?.rows != null)
            {
                var expected = BuildManifest();
                if (string.IsNullOrEmpty(saved.runId) || saved.runId != expected.runId || saved.commit != expected.commit
                    || saved.unityVersion != expected.unityVersion || saved.platform != expected.platform
                    || saved.graphicsDevice != expected.graphicsDevice || saved.graphicsDeviceType != expected.graphicsDeviceType
                    || saved.theme != expected.theme || saved.pixelsPerPoint != expected.pixelsPerPoint
                    || saved.warmupSamples != expected.warmupSamples || saved.requestedSamples != expected.requestedSamples
                    || saved.timingMode != expected.timingMode
                    || saved.nativeWidth != expected.nativeWidth)
                    throw new Exception("Capture checkpoint belongs to a different run.");
                rows.AddRange(saved.rows);
            }
        }
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RUNITY_VISUAL_SCALE_BACKUP")))
            EditorApplication.quitting += RestoreScale;
        string theme = Environment.GetEnvironmentVariable("RUNITY_VISUAL_THEME");
        if (theme == "light" || theme == "dark")
        {
            string backup = Environment.GetEnvironmentVariable("RUNITY_VISUAL_THEME_BACKUP");
            if (string.IsNullOrEmpty(backup)) throw new Exception("A theme backup path is required.");
            if (!File.Exists(backup))
                File.WriteAllText(backup, (EditorPrefs.HasKey("UserSkin") ? "1" : "0") + ":" + EditorPrefs.GetInt("UserSkin", 0));
            hadTheme = EditorPrefs.HasKey("UserSkin");
            previousTheme = EditorPrefs.GetInt("UserSkin", EditorGUIUtility.isProSkin ? 1 : 0);
            // Allows recovery after Unity reloads its GUI domain while switching
            // skin. The original preference in this review was Dark.
            if (Environment.GetEnvironmentVariable("RUNITY_VISUAL_RESTORE_THEME") == "dark")
            { hadTheme = true; previousTheme = 1; }
            changedTheme = true;
            EditorApplication.quitting += RestoreTheme;
            bool wantDark = theme == "dark";
            if (EditorGUIUtility.isProSkin != wantDark)
            {
                EditorPrefs.SetInt("UserSkin", wantDark ? 1 : 0);
                SwitchTheme();
            }
            Debug.Log("RUNITY_VISUAL127_THEME requested=" + theme + " actualPro=" + EditorGUIUtility.isProSkin);
        }
        bool supplement = Environment.GetEnvironmentVariable("RUNITY_VISUAL_SUPPLEMENT") == "1";
        bool scaleSample = Environment.GetEnvironmentVariable("RUNITY_VISUAL_SCALE_SAMPLE") == "1";
        bool quick = Environment.GetEnvironmentVariable("RUNITY_VISUAL_QUICK") == "1";
        bool all = Environment.GetEnvironmentVariable("RUNITY_VISUAL_ALL_CHECK") == "1";
        bool events = Environment.GetEnvironmentVariable("RUNITY_VISUAL_EVENTS") == "1";
        bool matrix = Environment.GetEnvironmentVariable("RUNITY_VISUAL_MATRIX") == "1";
        if (matrix)
            foreach (string name in File.ReadAllLines(types).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct())
                foreach (int width in new[] { 260, 400, 800 })
                {
                    jobs.Enqueue((name.Trim(), width, "Основной"));
                    jobs.Enqueue((name.Trim(), width, "Плотная настройка"));
                }
        else if (events)
            foreach (string name in new[] { "МашинаСостояний", "Здоровье", "ВыводЗначения" })
                foreach (int width in new[] { 400, 800 }) jobs.Enqueue((name, width, "Связанные данные"));
        else if (all)
            foreach (string name in File.ReadAllLines(types).Where(s => !string.IsNullOrWhiteSpace(s)))
                jobs.Enqueue((name.Trim(), 400, "Проверка отрисовки"));
        else if (quick)
            foreach (string name in new[] { "АниматорИгрока", "Касание", "ВыводЗначения", "ГруппаЭлементов", "Шарнир2D", "Вода" })
                foreach (int width in new[] { 260, 400, 800 }) jobs.Enqueue((name, width, "Плотная настройка"));
        else if (scaleSample)
            foreach (string name in new[] { "АниматорИгрока", "Касание", "ВыводЗначения", "ГруппаЭлементов" })
                jobs.Enqueue((name, 400, "Плотная настройка"));
        else if (supplement)
            foreach (string name in new[] { "Бег", "Здоровье", "ВыводЗначения", "МашинаСостояний" })
                jobs.Enqueue((name, 800, "Связанные данные"));
        else if (Environment.GetEnvironmentVariable("RUNITY_VISUAL_DETAILS_ONLY") != "1")
            foreach (string name in File.ReadAllLines(types).Where(s => !string.IsNullOrWhiteSpace(s)))
                foreach (int width in new[] { 800, 260 }) jobs.Enqueue((name.Trim(), width, "Основной"));
        if (!supplement && !scaleSample && !quick && !all && !events && !matrix)
            foreach (string name in complex)
                foreach (int width in new[] { 260, 400, 800 })
                    jobs.Enqueue((name, width, "Плотная настройка"));
        host = CreateInstance<VisualReview127>();
        host.titleContent = new GUIContent("Runity visual review");
        host.minSize = new Vector2(100, 100);
        host.maxSize = new Vector2(2000, 2000);
        host.position = new Rect(20, 20, 800, 700);
        if (NativeWidth) host.ShowUtility();
        else host.Show();
        host.Focus();
        Debug.Log("RUNITY_VISUAL127_WINDOW_READY");
        EditorApplication.update += Tick;
    }

    static void SwitchTheme()
    {
        var method = typeof(UnityEditorInternal.InternalEditorUtility).GetMethod(
            "SwitchSkinAndRepaintAllViews", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (method == null) throw new Exception("Unity does not expose theme switching.");
        method.Invoke(null, null);
    }

    static void RestoreTheme()
    {
        if (!changedTheme) return;
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RUNITY_VISUAL_THEME_BACKUP")))
        {
            RestoreThemeFromBackup();
            changedTheme = false;
            EditorApplication.quitting -= RestoreTheme;
            SwitchTheme();
            return;
        }
        if (hadTheme) EditorPrefs.SetInt("UserSkin", previousTheme);
        else EditorPrefs.DeleteKey("UserSkin");
        changedTheme = false;
        EditorApplication.quitting -= RestoreTheme;
        SwitchTheme();
    }

    static void Cleanup()
    {
        if (editor != null) DestroyImmediate(editor);
        if (target != null) { target.Release(); DestroyImmediate(target); }
        if (root != null) DestroyImmediate(root);
        editor = null; target = null; root = null; beforeDraw = null;
    }

    static Dictionary<Component, string> Snapshot()
    {
        var result = new Dictionary<Component, string>();
        if (root == null) return result;
        foreach (var component in root.GetComponentsInChildren<Component>(true))
            if (component != null)
            {
                string json = EditorJsonUtility.ToJson(component);
                // Light2D rebuilds its derived mesh bounds on the first repaint.
                // All other serialized settings remain part of the comparison.
                if (component.GetType().Name == "Light2D")
                    json = System.Text.RegularExpressions.Regex.Replace(json,
                        @"""m_LocalBounds"":\{""m_Center"":\{[^}]*\},""m_Extent"":\{[^}]*\}\}", @"""m_LocalBounds"":{}");
                result[component] = json;
            }
        return result;
    }

    static Type FindType(string name) => TypeCache.GetTypesDerivedFrom<MonoBehaviour>()
        .FirstOrDefault(t => t.Name == name || t.FullName == name);

    static void Prepare(string name, int width, string state)
    {
        Cleanup();
        done = false; error = null;
        layouts.Clear(); repaints.Clear(); layoutBytes = repaintBytes = 0;
        layoutWarmup = repaintWarmup = 0;
        measuredViewWidth = 0; resizeAttempts = 0;
        current = new Row {
            component = name, width = width, height = 700, state = state, commit = hash,
            theme = EditorGUIUtility.isProSkin ? "Тёмная" : "Светлая",
            pixelsPerPoint = EditorGUIUtility.pixelsPerPoint
        };
        if (Environment.GetEnvironmentVariable("RUNITY_VISUAL_ALL_CHECK") == "1" &&
            new[] { "ComponentKiller", "СетевойМост", "СторожСохранений", "ВладельческаяСинхронизация" }.Contains(name))
        {
            error = "Служебный компонент с побочными действиями при добавлении. Проверяется через владельца.";
            done = true; return;
        }
        Type type = FindType(name);
        if (type == null || type.IsAbstract || type.ContainsGenericParameters)
        {
            error = "Тип отсутствует или абстрактен. Отдельный Inspector экземпляра недоступен.";
            done = true; return;
        }
        root = name == "ВыводЗначения"
            ? new GameObject("Пример " + name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
            : name == "ГруппаЭлементов" ? new GameObject("Пример " + name, typeof(RectTransform))
            : new GameObject("Пример " + name);
        // A real scene hierarchy provides selectable references for the Inspector.
        var reference = new GameObject("Цель");
        reference.transform.SetParent(root.transform, false);
        reference.transform.localPosition = new Vector3(2, 1, 3);
        var movement = name == "Бег" && state == "Связанные данные"
            ? root.AddComponent<Передвижение3D>() : null;
        var component = root.AddComponent(type);
        if (component == null) { error = "Unity не создала компонент."; done = true; return; }
        if (component is ГруппаЭлементов group && group.оригинал == null)
            group.режим = РежимГруппы.Сеткой;
        if (component is БлокИнвентаря)
        {
            var groupBlock = root.GetComponent<ГруппаЭлементов>();
            if (groupBlock != null && groupBlock.оригинал == null) groupBlock.режим = РежимГруппы.Сеткой;
        }
        if (component is СетевойОбъект network && network.синхронизироватьПоложение &&
            root.GetComponent<ВладельческаяСинхронизация>() == null)
            root.AddComponent<ВладельческаяСинхронизация>();
        if (movement != null)
        {
            var run = new SerializedObject(component);
            run.FindProperty("_движение").objectReferenceValue = movement;
            run.ApplyModifiedPropertiesWithoutUndo();
            reference.AddComponent<Управление>();
        }
        // Populate representative real relationships on disposable scene objects.
        if (component is Здоровье health)
        {
            health.максимальное = 100;
            health.текущее = 65;
            if (state != "Основной")
                health.действиеПриПотереЗдоровья = ДействиеПриПотереЗдоровья.УказанноеДействие;
            if (state == "Связанные данные") BindHealthEvent(health, reference);
        }
        if (component is ВыводЗначения display)
        {
            var sourceHealth = reference.AddComponent<Здоровье>();
            sourceHealth.максимальное = 100;
            sourceHealth.текущее = 65;
            display.НазначитьИсточник(sourceHealth, "доля");
            display.текст = root.GetComponent<Text>();
            display.текстДо = "Здоровье: ";
            if (state == "Связанные данные")
            {
                var counterObject = new GameObject("Счётчик изменений");
                counterObject.transform.SetParent(reference.transform, false);
                BindHealthEvent(sourceHealth, counterObject);
            }
            display.формат = ФорматВыводаЗначения.Проценты;
            if (state != "Основной")
            {
                display.формат = ФорматВыводаЗначения.ДваЗначения;
                display.второйИсточник.Назначить(sourceHealth, "максимальное");
            }
        }
        if (component is МашинаСостояний machine)
        {
            machine.ДобавитьСостояние("Ожидание");
            machine.ДобавитьСостояние("Движение");
            machine.ДобавитьПереход("Ожидание", "Движение", "Начать");
        }
        if (component is ФизическоеТело2D body && state != "Основной")
        {
            body.режим = РежимФизическогоТела.ПодчиняетсяТолькоКоду;
            body.гравитация = 0;
        }
        EditorUtility.SetDirty(component);
        var serialized = new SerializedObject(component);
        var property = serialized.GetIterator();
        while (property.NextVisible(true))
        {
            if (property.propertyPath == "m_Script" || property.propertyPath == "m_Enabled") continue;
            if (property.depth != 0) continue;
            if (property.propertyType == SerializedPropertyType.String && string.IsNullOrEmpty(property.stringValue) &&
                new[] { "имя", "текст", "название", "описание" }.Contains(property.name.TrimStart('_')))
                property.stringValue = "Пример";
            if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null)
            {
                // Assign only references whose declared Unity type is known.
                if (property.type.Contains("$GameObject")) property.objectReferenceValue = reference;
                else if (property.type.Contains("$Transform")) property.objectReferenceValue = reference.transform;
            }
            if (state == "Плотная настройка" && property.propertyType == SerializedPropertyType.Float &&
                property.floatValue == 0 && property.name.IndexOf("time", StringComparison.OrdinalIgnoreCase) >= 0)
                property.floatValue = 1;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        Selection.activeGameObject = root;
        beforeDraw = Snapshot();
        editor = Editor.CreateEditor(component);
        if (editor == null) { error = "Unity не создала Editor."; done = true; return; }
        current.inspector = editor.GetType().FullName;
        host.position = new Rect(20, 20, NativeWidth ? width : 800, 700);
        float scale = EditorGUIUtility.pixelsPerPoint;
        target = new RenderTexture(Mathf.RoundToInt(width * scale), Mathf.RoundToInt(700 * scale), 24);
        target.Create();
        ready = EditorApplication.timeSinceStartup + 0.35;
        deadline = ready + (Timing ? 180 : 25);
        host.Focus();
        host.Repaint();
    }

    static void BindHealthEvent(Здоровье health, GameObject targetObject)
    {
        var counter = targetObject.AddComponent<Счётчик>();
        const BindingFlags flags = BindingFlags.Static | BindingFlags.Instance |
            BindingFlags.Public | BindingFlags.NonPublic;
        var catalog = typeof(Событие);
        var variants = (System.Collections.IEnumerable)catalog.GetMethod("Варианты", flags)
            .Invoke(null, new object[] { targetObject });
        foreach (object variant in variants)
        {
            var vt = variant.GetType();
            var member = (MemberInfo)vt.GetField("член", flags).GetValue(variant);
            var owner = (Component)vt.GetField("владелец", flags).GetValue(variant);
            if (owner != counter || member is not MethodInfo method ||
                method.Name != "Прибавить" || method.GetParameters().Length != 0) continue;
            var signature = catalog.GetMethod("Подпись", flags, null, new[] { vt }, null)
                .Invoke(null, new[] { variant }) as string;
            var typeName = catalog.GetMethod("ИмяТипа", flags, null, new[] { typeof(Type) }, null)
                .Invoke(null, new object[] { typeof(Счётчик) }) as string;
            var action = new Событие {
                объект = targetObject, компонентЦели = counter, сигнатура = signature, типЦели = typeName
            };
            typeof(Здоровье).GetField("_приИзмененииЗдоровья", flags).SetValue(health,
                new События { события = new List<Событие> { action } });
            EditorUtility.SetDirty(health);
            return;
        }
        throw new Exception("Не найдено действие счётчика.");
    }

    static void Tick()
    {
        try
        {
            if (current != null && !done && EditorApplication.timeSinceStartup > deadline)
            { error = "Тайм-аут Repaint или ошибка Inspector."; done = true; }
            if (current != null && done)
            {
                current.error = error;
                rows.Add(current);
                File.WriteAllText(Path.Combine(output, "capture.json"),
                    JsonUtility.ToJson(BuildManifest(), true));
                current = null;
                Debug.Log("RUNITY_VISUAL127_SAVED " + rows.Count);
                Cleanup();
            }
            if (host == null && current != null)
            {
                host = CreateInstance<VisualReview127>();
                host.titleContent = new GUIContent("Runity visual review");
                host.minSize = new Vector2(100, 100);
                host.position = new Rect(20, 20, 800, 700);
                host.ShowUtility();
                host.Focus();
            }
            if (current == null && jobs.Count > 0)
            {
                var job = jobs.Dequeue();
                if (rows.Any(r => r.component == job.type && r.width == job.width && r.state == job.state)) return;
                try { Prepare(job.type, job.width, job.state); }
                catch (Exception ex) { error = ex.ToString(); done = true; }
                return;
            }
            if (current == null && jobs.Count == 0)
            {
                EditorApplication.update -= Tick;
                Debug.Log("RUNITY_VISUAL127_FINISH");
                Cleanup();
                RestoreTheme();
                RestoreScale();
                if (host != null) host.Close();
                Debug.Log("RUNITY_VISUAL127_DONE " + rows.Count);
                if (Environment.GetEnvironmentVariable("RUNITY_VISUAL_KEEP_OPEN") == "1")
                {
                    var sample = new GameObject("Пример для меню Runity");
                    sample.AddComponent<Здоровье>();
                    sample.AddComponent<Персонаж>();
                    Selection.activeGameObject = sample;
                    return;
                }
                EditorApplication.Exit(0); return;
            }
            if (NativeWidth && current != null && !done && host != null && measuredViewWidth > 40
                && EditorApplication.timeSinceStartup >= ready
                && Mathf.Abs(measuredViewWidth - current.width) > 2)
            {
                if (resizeAttempts++ >= 12)
                {
                    error = "Не удалось получить запрошенную ширину окна. Фактическая область " + measuredViewWidth;
                    done = true;
                }
                else
                {
                    var rect = host.position;
                    rect.width = Mathf.Max(100, rect.width + current.width - measuredViewWidth);
                    measuredViewWidth = 0;
                    host.position = rect;
                    ready = EditorApplication.timeSinceStartup + 0.35;
                }
            }
            if (!done && host != null) host.Repaint();
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    [Serializable] sealed class Manifest
    {
        public string runId, commit, unityVersion, platform, graphicsDevice, graphicsDeviceType, timingMode, theme;
        public float pixelsPerPoint;
        public int warmupSamples, requestedSamples;
        public bool nativeWidth;
        public Row[] rows;
    }

    static Manifest BuildManifest() => new Manifest {
        runId = Environment.GetEnvironmentVariable("RUNITY_VISUAL_RUN_ID") ?? hash + "-" + (EditorGUIUtility.isProSkin ? "dark" : "light"),
        commit = hash,
        unityVersion = Application.unityVersion,
        platform = Application.platform.ToString(),
        graphicsDevice = SystemInfo.graphicsDeviceName,
        graphicsDeviceType = SystemInfo.graphicsDeviceType.ToString(),
        theme = EditorGUIUtility.isProSkin ? "dark" : "light",
        pixelsPerPoint = EditorGUIUtility.pixelsPerPoint,
        timingMode = Timing ? (TimingSamples == 300 ? "long" : "short") : "off",
        warmupSamples = Timing ? TimingWarmup : 0,
        requestedSamples = Timing ? TimingSamples : 0,
        nativeWidth = NativeWidth,
        rows = rows.ToArray()
    };

    static Row observed, repainted;
    static int TimingSamples => Environment.GetEnvironmentVariable("RUNITY_VISUAL_TIMING_LONG") == "1" ? 300 : 30;
    void OnGUI()
    {
        if (current != null && observed != current)
        {
            observed = current;
            Debug.Log("RUNITY_VISUAL127_GUI " + current.component + " " + current.width);
        }
        if (editor == null || target == null || current == null) return;
        if (NativeWidth) measuredViewWidth = EditorGUIUtility.currentViewWidth;
        float scale = EditorGUIUtility.pixelsPerPoint;
        int pixelWidth = Mathf.RoundToInt(current.width * scale);
        int pixelHeight = Mathf.RoundToInt(current.height * scale);
        bool capture = Event.current.type == EventType.Repaint &&
            EditorApplication.timeSinceStartup >= ready && !done &&
            (!NativeWidth || Mathf.Abs(measuredViewWidth - current.width) <= 2) &&
            (!Timing || layouts.Count >= TimingSamples && repaints.Count >= TimingSamples) &&
            true;
        var previous = RenderTexture.active;
        try
        {
            if (capture)
            {
                RenderTexture.active = target;
                GL.Clear(true, true, EditorGUIUtility.isProSkin
                    ? new Color(.22f, .22f, .22f) : new Color(.76f, .76f, .76f));
            }
            EventType eventType = Event.current.type;
            bool measure = Timing && EditorApplication.timeSinceStartup >= ready &&
                (eventType == EventType.Layout || eventType == EventType.Repaint);
            long start = measure ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            long bytes = measure ? GC.GetAllocatedBytesForCurrentThread() : 0;
            GUILayout.BeginArea(new Rect(0, 0, current.width, current.height));
            try
            {
                EditorGUILayout.InspectorTitlebar(true, editor.target);
                editor.OnInspectorGUI();
            }
            finally { GUILayout.EndArea(); }
            if (measure)
            {
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
                if (eventType == EventType.Layout && layoutWarmup++ >= TimingWarmup && layouts.Count < TimingSamples) { layouts.Add(ms); layoutBytes += allocated; }
                if (eventType == EventType.Repaint && repaintWarmup++ >= TimingWarmup && repaints.Count < TimingSamples) { repaints.Add(ms); repaintBytes += allocated; }
            }
            if (beforeDraw != null)
            {
                var after = Snapshot();
                if (beforeDraw.Count != after.Count || beforeDraw.Any(p => !after.TryGetValue(p.Key, out string json) || json != p.Value))
                {
                    error = "Inspector изменил сериализованные данные при пассивной отрисовке.";
                    string path = Path.Combine(output, "mutation-" + current.component + "-" + current.width + ".txt");
                    if (!File.Exists(path))
                        File.WriteAllText(path, string.Join("\n", beforeDraw.Select(p =>
                            p.Key.GetType().Name + "\nДо " + p.Value + "\nПосле " +
                            (after.TryGetValue(p.Key, out string json) ? json : "<удалено>"))));
                }
            }
            if (!capture) return;
            if (Timing)
            {
                current.layoutSamples = layouts.Count; current.repaintSamples = repaints.Count;
                current.layoutRawMs = layouts.ToArray(); current.repaintRawMs = repaints.ToArray();
                current.allocationSupported = AllocationSupported();
                current.layoutMedianMs = Percentile(layouts, .5); current.layoutP95Ms = Percentile(layouts, .95);
                current.repaintMedianMs = Percentile(repaints, .5); current.repaintP95Ms = Percentile(repaints, .95);
                current.layoutBytes = current.allocationSupported ? layoutBytes / (double)Math.Max(1, layouts.Count) : -1;
                current.repaintBytes = current.allocationSupported ? repaintBytes / (double)Math.Max(1, repaints.Count) : -1;
            }
            if (Environment.GetEnvironmentVariable("RUNITY_VISUAL_ALL_CHECK") == "1")
            {
                current.viewWidth = EditorGUIUtility.currentViewWidth;
                current.windowWidth = host != null ? host.position.width : 0;
                current.windowHeight = host != null ? host.position.height : 0;
                current.nativeWidthVerified = NativeWidth && Mathf.Abs(current.viewWidth - current.width) <= 2;
                current.pixelsPerPoint = scale;
                done = true;
                return;
            }
            var image = new Texture2D(pixelWidth, pixelHeight, TextureFormat.RGBA32, false);
            try
            {
                image.ReadPixels(new Rect(0, 0, pixelWidth, pixelHeight), 0, 0);
                image.Apply();
                string filename = current.component + "-" + current.width + "-" +
                    (current.state == "Основной" ? "main" : current.state == "Связанные данные" ? "events" : "detail") + "-" +
                    (EditorGUIUtility.isProSkin ? "dark" : "light") + (scale > 1.1f ? "-scaled" : "") + ".png";
                File.WriteAllBytes(Path.Combine(output, filename), image.EncodeToPNG());
                current.viewWidth = EditorGUIUtility.currentViewWidth;
                current.windowWidth = host != null ? host.position.width : 0;
                current.windowHeight = host != null ? host.position.height : 0;
                current.nativeWidthVerified = NativeWidth && Mathf.Abs(current.viewWidth - current.width) <= 2;
                current.pixelsPerPoint = scale;
                current.file = filename;
                done = true;
            }
            finally { DestroyImmediate(image); }
        }
        catch (ExitGUIException) { throw; }
        catch (Exception ex) { error = ex.ToString(); done = true; }
        finally { RenderTexture.active = previous; }
    }
}
#endif
