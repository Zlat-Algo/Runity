"""Offline, explicitly approved file transaction for disposable project copies.

The caller supplies raw SHA-256 values and payload files. No Git operations are
performed. Stop Unity and other writers first. Hash checks cannot provide an
atomic compare-and-swap against non-cooperating filesystem writers.
"""
import contextlib
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import stat
import unicodedata


def sha(data):
    return hashlib.sha256(data).hexdigest()


def sandbox_root(root):
    root = Path(root).resolve()
    if (root.name != "Runity" or root.parent.name != "Assets" or
            not any(p.name == "RunityTemp" for p in root.parents)):
        raise ValueError("Only isolated RunityTemp project copies are supported")
    marker = root.parent / ".runity-sync-sandbox"
    if not marker.is_file() or marker.read_text(encoding="utf-8").strip() != str(root):
        raise ValueError("Missing or mismatched isolated-copy marker")
    return root


def checked(root, name):
    """Reject traversal, aliases and reparse points, including existing parents."""
    if not isinstance(name, str) or not name or "\\" in name or ":" in name:
        raise ValueError("Invalid path")
    parts = name.split("/")
    devices = {"CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$"}
    devices.update(prefix + n for prefix in ("COM", "LPT") for n in "123456789¹²³")
    if any(p in ("", ".", "..") or p.endswith((" ", ".")) or
           p.split(".")[0].rstrip(" ").upper() in devices for p in parts):
        raise ValueError("Invalid path: " + name)
    if PurePosixPath(name).is_absolute() or any(p.lower() == ".git" for p in parts):
        raise ValueError("Invalid path: " + name)
    current = root
    for part in parts:
        current = current / part
        try:
            s = current.lstat()
        except FileNotFoundError:
            continue
        if stat.S_ISLNK(s.st_mode) or getattr(s, "st_file_attributes", 0) & 0x400:
            raise ValueError("Reparse point: " + str(current))
    return current


def read_file(path):
    if not path.exists():
        return None
    if not path.is_file():
        raise ValueError("Not a regular file: " + str(path))
    return path.read_bytes()


def file_hash(path):
    data = read_file(path)
    return None if data is None else sha(data)


def durable_write(path, data, mode=None):
    """Replace one file atomically. Temporary file lives beside its destination."""
    import tempfile
    fd, tmp = tempfile.mkstemp(prefix=".sync-", dir=path.parent)
    try:
        with os.fdopen(fd, "wb") as stream:
            stream.write(data)
            stream.flush()
            os.fsync(stream.fileno())
        if mode is not None:
            os.chmod(tmp, mode)
        os.replace(tmp, path)
        if os.name != "nt":
            dfd = os.open(path.parent, os.O_RDONLY)
            try:
                os.fsync(dfd)
            finally:
                os.close(dfd)
    finally:
        if os.path.exists(tmp):
            os.unlink(tmp)


@contextlib.contextmanager
def lock(journal):
    # A stale lock after process death is deliberately never broken automatically.
    path = journal / "writer.lock"
    with path.open("x", encoding="ascii") as stream:
        stream.write(str(os.getpid()))
    try:
        yield
    finally:
        path.unlink()


def write_state(journal, state):
    durable_write(journal / "state.json",
                  json.dumps(state, ensure_ascii=False, indent=2).encode("utf-8"))


def prepare(root, journal, payload, operations, approval):
    """Create a fresh journal before writes. Operations have path, before, after.

    approval is the SHA-256 of canonical JSON operations. None denotes absence.
    Payload is a directory containing files at their destination-relative paths.
    """
    root = sandbox_root(root)
    journal, payload = map(lambda p: Path(p).resolve(), (journal, payload))
    if not root.is_dir() or root == journal or root in journal.parents or journal in root.parents:
        raise ValueError("Journal must be outside consumer")
    if root == payload or root in payload.parents or payload in root.parents:
        raise ValueError("Payload must be outside consumer")
    canonical = json.dumps(operations, ensure_ascii=False, sort_keys=True,
                           separators=(",", ":")).encode("utf-8")
    if not approval or sha(canonical) != approval:
        raise ValueError("Approval digest mismatch")
    seen = set()
    prepared = []
    for op in operations:
        name, before, after = op["path"], op["before"], op["after"]
        key = unicodedata.normalize("NFC", name).casefold()
        if key in seen or before == after:
            raise ValueError("Duplicate or empty operation: " + name)
        seen.add(key)
        for h in (before, after):
            if h is not None and (not isinstance(h, str) or len(h) != 64 or
                                  any(c not in "0123456789abcdef" for c in h)):
                raise ValueError("Invalid SHA-256")
        dest = checked(root, name)
        old = read_file(dest)
        if (None if old is None else sha(old)) != before:
            raise ValueError("Consumer changed: " + name)
        new = None if after is None else read_file(checked(payload, name))
        if (None if new is None else sha(new)) != after:
            raise ValueError("Payload changed: " + name)
        mode = stat.S_IMODE(dest.stat().st_mode) if old is not None else None
        prepared.append((dict(op, mode=mode), old, new))
    journal.mkdir(parents=False, exist_ok=False)
    state = {"format": 1, "root": str(root), "approval": approval, "attempted": [],
             "phase": "prepared", "operations": [p[0] for p in prepared]}
    for i, (_, old, new) in enumerate(prepared):
        if old is not None:
            durable_write(journal / (str(i) + ".before"), old)
        if new is not None:
            durable_write(journal / (str(i) + ".after"), new)
    write_state(journal, state)
    return state


