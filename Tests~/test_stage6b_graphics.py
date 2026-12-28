import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
COMPONENTS = ROOT / "Runtime/Scripts/Компоненты"


def editor(name):
    return (COMPONENTS / (name + ".cs")).read_text(encoding="utf-8-sig").split("#if UNITY_EDITOR")[-1]


class GraphicsInspectorContracts(unittest.TestCase):
    def test_camera_does_not_create_urp_data_on_read(self):
        source = editor("Камера")
        self.assertNotIn(".GetUniversalAdditionalCameraData()", source)
        self.assertIn("Undo.AddComponent<UniversalAdditionalCameraData>", source)
        self.assertIn("Undo.RecordObjects", source)

    def test_fog_records_scene_settings(self):
        source = editor("Туман")
        self.assertIn("Undo.RecordObject(настройки", source)
        self.assertIn("EditorGUI.EndChangeCheck()", source)
        self.assertIn("MarkSceneDirty", source)

    def test_renderer_checks_are_cached_and_read_only(self):
        source = editor("Свет2D")
        self.assertIn("m_DefaultRendererIndex", source)
        self.assertIn("m_RendererIndex", source)
        self.assertIn("следующаяПроверка", source)
        self.assertNotIn("AddComponent", source)
        self.assertIn("ЕстьОтсечение", editor("СкрытиеЗаПрепятствиями"))


if __name__ == "__main__":
    unittest.main()
