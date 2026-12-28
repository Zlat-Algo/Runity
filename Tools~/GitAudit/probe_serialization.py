"""Run Unity reserialization in a NEW disposable project. Never writes source."""
import argparse
import csv
import hashlib
import json
import os
import shutil
import subprocess
from pathlib import Path, PurePosixPath


def sha(data):
    return hashlib.sha256(data.replace(b"\r\n", b"\n")).hexdigest()


def blob(data):
    return hashlib.sha1(b"blob " + str(len(data)).encode() + b"\0" + data).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ("audit", "source", "git-root", "project", "unity"):
        parser.add_argument("--" + arg, type=Path, required=True)
    args = parser.parse_args()
    project = args.project.resolve()
    for source in (args.source.resolve(), args.git_root.resolve()):
        if project == source or source in project.parents:
            parser.error("Probe must be outside source and Git tree")
    project.mkdir(parents=True, exist_ok=False)
    rows = [r for r in csv.DictReader(args.audit.open(encoding="utf-8-sig"))
            if r["difference"] == "different" and
            r["package_path"].endswith((".anim", ".asset", ".unity", ".prefab"))]
    editor = project / "Assets/Editor"
    editor.mkdir(parents=True)
    shutil.copyfile(Path(__file__).with_name("UnitySerializationProbe.cs"),
                    editor / "UnitySerializationProbe.cs")
    (project / "ProjectSettings").mkdir()
    (project / "ProjectSettings/ProjectVersion.txt").write_text(
        "m_EditorVersion: 6000.5.5f1\n", encoding="utf-8")
    (project / "Packages").mkdir()
    (project / "Packages/manifest.json").write_text(
        '{"dependencies":{"com.unity.modules.animation":"1.0.0"}}', encoding="utf-8")
    paths = []
    originals = {}
    with subprocess.Popen(["git", "-C", str(args.git_root), "cat-file", "--batch"],
                          stdin=subprocess.PIPE, stdout=subprocess.PIPE) as batch:
        for r in rows:
            rel = PurePosixPath(r["package_path"])
            if rel.is_absolute() or ".." in rel.parts:
                raise ValueError("Invalid path")
            source = args.source.joinpath(*rel.parts)
            candidate = source.read_bytes()
            if blob(candidate) != r["working_blob"]:
                raise ValueError("Source changed since audit: " + str(rel))
            oid = r["published_blob"].encode()
            batch.stdin.write(oid + b"\n")
            batch.stdin.flush()
            info = batch.stdout.readline().split()
            if len(info) != 3 or info[1] != b"blob":
                raise ValueError("Baseline blob unavailable: " + oid.decode())
            baseline = batch.stdout.read(int(info[2]))
            if batch.stdout.read(1) != b"\n":
                raise ValueError("Invalid batch separator")
            dest = project / "Assets/Runity" / Path(*rel.parts)
            dest.parent.mkdir(parents=True, exist_ok=True)
            dest.write_bytes(baseline)
            shutil.copyfile(str(source) + ".meta", str(dest) + ".meta")
            paths.append("Assets/Runity/" + rel.as_posix())
            originals[paths[-1]] = candidate
        batch.stdin.close()
        if batch.wait():
            raise RuntimeError("git cat-file failed")
    (project / "probe-paths.txt").write_text("\n".join(paths), encoding="utf-8")
    candidate_project = project / "candidate-project"
    candidate_project.mkdir()
    for folder in ("Assets", "Packages", "ProjectSettings"):
        shutil.copytree(project / folder, candidate_project / folder)
    shutil.copyfile(project / "probe-paths.txt", candidate_project / "probe-paths.txt")
    results = {}
    for phase in ("baseline", "candidate"):
        active = project if phase == "baseline" else candidate_project
        if phase == "candidate":
            for path, data in originals.items():
                (active / path).write_bytes(data)
        log = project / (phase + ".log")
        subprocess.run([str(args.unity), "-batchmode", "-nographics", "-quit",
                        "-projectPath", str(active), "-executeMethod",
                        "UnitySerializationProbe.Run", "-logFile", str(log)],
                       check=True)
        status = {}
        for line in (active / "probe-status.tsv").read_text(
                encoding="utf-8-sig").splitlines():
            path, state, detail = line.split("\t", 2)
            status[path] = (state, detail)
        if set(status) != set(paths):
            raise RuntimeError("Incomplete probe status: " + phase)
        results[phase] = {}
        for path in paths:
            data = (active / path).read_bytes()
            state = status[path]
            if not data.startswith(b"%YAML"):
                state = ("not-yaml", "")
            results[phase][path] = (sha(data), state)
    report = []
    for path in paths:
        a, b = results["baseline"][path], results["candidate"][path]
        roundtrip = sha(originals[path]) == b[0]
        state = ("inconclusive" if a[1] != ("ok", "") or b[1] != ("ok", "")
                 or not roundtrip else "normalized-equal" if a[0] == b[0]
                 else "normalized-different")
        report.append({"path": path, "result": state, "baseline": a,
                       "candidate": b, "candidate_roundtrip_equal": roundtrip})
    (project / "comparison.json").write_text(json.dumps(report, ensure_ascii=False,
                                                        indent=2), encoding="utf-8")
    print("Probe results:", project / "comparison.json")


if __name__ == "__main__":
    main()
