"""Prepare the 30 historical inconclusive cases in a pre-copied disposable project."""
import argparse
import csv
import hashlib
import json
import subprocess
from pathlib import Path
from sync_transaction import checked


def blob(data):
    return hashlib.sha1(b"blob " + str(len(data)).encode() + b"\0" + data).hexdigest()


def git(repo, *args):
    return subprocess.check_output(["git", "-C", str(repo), *args])


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--project", required=True, type=Path)
    parser.add_argument("--source", required=True, type=Path)
    parser.add_argument("--repo", required=True, type=Path)
    args = parser.parse_args()
    project = args.project.resolve()
    source = args.source.resolve()
    if project.name != "GitAuditFull127" or "RunityTemp" not in project.parts or project == source or source in project.parents:
        raise ValueError("Expected isolated GitAuditFull127 project")
    if (project / "probe-input").exists():
        raise ValueError("Probe already prepared")
    here = Path(__file__).parent
    rows = json.loads((here / "SERIALIZATION_STRUCTURE.json").read_text(encoding="utf-8-sig"))
    paths = [r["path"] for r in rows if r["result"] == "inconclusive"]
    history = {r["package_path"]: r for r in csv.DictReader(
        (here / "HISTORICAL_PACKAGE_DIFF.csv").open(encoding="utf-8-sig"))}
    if len(paths) != 30:
        raise ValueError("Unexpected case count")
    staged = []
    for path in paths:
        rel = path.removeprefix("Assets/Runity/")
        if rel == path or ".." in Path(rel).parts:
            raise ValueError("Invalid path")
        row = history[rel]
        candidate = (source / path).read_bytes()
        meta = (source / (path + ".meta")).read_bytes()
        if blob(candidate) != row["working_blob"] or checked(project, path).read_bytes() != candidate or checked(project, path + ".meta").read_bytes() != meta:
            raise ValueError("Source or copy changed: " + path)
        baseline = git(args.repo, "cat-file", "blob", row["published_blob"])
        baseline_meta = git(args.repo, "show", "a70dc74:" + rel + ".meta")
        staged.append((path, candidate, meta, baseline, baseline_meta, row))
    inputs = project / "probe-input"
    inputs.mkdir()
    manifest = []
    for i, (path, candidate, meta, baseline, baseline_meta, row) in enumerate(staged):
        for suffix, data in [("candidate", candidate), ("candidate.meta", meta),
                             ("baseline", baseline), ("baseline.meta", baseline_meta)]:
            (inputs / (str(i) + "." + suffix)).write_bytes(data)
        manifest.append({"path": path, "baseline_blob": row["published_blob"],
                         "candidate_blob": blob(candidate), "baseline_meta_blob": blob(baseline_meta),
                         "candidate_meta_blob": blob(meta)})
        checked(project, path).write_bytes(baseline)
        checked(project, path + ".meta").write_bytes(baseline_meta)
    (inputs / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    (project / "probe-paths.txt").write_text("\n".join(paths), encoding="utf-8")
    (project / "probe-phase.txt").write_text("baseline", encoding="utf-8")
    editor = project / "Assets/Editor/FullProjectProbe.cs"
    if editor.exists():
        raise ValueError("Probe editor path already exists")
    editor.parent.mkdir(parents=True, exist_ok=True)
    editor.write_bytes((here / "FullProjectProbe.cs").read_bytes())


if __name__ == "__main__":
    main()
