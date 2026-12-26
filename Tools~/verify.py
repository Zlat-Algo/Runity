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
import uuid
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
            "Stage042Fixture", "Stage043Fixture", "Stage044Fixture",
            "AuditEventsFixture", "AuditEventsDerived"]
GRAPHICAL = ["animator-window", "animator-docking"]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--unity", default=os.environ.get("UNITY_EDITOR"))
    parser.add_argument("--unity-version", default="6000.5.5f1")
    parser.add_argument("--require-unity", action="store_true")
    parser.add_argument("--skip-unity", action="store_true")
    parser.add_argument("--unity-only", action="store_true", help="Skip Python and .NET checks for Unity retries")
    parser.add_argument("--reuse-library", action="store_true", help="Keep the owned Unity Library for a retry")
    parser.add_argument("--il2cpp", action="store_true", help="Require a real IL2CPP build and player probe")
    parser.add_argument("--interactive-animator", action="store_true",
                        help="Also open the graphical editor for animator window and docking checks")
    parser.add_argument("--timeout", type=int, default=7200)
    parser.add_argument("--import-timeout", type=int, default=1800)
    parser.add_argument("--offline-lock", type=Path, help="Existing project's packages-lock.json")
    parser.add_argument("--package-cache", type=Path, help="Matching Library/PackageCache directory")
    args = parser.parse_args()
    if bool(args.offline_lock) != bool(args.package_cache):
        parser.error("--offline-lock and --package-cache must be supplied together")
    if args.timeout <= 0 or args.import_timeout <= 0:
        parser.error("Timeouts must be positive")
    root = temporary_root()
    work = root / "RunityValidation"
    marker = work / ".runity-validation"
    if work.exists() and (not marker.is_file() or marker.read_text() != "RunityValidation v1"):
        parser.error("Validation directory exists without its ownership marker")
    work.mkdir(exist_ok=True)
    marker.write_text("RunityValidation v1")
    # Unity's licensing client can retain an open log handle after the editor exits.
    # Each invocation gets fresh log paths without discarding earlier diagnostics.
    logs = work / ("logs-" + uuid.uuid4().hex)
    logs.mkdir()
    results = []
    unity_version = "unverified"
    upm_cache = None
    env = dict(os.environ, RUNITY_TEMP=str(root), PYTHONDONTWRITEBYTECODE="1",
               RUNITY_RESULTS=str(work / "unity-results.jsonl"))

    def record(name, status, detail=""):
        results.append(dict(name=name, status=status, detail=str(detail)))
        print(f"{status}: {name} {detail}", flush=True)

    def command(name, argv, timeout=600, log=None, marker=None, allow_expected=False, player=False,
                continue_if_import_ready=False, continue_if_build_ready=False):
        try:
            p = subprocess.run([str(x) for x in argv], cwd=ROOT, env=env,
                               stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                               text=True, encoding="utf-8", errors="replace", timeout=timeout)
            unity_validation.write_process_output(work, name, p.stdout)
            if p.returncode != 0:
                record(name, "FAIL", f"exit {p.returncode}; {unity_validation.last_stage(log)}" if log else f"exit {p.returncode}")
                return False
            if log:
                error = (unity_validation.player_log_error(log, marker) if player else
                         unity_validation.read_log(log, marker, args.unity_version, allow_expected)[1])
                if error:
                    record(name, "FAIL", error)
                    return ((continue_if_import_ready and unity_validation.import_ready(log, args.unity_version))
                            or (continue_if_build_ready and unity_validation.build_ready(log, args.unity_version)))
            record(name, "PASS", "exit 0")
            return True
        except subprocess.TimeoutExpired as exc:
            output = exc.stdout or ""
            if isinstance(output, bytes):
                output = output.decode("utf-8", errors="replace")
            unity_validation.write_process_output(work, name, output)
            record(name, "FAIL", f"process timed out after {timeout}s; {unity_validation.last_stage(log)}")
            return False
        except OSError as exc:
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
        for name in ["upm-import", "edit-mode", "event-audit", "play-mode", "play-mode-lifecycle",
                     "state-lifecycle", "image-reload", "image-crash", *GRAPHICAL, "il2cpp"]:
            record(name, "SKIP", reason)
    else:
        registry = None
        try:
            upm_cache = unity_validation.isolated_upm_environment(env, work)
            unity_validation.clear_outputs(work, ["unity-results.jsonl", "il2cpp-result.txt"])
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
                unity_validation.check_reused_assets(project / "Assets")
            else:
                project_owner.write_text("RunityValidation project", encoding="utf-8")
            project.mkdir(exist_ok=True)
            for directory in ["Assets", "Packages", "ProjectSettings"]:
                (project / directory).mkdir(exist_ok=True)
            # An offline run must never leave local package resolutions in a registry run.
            unity_validation.clear_outputs(project / "Packages", ["packages-lock.json"])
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
            imported = command("upm-import", base + ["-quit", "-logFile", logs / "import-unity.log"],
                               args.import_timeout, logs / "import-unity.log", "Application.AssetDatabase Initial Refresh End",
                               continue_if_import_ready=True)
            unity_version, error = unity_validation.read_log(
                logs / "import-unity.log", "Application.AssetDatabase Initial Refresh End", args.unity_version)
            unity_version = unity_version or "unverified"
            if not imported:
                for name in ["edit-mode", "event-audit", "play-mode", "play-mode-lifecycle",
                             "state-lifecycle", "image-reload", "image-crash", *GRAPHICAL, "il2cpp"]:
                    record(name, "SKIP", "UPM import failed")
            else:
                editor = project / "Assets/RunityValidation/Editor"
                fixtures = editor.parent / "Fixtures"
                editor.mkdir(parents=True, exist_ok=True)
                fixtures.mkdir(parents=True, exist_ok=True)
                for names, dest in [(EDIT + ["Stage044PlayMode", "Stage050EditMode", "Stage053PlayModeChanges", "Stage053PlayModeLifecycle", "Stage053SafetyChecks", "AuditAnimatorRegressions", "AuditEventsRegression",
                                              "Stage055DataAnimation", "Stage056ImageAudit", "Stage056ImageReload", "Stage057StateLifecycle", "Stage058EventSearch", "Stage060LogicPresentation", "Stage061EventDiagnostics", "Stage062PlayModeReview", "Stage063MovementDisplay", "Stage064MaterialReview", "Stage065CameraMovement", "Stage066ImageLifecycle", "Stage066TexturePresentation", "Stage075EventTypes", "ImageCrashProbe"]
                                     + (["Stage045WindowChecks", "Stage045DockChecks"] if args.interactive_animator else []), editor),
                                    (FIXTURES + ["Stage053Fixture", "Stage053ManagedFixture", "Stage057StateFixture", "Stage058EventFixture", "Stage060Probe", "Stage065CameraPlayProbe"] + (["Stage052Player"] if args.il2cpp else []), fixtures)]:
                    for name in names:
                        shutil.copy2(TESTS / (name + ".cs"), dest / (name + ".cs"))
                shutil.copytree(TESTS / "Stage051UserTypes", editor.parent / "Stage051UserTypes")
                if args.il2cpp:
                    shutil.copy2(TESTS / "Stage052Build.cs", editor / "Stage052Build.cs")
                result_file = work / "unity-results.jsonl"
                if result_file.exists():
                    result_file.unlink()
                command("edit-mode", base + ["-executeMethod", "Stage050EditMode.Run",
                        "-logFile", logs / "edit-unity.log"], args.timeout,
                        logs / "edit-unity.log", allow_expected=True)
                rows, errors = unity_validation.read_scenarios(result_file)
                for row in rows:
                    record(row["name"], row["status"], row.get("detail", ""))
                for error in errors:
                    record("edit-results", "FAIL", error)
                audit_file = work / "event-audit-results.jsonl"
                unity_validation.clear_outputs(work, [audit_file.name])
                env["RUNITY_RESULTS"] = str(audit_file)
                command("event-audit", base + ["-executeMethod", "AuditEventsRegression.RunAudit",
                        "-logFile", logs / "event-audit-unity.log"], args.timeout,
                        logs / "event-audit-unity.log", "RUNITY_EVENT_AUDIT_COMPLETE")
                env["RUNITY_RESULTS"] = str(result_file)
                rows, errors = unity_validation.read_scenarios(audit_file, unity_validation.EXPECTED_EVENT_AUDIT)
                for row in rows:
                    record(row["name"], row["status"], row.get("detail", ""))
                for error in errors:
                    record("event-audit-results", "FAIL", error)
                presentation_log = logs / "logic-presentation.log"
                command("logic-presentation", base + ["-executeMethod", "Stage060LogicPresentation.Run", "-quit",
                        "-logFile", presentation_log], args.timeout, presentation_log, "RUNITY_STAGE060_PRESENTATION_PASS")
                for name, method, marker_text in [
                    ("event-types", "Stage075EventTypes.Run", "RUNITY_075_EVENT_TYPES_PASS"),
                    ("event-diagnostics", "Stage061EventDiagnostics.Run", "RUNITY_STAGE061_EVENT_DIAGNOSTICS_PASS"),
                    ("play-mode-review", "Stage062PlayModeReview.Run", "RUNITY_STAGE062_PLAYMODE_REVIEW_PASS"),
                    ("movement-display", "Stage063MovementDisplay.Run", "STAGE063 MOVEMENT DISPLAY PASS"),
                    ("material-review", "Stage064MaterialReview.Run", "RUNITY_STAGE064_MATERIAL_PASS"),
                    ("camera-movement", "Stage065CameraMovement.Run", "STAGE065 CAMERA MOVEMENT PASS"),
                    ("image-lifecycle", "Stage066ImageLifecycle.Run", "STAGE066 IMAGE LIFECYCLE PASS"),
                    ("texture-presentation", "Stage066TexturePresentation.Run", "RUNITY_STAGE066_TEXTURE_PRESENTATION_PASS"),
                ]:
                    log = logs / (name + ".log")
                    unity_validation.clear_outputs(logs, [log.name])
                    command(name, base + ["-executeMethod", method, "-quit", "-logFile", log],
                            args.timeout, log, marker_text)
                playlog = logs / "play-unity.log"
                camera_log = logs / "camera-play.log"
                unity_validation.clear_outputs(logs, [camera_log.name])
                command("camera-play", base + ["-executeMethod", "Stage065CameraMovement.RunPlay",
                        "-logFile", camera_log], args.timeout, camera_log, "STAGE065 CAMERA PLAY PASS")
                if playlog.exists():
                    playlog.unlink()
                command("play-mode", base + ["-executeMethod", "Stage044PlayMode.Run",
                        "-logFile", playlog], args.timeout, playlog, "STAGE044 PLAYMODE PASS")
                lifecycle_log = logs / "play-mode-lifecycle.log"
                unity_validation.clear_outputs(logs, [lifecycle_log.name])
                command("play-mode-lifecycle", base + ["-executeMethod", "Stage053PlayModeLifecycle.Run",
                        "-logFile", lifecycle_log], args.timeout, lifecycle_log, "STAGE053 LIFECYCLE PASS")
                for name, method, marker_text in [
                    ("state-lifecycle", "Stage057StateLifecycle.Run", "STAGE057 STATE LIFECYCLE PASS"),
                    ("image-reload", "Stage056ImageReload.Run", "STAGE056 IMAGE RELOAD PASS")
                ]:
                    log = logs / (name + ".log")
                    unity_validation.clear_outputs(logs, [log.name])
                    command(name, base + ["-executeMethod", method, "-logFile", log],
                            args.timeout, log, marker_text)
                crash_marker = project / ".runity-image-test-project"
                if crash_marker.exists() and crash_marker.read_text(encoding="utf-8").strip() != "Runity128ImageProbe":
                    raise OSError("Unowned image crash marker")
                crash_marker.write_text("Runity128ImageProbe", encoding="utf-8")
                env["RUNITY_IMAGE_CRASH_PROBE"] = "1"
                try:
                    crash_ok = True
                    reached_all_points = True
                    for method, point in [("Crash", "crash-point.txt"),
                                          ("InterruptRecoveryBefore", "recovery-before.txt"),
                                          ("InterruptRecoveryAfter", "recovery-after.txt")]:
                        log = logs / ("image-" + method + ".log")
                        unity_validation.clear_outputs(logs, [log.name])
                        point_file = project / "Library/RunityImageCrashProbe" / point
                        try:
                            p = subprocess.run([str(x) for x in base + ["-executeMethod",
                                "ImageCrashProbe." + method, "-logFile", log]], cwd=ROOT, env=env,
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=args.timeout)
                            version, error = unity_validation.read_log(log, expected_version=args.unity_version)
                            if p.returncode == 0 or not point_file.is_file() or error:
                                record("image-" + method, "FAIL", error or "Expected crash point was not reached")
                                crash_ok = False
                            else:
                                record("image-" + method, "PASS", "Expected process termination")
                        except (OSError, subprocess.TimeoutExpired) as exc:
                            record("image-" + method, "FAIL", exc)
                            crash_ok = False
                        if not point_file.is_file():
                            reached_all_points = False
                            break
                    if reached_all_points:
                        log = logs / "image-Verify.log"
                        unity_validation.clear_outputs(logs, [log.name])
                        recovered = command("image-recovery", base + ["-executeMethod", "ImageCrashProbe.Verify", "-quit",
                            "-logFile", log], args.timeout, log, "RUNITY_IMAGE_CRASH_RECOVERY_PASSED")
                        crash_ok = crash_ok and recovered
                    record("image-crash", "PASS" if crash_ok else "FAIL",
                           "Crash and interrupted recovery" if crash_ok else "See image crash logs")
                finally:
                    env.pop("RUNITY_IMAGE_CRASH_PROBE", None)
                    crash_marker.unlink(missing_ok=True)
                if args.interactive_animator:
                    graphical_base = [unity, "-projectPath", project]
                    for name, method, marker_text in [
                        ("animator-window", "Stage045WindowChecks.Run", "STAGE045_PASS"),
                        ("animator-docking", "Stage045DockChecks.Run", "STAGE045_DOCK_PASS"),
                    ]:
                        log = logs / (name + ".log")
                        command(name, graphical_base + ["-executeMethod", method, "-logFile", log],
                                args.timeout, log, marker_text)
                else:
                    for name in GRAPHICAL:
                        record(name, "SKIP", "requires --interactive-animator and a graphical editor")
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
                        # Build the complete installation, including the shipped resources.
                        built = command("il2cpp-build", base + ["-buildTarget", "Win64",
                            "-executeMethod", "Stage052Build.Run", "-logFile", logs / "il2cpp-build.log"], args.timeout,
                            logs / "il2cpp-build.log", "RUNITY_IL2CPP_BUILD_PASS", continue_if_build_ready=True)
                        build_passed = results[-1]["status"] == "PASS"
                        if not built or not executable.is_file():
                            record("il2cpp", "FAIL", unity_validation.il2cpp_failure(
                                logs / "il2cpp-build.log") if not built else "Player executable missing")
                        else:
                            ran = command("il2cpp-player", [executable, "-batchmode", "-nographics",
                                "-logFile", logs / "il2cpp-player.log"], args.timeout,
                                logs / "il2cpp-player.log", "RUNITY_IL2CPP_PLAYER_PASS", player=True)
                            passed = player_result.is_file() and player_result.read_text(
                                encoding="utf-8").startswith("PASS:")
                            record("il2cpp", "PASS" if build_passed and ran and passed else "FAIL",
                                   "Windows x64, IL2CPP, High stripping" if build_passed and ran and passed
                                   else "Player passed; build diagnostics failed (see il2cpp-build)"
                                   if ran and passed and not build_passed
                                   else "Player did not produce a passing result")
        except (OSError, ValueError, SystemExit, shutil.Error) as exc:
            record("unity-setup", "FAIL", exc)
        finally:
            if registry is not None:
                registry.shutdown()
                registry.server_close()

    report = {"unity": str(unity or "unavailable"), "unity_version": unity_version,
              "requested_unity_version": args.unity_version, "platform": platform.platform(), "logs": str(logs),
              "dependency_mode": "offline cache overrides" if args.offline_lock else "registry",
              "project_cache": "reused" if args.reuse_library else "clean",
              "upm_global_cache": str(upm_cache) if upm_cache else "not used",
              "package": json.loads((ROOT / "package.json").read_text(encoding="utf-8-sig"))["version"],
              "checks": results}
    (work / "report.json").write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
    print("Report:", work / "report.json")
    if any(r["status"] == "FAIL" for r in results):
        return 1
    if args.il2cpp and any(r["name"] == "il2cpp" and r["status"] != "PASS" for r in results):
        return 2
    if args.require_unity and unity_validation.required_unity_errors(results):
        print("Required Unity results missing or unsuccessful:",
              ", ".join(unity_validation.required_unity_errors(results)))
        return 2
    if args.interactive_animator and any(r["name"] in GRAPHICAL and r["status"] != "PASS" for r in results):
        return 2
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
