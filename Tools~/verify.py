"""Run Runity development checks and an isolated UPM installation."""
import argparse
import importlib.util
import json
import os
from pathlib import Path
import platform
import shutil
import subprocess
import sys
import time
import re
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
TESTS = ROOT / "Tests~"
sys.path.insert(0, str(TESTS))
from test_support import temporary_root

spec = importlib.util.spec_from_file_location("build_upm", ROOT / "Tools~/build_upm.py")
build_upm = importlib.util.module_from_spec(spec)
spec.loader.exec_module(build_upm)

EDIT = ["Stage035ImageState", "Stage036SharedSprite", "Stage037Workflow",
        "Stage038Migration", "Stage039Transactions", "Stage040Editor",
        "Stage041Editor", "Stage042GameData", "Stage043PlayModeChanges",
        "Stage044StateMachine", "Stage048ComponentSearch", "Stage050Linker"]
FIXTURES = ["Stage040Fixture", "Stage040Derived", "Stage041Fixture",
            "Stage042Fixture", "Stage043Fixture", "Stage044Fixture"]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--unity", default=os.environ.get("UNITY_EDITOR"))
    parser.add_argument("--unity-version", default="6000.5.5f1")
    parser.add_argument("--require-unity", action="store_true")
    parser.add_argument("--skip-unity", action="store_true")
    parser.add_argument("--il2cpp", action="store_true", help="Require a real IL2CPP build and player probe")
    parser.add_argument("--timeout", type=int, default=600)
    args = parser.parse_args()
    root = temporary_root()
    work = root / "RunityValidation"
    marker = work / ".runity-validation"
    if work.exists() and (not marker.is_file() or marker.read_text() != "RunityValidation v1"):
        parser.error("Validation directory exists without its ownership marker")
    work.mkdir(exist_ok=True)
    marker.write_text("RunityValidation v1")
    results = []
    env = dict(os.environ, RUNITY_TEMP=str(root), PYTHONDONTWRITEBYTECODE="1",
               RUNITY_RESULTS=str(work / "unity-results.jsonl"))

    def record(name, status, detail=""):
        results.append(dict(name=name, status=status, detail=str(detail)))
        print(f"{status}: {name} {detail}", flush=True)

    def command(name, argv, timeout=120):
        try:
            p = subprocess.run([str(x) for x in argv], cwd=ROOT, env=env,
                               stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                               text=True, encoding="utf-8", errors="replace", timeout=timeout)
            (work / (name + ".log")).write_text(p.stdout, encoding="utf-8")
            record(name, "PASS" if p.returncode == 0 else "FAIL", f"exit {p.returncode}")
            return p.returncode == 0
        except (OSError, subprocess.TimeoutExpired) as exc:
            record(name, "FAIL", exc)
            return False

    for name in ["Stage010EditorChecks", "Stage017SourceChecks", "Stage018SourceChecks",
                 "Stage020SourceChecks", "Stage021SourceChecks", "Stage032SourceChecks"]:
        command(name, [sys.executable, "-B", TESTS / (name + ".py")])
    command("python-unit", [sys.executable, "-B", "-m", "unittest", "discover",
                            "-s", TESTS, "-p", "test_*.py"])
    if os.name == "nt":
        for key, value in {"ProgramFiles(x86)": r"C:\Program Files (x86)",
                           "ProgramFiles": r"C:\Program Files",
                           "ProgramData": r"C:\ProgramData"}.items():
            env.setdefault(key, value)
    env.setdefault("DOTNET_CLI_HOME", str(work / "dotnet-home"))
    env.setdefault("NUGET_PACKAGES", str(work / "nuget"))
    if shutil.which("dotnet"):
        for name in ["Stage005Progress", "Stage010Network", "ZipRegression"]:
            command(name, ["dotnet", "run", "--project", TESTS / (name + ".csproj"),
                           "--artifacts-path", work / "dotnet" / name])
    else:
        for name in ["Stage005Progress", "Stage010Network", "ZipRegression"]:
            record(name, "SKIP", "dotnet SDK unavailable")

    unity = Path(args.unity) if args.unity else None
    if not unity or not unity.is_file():
        candidates = [Path("D:/Unity") / args.unity_version / "Editor/Unity.exe",
                      Path("C:/Program Files/Unity/Hub/Editor") / args.unity_version / "Editor/Unity.exe"]
        unity = next((p for p in candidates if p.is_file()), None)
    if args.skip_unity or not unity:
        reason = "disabled" if args.skip_unity else "Unity editor unavailable"
        for name in ["upm-import", "edit-mode", "play-mode", "il2cpp"]:
            record(name, "SKIP", reason)
    else:
        try:
            package = work / "package"
            owner = work / ".runity-package"
            if package.exists():
                if not owner.is_file() or package.is_symlink() or package.resolve().parent != work.resolve():
                    raise OSError("Unowned package directory")
                shutil.rmtree(package)
            owner.write_text("RunityValidation package", encoding="utf-8")
            build_upm.build_upm(package, allow_dirty=True)
            project = work / "project"
            project_owner = work / ".runity-project"
            if project.exists():
                if (not project_owner.is_file() or project.is_symlink()
                        or project.resolve().parent != work.resolve()):
                    raise OSError("Unowned validation project")
                # Remove only generated test assets and the Unity cache of this project.
                for name in ["Assets/RunityValidation", "Library"]:
                    generated = project / name
                    if generated.is_symlink() or not generated.resolve().is_relative_to(project.resolve()):
                        raise OSError("Unexpected validation path")
                    if generated.is_dir():
                        shutil.rmtree(generated)
                generated_meta = project / "Assets/RunityValidation.meta"
                if generated_meta.is_file() and not generated_meta.is_symlink():
                    generated_meta.unlink()
                assets = project / "Assets"
                if assets.exists() and any(assets.iterdir()):
                    raise OSError("Unexpected assets in validation project")
            else:
                project_owner.write_text("RunityValidation project", encoding="utf-8")
            project.mkdir(exist_ok=True)
            for directory in ["Assets", "Packages", "ProjectSettings"]:
                (project / directory).mkdir(exist_ok=True)
            manifest = {"dependencies": {"com.zlatalgo.runity": "file:" + package.as_posix()}}
            (project / "Packages/manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
            (project / "ProjectSettings/ProjectVersion.txt").write_text(
                "m_EditorVersion: " + args.unity_version + "\n", encoding="utf-8")
            base = [unity, "-batchmode", "-nographics", "-projectPath", project]
            imported = command("upm-import", base + ["-quit", "-logFile", work / "import-unity.log"], args.timeout)
            if not imported:
                for name in ["edit-mode", "play-mode", "il2cpp"]:
                    record(name, "SKIP", "UPM import failed")
            else:
                editor = project / "Assets/RunityValidation/Editor"
                fixtures = editor.parent / "Fixtures"
                editor.mkdir(parents=True, exist_ok=True)
                fixtures.mkdir(parents=True, exist_ok=True)
                for names, dest in [(EDIT + ["Stage044PlayMode", "Stage050EditMode"], editor),
                                    (FIXTURES, fixtures)]:
                    for name in names:
                        shutil.copy2(TESTS / (name + ".cs"), dest / (name + ".cs"))
                result_file = work / "unity-results.jsonl"
                if result_file.exists():
                    result_file.unlink()
                command("edit-mode", base + ["-executeMethod", "Stage050EditMode.Run",
                        "-logFile", work / "edit-unity.log"], args.timeout)
                if result_file.exists():
                    seen = set()
                    for line in result_file.read_text(encoding="utf-8").splitlines():
                        row = json.loads(line)
                        if row["name"] in seen or row["status"] not in {"PASS", "FAIL"}:
                            record("edit-results", "FAIL", "Invalid or duplicate scenario")
                        seen.add(row["name"])
                        record(row["name"], row["status"], row.get("detail", ""))
                    if len(seen) != len(EDIT):
                        record("edit-results", "FAIL", "Incomplete scenario results")
                else:
                    record("edit-results", "FAIL", "Unity produced no scenario results")
                playlog = work / "play-unity.log"
                if playlog.exists():
                    playlog.unlink()
                if command("play-mode", base + ["-executeMethod", "Stage044PlayMode.Run",
                        "-logFile", playlog], args.timeout) and (not playlog.exists() or "STAGE044 PLAYMODE PASS" not in playlog.read_text(encoding="utf-8", errors="replace")):
                    record("play-results", "FAIL", "Missing Play Mode completion marker")
                record("il2cpp", "SKIP", "No automated player probe is available; build and run an IL2CPP player as documented"
                       if args.il2cpp else "not requested")
        except (OSError, ValueError, SystemExit, shutil.Error) as exc:
            record("unity-setup", "FAIL", exc)

    unity_log = work / "import-unity.log"
    unity_version = "unverified"
    if not args.skip_unity and unity_log.is_file():
        match = re.search(r"Initialize engine version:\s*([^\s]+)", unity_log.read_text(encoding="utf-8", errors="replace"))
        if match:
            unity_version = match.group(1)
    report = {"unity": str(unity or "unavailable"), "unity_version": unity_version,
              "requested_unity_version": args.unity_version, "platform": platform.platform(),
              "package": json.loads((ROOT / "package.json").read_text(encoding="utf-8-sig"))["version"],
              "checks": results}
    (work / "report.json").write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
    print("Report:", work / "report.json")
    if any(r["status"] == "FAIL" for r in results):
        return 1
    if args.il2cpp and any(r["name"] == "il2cpp" and r["status"] != "PASS" for r in results):
        return 2
    if args.require_unity and any(r["status"] == "SKIP" and r["name"] in
                                 {"upm-import", "edit-mode", "play-mode"} for r in results):
        return 2
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
