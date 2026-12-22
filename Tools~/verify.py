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
import unity_validation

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
        "Stage044StateMachine", "Stage048ComponentSearch", "Stage050Linker", "Stage051Linker"]
FIXTURES = ["Stage040Fixture", "Stage040Derived", "Stage041Fixture",
            "Stage042Fixture", "Stage043Fixture", "Stage044Fixture"]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--unity", default=os.environ.get("UNITY_EDITOR"))
    parser.add_argument("--unity-version", default="6000.5.5f1")
    parser.add_argument("--require-unity", action="store_true")
    parser.add_argument("--skip-unity", action="store_true")
    parser.add_argument("--unity-only", action="store_true", help="Skip Python and .NET checks for Unity retries")
    parser.add_argument("--reuse-library", action="store_true", help="Keep the owned Unity Library for a retry")
    parser.add_argument("--il2cpp", action="store_true", help="Require a real IL2CPP build and player probe")
    parser.add_argument("--timeout", type=int, default=600)
    parser.add_argument("--import-timeout", type=int, default=300)
    parser.add_argument("--offline-lock", type=Path, help="Existing project's packages-lock.json")
    parser.add_argument("--package-cache", type=Path, help="Matching Library/PackageCache directory")
    args = parser.parse_args()
    if bool(args.offline_lock) != bool(args.package_cache):
        parser.error("--offline-lock and --package-cache must be supplied together")
    root = temporary_root()
    work = root / "RunityValidation"
    marker = work / ".runity-validation"
    if work.exists() and (not marker.is_file() or marker.read_text() != "RunityValidation v1"):
        parser.error("Validation directory exists without its ownership marker")
    work.mkdir(exist_ok=True)
    marker.write_text("RunityValidation v1")
    results = []
    unity_version = "unverified"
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

    source_checks = ["Stage010EditorChecks", "Stage017SourceChecks", "Stage018SourceChecks",
                     "Stage020SourceChecks", "Stage021SourceChecks", "Stage032SourceChecks"]
    for name in source_checks:
        if args.unity_only:
            record(name, "SKIP", "--unity-only")
        else:
            command(name, [sys.executable, "-B", TESTS / (name + ".py")])
    if args.unity_only:
        record("python-unit", "SKIP", "--unity-only")
    else:
        command("python-unit", [sys.executable, "-B", "-m", "unittest", "discover",
                                "-s", TESTS, "-p", "test_*.py"])
    if os.name == "nt":
        for key, value in {"ProgramFiles(x86)": r"C:\Program Files (x86)",
                           "ProgramFiles": r"C:\Program Files",
                           "ProgramData": r"C:\ProgramData"}.items():
            env.setdefault(key, value)
    env.setdefault("DOTNET_CLI_HOME", str(work / "dotnet-home"))
    env.setdefault("NUGET_PACKAGES", str(work / "nuget"))
    if args.unity_only:
        for name in ["Stage005Progress", "Stage010Network", "ZipRegression"]:
            record(name, "SKIP", "--unity-only")
    elif shutil.which("dotnet"):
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
        registry = None
        try:
            unity_validation.clear_outputs(work, [
                "import-unity.log", "edit-unity.log", "play-unity.log",
                "il2cpp-build.log", "il2cpp-player.log", "unity-results.jsonl", "il2cpp-result.txt"])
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
                generated_paths = ["Assets/RunityValidation"] + ([] if args.reuse_library else ["Library"])
                for name in generated_paths:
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
            dependencies = {"com.zlatalgo.runity": "file:" + package.as_posix()}
            if args.offline_lock:
                package_info = json.loads((ROOT / "package.json").read_text(encoding="utf-8-sig"))
                overrides = unity_validation.cached_dependencies(package_info, args.offline_lock, args.package_cache)
                dependencies.update(overrides)
                lock = unity_validation.offline_lock(package_info, args.offline_lock, overrides, package)
                (project / "Packages/packages-lock.json").write_text(json.dumps(lock, indent=2), encoding="utf-8")
            manifest = {"dependencies": dependencies}
            if args.offline_lock:
                registry = unity_validation.offline_registry()
                manifest["scopedRegistries"] = [{
                    "name": "Runity offline validation",
                    "url": f"http://127.0.0.1:{registry.server_port}",
                    "scopes": ["com.unity"],
                }]
            (project / "Packages/manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
            (project / "ProjectSettings/ProjectVersion.txt").write_text(
                "m_EditorVersion: " + args.unity_version + "\n", encoding="utf-8")
            base = [unity, "-batchmode", "-nographics", "-projectPath", project]
            imported = command("upm-import", base + ["-quit", "-logFile", work / "import-unity.log"], args.import_timeout)
            unity_version, error = unity_validation.read_log(
                work / "import-unity.log", "Application.AssetDatabase Initial Refresh End", args.unity_version)
            unity_version = unity_version or "unverified"
            if error:
                record("upm-import-log", "FAIL", error)
                imported = False
            if not imported:
                for name in ["edit-mode", "play-mode", "il2cpp"]:
                    record(name, "SKIP", "UPM import failed")
            else:
                editor = project / "Assets/RunityValidation/Editor"
                fixtures = editor.parent / "Fixtures"
                editor.mkdir(parents=True, exist_ok=True)
                fixtures.mkdir(parents=True, exist_ok=True)
                for names, dest in [(EDIT + ["Stage044PlayMode", "Stage050EditMode"], editor),
                                    (FIXTURES + (["Stage052Player"] if args.il2cpp else []), fixtures)]:
                    for name in names:
                        shutil.copy2(TESTS / (name + ".cs"), dest / (name + ".cs"))
                shutil.copytree(TESTS / "Stage051UserTypes", editor.parent / "Stage051UserTypes")
                if args.il2cpp:
                    shutil.copy2(TESTS / "Stage052Build.cs", editor / "Stage052Build.cs")
                result_file = work / "unity-results.jsonl"
                if result_file.exists():
                    result_file.unlink()
                command("edit-mode", base + ["-executeMethod", "Stage050EditMode.Run",
                        "-logFile", work / "edit-unity.log"], args.timeout)
                _, error = unity_validation.read_log(work / "edit-unity.log", expected_version=args.unity_version)
                if error:
                    record("edit-log", "FAIL", error)
                rows, errors = unity_validation.read_scenarios(result_file)
                for row in rows:
                    record(row["name"], row["status"], row.get("detail", ""))
                for error in errors:
                    record("edit-results", "FAIL", error)
                playlog = work / "play-unity.log"
                if playlog.exists():
                    playlog.unlink()
                command("play-mode", base + ["-executeMethod", "Stage044PlayMode.Run",
                        "-logFile", playlog], args.timeout)
                _, error = unity_validation.read_log(playlog, "STAGE044 PLAYMODE PASS", args.unity_version)
                if error:
                    record("play-results", "FAIL", error)
                if not args.il2cpp:
                    record("il2cpp", "SKIP", "not requested")
                else:
                    variations = unity.parent / "Data/PlaybackEngines/WindowsStandaloneSupport/Variations"
                    if os.name != "nt" or not variations.is_dir() or not any(
                            "il2cpp" in p.name.lower() for p in variations.iterdir()):
                        record("il2cpp", "SKIP", "Windows IL2CPP support module unavailable")
                    else:
                        player_dir = work / "player"
                        player_marker = work / ".runity-player"
                        if player_dir.exists():
                            if (not player_marker.is_file() or player_dir.is_symlink()
                                    or player_dir.resolve().parent != work.resolve()):
                                raise OSError("Unowned player directory")
                            shutil.rmtree(player_dir)
                        player_marker.write_text("RunityValidation player", encoding="utf-8")
                        executable = player_dir / "RunityProbe.exe"
                        player_result = work / "il2cpp-result.txt"
                        unity_validation.clear_outputs(work, ["il2cpp-result.txt"])
                        env["RUNITY_PLAYER_BUILD"] = str(executable)
                        env["RUNITY_PLAYER_RESULT"] = str(player_result)
                        # The probe has no rendering. Avoid compiling the package's rendering resources.
                        with unity_validation.omit_probe_render_resources(package, work):
                            built = command("il2cpp-build", base + ["-buildTarget", "Win64",
                                "-executeMethod", "Stage052Build.Run", "-logFile", work / "il2cpp-build.log"], args.timeout)
                        _, error = unity_validation.read_log(work / "il2cpp-build.log",
                            "RUNITY_IL2CPP_BUILD_PASS", args.unity_version)
                        if not built or error or not executable.is_file():
                            record("il2cpp", "FAIL", unity_validation.il2cpp_failure(
                                work / "il2cpp-build.log") if not built else error or
                                "Player executable missing")
                        else:
                            ran = command("il2cpp-player", [executable, "-batchmode", "-nographics",
                                "-logFile", work / "il2cpp-player.log"], args.timeout)
                            passed = player_result.is_file() and player_result.read_text(
                                encoding="utf-8").startswith("PASS:")
                            record("il2cpp", "PASS" if ran and passed else "FAIL",
                                   "Windows x64, IL2CPP, High stripping" if ran and passed
                                   else "Player did not produce a passing result")
        except (OSError, ValueError, SystemExit, shutil.Error) as exc:
            record("unity-setup", "FAIL", exc)
        finally:
            if registry is not None:
                registry.shutdown()
                registry.server_close()

    report = {"unity": str(unity or "unavailable"), "unity_version": unity_version,
              "requested_unity_version": args.unity_version, "platform": platform.platform(),
              "dependency_mode": "offline cache overrides" if args.offline_lock else "registry",
              "project_cache": "reused" if args.reuse_library else "clean",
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
