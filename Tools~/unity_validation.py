"""Validation of outputs from one Unity invocation."""
from pathlib import Path
import json
import re
import tempfile
import shutil
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from threading import Thread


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
    "transactions", "events", "inspector", "game-data", "play-mode-changes", "play-mode-transfer", "play-mode-safety",
    "state-machine", "component-search", "linker", "linker-signatures",
    "animator-sparse", "animator-workspace", "event-guard", "infrastructure-log-probe",
    "data-animation-safety", "image-safety", "event-search-safety",
})
EXPECTED_EVENT_AUDIT = frozenset({
    "audit-event-reentry", "audit-event-mutation", "audit-event-dynamic-base", "audit-state-priority",
})

# Only these exact diagnostics are expected, once, in the named scenario.
EXPECTED_DIAGNOSTICS = {
    "migration": (
        "IOException: Изображение, его нарезка или слои изменились вне редактора. Откройте источник заново.",
        "IOException: Кадровая анимация изменилась вне редактора. Откройте её заново.",
    ),
    "event-guard": ("InvalidOperationException: AuditEventsGuard expected exception",
                    "System.InvalidOperationException: AuditEventsGuard expected exception"),
    "infrastructure-log-probe": ("Runity validation intentional error probe",),
}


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


def write_process_output(work, name, output):
    """Keep process output separate from Unity's own -logFile."""
    path = Path(work) / (name + "-stdout.log")
    path.write_text(output, encoding="utf-8")


def check_reused_assets(assets):
    """Permit only the known default assets generated by Unity on import."""
    allowed = {
        "DefaultNetworkPrefabs.asset", "DefaultVolumeProfile.asset",
        "UniversalRenderPipelineGlobalSettings.asset", "Resources",
        "Resources/Runity", "Resources/Runity/Каталог вещей.asset",
        "Resources/PerformanceTestRunInfo.json", "Resources/PerformanceTestRunSettings.json",
    }
    allowed.update(name + ".meta" for name in tuple(allowed))
    if assets.exists() and any(p.is_symlink() or p.relative_to(assets).as_posix() not in allowed
                               for p in assets.rglob("*")):
        raise OSError("Unexpected assets in validation project")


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


_ERROR_LINE = re.compile(
    r"^(?:\[[^\]\r\n]+\]\s*)?(?:"
    r"(?:[\w.]+(?:Exception|Error)|Exception|Error|Assert(?:ion)?(?: failed| failure)?|Fatal(?: error)?)\s*:"
    r"|Assertion failed\b|Assertion failure\b|Scripts have compiler errors\b"
    r"|Aborting batchmode\b|Failed to resolve packages\b|Crash!!!"
    r"|(?:Unhandled|Uncaught) (?:exception|error)\b)",
    re.IGNORECASE,
)
_LOG_CALL = re.compile(r"\b(?:UnityEngine\.)?(?:Debug|Logger)[:.](?:LogError(?:Format)?|LogException|LogAssertion(?:Format)?|Assert(?:Format)?)\s*\(", re.I)
_STACK_LINE = re.compile(r"^(?:\s*at\s|\s*---|[\w.]+:[\w.]+\s*\(|\s*\(at\s)|\s\(at\s")
_PREFIX = re.compile(r"^(?:(?:\d{4}-\d\d-\d\d[ T])?\d\d:\d\d:\d\d(?:[.,]\d+)?(?:Z|[+-]\d\d:?\d\d)?\s+|\[(?:\d{4}-\d\d-\d\d[^\]]*|(?:ERROR|EXCEPTION|ASSERT|FATAL))\]\s*)", re.I)
_BARE_ERROR = re.compile(r"^(?:error|exception|assert(?:ion)?(?: failed)?|fatal(?: error)?|(?:unhandled|uncaught) (?:exception|error))\s*$", re.I)


def required_unity_errors(results):
    """Require one passing result for every mandatory stage and scenario."""
    required = {"upm-import", "edit-mode", "event-audit", "play-mode", "play-mode-lifecycle",
                "state-lifecycle", "image-reload", "image-crash", "camera-movement", "camera-play",
                "image-lifecycle", "texture-presentation"} | EXPECTED_EDIT | EXPECTED_EVENT_AUDIT
    return [name for name in sorted(required)
            if [r["status"] for r in results if r["name"] == name] != ["PASS"]]


def unexpected_diagnostics(content, allow_expected=False):
    """Find error messages, including Unity's unprefixed Debug.LogError output."""
    lines = [re.sub(r"^\[(ERROR|EXCEPTION|ASSERT|FATAL)\]\s*", r"\1: ",
                    _PREFIX.sub("", line.strip()), flags=re.I)
             if not re.match(r"^\[(ERROR|EXCEPTION|ASSERT|FATAL)\]", line.strip())
             else re.sub(r"^\[(ERROR|EXCEPTION|ASSERT|FATAL)\]\s*", r"\1: ", line.strip(), flags=re.I)
             for line in content.splitlines()]
    candidates = {i for i, line in enumerate(lines)
                  if _ERROR_LINE.search(line) or _BARE_ERROR.fullmatch(line)}
    for i, line in enumerate(lines):
        if not _LOG_CALL.search(line):
            continue
        # Unity prints the message before its managed call stack.
        j = i - 1
        while j >= 0 and (not lines[j].strip() or _STACK_LINE.search(lines[j])):
            j -= 1
        if j >= 0:
            candidates.add(j)
        else:
            candidates.add(i)

    active = None
    counts = {}
    errors = []
    for i, line in enumerate(lines):
        stripped = line.strip()
        begin = re.fullmatch(r"RUNITY_SCENARIO_BEGIN ([\w-]+)", stripped)
        end = re.fullmatch(r"RUNITY_SCENARIO_END ([\w-]+)", stripped)
        if begin:
            if active is not None:
                errors.append(f"Nested scenario marker at line {i + 1}")
            active = begin.group(1)
        elif end:
            if active != end.group(1):
                errors.append(f"Mismatched scenario marker at line {i + 1}")
            active = None
        if i not in candidates:
            continue
        expected = EXPECTED_DIAGNOSTICS.get(active, ()) if allow_expected else ()
        continuation = (i + 1 < len(lines) and bool(lines[i + 1])
                        and not _STACK_LINE.search(lines[i + 1])
                        and not _LOG_CALL.search(lines[i + 1])
                        and not lines[i + 1].startswith("RUNITY_SCENARIO_END "))
        key = (active, stripped)
        if stripped in expected and counts.get(key, 0) == 0 and not continuation:
            counts[key] = 1
        else:
            errors.append(f"Line {i + 1}: {stripped[:240]}")
    if active is not None:
        errors.append(f"Unclosed scenario marker: {active}")
    return errors


