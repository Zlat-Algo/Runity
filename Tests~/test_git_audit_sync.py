import importlib.util
import unittest
from pathlib import Path

SPEC = importlib.util.spec_from_file_location(
    "sync_plan", Path(__file__).resolve().parents[1] / "Tools~/GitAudit/sync_plan.py")
SYNC = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(SYNC)


class SyncPlanTests(unittest.TestCase):
    def test_three_way(self):
        base = {"a": "old", "b": "old", "c": "old", "d": "old"}
        target = {"a": "new", "b": "new", "c": "old", "e": "new"}
        local = {"a": "old", "b": "local", "c": "local", "d": "old"}
        actions = {r["path"]: r["action"] for r in SYNC.classify(base, target, local)}
        self.assertEqual(actions, {"a": "update", "b": "conflict", "c": "conflict",
                                   "d": "review-delete", "e": "add"})

    def test_already_applied(self):
        self.assertEqual(SYNC.classify({"a": "old"}, {"a": "new"}, {"a": "new"}), [])

    def test_local_only_blocks(self):
        self.assertEqual(SYNC.classify({}, {}, {"x": "local"})[0]["action"], "conflict")

    def test_line_endings_only_for_known_text(self):
        self.assertEqual(SYNC.digest(b"a\r\n", "a.cs"), SYNC.digest(b"a\n", "a.cs"))
        self.assertNotEqual(SYNC.digest(b"a\r\n", "a.png"), SYNC.digest(b"a\n", "a.png"))


if __name__ == "__main__":
    unittest.main()
