import importlib.util
from pathlib import Path
import unittest

spec = importlib.util.spec_from_file_location("contract_diff", Path(__file__).with_name("stage8_contract_diff.py"))
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)


class ContractDiffTests(unittest.TestCase):
    def test_literal_event_ids(self):
        self.assertEqual(module.event_lines("a.cs", 'x.ВызватьИз(this, "abc");'),
                         {"event-id|a.cs|abc"})
        self.assertEqual(module.event_lines("a.cs", 'x.ВызватьИз(this, variable);'), set())

    def test_removed_and_added(self):
        self.assertEqual(module.compare({"a", "b"}, {"b", "c"}),
                         {"removed": ["a"], "added": ["c"]})

    def test_whitespace(self):
        self.assertEqual(module.event_lines("a.cs", 'x.ВызватьИз(\n this, "ключ");'),
                         {"event-id|a.cs|ключ"})


if __name__ == "__main__":
    unittest.main()
