"""Switch the isolated full-project probe and summarize captured evidence."""
import argparse
import hashlib
import json
from pathlib import Path
from sync_transaction import checked


def sha(data):
    return hashlib.sha256(data).hexdigest()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--project", required=True, type=Path)
    parser.add_argument("--switch", action="store_true")
    args = parser.parse_args()
    p = args.project.resolve()
    if p.name != "GitAuditFull127" or "RunityTemp" not in p.parts:
        raise ValueError("Expected isolated GitAuditFull127")
    manifest = json.loads((p / "probe-input/manifest.json").read_text(encoding="utf-8"))
    if args.switch:
        if not (p / "probe-output/baseline/status.tsv").is_file():
            raise ValueError("Baseline capture missing")
        if (p / "probe-phase.txt").read_text(encoding="utf-8").strip() != "baseline":
            raise ValueError("Already switched")
        for i, row in enumerate(manifest):
            dest = checked(p, row["path"])
            meta = checked(p, row["path"] + ".meta")
            if (dest.read_bytes() != (p / "probe-input" / (str(i) + ".baseline")).read_bytes()
                    or meta.read_bytes() != (p / "probe-input" / (str(i) + ".baseline.meta")).read_bytes()):
                raise ValueError("Baseline changed during import: " + row["path"])
        for i, row in enumerate(manifest):
            dest = checked(p, row["path"])
            dest.write_bytes((p / "probe-input" / (str(i) + ".candidate")).read_bytes())
            Path(str(dest) + ".meta").write_bytes((p / "probe-input" / (str(i) + ".candidate.meta")).read_bytes())
        (p / "probe-phase.txt").write_text("candidate", encoding="utf-8")
        return
    statuses = {}
    for phase in ("baseline", "candidate"):
        lines = (p / ("probe-output/" + phase + "/status.tsv")).read_text(encoding="utf-8-sig").splitlines()
        statuses[phase] = {int(i): (path, status) for i, path, status in (l.split("\t", 2) for l in lines)}
    results = []
    for i, row in enumerate(manifest):
        captures = {}
        for phase in ("baseline", "candidate"):
            path, status = statuses[phase][i]
            if path != row["path"]:
                raise ValueError("Status path mismatch")
            data = (p / ("probe-output/" + phase) / (f"{i:02}.txt")).read_bytes()
            captures[phase] = {"status": status, "sha256": sha(data), "lines": len(data.splitlines())}
        a, b = captures["baseline"], captures["candidate"]
        result = ("inconclusive" if a["status"] != "captured" or b["status"] != "captured"
                  else "capture-equal" if a["sha256"] == b["sha256"] else "capture-different")
        results.append(dict(row, result=result, observed_capture_equal=a["sha256"] == b["sha256"], captures=captures))
    print(json.dumps(results, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
