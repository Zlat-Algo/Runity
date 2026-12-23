#if UNITY_EDITOR
using System;
using System.IO;
using System.Threading;
using UnityEditor;
using UnityEngine;

public static class Stage050EditMode
{
    [Serializable] sealed class Result { public string name, status, detail; }

    // Unity can log an error without throwing into the test. Capture severity and
    // allow only the exact, single diagnostic deliberately emitted by each probe.
    sealed class LogGuard : IDisposable
    {
        readonly string scenario;
        readonly object gate = new object();
        int expectedCount;
        readonly System.Collections.Generic.HashSet<string> migrationErrors = new();
        static readonly string[] MigrationErrors = {
            "IOException: Изображение, его нарезка или слои изменились вне редактора. Откройте источник заново.",
            "IOException: Кадровая анимация изменилась вне редактора. Откройте её заново."
        };
        string unexpected;
        bool disposed;

        public LogGuard(string scenario)
        {
            this.scenario = scenario;
            Application.logMessageReceivedThreaded += OnLog;
        }

        void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            lock (gate)
            {
                bool expected = scenario == "event-guard" && type == LogType.Exception &&
                    (message == "InvalidOperationException: AuditEventsGuard expected exception" ||
                     message == "System.InvalidOperationException: AuditEventsGuard expected exception");
                expected |= scenario == "infrastructure-log-probe" && type == LogType.Error &&
                    message == "Runity validation intentional error probe";
                if (scenario == "migration" && type == LogType.Exception &&
                    System.Array.IndexOf(MigrationErrors, message) >= 0 &&
                    stack.Contains("СохранитьАссет") && migrationErrors.Add(message)) return;
                if (expected && expectedCount == 0) expectedCount++;
                else if (unexpected == null) unexpected = type + ": " + message;
            }
        }

        public string Problems()
        {
            Dispose();
            lock (gate)
            {
                if (unexpected != null) return unexpected;
                if (scenario == "migration" && migrationErrors.Count != MigrationErrors.Length)
                    return "Expected migration conflict diagnostics were not observed.";
                if ((scenario == "event-guard" || scenario == "infrastructure-log-probe") && expectedCount != 1)
                    return "Expected diagnostic was not observed.";
                return null;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            Application.logMessageReceivedThreaded -= OnLog;
            disposed = true;
        }
    }

    static void LogProbe() => Debug.LogError("Runity validation intentional error probe");

    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new InvalidOperationException("Use an isolated RunityTemp project.");
        string output = Environment.GetEnvironmentVariable("RUNITY_RESULTS");
        if (string.IsNullOrEmpty(output)) throw new InvalidOperationException("RUNITY_RESULTS is required.");
        int failures = 0;
        foreach (var test in new (string, Action)[] {
            ("image-state", Stage035ImageState.Run), ("shared-sprite", Stage036SharedSprite.Run),
            ("image-workflow", Stage037Workflow.Run), ("migration", Stage038Migration.Run),
            ("transactions", Stage039Transactions.Run), ("events", Stage040Editor.Run),
            ("inspector", Stage041Editor.Run), ("game-data", Stage042GameData.Run),
            ("play-mode-changes", Stage043PlayModeChanges.Run), ("play-mode-transfer", Stage053PlayModeChanges.Run),
            ("play-mode-safety", Stage053SafetyChecks.Run),
            ("state-machine", Stage044StateMachine.Run),
            ("component-search", Stage048ComponentSearch.Run), ("linker", Stage050Linker.Run),
            ("linker-signatures", Stage051Linker.Run),
            ("animator-sparse", AuditAnimatorRegressions.SparseMuscleCurve),
            ("animator-workspace", AuditAnimatorRegressions.WorkspaceCommands),
            ("data-animation-safety", Stage055DataAnimation.Run),
            ("image-safety", Stage056ImageAudit.Run),
            ("event-search-safety", Stage058EventSearch.Run),
            ("event-guard", AuditEventsRegression.Guard),
            ("infrastructure-log-probe", LogProbe)
        })
        {
            var result = new Result { name = test.Item1, status = "PASS", detail = "" };
            Debug.Log("RUNITY_SCENARIO_BEGIN " + test.Item1);
            using (var logs = new LogGuard(test.Item1))
            {
                try { test.Item2(); }
                catch (Exception e) { result.status = "FAIL"; result.detail = e.ToString(); }
                string problem = logs.Problems();
                if (problem != null)
                {
                    result.status = "FAIL";
                    result.detail += "\n" + problem;
                }
            }
            Debug.Log("RUNITY_SCENARIO_END " + test.Item1);
            if (result.status == "FAIL") failures++;
            File.AppendAllText(output, JsonUtility.ToJson(result) + "\n");
            Debug.Log("Runity validation " + result.name + " " + result.status);
        }
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }
}
#endif
