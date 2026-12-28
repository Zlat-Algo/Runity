import importlib.util
import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

SPEC = importlib.util.spec_from_file_location(
    "sync_plan_guards", Path(__file__).resolve().parents[1] / "Tools~/GitAudit/sync_plan.py")
SYNC = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(SYNC)


class GuardTests(unittest.TestCase):
    def test_baseline_requires_attestation_and_exact_tree(self):
        base = {"commit": "abc", "files": {"a": "hash"}}
        record = dict(base, schema=SYNC.SCHEMA, algorithm=SYNC.ALGORITHM,
                      state="imported", evidence="reviewed import commit xyz")
        SYNC.verify_baseline(record, base)
        for key, value in [("state", "proposed"), ("evidence", ""),
                           ("algorithm", "other"), ("commit", "def"), ("files", {})]:
            with self.subTest(key=key), self.assertRaises(ValueError):
                SYNC.verify_baseline(dict(record, **{key: value}), base)

    def test_binary_and_non_utf8_not_normalized(self):
        for name, a in [("a.asset", b"binary\r\n"), ("a.cs", b"\xff\r\n"),
                        ("a.anim", b"%YAML\x00\r\n")]:
            self.assertNotEqual(SYNC.digest(a, name), SYNC.digest(a.replace(b"\r\n", b"\n"), name))
        self.assertEqual(SYNC.digest(b"%YAML\r\nx", "a.asset"),
                         SYNC.digest(b"%YAML\nx", "a.asset"))

    def test_folder_meta_required(self):
        files = {"package.json": "x", "Folder/a.cs": "x", "Folder/a.cs.meta": "x"}
        metas = {"Folder/a.cs.meta": b"guid: " + b"1" * 32}
        self.assertIn("Missing target folder meta: Folder", SYNC.meta_problems(files, metas))
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / "package.json").write_text("{}")
            (root / "Folder").mkdir()
            _, problems = SYNC.physical(root)
            self.assertIn("Missing folder meta: Folder", problems)

    def test_guid_replacement_detected(self):
        a = {"metas": {"x.meta": b"guid: " + b"1" * 32}}
        b = {"metas": {"x.meta": b"guid: " + b"2" * 32}}
        self.assertEqual(SYNC.guid_changes(a, b), ["x.meta"])

    def test_raw_change_during_scan_blocks(self):
        with patch.object(SYNC, "physical", side_effect=[({"x": "a"}, []), ({"x": "b"}, [])]):
            with self.assertRaises(ValueError):
                SYNC.stable_physical(Path("."))

    def test_rename_hint_does_not_remove_delete_review(self):
        self.assertEqual(SYNC.rename_hints({"old": "h"}, {"new": "h"}),
                         [{"from": "old", "to": "new"}])
        self.assertIn("review-delete", [r["action"] for r in
                      SYNC.classify({"old": "h"}, {"new": "h"}, {"old": "h"})])
        self.assertEqual(SYNC.rename_hints({"a": "h", "b": "h"}, {"c": "h"}), [])

    def test_directory_prefix_collisions(self):
        self.assertTrue(SYNC.path_problems(["A/x", "a/y"]))
        self.assertTrue(SYNC.path_problems(["é/x", "e\u0301/y"]))
        self.assertFalse(SYNC.path_problems(["A/x", "A/y"]))

    def test_consumer_gate_detects_raw_change(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / "package.json").write_bytes(b"{}")
            _, problems, raw = SYNC.stable_physical(root)
            self.assertFalse(problems)
            plan = {"schema": SYNC.SCHEMA, "algorithm": SYNC.ALGORITHM,
                    "consumer_raw_hashes": raw}
            SYNC.verify_consumer_gate(root, plan)
            (root / "package.json").write_bytes(b"{}\r\n")
            with self.assertRaises(ValueError):
                SYNC.verify_consumer_gate(root, plan)


if __name__ == "__main__":
    unittest.main()
