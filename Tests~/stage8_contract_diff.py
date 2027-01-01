"""Compare Unity reflection snapshots and source event identifiers. Python 3, no dependencies."""
import argparse
import io
import json
from pathlib import Path
import re
import subprocess
import tarfile

ROOT = Path(__file__).resolve().parents[1]
# This covers literal IDs passed to ВызватьИз, not dynamic IDs.
EVENT = re.compile(r'\.ВызватьИз\s*\(\s*this\s*,\s*"([^"\r\n]+)"')


def event_lines(path, source):
    return {"event-id|" + path + "|" + name for name in EVENT.findall(source)}


def events(ref=None):
    if ref:
        data = subprocess.check_output(
            ["git", "archive", "--format=tar", ref, "Runtime/Scripts"], cwd=ROOT)
        result = set()
        with tarfile.open(fileobj=io.BytesIO(data)) as archive:
            for member in archive:
                if member.isfile() and member.name.endswith(".cs"):
                    source = archive.extractfile(member).read().decode("utf-8-sig")
                    result.update(event_lines(member.name, source))
        return result
    result = set()
    for path in (ROOT / "Runtime/Scripts").rglob("*.cs"):
        result.update(event_lines(path.relative_to(ROOT).as_posix(), path.read_text(encoding="utf-8-sig")))
    return result


def compare(before, after):
    return {"removed": sorted(before - after), "added": sorted(after - before)}


def snapshot(path):
    lines = set(Path(path).read_text(encoding="utf-8-sig").splitlines()) - {""}
    enums = {line.split("|")[1] for line in lines if line.startswith("enum|")}
    # Older exports may contain compiler-generated iterator and closure fields.
    return {line for line in lines if not re.search(r"\|(?:[^|]*\+)?<", line)
            and "|value__:" not in line
            and not (line.startswith(("field|", "serialized|")) and line.split("|")[1] in enums)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)
    event = sub.add_parser("events")
    event.add_argument("--base", required=True)
    event.add_argument("--output", required=True)
    compare_parser = sub.add_parser("snapshots")
    compare_parser.add_argument("base")
    compare_parser.add_argument("candidate")
    compare_parser.add_argument("--output", required=True)
    args = parser.parse_args()
    if args.command == "events":
        before, after = events(args.base), events()
    else:
        before, after = snapshot(args.base), snapshot(args.candidate)
        if not before or not after:
            parser.error("Empty reflection snapshot")
    result = {"baseCount": len(before), "candidateCount": len(after), **compare(before, after)}
    Path(args.output).write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print("base", len(before), "candidate", len(after), "removed", len(result["removed"]), "added", len(result["added"]))
    return 1 if result["removed"] else 0


if __name__ == "__main__":
    raise SystemExit(main())
