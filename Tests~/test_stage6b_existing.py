import pathlib
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[1]
COMP = ROOT / "Runtime/Scripts/Компоненты"


class ExistingContracts(unittest.TestCase):
    def test_light_context(self):
        s = (COMP / "Свет.cs").read_text(encoding="utf-8-sig")
        self.assertIn("x.тип != ТипСвета.Направленный", s)
        self.assertIn("x.тип == ТипСвета.Конус", s)
        self.assertIn("Дальность (м)", s)

    def test_pickup_identity(self):
        s = (COMP / "Подбираемое.cs").read_text(encoding="utf-8-sig")
        self.assertIn("ВещьDrawer.Выбрать", s)
        self.assertIn("x.вещь == null", s)
        self.assertIn("инвентарь.Добавить(вещь, количество)", s)
        self.assertIn("инвентарь.Добавить(название, количество)", s)

    def test_gate_is_owned_by_track(self):
        s = (COMP / "Трасса.cs").read_text(encoding="utf-8-sig")
        gate = s.split("internal class ВоротаТрассы", 1)[1].split("#if UNITY_EDITOR", 1)[0]
        self.assertIn("internal Трасса трасса", gate)
        self.assertIn("трасса.Проехал", gate)
        self.assertNotIn("CustomEditor(typeof(ВоротаТрассы", s)


if __name__ == "__main__":
    unittest.main()
