import importlib.util
import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("inspector_inventory", ROOT / "Tools~" / "inspector_inventory.py")
inspector = importlib.util.module_from_spec(spec)
spec.loader.exec_module(inspector)


class InspectorInventoryTests(unittest.TestCase):
    def test_balanced_delimiters(self):
        self.assertEqual(inspector.end_pair("(a(b)c)", 0), 6)
        self.assertEqual(inspector.end_pair("{a{b}c}", 0, "{", "}"), 6)

    def test_evidence_is_linked_to_component_sources(self):
        folder = ROOT / "Tools~" / "Inventory127"
        components = json.loads((folder / "components.json").read_text(encoding="utf-8-sig"))["components"]
        evidence = json.loads((folder / "inspector.json").read_text(encoding="utf-8-sig"))["components"]
        self.assertEqual({(c["source"], c["name"]) for c in components},
                         {(c["source"], c["type"]) for c in evidence})
        body = next(c for c in evidence if c["type"] == "ФизическоеТело")
        self.assertTrue(any(e["editor"] == "ФизическоеТелоEditor" for e in body["editors"]))
        calls = [call for e in body["editors"] for m in e["methods"] for call in m["calls"]]
        self.assertTrue(any(c["label"] == "Масса (кг)" and c["enclosing_conditions"] for c in calls))
        self.assertTrue(any(n["member"] == "масса" for n in body["inspector_policy"]["labels"]))


if __name__ == "__main__":
    unittest.main()
