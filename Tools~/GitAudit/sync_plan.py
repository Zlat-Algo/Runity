"""Read-only three-way package/consumer preflight. Never writes to either tree."""
import argparse
import hashlib
import json
import os
import re
import subprocess
import unicodedata
from pathlib import Path

ALGORITHM = "sha256-utf8-text-crlf-v2"
SCHEMA = 2


def digest(data, name):
    text_suffixes = {".cs", ".meta", ".md", ".json", ".txt", ".csv", ".yaml",
                     ".yml", ".unity", ".prefab", ".asset", ".anim", ".py",
                     ".asmdef", ".asmref", ".gitignore"}
    suffix = Path(name).suffix.lower()
    if suffix in text_suffixes and b"\0" not in data:
        try:
            data.decode("utf-8")
        except UnicodeDecodeError:
            pass
        else:
            unity = suffix in {".unity", ".prefab", ".asset", ".anim"}
            if not unity or data.startswith(b"%YAML"):
                data = data.replace(b"\r\n", b"\n")
    return hashlib.sha256(data).hexdigest()


def git(repo, *args):
    return subprocess.check_output(["git", "-C", str(repo), *args])


def snapshot(repo, ref):
    commit = git(repo, "rev-parse", "--verify", ref + "^{commit}").decode().strip()
    files = {}
    metas = {}
    with subprocess.Popen(["git", "-C", str(repo), "cat-file", "--batch"],
                          stdin=subprocess.PIPE, stdout=subprocess.PIPE) as batch:
        for record in git(repo, "ls-tree", "-rz", commit).split(b"\0"):
            if not record:
                continue
            header, path = record.split(b"\t", 1)
            mode, kind, oid = header.split()
            if kind != b"blob" or mode not in (b"100644", b"100755"):
                raise ValueError("Unsupported Git entry: " + repr(path))
            name = path.decode("utf-8")
            batch.stdin.write(oid + b"\n")
            batch.stdin.flush()
            info = batch.stdout.readline().split()
            if len(info) != 3 or info[1] != b"blob":
                raise ValueError("Invalid batch response")
            data = batch.stdout.read(int(info[2]))
            if batch.stdout.read(1) != b"\n":
                raise ValueError("Invalid batch separator")
            files[name] = digest(data, name)
            if name.endswith(".meta"):
                metas[name] = data
        batch.stdin.close()
        if batch.wait():
            raise RuntimeError("git cat-file failed")
    return {"commit": commit, "files": files, "metas": metas}


def physical(root, raw=False):
    root = Path(root).absolute()
    for ancestor in (root, *root.parents):
        info = ancestor.lstat()
        if ancestor.is_symlink() or getattr(info, "st_file_attributes", 0) & 0x400:
            raise ValueError("Consumer path contains a reparse point: " + str(ancestor))
    if not root.is_dir() or not (root / "package.json").is_file():
        raise ValueError("Consumer must be an existing Runity package with package.json")
    files = {}
    folded = {}
    guids = {}
    problems = []
    paths = []
    all_names = []
    def walk_error(error):
        raise error
    for parent, directories, names in os.walk(root, followlinks=False, onerror=walk_error):
        for name in list(directories) + names:
            path = Path(parent) / name
            info = path.lstat()
            if path.is_symlink() or getattr(info, "st_file_attributes", 0) & 0x400:
                problems.append("Reparse point: " + str(path))
                if name in directories:
                    directories.remove(name)
            elif name in names:
                all_names.append(path.relative_to(root).as_posix())
                paths.append(path)
            else:
                all_names.append(path.relative_to(root).as_posix())
                if unity_visible(path.relative_to(root).as_posix()) and not Path(str(path) + ".meta").is_file():
                    problems.append("Missing folder meta: " + path.relative_to(root).as_posix())
    problems.extend(path_problems(all_names))
    for path in paths:
        name = path.relative_to(root).as_posix()
        key = unicodedata.normalize("NFC", name).casefold()
        if key in folded:
            problems.append("Path collision: " + name)
        folded[key] = name
        data = path.read_bytes()
        files[name] = hashlib.sha256(data).hexdigest() if raw else digest(data, name)
        if name.endswith(".meta"):
            match = re.search(rb"(?m)^guid: ([0-9a-fA-F]{32})\s*$", data)
            if not match:
                problems.append("Invalid meta: " + name)
            else:
                guid = match[1].lower().decode()
                if guid in guids:
                    problems.append("Duplicate GUID: " + name + " / " + guids[guid])
                guids[guid] = name
        if name.endswith(".meta") and not Path(str(path)[:-5]).exists():
            problems.append("Orphan meta: " + name)
        if (name != "package.json" and not name.endswith(".meta") and unity_visible(name)
                and not Path(str(path) + ".meta").is_file()):
            problems.append("Missing meta: " + name)
    return files, problems


