import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SHARED = ROOT / "Runtime/Scripts/Мамыпапы/RunityComponent.cs"
ATTRIBUTES = ROOT / "Runtime/Scripts/Данные/Атрибуты.cs"
POLICY = ROOT / "Runtime/Scripts/Мамыпапы/ПолитикаИнспектора.cs"


class Stage6BSharedContracts(unittest.TestCase):
    def test_minimum_is_guarded_by_explicit_edit(self):
        source = ATTRIBUTES.read_text(encoding="utf-8-sig")
        drawer = source.split("internal class АтрибутRunityDrawer", 1)[1]
        change = drawer.index("bool изменено = EditorGUI.EndChangeCheck()")
        guard = drawer.index("if (изменено && минимум != null)", change)
        write = drawer.index("внутри.floatValue = минимум.минимум", guard)
        self.assertLess(change, guard)
        self.assertLess(guard, write)

    def test_pair_edits_preserve_other_axis(self):
        source = SHARED.read_text(encoding="utf-8-sig")
        pair = source.split("protected bool2 СинхрополеСДвойнымBool", 1)[1].split(
            "TValue НарисоватьСОбязательностью", 1)[0]
        self.assertIn("Записать(propertyFirstInfo, к, x)", pair)
        self.assertIn("Записать(propertySecondInfo, к, y)", pair)
        self.assertNotIn("Set(component, value)", pair)

    def test_shared_plan_accounts_for_value_and_units(self):
        source = SHARED.read_text(encoding="utf-8-sig")
        policy = POLICY.read_text(encoding="utf-8-sig")
        self.assertIn("ПланСтроки(подпись, ширина, минимум + ширинаЕдиницы)", source)
        self.assertIn("ширина - колонка < минимумЗначения", policy)


if __name__ == "__main__":
    unittest.main()
