import hashlib
import importlib.util
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

MODULE = Path(__file__).resolve().parents[1] / "Tools~" / "GitAudit" / "sync_transaction.py"
spec = importlib.util.spec_from_file_location("sync_transaction", MODULE)
tx = importlib.util.module_from_spec(spec)
spec.loader.exec_module(tx)


def digest(data):
    return None if data is None else hashlib.sha256(data).hexdigest()


def approval(ops):
    return digest(json.dumps(ops, ensure_ascii=False, sort_keys=True,
                             separators=(",", ":")).encode())


class TransactionTests(unittest.TestCase):
    def setUp(self):
        # A fake isolated project. Never point tests at the user's project.
        self.tmp = tempfile.TemporaryDirectory(
            dir=Path(__file__).resolve().parents[2])
        self.addCleanup(self.tmp.cleanup)
        self.base = Path(self.tmp.name) / "RunityTemp"
        self.root = self.base / "Copy" / "Assets" / "Runity"
        self.root.mkdir(parents=True)
        (self.root.parent / ".runity-sync-sandbox").write_text(str(self.root.resolve()), encoding="utf-8")
        self.payload = self.base / "payload"
        self.payload.mkdir()
        self.journal = self.base / "journal"
        self.ops = []

    def operation(self, name, before, after):
        if before is not None:
            p = self.root / name
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_bytes(before)
        if after is not None:
            p = self.payload / name
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_bytes(after)
        self.ops.append(dict(path=name, before=digest(before), after=digest(after)))

    def prepare(self):
        self.approval = approval(self.ops)
        tx.prepare(self.root, self.journal, self.payload, self.ops, self.approval)

    def test_apply_and_rollback_exact_bytes(self):
        self.operation("a.asset", b"old\r\n", b"new\n")
        self.operation("a.asset.meta", b"guid: old\r\n", b"guid: old\n")
        self.operation("new/b.cs", None, b"new")
        self.operation("gone.txt", b"gone", None)
        self.prepare()
        tx.apply(self.root, self.journal, self.approval)
        self.assertEqual((self.root / "a.asset").read_bytes(), b"new\n")
        self.assertFalse((self.root / "gone.txt").exists())
        self.assertEqual(tx.rollback(self.root, self.journal, self.approval), [])
        self.assertEqual((self.root / "a.asset").read_bytes(), b"old\r\n")
        self.assertEqual((self.root / "a.asset.meta").read_bytes(), b"guid: old\r\n")
        self.assertFalse((self.root / "new/b.cs").exists())
        self.assertEqual((self.root / "gone.txt").read_bytes(), b"gone")
        self.assertEqual(tx.rollback(self.root, self.journal, self.approval), [])

    def test_interrupted_apply_and_concurrent_change(self):
        self.operation("a", b"old", b"new")
        self.operation("b", b"old", b"new")
        self.prepare()
        def crash(_):
            raise RuntimeError("simulated failure")
        with self.assertRaises(RuntimeError):
            tx.apply(self.root, self.journal, self.approval, crash)
        (self.root / "a").write_bytes(b"third")
        self.assertEqual(tx.rollback(self.root, self.journal, self.approval), ["a"])
        self.assertEqual((self.root / "a").read_bytes(), b"third")
        self.assertEqual((self.root / "b").read_bytes(), b"old")
        (self.root / "a").write_bytes(b"new")
        self.assertEqual(tx.rollback(self.root, self.journal, self.approval), [])
        self.assertEqual((self.root / "a").read_bytes(), b"old")

    def test_stale_input_rejected_before_first_write(self):
        self.operation("a", b"old", b"new")
        self.operation("b", b"old", b"new")
        self.prepare()
        (self.root / "b").write_bytes(b"other")
        with self.assertRaises(ValueError):
            tx.apply(self.root, self.journal, self.approval)
        self.assertEqual((self.root / "a").read_bytes(), b"old")

    def test_rollback_preserves_unattempted_external_target(self):
        self.operation("a", b"old", b"new")
        self.operation("b", b"old", b"new")
        self.prepare()
        def interrupt(_):
            (self.root / "b").write_bytes(b"new")
            raise RuntimeError("interrupted")
        with self.assertRaises(RuntimeError):
            tx.apply(self.root, self.journal, self.approval, interrupt)
        self.assertEqual(tx.rollback(self.root, self.journal, self.approval), [])
        self.assertEqual((self.root / "a").read_bytes(), b"old")
        self.assertEqual((self.root / "b").read_bytes(), b"new")

    def test_process_death_requires_explicit_lock_recovery(self):
        self.operation("a", b"old", b"new")
        self.prepare()
        program = """
import importlib.util, os, sys
spec = importlib.util.spec_from_file_location('tx', sys.argv[1])
tx = importlib.util.module_from_spec(spec)
spec.loader.exec_module(tx)
tx.apply(sys.argv[2], sys.argv[3], sys.argv[4], lambda _: os._exit(73))
"""
        result = subprocess.run([sys.executable, "-B", "-c", program, str(MODULE),
                                 str(self.root), str(self.journal), self.approval])
        self.assertEqual(result.returncode, 73)
        with self.assertRaises(FileExistsError):
            tx.rollback(self.root, self.journal, self.approval)
        # The child has exited and has been waited for. An operator must
        # establish this independently before removing a stale production lock.
        (self.journal / "writer.lock").unlink()
        self.assertEqual(tx.rollback(self.root, self.journal, self.approval), [])
        self.assertEqual((self.root / "a").read_bytes(), b"old")

    def test_corrupt_journal_and_approval_rejected(self):
        self.operation("a", b"old", b"new")
        self.prepare()
        with self.assertRaises(ValueError):
            tx.apply(self.root, self.journal, "0" * 64)
        (self.journal / "0.after").write_bytes(b"bad")
        with self.assertRaises(ValueError):
            tx.apply(self.root, self.journal, self.approval)
        self.assertEqual((self.root / "a").read_bytes(), b"old")

    def test_path_escape_and_missing_marker_rejected(self):
        for path in ("../outside", "/absolute", "a\\b", ".git/config", "C:/file"):
            with self.assertRaises(ValueError):
                tx.checked(self.root, path)
        (self.root.parent / ".runity-sync-sandbox").unlink()
        with self.assertRaises(ValueError):
            tx.sandbox_root(self.root)

    def test_lock_blocks_competing_transaction(self):
        self.operation("a", b"old", b"new")
        self.prepare()
        with tx.lock(self.journal):
            with self.assertRaises(FileExistsError):
                tx.apply(self.root, self.journal, self.approval)


if __name__ == "__main__":
    unittest.main()
