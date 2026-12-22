"""Validation of outputs from one Unity invocation."""
from pathlib import Path
from contextlib import contextmanager
import json
import re
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from threading import Thread


@contextmanager
def omit_probe_render_resources(package, work):
    """Temporarily omit rendering-only resources from the owned IL2CPP probe snapshot."""
    package, work = Path(package).resolve(), Path(work).resolve()
    source = package / "Runtime/Resources/Runity"
    meta = source.with_suffix(".meta")
    holding = work / "probe-render-resources"
    if package.parent != work or source.is_symlink() or meta.is_symlink() or holding.exists():
        raise ValueError("Unexpected probe resource path")
    if not source.is_dir() or not meta.is_file():
        raise ValueError("Probe render resources are missing")
    holding.mkdir()
    try:
        source.rename(holding / source.name)
        meta.rename(holding / meta.name)
        yield
    finally:
        if (holding / source.name).exists():
            (holding / source.name).rename(source)
        if (holding / meta.name).exists():
            (holding / meta.name).rename(meta)
        holding.rmdir()


def offline_registry():
    """Fail unexpected registry lookups immediately during an offline run."""
    class Handler(BaseHTTPRequestHandler):
        def do_GET(self):
            self.send_error(404, "Package is not in the offline cache")

        def log_message(self, format, *args):
            pass

    server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
    thread = Thread(target=server.serve_forever, daemon=True)
    thread.start()
    return server


def cached_dependencies(package, lock_file, cache):
    """Resolve registry packages from an existing project's lock and package cache.

    Unity's built-in packages remain under the editor's control.
    """
    lock = json.loads(Path(lock_file).read_text(encoding="utf-8-sig"))["dependencies"]
    available = {}
    for directory in Path(cache).iterdir():
        manifest = directory / "package.json"
        if directory.is_dir() and manifest.is_file():
            data = json.loads(manifest.read_text(encoding="utf-8-sig"))
            available[data["name"], data["version"]] = directory.resolve()
    pending = list(package["dependencies"])
    seen, overrides = set(), {}
    while pending:
        name = pending.pop()
        if name in seen or name.startswith("com.unity.modules."):
            continue
        seen.add(name)
        entry = lock.get(name)
        if not entry:
            raise ValueError(f"Package missing from offline lock: {name}")
        if entry["source"] == "registry":
            directory = available.get((name, entry["version"]))
            if not directory:
                raise ValueError(f"Missing cached package: {name}@{entry['version']}")
            overrides[name] = "file:" + directory.as_posix()
        elif entry["source"] != "builtin":
            raise ValueError(f"Unsupported offline package source: {name} ({entry['source']})")
        pending.extend(entry.get("dependencies", {}))
    return overrides


def offline_lock(package, lock_file, overrides, snapshot):
    """Create a lock for the isolated project using the resolved cache versions."""
    original = json.loads(Path(lock_file).read_text(encoding="utf-8-sig"))["dependencies"]
    locked = {}
    pending = [("com.zlatalgo.runity", 0)]
    while pending:
        name, depth = pending.pop(0)
        if name in locked and locked[name]["depth"] <= depth:
            continue
        if name == "com.zlatalgo.runity":
            entry = {"version": "file:" + snapshot.as_posix(), "source": "local",
                     "dependencies": package["dependencies"]}
        else:
            entry = dict(original[name])
            if name in overrides:
                entry = {"version": overrides[name], "source": "local",
                         "dependencies": entry.get("dependencies", {})}
            elif entry["source"] != "builtin":
                raise ValueError(f"Unresolved offline dependency: {name}")
        entry["depth"] = 0 if name in overrides else depth
        locked[name] = entry
        pending.extend((child, entry["depth"] + 1) for child in entry.get("dependencies", {}))
    return {"dependencies": locked}


EXPECTED_EDIT = frozenset({
    "image-state", "shared-sprite", "image-workflow", "migration",
    "transactions", "events", "inspector", "game-data", "play-mode-changes",
    "state-machine", "component-search", "linker", "linker-signatures",
})


def clear_outputs(work, names):
    """Remove only known outputs before starting a new Unity invocation."""
    work = Path(work).resolve()
    for name in names:
        path = work / name
        if path.parent != work or path.is_symlink():
            raise ValueError(f"Unexpected output path: {path}")
        if path.exists():
            if not path.is_file():
                raise ValueError(f"Expected a file: {path}")
            path.unlink()


def read_scenarios(path, expected=EXPECTED_EDIT):
    """Return valid results and errors, including missing or duplicate scenarios."""
    rows, errors, seen = [], [], set()
    path = Path(path)
    if not path.is_file():
        return rows, ["Unity produced no scenario results"]
    for number, line in enumerate(path.read_text(encoding="utf-8-sig").splitlines(), 1):
        try:
            row = json.loads(line)
            name, status = row["name"], row["status"]
            if not isinstance(name, str) or name not in expected:
                raise ValueError(f"Unexpected scenario {name!r}")
            if name in seen:
                raise ValueError(f"Duplicate scenario {name!r}")
            if status not in ("PASS", "FAIL") or not isinstance(row.get("detail", ""), str):
                raise ValueError(f"Invalid status or detail for {name!r}")
            seen.add(name)
            rows.append(row)
        except (ValueError, KeyError, TypeError) as exc:
            errors.append(f"Line {number}: {exc}")
    missing = sorted(expected - seen)
    if missing:
        errors.append("Missing scenarios: " + ", ".join(missing))
    return rows, errors


def read_log(path, marker=None, expected_version=None):
    """Inspect a log that was cleared immediately before its process started."""
    path = Path(path)
    if not path.is_file():
        return None, "Unity produced no log"
    content = path.read_text(encoding="utf-8-sig", errors="replace")
    version = re.search(r"Initialize engine version:\s*([^\s]+)", content)
    if not version:
        return None, "Unity version missing from log"
    if expected_version and version.group(1) != expected_version:
        return version.group(1), f"Expected Unity {expected_version}, got {version.group(1)}"
    if re.search(r"\berror CS\d+\b|Scripts have compiler errors|Aborting batchmode|Failed to resolve packages", content, re.I):
        return version.group(1), "Unity reported a compilation or package error"
    if marker and marker not in content:
        return version.group(1), f"Missing completion marker: {marker}"
    return version.group(1), None


def il2cpp_failure(path):
    """Extract a useful toolchain failure from the current build log."""
    path = Path(path)
    if path.is_file():
        content = path.read_text(encoding="utf-8-sig", errors="replace")
        if "ToolchainNotFoundException" in content:
            sdk = re.search(r"Windows SDK \(version [^)]+\) is not installed", content)
            return sdk.group(0) if sdk else "IL2CPP C++ toolchain not found"
    return "Player executable or successful build marker missing"
