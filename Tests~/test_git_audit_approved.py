import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

TOOLS = Path(__file__).resolve().parents[1] / "Tools~" / "GitAudit"
sys.path.insert(0, str(TOOLS))
import approved_sync as sync
import sync_plan as planner
import sync_transaction as tx


class ApprovedSyncTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(dir=Path(__file__).resolve().parents[2])
        self.addCleanup(self.tmp.cleanup)
        self.base = Path(self.tmp.name)
        self.repo = self.base / "repo"
        self.repo.mkdir()
        self.root = self.base / "Copy" / "Assets" / "Runity"
        self.root.mkdir(parents=True)
        (self.root.parent / ".runity-sync-sandbox").write_text(
            str(self.root.resolve()), encoding="utf-8")
        # A real, disposable Git repository, with valid Unity meta pairs.
        self.git("init")
        self.git("config", "user.email", "test@example.invalid")
        self.git("config", "user.name", "Test")
        files = {
            "package.json": b'{"name":"test"}\n',
            "a.cs": b"old\r\n",
            "a.cs.meta": b"guid: 11111111111111111111111111111111\n",
            "gone.cs": b"gone",
            "gone.cs.meta": b"guid: 22222222222222222222222222222222\n",
        }
        for name, data in files.items():
            (self.repo / name).write_bytes(data)
            (self.root / name).write_bytes(data)
        self.git("add", ".")
        self.git("commit", "-m", "base")
        self.base_sha = self.git("rev-parse", "HEAD").decode().strip()
        (self.repo / "a.cs").write_bytes(b"new\n")
        (self.repo / "gone.cs").unlink()
        (self.repo / "gone.cs.meta").unlink()
        (self.repo / "added.cs").write_bytes(b"added")
        (self.repo / "added.cs.meta").write_bytes(
            b"guid: 33333333333333333333333333333333\n")
        self.git("add", "-A")
        self.git("commit", "-m", "target")
        self.target_sha = self.git("rev-parse", "HEAD").decode().strip()
        base = planner.snapshot(self.repo, self.base_sha)
        target = planner.snapshot(self.repo, self.target_sha)
        local, problems, raw = planner.stable_physical(self.root)
        self.assertEqual(problems, [])
        self.manifest = dict(schema=planner.SCHEMA, algorithm=planner.ALGORITHM,
                             state="imported", evidence="test fixture", commit=self.base_sha,
                             files=base["files"])
        self.plan = dict(schema=planner.SCHEMA, algorithm=planner.ALGORITHM,
                         base=self.base_sha, target=self.target_sha, baseline_verified=True,
                         consumer_hashes=local, consumer_raw_hashes=raw, problems=[],
                         actions=planner.classify(base["files"], target["files"], local),
                         conflict_free=False)
        self.deletes = {"gone.cs", "gone.cs.meta"}
        self.journal = self.base / "journal"

    def git(self, *args):
        return subprocess.check_output(["git", "-C", str(self.repo), *args],
                                       stderr=subprocess.DEVNULL)

    def execute(self, deletes=None):
        return sync.execute(self.repo, self.root, self.journal, self.plan, self.manifest,
                            sync.document_hash(self.plan),
                            self.deletes if deletes is None else deletes)

    def test_exact_target_and_rollback(self):
        approval = self.execute()
        self.assertEqual((self.root / "a.cs").read_bytes(), b"new\n")
        self.assertEqual((self.root / "added.cs").read_bytes(), b"added")
        self.assertFalse((self.root / "gone.cs").exists())
        self.assertEqual(sync.recover(self.repo, self.root, self.journal, self.plan,
                                      self.manifest, sync.document_hash(self.plan),
                                      self.deletes), [])
        self.assertEqual((self.root / "a.cs").read_bytes(), b"old\r\n")
        self.assertEqual((self.root / "gone.cs").read_bytes(), b"gone")
        self.assertFalse((self.root / "added.cs").exists())

    def test_delete_approval_required(self):
        with self.assertRaises(ValueError):
            self.execute(set())
        self.assertFalse(self.journal.exists())

    def test_untouched_file_change_blocks(self):
        (self.root / "package.json").write_bytes(b"local change")
        with self.assertRaises(ValueError):
            self.execute()
        self.assertFalse(self.journal.exists())

    def test_tampered_actions_and_approval(self):
        with self.assertRaises(ValueError):
            sync.derive(self.repo, self.root, self.plan, self.manifest, "0" * 64, self.deletes)
        self.plan["actions"].pop()
        with self.assertRaises(ValueError):
            self.execute()

    def test_baseline_mismatch(self):
        self.manifest["commit"] = self.target_sha
        with self.assertRaises(ValueError):
            self.execute()

    def test_journal_must_be_outside_project(self):
        for path in (self.root.parents[1] / "journal", self.root.parent / "journal"):
            with self.assertRaises(ValueError):
                sync.journal_location(self.repo, self.root, path)

    def test_post_apply_unrelated_change_retains_journal(self):
        real_apply = tx.apply
        def apply_with_external_change(*args, **kwargs):
            real_apply(*args, **kwargs)
            (self.root / "package.json").write_bytes(b"external")
        with patch.object(tx, "apply", side_effect=apply_with_external_change):
            with self.assertRaisesRegex(ValueError, "Post-apply"):
                self.execute()
        self.assertTrue(self.journal.is_dir())
        self.assertEqual(sync.recover(self.repo, self.root, self.journal, self.plan,
                                      self.manifest, sync.document_hash(self.plan),
                                      self.deletes), [])
        self.assertEqual((self.root / "package.json").read_bytes(), b"external")


if __name__ == "__main__":
    unittest.main()
