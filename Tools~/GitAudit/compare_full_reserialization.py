"""Check whether Unity reserialization preserves each candidate YAML graph."""
import argparse
import hashlib
import json
from pathlib import Path

from compare_unity_yaml import fingerprint


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--project", required=True, type=Path)
    p = parser.parse_args().project
    if p.name != "GitAuditFull127" or "RunityTemp" not in p.parts:
        raise ValueError("Expected isolated full project")
    rows = json.loads((p / "probe-input/manifest.json").read_text(encoding="utf-8"))
    statuses = {int(i): (path, status) for i, path, status in (
        l.split("\t", 2) for l in (p / "probe-output/reserialized/status.tsv").read_text(encoding="utf-8-sig").splitlines())}
    result = []
    for i, row in enumerate(rows):
        record = {"path": row["path"], "result": "inconclusive"}
        try:
            if statuses[i] != (row["path"], "ok"):
                raise ValueError("Unity serialization failed")
            before = (p / "probe-input" / (str(i) + ".candidate")).read_bytes()
            after = (p / "probe-output/reserialized" / (f"{i:02}.yaml")).read_bytes()
            a, b = fingerprint(before), fingerprint(after)
            record.update(original_graph=a, serialized_graph=b,
                          result="graph-equal" if a == b else "graph-different")
        except Exception as e:
            record["reason"] = type(e).__name__ + ": " + str(e)[:160]
        result.append(record)
    print(json.dumps(result, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
