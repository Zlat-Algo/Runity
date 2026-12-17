"""Source checks for editor safeguards. Unity execution is still required."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1] / "Runtime" / "Scripts"


def source(path):
    return (ROOT / path).read_text(encoding="utf-8-sig")


class EditorSafeguards(unittest.TestCase):
    def test_scene_creation(self):
        s = source("Кнопочки/SceneCreator.cs")
        self.assertIn("!EditorSceneManager.SaveScene", s)
        self.assertIn("string.IsNullOrEmpty(ошибка)", s)
        self.assertIn("AssetDatabase.DeleteAsset(temporaryPath)", s)
        self.assertIn("сохранена &&", s)

    def test_animation_preserves_importer(self):
        s = source("Кнопочки/АнимацияВКлип.cs")
        self.assertNotIn("SaveAndReimport", s)
        self.assertIn("анимация.пикселейНаЕдиницу", s)

    def test_audio_read_failure(self):
        s = source("Кнопочки/ОбрезкаЗвука.cs")
        self.assertIn("!звук.GetData", s)
        self.assertNotIn("импорт.SaveAndReimport", s)
        self.assertIn("FileMode.CreateNew", s)

    def test_model_readability_requires_separate_action(self):
        s = source("Кнопочки/СоветникОптимизации.cs")
        self.assertIn("!с.отдельно", s)
        self.assertIn("отдельно = true", s)

    def test_scene_setup_and_package_retry(self):
        s = source("Кнопочки/ОбновлениеПроекта.cs")
        self.assertIn("GetSceneManagerSetup", s)
        self.assertIn("RestoreSceneManagerSetup", s)
        s = source("Установщик/УстановщикЗависимостей.cs")
        self.assertIn("готовый.Error", s)
        self.assertIn("ПроверитьВручную", s)
        self.assertIn("Client.List(true, true)", s)

    def test_property_probe_requires_opt_in(self):
        s = source("Мамыпапы/RunityComponent.cs")
        self.assertLess(s.index("!Attribute.IsDefined"), s.index('new GameObject("Runity проба")'))


if __name__ == "__main__":
    unittest.main()
