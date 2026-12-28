"""Compare material saved properties by shader property name, ignoring map order."""
import argparse
import base64
import json
from pathlib import Path
import re

PAIR = re.compile(r"^(m_SavedProperties\.m_(?:Floats|Colors|TexEnvs|Ints))\.Array\.data\[(\d+)\]\.(first|second)(.*)$")


def read(path):
    groups, other = {}, {}
    obj = ""
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        if line.startswith("OBJECT|"):
            obj = line
            continue
        parts = line.split("|", 2)
        if len(parts) != 3:
            continue
        name, kind, encoded = parts
        m = PAIR.match(name)
        if m:
            prefix, index, side, suffix = m.groups()
            item = groups.setdefault((obj, prefix, index), {})
            item[(side, suffix)] = (kind, encoded)
        else:
            other[(obj, name)] = (kind, encoded)
    mapped = {}
    for (obj, prefix, index), item in groups.items():
        key = item.get(("first", ""))
        if key is None:
            continue
        name = base64.b64decode(key[1]).decode("utf-8")
        for (side, suffix), value in item.items():
            if side == "second":
                mapped[(obj, prefix, name, suffix)] = value
    return mapped, other


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--project", required=True, type=Path)
    p = parser.parse_args().project
    if p.name != "GitAuditFull127" or "RunityTemp" not in p.parts:
        raise ValueError("Expected isolated full project")
    rows = json.loads((p / "probe-input/manifest.json").read_text(encoding="utf-8"))
    results = []
    for i, row in enumerate(rows):
        if not row["path"].endswith(".asset") or "/Материалы/" not in row["path"]:
            continue
        a, ax = read(p / "probe-output/baseline" / f"{i:02}.txt")
        b, bx = read(p / "probe-output/candidate" / f"{i:02}.txt")
        changes = sorted({" / ".join(k[1:3]) for k in a.keys() | b.keys() if a.get(k) != b.get(k)})
        other = sorted({k[1] for k in ax.keys() | bx.keys() if ax.get(k) != bx.get(k)
                        and not re.search(r"\.Array(?:\.data\[\d+\].*)?$", k[1])})
        results.append({"path": row["path"], "changed_named_properties": changes,
                        "other_changed_fields": other})
    print(json.dumps(results, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
