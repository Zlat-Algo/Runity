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
        names = re.findall(r'\("([^"]+)", Stage\d+\w+\.Run\)', harness)
        self.assertEqual(len(names), len(set(names)))
        self.assertEqual(set(names), validation.EXPECTED_EDIT)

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


if __name__ == "__main__":
    unittest.main()
