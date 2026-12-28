"""Compare paired Unity Layout/Repaint measurements from visual capture manifests."""
import csv
import json
from pathlib import Path

root = Path(__file__).resolve().parent / "Stage6BPerformance"
def load(name):
    rows = json.loads((root / name).read_text(encoding="utf-8-sig"))["rows"]
    return {(r["component"], r["width"], r["theme"]): r for r in rows}

before, after = load("BeforeLayout.json"), load("AfterLayout.json")
assert before.keys() == after.keys()
with (root / "LayoutRepaint.csv").open("w", encoding="utf-8", newline="") as f:
    fields = ["type", "width", "theme", "event", "beforeSamples", "afterSamples",
              "beforeMedianMs", "afterMedianMs", "beforeP95Ms", "afterP95Ms",
              "beforeBytes", "afterBytes"]
    writer = csv.DictWriter(f, fieldnames=fields, lineterminator="\n")
    writer.writeheader()
    for key in sorted(before):
        b, a = before[key], after[key]
        for event in ("layout", "repaint"):
            assert b[event + "Samples"] == a[event + "Samples"] == 30
            writer.writerow(dict(zip(fields, (*key, event, b[event + "Samples"], a[event + "Samples"],
                b[event + "MedianMs"], a[event + "MedianMs"], b[event + "P95Ms"], a[event + "P95Ms"],
                b[event + "Bytes"], a[event + "Bytes"]))))
