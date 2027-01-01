"""Compare Roslyn component inventories without line numbers or implementation bodies."""
import argparse
import json
from pathlib import Path


def load(path):
    data = json.loads(Path(path).read_text(encoding="utf-8-sig"))
    result = {}
    for component in data["components"]:
        members = set()
        for m in component["members"]:
            if m["surface"] == "implementation":
                continue
            params = ",".join(p["type"] + " " + " ".join(p["modifiers"]) for p in (m.get("parameters") or []))
            members.add("|".join((m["declaredIn"], m["kind"], m["name"], m.get("type") or "", params,
                                  m["surface"], ",".join(m["modifiers"]), m.get("accessors") or "",
                                  m["eventAction"], m["eventSource"])))
        result[component["fullName"]] = members
    return result


def compare(a, b):
    common = a.keys() & b.keys()
    return {
        "scope": "Public and serialized member signatures, inherited included; source lines and bodies excluded",
        "typesAdded": sorted(b.keys() - a.keys()),
        "typesRemoved": sorted(a.keys() - b.keys()),
        "members": {k: {"added": sorted(b[k] - a[k]), "removed": sorted(a[k] - b[k])}
                    for k in sorted(common) if a[k] != b[k]},
    }


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("baseline")
    parser.add_argument("candidate")
    parser.add_argument("output")
    args = parser.parse_args()
    result = compare(load(args.baseline), load(args.candidate))
    Path(args.output).write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
