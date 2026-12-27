import csv
import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class Stage6Matrix(unittest.TestCase):
    def test_inventory_coverage(self):
        inventory = json.loads((ROOT / "Tools~/Inventory127/components.json").read_text(encoding="utf-8"))
        with (ROOT / "Tools~/STAGE6_DECISIONS.csv").open(encoding="utf-8-sig", newline="") as stream:
            rows = list(csv.DictReader(stream))
        names = [row["тип"] for row in rows]
        self.assertEqual(len(names), 155)
        self.assertEqual(len(names), len(set(names)))
        self.assertEqual(set(names), {c["name"] for c in inventory["components"]})
        for row in rows:
            self.assertIn(row["статус"], {"реализовано", "сохранено", "отложено", "блокер"})
            self.assertTrue(row["решение"])
            source = row["исходник"].rsplit(":", 1)[0]
            self.assertTrue((ROOT / source).is_file(), source)


if __name__ == "__main__":
    unittest.main()