def unity_visible(name):
    return all(not part.startswith(".") and not part.endswith("~")
               for part in name.split("/"))


def path_problems(files):
    folded = {}
    problems = []
    for name in files:
        parts = name.split("/")
        for i in range(1, len(parts) + 1):
            prefix = "/".join(parts[:i])
            key = unicodedata.normalize("NFC", prefix).casefold()
            if key in folded and folded[key] != prefix:
                problems.append("Path collision: " + prefix + " / " + folded[key])
            folded[key] = prefix
    return sorted(set(problems))


def meta_problems(files, metas):
    problems = []
    seen = {}
    for name, data in metas.items():
        match = re.search(rb"(?m)^guid: ([0-9a-fA-F]{32})\s*$", data)
        if not match:
            problems.append("Invalid target meta: " + name)
            continue
        guid = match[1].lower()
        if guid in seen:
            problems.append("Duplicate target GUID: " + name + " / " + seen[guid])
        seen[guid] = name
        asset = name[:-5]
        if asset not in files and not any(p.startswith(asset + "/") for p in files):
            problems.append("Orphan target meta: " + name)
    for name in files:
        if name != "package.json" and unity_visible(name) and not name.endswith(".meta"):
            if name + ".meta" not in metas:
                problems.append("Missing target meta: " + name)
        parts = name.split("/")
        for i in range(1, len(parts)):
            folder = "/".join(parts[:i])
            if unity_visible(folder) and folder + ".meta" not in metas:
                problems.append("Missing target folder meta: " + folder)
    return sorted(set(problems))


def verify_baseline(manifest, base):
    """Validate an operator-attested import record against the exact Git tree."""
    if manifest.get("schema") != SCHEMA or manifest.get("algorithm") != ALGORITHM:
        raise ValueError("Unsupported baseline schema or digest algorithm")
    if manifest.get("state") != "imported" or not manifest.get("evidence"):
        raise ValueError("Baseline requires an imported state and provenance evidence")
    if manifest.get("commit") != base["commit"] or manifest.get("files") != base["files"]:
        raise ValueError("Baseline commit or file hashes do not match Git")


def stable_physical(root):
    """Two independent scans detect changes during preflight. Recheck before apply."""
    first, p1 = physical(root, raw=True)
    second, p2 = physical(root, raw=True)
    if first != second or sorted(p1) != sorted(p2):
        raise ValueError("Consumer changed during scan; retry on a frozen copy")
    normalized, p3 = physical(root)
    third, p4 = physical(root, raw=True)
    if third != second or sorted(p2) != sorted(p3) or sorted(p3) != sorted(p4):
        raise ValueError("Consumer changed during normalization; retry on a frozen copy")
    return normalized, p2, second


def verify_consumer_gate(root, plan):
    """Revalidate byte-level inputs immediately before an isolated apply."""
    if plan.get("schema") != SCHEMA or plan.get("algorithm") != ALGORITHM:
        raise ValueError("Unsupported plan schema or digest algorithm")
    _, problems, raw = stable_physical(root)
    if problems:
        raise ValueError("Consumer has structural problems: " + "; ".join(problems))
    if raw != plan.get("consumer_raw_hashes"):
        raise ValueError("Consumer bytes changed since plan creation")


