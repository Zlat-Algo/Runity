"""Compare independent Unity GUI capture series. Invalid or incomplete evidence fails closed."""
import argparse
import json
import math
import statistics
from pathlib import Path


def percentile(values, fraction):
    ordered = sorted(values)
    return ordered[max(0, math.ceil(len(ordered) * fraction) - 1)]


def index_capture(document, sha, samples=300):
    for field in ("runId", "unityVersion", "platform", "graphicsDevice", "graphicsDeviceType", "theme"):
        if not document.get(field):
            raise ValueError(f"Missing capture metadata: {field}")
    if document.get("commit") != sha or document.get("timingMode") != "long":
        raise ValueError("Wrong capture commit or timing mode")
    if not document.get("nativeWidth") or document.get("warmupSamples", 0) < 30:
        raise ValueError("Native width and warmup are required")
    if document.get("requestedSamples", 0) < samples:
        raise ValueError("Insufficient requested samples")
    rows = document.get("rows")
    if not isinstance(rows, list) or not rows:
        raise ValueError("Empty capture")
    result = {}
    for row in rows:
        if row.get("error"):
            raise ValueError(f"Capture error: {row.get('component')}: {row['error']}")
        if row.get("commit") != sha:
            raise ValueError(f"Unexpected commit for {row.get('component')}")
        key = tuple(row.get(k) for k in ("component", "state", "theme", "width"))
        if any(v is None for v in key) or key in result:
            raise ValueError(f"Missing or duplicate row {key}")
        if not row.get("nativeWidthVerified"):
            raise ValueError(f"Native width not verified: {key}")
        if abs(row.get("viewWidth", 0) - row["width"]) > 2 or row.get("windowWidth", 0) <= 0:
            raise ValueError(f"Invalid width: {key}")
        for event in ("layout", "repaint"):
            raw = row.get(event + "RawMs") or []
            if len(raw) < samples or row.get(event + "Samples") != len(raw):
                raise ValueError(f"Insufficient {event} samples: {key}")
            if any(not isinstance(x, (int, float)) or not math.isfinite(x) or x <= 0 for x in raw):
                raise ValueError(f"Invalid {event} samples: {key}")
        result[key] = row
    return result


def compare(bases, candidates, base_sha, candidate_sha, samples=300, series=3):
    if len(bases) < series or len(candidates) < series or len(bases) != len(candidates):
        raise ValueError(f"Provide at least {series} matched independent series")
    documents = bases + candidates
    base_ids = [d.get("runId") for d in bases]
    candidate_ids = [d.get("runId") for d in candidates]
    if len(set(base_ids)) != len(base_ids) or len(set(candidate_ids)) != len(candidate_ids):
        raise ValueError("Run IDs must be unique within each side")
    if set(base_ids) != set(candidate_ids):
        raise ValueError("Base and candidate run IDs must be paired")
    for field in ("unityVersion", "platform", "graphicsDevice", "graphicsDeviceType", "theme",
                  "warmupSamples", "requestedSamples"):
        if len({d.get(field) for d in documents}) != 1:
            raise ValueError(f"Unmatched capture metadata: {field}")
    groups = [index_capture(d, base_sha, samples) for d in bases]
    groups += [index_capture(d, candidate_sha, samples) for d in candidates]
    keys = set(groups[0])
    if any(set(g) != keys for g in groups):
        raise ValueError("Capture keys differ across series")
    output = []
    for key in sorted(keys):
        rows = [g[key] for g in groups]
        for field in ("viewWidth", "windowWidth", "windowHeight", "pixelsPerPoint"):
            values = [r.get(field, 0) for r in rows]
            tolerance = 0.01 if field == "pixelsPerPoint" else 2
            if min(values) <= 0 or max(values) - min(values) > tolerance:
                raise ValueError(f"Unmatched {field}: {key}: {values}")
        entry = dict(zip(("component", "state", "theme", "width"), key))
        for event in ("layout", "repaint"):
            metrics = {}
            for name, subset in (("base", rows[:len(bases)]), ("candidate", rows[len(bases):])):
                raw = [r[event + "RawMs"] for r in subset]
                medians = [statistics.median(v) for v in raw]
                p95 = [percentile(v, .95) for v in raw]
                gc = [r.get(event + "Bytes", -1) if r.get("allocationSupported") else None for r in subset]
                metrics[name] = {"medianMsBySeries": medians, "p95MsBySeries": p95,
                                 "bytesPerEventBySeries": gc}
            delta = {}
            for metric in ("medianMsBySeries", "p95MsBySeries"):
                a = statistics.median(metrics["base"][metric])
                b = statistics.median(metrics["candidate"][metric])
                delta[metric] = {"absoluteMs": b-a, "percent": (b/a-1)*100 if a > 0 else None}
            entry[event] = {**metrics, "delta": delta}
        output.append(entry)
    return {"baseSha": base_sha, "candidateSha": candidate_sha,
            "seriesPerSide": len(bases), "minimumSamples": samples, "rows": output}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base", action="append", required=True, type=Path)
    parser.add_argument("--candidate", action="append", required=True, type=Path)
    parser.add_argument("--base-sha", required=True)
    parser.add_argument("--candidate-sha", required=True)
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    try:
        read = lambda paths: [json.loads(p.read_text(encoding="utf-8-sig")) for p in paths]
        report = compare(read(args.base), read(args.candidate), args.base_sha, args.candidate_sha)
        args.out.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    except (ValueError, KeyError, OSError, TypeError) as error:
        parser.exit(1, f"Comparison rejected: {error}\n")


if __name__ == "__main__":
    main()
