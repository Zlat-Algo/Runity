import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / "Runtime/Scripts/Компоненты"


class AnimationAudioInspectorContracts(unittest.TestCase):
    def source(self, name):
        return (ROOT / (name + ".cs")).read_text(encoding="utf-8-sig").split("#if UNITY_EDITOR")[-1]

    def test_audio_preserves_spatial_blend(self):
        source = self.source("ИсточникЗвука")
        self.assertIn("источник.spatialBlend = новое", source)
        self.assertIn("Undo.RecordObjects", source)
        self.assertIn("Mathf.Approximately", source)

    def test_frame_summary_separates_rate_and_loop(self):
        source = self.source("ПроигрывательКадров")
        self.assertIn("кадровВСекунду", source)
        self.assertIn("Повтор из анимации", source)
        self.assertIn("Приостановить()", source)
        self.assertIn("Остановить()", source)

    def test_controller_and_bones(self):
        self.assertIn("В контроллере пока нет состояний", self.source("Аниматор"))
        source = self.source("КреплениеКГуманоиду")
        self.assertIn("if (именаКостей != null) return именаКостей", source)
        self.assertIn("Undo.SetTransformParent", source)


if __name__ == "__main__":
    unittest.main()