def rename_hints(base, target):
    """Only unique identical-content pairs are hints. Deletions still require review."""
    removed, added = {}, {}
    for path in base.keys() - target.keys():
        removed.setdefault(base[path], []).append(path)
    for path in target.keys() - base.keys():
        added.setdefault(target[path], []).append(path)
    return [{"from": removed[h][0], "to": added[h][0]}
            for h in sorted(removed.keys() & added.keys())
            if len(removed[h]) == len(added[h]) == 1]


def guid_changes(base, target):
    def guid(data):
        match = re.search(rb"(?m)^guid: ([0-9a-fA-F]{32})\s*$", data)
        return match[1].lower() if match else None
    return sorted(name for name in base["metas"].keys() & target["metas"].keys()
                  if guid(base["metas"][name]) != guid(target["metas"][name]))


def classify(base, target, local):
    rows = []
    for path in sorted(set(base) | set(target) | set(local)):
        b, t, l = base.get(path), target.get(path), local.get(path)
        if t == l:
            continue
        if l != b:
            action = "conflict"
        elif t is None:
            action = "review-delete"
        elif b is None:
            action = "add"
        else:
            action = "update"
        rows.append({"path": path, "action": action, "base": b, "target": t, "local": l})
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo", type=Path, required=True)
    parser.add_argument("--base", required=True, help="Previously imported package commit")
    parser.add_argument("--import-manifest", type=Path,
                        help="Previously attested imported manifest; absent means manual initial review")
    parser.add_argument("--target", required=True, help="Approved package commit")
    parser.add_argument("--consumer", type=Path, required=True, help="Assets/Runity directory")
    parser.add_argument("--output", type=Path, required=True, help="JSON outside both trees")
    parser.add_argument("--manifest-output", type=Path,
                        help="Optional proposed target manifest outside both trees")
    args = parser.parse_args()
    output = args.output.resolve()
    manifest = args.manifest_output.resolve() if args.manifest_output else None
    for destination in (output, manifest):
        if destination is None:
            continue
        for root in (args.repo.resolve(), args.consumer.resolve()):
            if destination == root or root in destination.parents:
                parser.error("Output must be outside both trees")
    if manifest == output:
        parser.error("Plan and manifest must be different files")
    base = snapshot(args.repo, args.base)
    target = snapshot(args.repo, args.target)
    local, problems, raw_local = stable_physical(args.consumer)
    baseline_verified = False
    if args.import_manifest:
        verify_baseline(json.loads(args.import_manifest.read_text(encoding="utf-8")), base)
        baseline_verified = True
    else:
        problems.append("Unknown imported baseline: manual initial review required")
    problems.extend(path_problems(target["files"]))
    problems.extend(meta_problems(target["files"], target["metas"]))
    changed_guids = guid_changes(base, target)
    problems.extend("GUID replacement requires review: " + p for p in changed_guids)
    rows = classify(base["files"], target["files"], local)
    result = {"base": base["commit"], "target": target["commit"],
              "schema": SCHEMA, "algorithm": ALGORITHM,
              "baseline_verified": baseline_verified, "consumer_hashes": local,
              "consumer_raw_hashes": raw_local, "rename_hints": rename_hints(base["files"], target["files"]),
              "problems": problems, "actions": rows,
              "conflict_free": not problems and not any(
                  r["action"] in ("conflict", "review-delete") for r in rows)}
    result["approval_required"] = True
    with output.open("x", encoding="utf-8") as stream:
        json.dump(result, stream, ensure_ascii=False, indent=2)
    if manifest:
        with manifest.open("x", encoding="utf-8") as stream:
            json.dump({"schema": SCHEMA, "algorithm": ALGORITHM,
                       "state": "proposed", "commit": target["commit"],
                       "files": target["files"]}, stream, ensure_ascii=False, indent=2)
    print("Plan written. Review required; no files synchronized.")


if __name__ == "__main__":
    main()
