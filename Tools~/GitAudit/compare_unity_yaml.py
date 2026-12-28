"""Compare Unity YAML object graphs without dropping fields or object IDs.

Requires PyYAML. Structural equality is evidence only, never automatic approval.
"""
import argparse
import hashlib
import json
import re
from pathlib import Path

import yaml

HEADER = re.compile(r"(?m)^--- !u!(\d+) &(-?\d+)( stripped)?[ \t]*$")


class StrictLoader(getattr(yaml, "CBaseLoader", yaml.BaseLoader)):
    def construct_mapping(self, node, deep=False):
        result = {}
        for key_node, value_node in node.value:
            key = self.construct_object(key_node, deep=True)
            if not isinstance(key, str) or key in result:
                raise ValueError("Non-scalar or duplicate mapping key")
            result[key] = self.construct_object(value_node, deep=True)
        return result


def graph(data):
    text = data.decode("utf-8-sig").replace("\r\n", "\n")
    if not text.startswith("%YAML"):
        raise ValueError("Not Unity YAML")
    matches = list(HEADER.finditer(text))
    if not matches:
        raise ValueError("No Unity object headers")
    preamble = text[:matches[0].start()].strip().splitlines()
    if any(not (line.startswith("%YAML ") or line.startswith("%TAG !u! "))
           for line in preamble):
        raise ValueError("Unexpected preamble")
    objects = []
    ids = set()
    for i, match in enumerate(matches):
        class_id, local_id, stripped = match.groups()
        if local_id in ids:
            raise ValueError("Duplicate local ID")
        ids.add(local_id)
        body = text[match.end():matches[i + 1].start() if i + 1 < len(matches) else len(text)]
        # Reject explicit YAML tags, anchors and aliases conservatively.
        if re.search(r"(?:^|[\s\[{,])[&*!][^\s,}\]]+", body):
            raise ValueError("Unexpected YAML reference or tag")
        value = yaml.load(body, Loader=StrictLoader)
        objects.append([class_id, local_id, bool(stripped), value])
    return objects


def fingerprint(data):
    canonical = json.dumps(graph(data), sort_keys=True, ensure_ascii=False,
                           separators=(",", ":")).encode("utf-8")
    return hashlib.sha256(canonical).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--probe", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    rows = json.loads((args.probe / "comparison.json").read_text(encoding="utf-8"))
    result = []
    for row in rows:
        path = row["path"]
        record = {"path": path, "result": "inconclusive"}
        try:
            if row["baseline"][1][0] != "ok" or row["candidate"][1][0] != "ok":
                raise ValueError("Import or GUID check incomplete")
            if not row["candidate_roundtrip_equal"]:
                raise ValueError("Candidate roundtrip changed")
            left = (args.probe / path).read_bytes()
            right = (args.probe / "candidate-project" / path).read_bytes()
            a = fingerprint(left)
            b = a if left.replace(b"\r\n", b"\n") == right.replace(b"\r\n", b"\n") else fingerprint(right)
            record.update(baseline=a, candidate=b,
                          result="structure-equal" if a == b else "structure-different")
        except (ValueError, UnicodeError, yaml.YAMLError, OSError, TypeError) as error:
            record["reason"] = str(error)
        result.append(record)
    with args.output.open("x", encoding="utf-8") as stream:
        json.dump(result, stream, ensure_ascii=False, indent=2)


if __name__ == "__main__":
    main()
