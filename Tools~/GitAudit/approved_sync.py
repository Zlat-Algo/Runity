"""Bind an independently approved planner document to an isolated transaction.

The approval digest must come from the reviewer, and deletion paths must be
explicitly supplied. This module has no command-line entry point for production.
"""
import json
from pathlib import Path
import re
import tempfile

import sync_plan as planner
import sync_transaction as tx


def document_hash(value):
    return tx.sha(json.dumps(value, ensure_ascii=False, sort_keys=True,
                             separators=(",", ":")).encode("utf-8"))


def derive(repo, root, plan, manifest, approval, approved_deletes):
    root = tx.sandbox_root(root)
    if document_hash(plan) != approval:
        raise ValueError("Plan approval digest mismatch")
    if plan.get("schema") != planner.SCHEMA or plan.get("algorithm") != planner.ALGORITHM:
        raise ValueError("Unsupported plan schema")
    if plan.get("baseline_verified") is not True:
        raise ValueError("Unverified baseline")
    for key in ("base", "target"):
        if not re.fullmatch(r"[0-9a-f]{40}|[0-9a-f]{64}", plan.get(key, "")):
            raise ValueError("Full commit IDs required")
    base = planner.snapshot(repo, plan["base"])
    target = planner.snapshot(repo, plan["target"])
    if base["commit"] != plan["base"] or target["commit"] != plan["target"]:
        raise ValueError("Commit identity mismatch")
    planner.verify_baseline(manifest, base)
    local, problems, raw = planner.stable_physical(root)
    if raw != plan.get("consumer_raw_hashes") or local != plan.get("consumer_hashes"):
        raise ValueError("Consumer snapshot changed")
    problems += planner.path_problems(target["files"])
    problems += planner.meta_problems(target["files"], target["metas"])
    problems += ["GUID replacement: " + p for p in planner.guid_changes(base, target)]
    if problems or plan.get("problems") != []:
        raise ValueError("Unsafe metadata or paths")
    rows = planner.classify(base["files"], target["files"], local)
    if rows != plan.get("actions") or any(r["action"] == "conflict" for r in rows):
        raise ValueError("Plan actions mismatch or conflict")
    deletes = {r["path"] for r in rows if r["action"] == "review-delete"}
    if set(approved_deletes) != deletes:
        raise ValueError("Every deletion requires explicit approval")
    # Planner marks review-delete as non-free. Exact per-path approval above
    # resolves only those deletions, after independently rejecting conflicts.
    if plan.get("conflict_free") is not (not deletes):
        raise ValueError("Inconsistent conflict-free flag")
    if any(r["action"] not in ("add", "update", "review-delete") for r in rows):
        raise ValueError("Unsupported action")
    return root, target, rows, raw


def target_blobs(repo, commit, names):
    entries = {}
    for record in planner.git(repo, "ls-tree", "-rz", commit).split(b"\0"):
        if record:
            header, name = record.split(b"\t", 1)
            mode, kind, oid = header.split()
            name = name.decode("utf-8")
            if name in names:
                if kind != b"blob" or mode not in (b"100644", b"100755"):
                    raise ValueError("Unsupported target entry")
                entries[name] = oid.decode("ascii")
    if set(entries) != set(names):
        raise ValueError("Missing target blobs")
    return {name: planner.git(repo, "cat-file", "blob", oid)
            for name, oid in entries.items()}


def journal_location(repo, root, journal):
    root = tx.sandbox_root(root)
    project = root.parents[1]
    journal = Path(journal).resolve()
    repo = Path(repo).resolve()
    if (not any(p.name == "RunityTemp" for p in journal.parents) or
            any(journal == p or p in journal.parents or journal in p.parents
                for p in (project, repo))):
        raise ValueError("Journal must be outside the project and repository under RunityTemp")
    return journal


def execute(repo, root, journal, plan, manifest, approval, approved_deletes):
    """Prepare and apply exactly the approved operations in a marked copy.

    On failure retain the journal. Recover with tx.rollback after inspecting it.
    Stop Unity and all other writers before calling.
    """
    journal = journal_location(repo, root, journal)
    root, target, rows, raw = derive(repo, root, plan, manifest, approval, approved_deletes)
    blobs = target_blobs(repo, target["commit"],
                         {r["path"] for r in rows if r["action"] != "review-delete"})
    ops = []
    with tempfile.TemporaryDirectory(dir=journal.parent) as tmp:
        payload = Path(tmp)
        for row in rows:
            name = row["path"]
            tx.checked(root, name)
            after = None
            if row["action"] != "review-delete":
                data = blobs[name]
                if planner.digest(data, name) != row["target"]:
                    raise ValueError("Target blob mismatch: " + name)
                after = tx.sha(data)
                dest = tx.checked(payload, name)
                dest.parent.mkdir(parents=True, exist_ok=True)
                dest.write_bytes(data)
            ops.append({"path": name, "before": raw.get(name), "after": after})
        # Recheck the entire consumer, including files outside the operation list.
        _, _, current = planner.stable_physical(root)
        if current != raw:
            raise ValueError("Consumer changed before preparation")
        op_approval = document_hash(ops)
        tx.prepare(root, journal, payload, ops, op_approval)
    _, problems, current = planner.stable_physical(root)
    if problems or current != raw:
        raise ValueError("Consumer changed before apply; prepared journal retained")
    tx.apply(root, journal, op_approval)
    actual, problems, _ = planner.stable_physical(root)
    if problems or actual != target["files"]:
        raise ValueError("Post-apply snapshot differs from target; journal retained for recovery")
    return op_approval


def recover(repo, root, journal, plan, manifest, approval, approved_deletes):
    """Recover a partial apply using the original approved plan and Git objects.

    The current consumer may be partially changed, so compare the journal
    against the original plan rather than requiring the pre-apply snapshot.
    """
    root = tx.sandbox_root(root)
    journal = journal_location(repo, root, journal)
    if document_hash(plan) != approval or plan.get("baseline_verified") is not True:
        raise ValueError("Unapproved plan")
    if plan.get("schema") != planner.SCHEMA or plan.get("algorithm") != planner.ALGORITHM:
        raise ValueError("Unsupported plan schema")
    for key in ("base", "target"):
        if not re.fullmatch(r"[0-9a-f]{40}|[0-9a-f]{64}", plan.get(key, "")):
            raise ValueError("Full commit IDs required")
    base = planner.snapshot(repo, plan["base"])
    target = planner.snapshot(repo, plan["target"])
    planner.verify_baseline(manifest, base)
    rows = planner.classify(base["files"], target["files"], plan["consumer_hashes"])
    deletes = {r["path"] for r in rows if r["action"] == "review-delete"}
    if (rows != plan.get("actions") or plan.get("problems") != [] or
            plan.get("conflict_free") is not (not deletes) or
            deletes != set(approved_deletes) or
            any(r["action"] not in ("add", "update", "review-delete") for r in rows)):
        raise ValueError("Invalid approved actions")
    blobs = target_blobs(repo, target["commit"],
                         {r["path"] for r in rows if r["action"] != "review-delete"})
    ops = []
    for row in rows:
        name = row["path"]
        tx.checked(root, name)
        if name in blobs and planner.digest(blobs[name], name) != row["target"]:
            raise ValueError("Target blob mismatch")
        ops.append({"path": name, "before": plan["consumer_raw_hashes"].get(name),
                    "after": tx.sha(blobs[name]) if name in blobs else None})
    return tx.rollback(root, journal, document_hash(ops))
