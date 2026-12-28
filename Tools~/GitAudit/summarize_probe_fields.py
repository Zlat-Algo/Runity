"""Summarize property differences without committing scene contents."""
import argparse
from collections import Counter, defaultdict
import json
from pathlib import Path


def parse(path):
    values = defaultdict(list)
    obj = ""
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        if line.startswith("OBJECT|"):
            obj = line
        elif line.startswith(("DEPENDENCY|", "OVERRIDE|", "MISSING_OBJECT")):
            values[("", line.split("|", 1)[0])].append(line)
        else:
            parts = line.split("|", 2)
            if len(parts) == 3:
                values[(obj, parts[0])].append(parts[1:])
    return values


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--project", required=True, type=Path)
    args = parser.parse_args()
    p = args.project
    if p.name != "GitAuditFull127" or "RunityTemp" not in p.parts:
        raise ValueError("Expected isolated full project")
    rows = json.loads((p / "probe-input/manifest.json").read_text(encoding="utf-8"))
    report = []
    for i, row in enumerate(rows):
        a = parse(p / "probe-output/baseline" / f"{i:02}.txt")
        b = parse(p / "probe-output/candidate" / f"{i:02}.txt")
        changed = [key for key in a.keys() | b.keys() if a.get(key) != b.get(key)]
        fields = Counter(key[1] for key in changed)
        report.append({"path": row["path"], "changed_property_groups": len(changed),
                       "most_frequent_fields": fields.most_common(12)})
    print(json.dumps(report, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
