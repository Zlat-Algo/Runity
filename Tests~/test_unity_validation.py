import importlib.util
import json
from pathlib import Path
import re
import unittest
from test_support import temporary_directory

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("unity_validation", ROOT / "Tools~/unity_validation.py")
validation = importlib.util.module_from_spec(spec)
spec.loader.exec_module(validation)


class UnityResults(unittest.TestCase):
    def test_nonstandard_diagnostics(self):
        for message in ("2026-12-23 12:00:00 ERROR: failure",
                        "[ERROR] failure", "Error\n  details",
                        "message\nUnityEngine.Debug.LogError (object)"):
            with self.subTest(message=message):
                self.assertTrue(validation.unexpected_diagnostics(message))
        message = ("RUNITY_SCENARIO_BEGIN event-guard\n"
                   "InvalidOperationException: AuditEventsGuard expected exception\n"
                   "  additional failure\nRUNITY_SCENARIO_END event-guard")
        self.assertTrue(validation.unexpected_diagnostics(message, True))

    def test_required_unity_results(self):
        names = ({"upm-import", "edit-mode", "event-audit", "play-mode", "play-mode-lifecycle",
                  "state-lifecycle", "image-reload", "image-crash", "camera-movement",
                  "camera-play", "image-lifecycle", "texture-presentation"}
                 | validation.EXPECTED_EDIT | validation.EXPECTED_EVENT_AUDIT)
        rows = [dict(name=n, status="PASS") for n in names]
        self.assertEqual(validation.required_unity_errors(rows), [])
        self.assertTrue(validation.required_unity_errors(rows[:-1]))
        self.assertTrue(validation.required_unity_errors(rows + rows[:1]))
        rows[0]["status"] = "SKIP"
        self.assertTrue(validation.required_unity_errors(rows))
    def test_reused_assets_reject_unknown_files(self):
        with temporary_directory() as folder:
            assets = Path(folder)
            (assets / "DefaultVolumeProfile.asset").touch()
            validation.check_reused_assets(assets)
            (assets / "Unexpected.asset").touch()
            with self.assertRaises(OSError):
                validation.check_reused_assets(assets)

    def test_toolchain_failure_is_reported(self):
        with temporary_directory() as folder:
            path = Path(folder) / "build.log"
            path.write_text("ToolchainNotFoundException: Windows SDK (version 10.0.19041.0 or newer) is not installed.",
                            encoding="utf-8")
            self.assertIn("Windows SDK", validation.il2cpp_failure(path))

    def test_harness_declares_every_expected_scenario(self):
        harness = (ROOT / "Tests~/Stage050EditMode.cs").read_text(encoding="utf-8-sig")
        names = re.findall(r'\("([^"]+)",\s*[\w.]+\)', harness)
        self.assertEqual(len(names), len(set(names)))
        self.assertEqual(set(names), validation.EXPECTED_EDIT)

    def test_event_audit_declares_every_expected_scenario(self):
        source = (ROOT / "Tests~/AuditEventsRegression.cs").read_text(encoding="utf-8-sig")
        for name in validation.EXPECTED_EVENT_AUDIT:
            self.assertIn('"' + name + '"', source)

    def test_offline_lock_preserves_builtin_and_uses_local_registry(self):
        with temporary_directory() as folder:
            root = Path(folder)
            lock = root / "packages-lock.json"
            lock.write_text(json.dumps({"dependencies": {
                "builtin": {"version": "1.0", "source": "builtin", "depth": 1, "dependencies": {}},
                "registry": {"version": "2.0", "source": "registry", "depth": 1,
                             "dependencies": {"builtin": "1.0"}}
            }}), encoding="utf-8")
            package = {"dependencies": {"registry": "2.0", "builtin": "1.0"}}
            result = validation.offline_lock(package, lock, {"registry": "file:D:/cache/registry"}, root)
            self.assertEqual(result["dependencies"]["registry"]["source"], "local")
            self.assertEqual(result["dependencies"]["builtin"]["source"], "builtin")
            self.assertEqual(result["dependencies"]["registry"]["depth"], 0)

    def test_exact_scenarios(self):
        with temporary_directory() as folder:
            path = Path(folder) / "results.jsonl"
            path.write_text("\n".join(json.dumps({"name": n, "status": "PASS"})
                                      for n in ("a", "b")), encoding="utf-8")
            rows, errors = validation.read_scenarios(path, {"a", "b"})
            self.assertEqual(len(rows), 2)
            self.assertEqual(errors, [])

    def test_equal_count_cannot_hide_missing_duplicate_or_unknown(self):
        with temporary_directory() as folder:
            path = Path(folder) / "results.jsonl"
            path.write_text('\n'.join(['{"name":"a","status":"PASS"}',
                '{"name":"a","status":"PASS"}', '{"name":"other","status":"PASS"}',
                'broken', '{"name":"b","status":"SKIP"}']), encoding="utf-8")
            rows, errors = validation.read_scenarios(path, {"a", "b"})
            self.assertEqual([r["name"] for r in rows], ["a"])
            self.assertTrue(any("Missing scenarios: b" in e for e in errors))
            self.assertGreaterEqual(len(errors), 5)

    def test_old_log_is_removed_before_launch(self):
        with temporary_directory() as folder:
            path = Path(folder) / "play.log"
            path.write_text("Initialize engine version: 6000.5.5f1\nPLAY PASS", encoding="utf-8")
            validation.clear_outputs(folder, ["play.log"])
            self.assertIsNotNone(validation.read_log(path, "PLAY PASS")[1])
            path.write_text("Initialize engine version: 6000.5.5f1\n", encoding="utf-8")
            self.assertIsNotNone(validation.read_log(path, "PLAY PASS")[1])
            self.assertIsNotNone(validation.read_log(path, expected_version="other")[1])
            self.assertEqual(validation.read_log(path)[1], None)

    def test_compiler_errors_reject_log(self):
        with temporary_directory() as folder:
            path = Path(folder) / "edit.log"
            path.write_text("Initialize engine version: 6000.5.5f1\nerror CS0246: missing", encoding="utf-8")
            self.assertIsNotNone(validation.read_log(path)[1])

    def test_unexpected_errors_reject_even_with_pass_marker(self):
        for diagnostic in (
            "NullReferenceException: failure",
            "System.InvalidOperationException: failure",
            "Assertion failed on expression: 'value'",
            "UnityEngine.Assertions.AssertionException: failure",
            "Unhandled Exception: failure",
            "[Package Manager] Error: failed",
            "A message without a prefix\nUnityEngine.Debug:LogError (object)",
            "A formatted message\nUnityEngine.Debug:LogErrorFormat (string,object[])",
            "A failed assertion\nUnityEngine.Debug:Assert (bool)",
        ):
            with self.subTest(diagnostic=diagnostic), temporary_directory() as folder:
                path = Path(folder) / "unity.log"
                path.write_text("Initialize engine version: 6000.5.5f1\n" + diagnostic + "\nPASS",
                                encoding="utf-8")
                self.assertIsNotNone(validation.read_log(path, "PASS", "6000.5.5f1")[1])

    def test_expected_diagnostic_is_exact_scoped_and_single(self):
        begin = "RUNITY_SCENARIO_BEGIN event-guard\n"
        end = "RUNITY_SCENARIO_END event-guard\n"
        error = "InvalidOperationException: AuditEventsGuard expected exception\n"
        self.assertEqual(validation.unexpected_diagnostics(begin + error + end, True), [])
        stack = ("AuditEventsFixture:Бросить () (at Assets/Fixture.cs:1)\n"
                 "  at System.Reflection.MethodBase.Invoke ()\n"
                 "UnityEngine.Debug:LogException (System.Exception,UnityEngine.Object)\n")
        self.assertEqual(validation.unexpected_diagnostics(begin + error + stack + end, True), [])
        self.assertTrue(validation.unexpected_diagnostics(begin + error + end))
        self.assertTrue(validation.unexpected_diagnostics(error + begin + end, True))
        self.assertTrue(validation.unexpected_diagnostics(begin + error + error + end, True))
        self.assertTrue(validation.unexpected_diagnostics(begin + error.replace("exception", "other") + end, True))
        self.assertTrue(validation.unexpected_diagnostics(begin + error, True))
        probe = ("RUNITY_SCENARIO_BEGIN infrastructure-log-probe\n"
                 "Runity validation intentional error probe\nUnityEngine.Debug:LogError (object)\n"
                 "RUNITY_SCENARIO_END infrastructure-log-probe\n")
        self.assertEqual(validation.unexpected_diagnostics(probe, True), [])
        self.assertTrue(validation.unexpected_diagnostics(probe))

    def test_migration_conflicts_are_distinct_and_scoped(self):
        begin = "RUNITY_SCENARIO_BEGIN migration\n"
        end = "RUNITY_SCENARIO_END migration\n"
        first, second = validation.EXPECTED_DIAGNOSTICS["migration"]
        stack = "\nUnityEngine.Debug:LogException (System.Exception)\n"
        self.assertEqual(validation.unexpected_diagnostics(begin + first + stack + second + stack + end, True), [])
        self.assertTrue(validation.unexpected_diagnostics(begin + first + "\n" + first + "\n" + end, True))
        self.assertTrue(validation.unexpected_diagnostics(first + "\n" + begin + end, True))
        self.assertTrue(validation.unexpected_diagnostics(begin + first + " changed\n" + end, True))

    def test_upm_cache_is_fresh_and_overrides_are_removed(self):
        with temporary_directory() as folder:
            env = {"UPM_CACHE_ROOT": "old", "UPM_NPM_CACHE_PATH": "other",
                   "UPM_GIT_LFS_CACHE_PATH": "lfs", "UPM_CACHE_PATH": "legacy", "OTHER": "keep"}
            first = validation.isolated_upm_environment(env, folder)
            (first / "old-package").touch()
            second = validation.isolated_upm_environment(env, folder)
            self.assertNotEqual(first, second)
            self.assertEqual(list(second.iterdir()), [])
            self.assertEqual(env, {"UPM_CACHE_ROOT": str(second), "OTHER": "keep"})

    def test_player_logs_and_stage_do_not_treat_marker_as_success(self):
        with temporary_directory() as folder:
            path = Path(folder) / "player.log"
            self.assertIsNotNone(validation.player_log_error(path, "PASS"))
            path.write_text("PASS\nNullReferenceException: failure", encoding="utf-8")
            self.assertIsNotNone(validation.player_log_error(path, "PASS"))
            path.write_text("RUNITY_IL2CPP_BUILD_PASS\nRUNITY_IL2CPP_RESTORE_BEGIN", encoding="utf-8")
            self.assertIn("RESTORE_BEGIN", validation.last_stage(path))

    def test_process_output_never_overwrites_unity_log(self):
        with temporary_directory() as folder:
            path = Path(folder) / "il2cpp-build.log"
            path.write_text("RUNITY_IL2CPP_BUILD_PASS", encoding="utf-8")
            validation.write_process_output(folder, "il2cpp-build", "process stdout")
            self.assertEqual(path.read_text(encoding="utf-8"), "RUNITY_IL2CPP_BUILD_PASS")
            self.assertEqual((Path(folder) / "il2cpp-build-stdout.log").read_text(encoding="utf-8"),
                             "process stdout")

    def test_import_readiness_does_not_waive_diagnostics(self):
        with temporary_directory() as folder:
            path = Path(folder) / "import.log"
            prefix = "Initialize engine version: 6000.5.5f1\n"
            refresh = "Application.AssetDatabase Initial Refresh End\n"
            path.write_text(prefix + "[Licensing::Module] Error: Access token is unavailable\n" + refresh,
                            encoding="utf-8")
            self.assertTrue(validation.import_ready(path, "6000.5.5f1"))
            self.assertIsNotNone(validation.read_log(path, expected_version="6000.5.5f1")[1])
            path.write_text(prefix + "error CS0246: missing\n" + refresh, encoding="utf-8")
            self.assertFalse(validation.import_ready(path, "6000.5.5f1"))
            path.write_text(prefix, encoding="utf-8")
            self.assertFalse(validation.import_ready(path, "6000.5.5f1"))

    def test_build_readiness_does_not_waive_diagnostics(self):
        with temporary_directory() as folder:
            path = Path(folder) / "build.log"
            path.write_text("Initialize engine version: 6000.5.5f1\n"
                            "Error: unexpected\nRUNITY_IL2CPP_BUILD_PASS", encoding="utf-8")
            self.assertTrue(validation.build_ready(path, "6000.5.5f1"))
            self.assertIsNotNone(validation.read_log(path, "RUNITY_IL2CPP_BUILD_PASS", "6000.5.5f1")[1])
            self.assertFalse(validation.build_ready(path, "other"))


if __name__ == "__main__":
    unittest.main()
