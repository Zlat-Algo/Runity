"""Produce per-resource review decisions from the recorded full-project evidence."""
import argparse
import json
from pathlib import Path

from compare_unity_yaml import graph


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--project", required=True, type=Path)
    p = parser.parse_args().project
    if p.name != "GitAuditFull127" or "RunityTemp" not in p.parts:
        raise ValueError("Expected isolated full project")
    here = Path(__file__).parent
    capture = json.loads((here / "FULL_PROJECT_CAPTURE.json").read_text(encoding="utf-8-sig"))
    yaml = json.loads((here / "FULL_PROJECT_YAML.json").read_text(encoding="utf-8-sig"))
    if len(capture) != 30 or len(yaml) != 30:
        raise ValueError("Incomplete evidence")
    result = []
    for i, (c, y) in enumerate(zip(capture, yaml)):
        if c["path"] != y["path"]:
            raise ValueError("Path mismatch")
        deps = []
        for phase in ("baseline", "candidate"):
            lines = (p / "probe-output" / phase / (f"{i:02}.txt")).read_text(encoding="utf-8-sig").splitlines()
            deps.append(set(l for l in lines if l.startswith("DEPENDENCY|")))
        removed = sorted(deps[0] - deps[1])
        added = sorted(deps[1] - deps[0])
        fields = []
        if y["result"] == "graph-different":
            before = graph((p / "probe-input" / (str(i) + ".candidate")).read_bytes())
            after = graph((p / "probe-output/reserialized" / (f"{i:02}.yaml")).read_bytes())
            for a, b in zip(before, after):
                if a[:3] != b[:3]:
                    fields.append("object identity or type")
                    continue
                av, bv = next(iter(a[3].values())), next(iter(b[3].values()))
                if isinstance(av, dict) and isinstance(bv, dict):
                    fields.extend(k for k in av.keys() | bv.keys() if av.get(k) != bv.get(k))
        if y["result"] == "graph-different":
            reason = "Unity changed candidate serialized fields. Review shader migration and visual behavior."
        elif c["result"] == "inconclusive":
            reason = "Unsupported property types in capture. Review scene or prefab references and overrides."
        elif c["result"] == "capture-equal":
            reason = "Captured properties and candidate reserialization match. Review before accepting."
        else:
            reason = "Captured properties or dependencies differ. Review the dependency change."
        result.append({"path": c["path"], "decision": "hold", "reason": reason,
                       "capture": c["result"], "yaml": y["result"],
                       "reserialized_changed_fields": sorted(set(fields)),
                       "dependencies_removed": removed, "dependencies_added": added})
    print(json.dumps(result, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