def load(journal, root, approval):
    state = json.loads((journal / "state.json").read_text(encoding="utf-8"))
    if state["format"] != 1 or state["root"] != str(root) or state["approval"] != approval:
        raise ValueError("Journal identity mismatch")
    canonical_ops = [{k: op[k] for k in ("path", "before", "after")}
                     for op in state["operations"]]
    canonical = json.dumps(canonical_ops, ensure_ascii=False, sort_keys=True,
                           separators=(",", ":")).encode("utf-8")
    if sha(canonical) != approval:
        raise ValueError("Journal operation digest mismatch")
    for i, op in enumerate(state["operations"]):
        checked(root, op["path"])
        for side in ("before", "after"):
            if op[side] is not None and file_hash(journal / (str(i) + "." + side)) != op[side]:
                raise ValueError("Journal payload corrupt")
    return state


def apply(root, journal, approval, after_write=None):
    root, journal = sandbox_root(root), Path(journal).resolve()
    with lock(journal):
        state = load(journal, root, approval)
        if state["phase"] != "prepared":
            raise ValueError("Only a prepared transaction can be applied")
        for op in state["operations"]:
            if file_hash(checked(root, op["path"])) != op["before"]:
                raise ValueError("Consumer changed: " + op["path"])
        state["phase"] = "applying"
        write_state(journal, state)
        for i, op in enumerate(state["operations"]):
            dest = checked(root, op["path"])
            if file_hash(dest) != op["before"]:
                raise ValueError("Concurrent change: " + op["path"])
            # Persist intent before touching the destination. Recovery must not
            # undo a later, unattempted operation whose bytes happen to match.
            state["attempted"].append(i)
            write_state(journal, state)
            if file_hash(checked(root, op["path"])) != op["before"]:
                raise ValueError("Concurrent change: " + op["path"])
            if op["after"] is None:
                dest.unlink()
            else:
                dest.parent.mkdir(parents=True, exist_ok=True)
                checked(root, op["path"])
                durable_write(dest, (journal / (str(i) + ".after")).read_bytes(), op["mode"])
            if after_write:
                after_write(i)
        for op in state["operations"]:
            if file_hash(checked(root, op["path"])) != op["after"]:
                raise ValueError("Post-write change: " + op["path"])
        state["phase"] = "applied"
        write_state(journal, state)


def rollback(root, journal, approval):
    """Recover even if stopped between a write and recording its completion.

    Never overwrite a third version. Preserve journal for manual resolution.
    """
    root, journal = sandbox_root(root), Path(journal).resolve()
    conflicts = []
    with lock(journal):
        state = load(journal, root, approval)
        if state["phase"] not in ("applying", "applied", "rolling-back", "rolled-back", "rollback-conflict"):
            raise ValueError("Transaction has not been applied")
        state["phase"] = "rolling-back"
        write_state(journal, state)
        attempted = state["attempted"]
        if attempted != list(range(len(attempted))) or len(attempted) > len(state["operations"]):
            raise ValueError("Invalid journal intent")
        for i in reversed(attempted):
            op = state["operations"][i]
            dest = checked(root, op["path"])
            current = file_hash(dest)
            if current == op["before"]:
                continue
            if current != op["after"]:
                conflicts.append(op["path"])
                continue
            if op["before"] is None:
                dest.unlink()
            else:
                dest.parent.mkdir(parents=True, exist_ok=True)
                checked(root, op["path"])
                durable_write(dest, (journal / (str(i) + ".before")).read_bytes(), op["mode"])
        state["phase"] = "rollback-conflict" if conflicts else "rolled-back"
        write_state(journal, state)
    return conflicts
