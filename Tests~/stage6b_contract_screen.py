"""Heuristic source screen; does not establish semantic or serialized compatibility."""
import collections
import re
import subprocess

BASE = "9709a615bca16c2b5802de7c81da803a98fdfea9"


def git(*args):
    return subprocess.check_output(["git", *args])


def main():
    paths = git("diff", "--name-only", "-z", BASE, "--", "Runtime/Scripts").decode().split("\0")
    paths = [p for p in paths if p.endswith(".cs")]
    patterns = {
        "public_protected": r"^\s*(?:public|protected)\s+[^\n{]+",
        "serialization": r"^\s*\[(?:SerializeField|SerializeReference|FormerlySerializedAs)[^\n]+",
        "event_ids": r'ВызватьИз\(this,\s*"([^"]+)"\)',
        "enums": r"\benum\s+\w+\s*(?::\s*\w+\s*)?\{[^}]*\}",
    }
    differences = collections.Counter()
    for path in paths:
        try:
            old = git("show", BASE + ":" + path).decode("utf-8-sig")
        except subprocess.CalledProcessError:
            continue
        with open(path, encoding="utf-8-sig") as file:
            new = file.read()
        for kind, pattern in patterns.items():
            def values(source):
                return collections.Counter(re.sub(r"\s+", " ", x.strip())
                                           for x in re.findall(pattern, source, re.M))
            a, b = values(old), values(new)
            if a != b:
                differences[kind] += 1
                print(kind, path, "removed", list((a-b).elements()), "added", list((b-a).elements()))
    print("Files", len(paths), "differences", dict(differences))


if __name__ == "__main__":
    main()
