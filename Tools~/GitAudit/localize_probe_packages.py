"""Point an isolated probe at its own copied Unity package cache."""
import argparse
import json
from pathlib import Path


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--project", required=True, type=Path)
    parser.add_argument("--cache", required=True, type=Path)
    args = parser.parse_args()
    project, cache = args.project.resolve(), args.cache.resolve()
    if project.name != "GitAuditFull127" or "RunityTemp" not in project.parts or project not in cache.parents:
        raise ValueError("Cache must be inside isolated probe")
    lock_path = project / "probe-input/packages-lock.original.json"
    manifest_path = project / "Packages/manifest.json"
    locked = json.loads(lock_path.read_text(encoding="utf-8-sig"))["dependencies"]
    manifest = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
    found = {}
    for directory in cache.iterdir():
        try:
            package = json.loads((directory / "package.json").read_text(encoding="utf-8-sig"))
            found[(package["name"], package["version"])] = directory
        except (OSError, ValueError, KeyError):
            continue
    for name, entry in locked.items():
        directory = found.get((name, entry["version"]))
        if directory is not None:
            manifest["dependencies"][name] = "file:" + directory.as_posix()
        elif entry["source"] != "embedded":
            raise ValueError("Missing installed package: " + name)
    manifest_path.write_text(json.dumps(manifest, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
