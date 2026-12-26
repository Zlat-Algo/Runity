import importlib.util
import unittest
from pathlib import Path

path = Path(__file__).resolve().parents[1] / 'Tools~' / 'component_inventory.py'
spec = importlib.util.spec_from_file_location('component_inventory', path)
inventory = importlib.util.module_from_spec(spec)
spec.loader.exec_module(inventory)


class InventoryTests(unittest.TestCase):
    def test_mask_preserves_offsets_and_ignores_fake_declarations(self):
        source = '/* class Fake {} */\npublic class Real { string x = "{ class Other {} }"; }'
        masked = inventory.mask(source)
        self.assertEqual(len(source), len(masked))
        self.assertEqual([m.group(1) for m in inventory.CLASS.finditer(masked)], ['Real'])
        start = masked.index('{')
        self.assertEqual(inventory.close_brace(masked, start), masked.rindex('}'))

    def test_member_kinds_and_metadata(self):
        source = '    /// <summary>Описание</summary>\n    [Подсказка("Текст")]\n    public int число = 3;\n'
        masked = inventory.mask(source)
        member = inventory.MEMBER.search(masked)
        self.assertEqual(member.group('name'), 'число')
        self.assertEqual(member.group('type'), 'int')
        self.assertEqual(inventory.preceding_metadata(source, member.start()),
                         ['/// <summary>Описание</summary>', '[Подсказка("Текст")]'])

    def test_event_and_method(self):
        source = 'public event Action Changed;\npublic virtual void Run(int x) {}'
        members = list(inventory.MEMBER.finditer(source))
        self.assertEqual([m.group('name') for m in members], ['Changed', 'Run'])
        self.assertIn('event', members[0].group('modifiers'))


if __name__ == '__main__':
    unittest.main()
