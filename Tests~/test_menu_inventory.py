import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'Tools~'))
import menu_inventory as menus


class MenuInventoryTests(unittest.TestCase):
    def test_literals(self):
        self.assertEqual(menus.literal('prefix + "Игрок"', {'prefix': 'GameObject/Runity/'}), 'GameObject/Runity/Игрок')
        self.assertIsNone(menus.literal('GetPath()', {}))
        self.assertIsNone(menus.literal('prefix + other', {'prefix': 'x'}))
        self.assertEqual(menus.literal('""', {}), '')

    def test_arguments(self):
        self.assertEqual(menus.arguments('"a,b", true, F(1, 2)'), ['"a,b"', 'true', 'F(1, 2)'])

    def test_guards(self):
        raw = '#if UNITY_EDITOR\n#if FEATURE\nx\n#else\ny\n#endif\n#endif'
        self.assertEqual(menus.guards(raw, raw.index('y')), ['#if UNITY_EDITOR', '#if FEATURE [#else]'])

    def test_source_inventory(self):
        root = Path(__file__).resolve().parents[1]
        items, dynamic, owners = menus.scan_file(root / 'Runtime/Scripts/Кнопочки/ИгрокиRunity.cs', root)
        item = next(x for x in items if x['method'] == 'П5')
        self.assertEqual(item['path'], 'GameObject/Runity/3D/Игрок/От первого лица/Великан')
        self.assertEqual(item['priority'], -793)
        self.assertTrue(item['implementation_evidence'])


if __name__ == '__main__':
    unittest.main()
