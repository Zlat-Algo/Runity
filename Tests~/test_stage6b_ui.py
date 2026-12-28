import pathlib
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[1]
COMP = ROOT / "Runtime/Scripts/Компоненты"


class Stage6BUI(unittest.TestCase):
    def test_preview_does_not_read_source(self):
        text = (COMP / "ВыводЗначения.cs").read_text(encoding="utf-8-sig")
        preview = text.split("static string Пример(", 1)[1].split("protected override void Отрисовать", 1)[0]
        self.assertNotIn(".Прочитать(", preview)
        self.assertNotIn("x.значение", preview)
        self.assertIn("37d / 100", preview)

    def test_optional_labels_preserve_existing(self):
        text = (COMP / "ВводТекста.cs").read_text(encoding="utf-8-sig")
        helper = text.split("internal static void СоздатьДляВыбранных", 1)[1].split("internal static Text Создать", 1)[0]
        self.assertIn("GetComponentInChildren<Text>(true)", helper)
        self.assertIn("GetComponentInChildren<TMPro.TMP_Text>(true)", helper)
        self.assertIn("Undo.CollapseUndoOperations", helper)
        for name in ("КнопкаИнтерфейса", "Галочка"):
            self.assertIn("СоздатьДляВыбранных", (COMP / (name + ".cs")).read_text(encoding="utf-8-sig"))

    def test_zero_zone_returns_before_application(self):
        text = (COMP / "ЗонаЗдоровья.cs").read_text(encoding="utf-8-sig")
        guard = text.split("if (изменение == 0)", 1)[1].split("foreach (Здоровье здоровье in внутри)", 1)[0]
        self.assertIn("таймеры.Clear()", guard)
        self.assertIn("return;", guard)

    def test_loading_copy_does_not_overwrite(self):
        text = (COMP / "ЭкранЗагрузки.cs").read_text(encoding="utf-8-sig")
        action = text.split('GUILayout.Button("Сохранить копию префаба', 1)[1]
        self.assertLess(action.index("LoadMainAssetAtPath"), action.index("SaveAsPrefabAsset"))
        self.assertIn("имяОбразца", action.split("SaveAsPrefabAsset", 1)[0])


if __name__ == "__main__":
    unittest.main()
