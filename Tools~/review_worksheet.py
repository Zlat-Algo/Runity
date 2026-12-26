"""Build a source-based review worksheet. Empty decisions require human review."""
import csv
import json
from pathlib import Path
import re

root = Path(__file__).resolve().parent / "Inventory127"
data = json.loads((root / "components.json").read_text(encoding="utf-8-sig"))
with (root / "review.csv").open("w", encoding="utf-8-sig", newline="") as f:
    writer = csv.writer(f)
    writer.writerow(["component", "member", "kind", "type", "source", "line", "description", "declared_initializer", "name_review", "description_review", "frequency_evidence", "inspector_position", "default_review", "missing_capabilities", "duplication", "presentation", "status"])
    for c in data["components"]:
        for m in c["members"]:
            if "public" not in m.get("modifiers", []):
                continue
            meta = "\n".join(m.get("metadata", []))
            desc = " ".join(re.sub(r"^\s*///\s?", "", line).strip() for line in meta.splitlines() if line.strip().startswith("///"))
            desc = re.sub(r"<[^>]+>", "", desc).strip()
            init = re.search(r"(?<![=>])=(?![=>])\s*([^;]+)", m.get("declaration", ""))
            writer.writerow([c["name"], m["name"], m["kind"], m["type"], c["source"], m["line"], desc,
                init.group(1).strip() if init else "", "проверить в контексте", "есть текст XML" if desc else "проверить описание",
                "нет данных", "проверить Inspector", "проверить сценарий создания", "проверить сценарии",
                "проверить пересечения", "проверить сценарий", "автоматическая выборка, требует оценки"])