def read_log(path, marker=None, expected_version=None, allow_expected=False):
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
    if re.search(r"\berror CS\d+\b", content, re.I):
        return version.group(1), "Unity reported a compilation or package error"
    errors = unexpected_diagnostics(content, allow_expected)
    if errors:
        return version.group(1), "Unexpected Unity diagnostics: " + "; ".join(errors[:5])
    if marker and marker not in content:
        return version.group(1), f"Missing completion marker: {marker}"
    return version.group(1), None


def import_ready(path, expected_version):
    """Determine whether a completed import can be followed by other checks.

    The import result still fails on any unexpected diagnostic. This only
    allows independent checks to run when the editor completed its refresh.
    """
    path = Path(path)
    if not path.is_file():
        return False
    content = path.read_text(encoding="utf-8-sig", errors="replace")
    version = re.search(r"Initialize engine version:\s*([^\s]+)", content)
    return bool(version and version.group(1) == expected_version
                and "Application.AssetDatabase Initial Refresh End" in content
                and not re.search(r"\berror CS\d+\b|Scripts have compiler errors|"
                                  r"Aborting batchmode|Failed to resolve packages", content, re.I))


def build_ready(path, expected_version):
    """A completed build can be probed even if the build log failed validation."""
    path = Path(path)
    if not path.is_file():
        return False
    content = path.read_text(encoding="utf-8-sig", errors="replace")
    version = re.search(r"Initialize engine version:\s*([^\s]+)", content)
    return bool(version and version.group(1) == expected_version
                and "RUNITY_IL2CPP_BUILD_PASS" in content)


def isolated_upm_environment(env, work):
    """Use a fresh global cache even when the caller supplied cache overrides."""
    work = Path(work).resolve()
    owner = work / ".runity-upm-cache"
    if owner.is_symlink():
        raise OSError("Unexpected UPM cache ownership marker")
    if owner.exists():
        name = owner.read_text(encoding="utf-8").strip()
        if not re.fullmatch(r"upm-cache-[a-z0-9_]+", name):
            raise OSError("Unexpected UPM cache ownership marker")
        previous = work / name
        if previous.is_symlink() or previous.resolve().parent != work:
            raise OSError("Unexpected UPM cache path")
        if previous.exists():
            shutil.rmtree(previous)
    cache = Path(tempfile.mkdtemp(prefix="upm-cache-", dir=work)).resolve()
    owner.write_text(cache.name, encoding="utf-8")
    overrides = {"UPM_NPM_CACHE_PATH", "UPM_GIT_LFS_CACHE_PATH", "UPM_CACHE_PATH", "UPM_CACHE_ROOT"}
    for name in tuple(env):
        if name.upper() in overrides:
            env.pop(name)
    env["UPM_CACHE_ROOT"] = str(cache)
    return cache


def player_log_error(path, marker):
    """Validate a player log without requiring an editor version banner."""
    path = Path(path)
    if not path.is_file():
        return "Player produced no log"
    content = path.read_text(encoding="utf-8-sig", errors="replace")
    errors = unexpected_diagnostics(content)
    if errors:
        return "Unexpected player diagnostics: " + "; ".join(errors[:5])
    if marker and marker not in content:
        return f"Missing completion marker: {marker}"
    return None


def last_stage(path):
    """Report the last observed stage when a process fails or times out."""
    if not path or not Path(path).is_file():
        return "no Unity log"
    with Path(path).open("rb") as stream:
        stream.seek(0, 2)
        stream.seek(max(0, stream.tell() - 32768))
        tail = stream.read().decode("utf-8", errors="replace")
    stages = re.findall(r"RUNITY_IL2CPP_[A-Z_]+", tail)
    if stages:
        return "last marker " + stages[-1]
    lines = [line.strip() for line in tail.splitlines() if line.strip()]
    return "last log line " + lines[-1][:160] if lines else "empty Unity log"


def il2cpp_failure(path):
    """Extract a useful toolchain failure from the current build log."""
    path = Path(path)
    if path.is_file():
        content = path.read_text(encoding="utf-8-sig", errors="replace")
        if "ToolchainNotFoundException" in content:
            sdk = re.search(r"Windows SDK \(version [^)]+\) is not installed", content)
            return sdk.group(0) if sdk else "IL2CPP C++ toolchain not found"
    return "Player executable or successful build marker missing"
