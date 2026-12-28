"""Exercise a partial file transaction on two assets in the stopped full probe."""
import argparse
import json
from pathlib import Path
import tempfile

import approved_sync
import sync_transaction as tx


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--project", required=True, type=Path)
    parser.add_argument("--journal", required=True, type=Path)
    parser.add_argument("--unity-stopped", action="store_true", required=True)
    args = parser.parse_args()
    project, journal = args.project.resolve(), args.journal.resolve()
    if project.name != "GitAuditFull127" or "RunityTemp" not in project.parts:
        raise ValueError("Expected isolated full project")
    if journal.exists() or project in journal.parents or journal.parent != project.parent:
        raise ValueError("Use a new sibling journal")
    root = project / "Assets/Runity"
    marker = root.parent / ".runity-sync-sandbox"
    if marker.exists():
        raise ValueError("Sandbox marker already exists")
    manifest = json.loads((project / "probe-input/manifest.json").read_text(encoding="utf-8"))
    selected = [(i, r) for i, r in enumerate(manifest) if r["path"].endswith(".asset")][:2]
    marker.write_text(str(root), encoding="utf-8")
    ops = []
    with tempfile.TemporaryDirectory(dir=project.parent) as temp:
        payload = Path(temp)
        for i, row in selected:
            name = row["path"].removeprefix("Assets/Runity/")
            before = tx.file_hash(tx.checked(root, name))
            data = (project / "probe-input" / (str(i) + ".baseline")).read_bytes()
            after = tx.sha(data)
            if before == after:
                raise ValueError("Expected different baseline bytes")
            destination = tx.checked(payload, name)
            destination.parent.mkdir(parents=True, exist_ok=True)
            destination.write_bytes(data)
            ops.append(dict(path=name, before=before, after=after))
        approval = approved_sync.document_hash(ops)
        tx.prepare(root, journal, payload, ops, approval)
        def fail(_):
            raise RuntimeError("Injected failure after first write")
        try:
            tx.apply(root, journal, approval, after_write=fail)
        except RuntimeError as error:
            if str(error) != "Injected failure after first write":
                raise
        else:
            raise AssertionError("Failure injection did not run")
        conflicts = tx.rollback(root, journal, approval)
        if conflicts or any(tx.file_hash(tx.checked(root, op["path"])) != op["before"] for op in ops):
            raise AssertionError("Rollback failed")
    print(json.dumps({"result": "restored", "operations": ops, "approval": approval,
                      "scope": "two asset files, offline, injected exception"}, ensure_ascii=False))
    marker.unlink()


if __name__ == "__main__":
    main()
