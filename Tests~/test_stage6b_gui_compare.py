import copy
import importlib.util
import unittest
from pathlib import Path

path = Path(__file__).resolve().parents[1] / "Tools~/Stage6BPerformance/compare_gui.py"
spec = importlib.util.spec_from_file_location("compare_gui", path)
gui = importlib.util.module_from_spec(spec)
spec.loader.exec_module(gui)


def capture(sha, duration=1, run=0):
    return {"runId": f"run-{run}", "commit": sha, "unityVersion": "6000.5.5f1",
            "platform": "WindowsEditor", "graphicsDevice": "GPU", "graphicsDeviceType": "D3D11",
            "theme": "dark", "timingMode": "long", "nativeWidth": True,
            "warmupSamples": 30, "requestedSamples": 300, "rows": [{"component": "Test", "state": "Expanded", "theme": "Dark", "width": 400,
                      "windowWidth": 420, "windowHeight": 700, "viewWidth": 400,
                      "pixelsPerPoint": 1, "nativeWidthVerified": True, "commit": sha,
                      "layoutSamples": 300, "repaintSamples": 300,
                      "layoutRawMs": [duration] * 300, "repaintRawMs": [duration] * 300,
                      "allocationSupported": False}]}


class GuiComparison(unittest.TestCase):
    def test_paired_statistics(self):
        report = gui.compare([capture("a", run=i) for i in range(3)], [capture("b", 1.2, i) for i in range(3)], "a", "b")
        delta = report["rows"][0]["layout"]["delta"]["p95MsBySeries"]
        self.assertAlmostEqual(delta["percent"], 20)
        self.assertIsNone(report["rows"][0]["layout"]["base"]["bytesPerEventBySeries"][0])

    def test_wrong_commit_and_missing_samples(self):
        doc = capture("a")
        with self.assertRaises(ValueError):
            gui.index_capture(doc, "b")
        doc["rows"][0]["layoutRawMs"].pop()
        with self.assertRaises(ValueError):
            gui.index_capture(doc, "a")

    def test_native_width_and_scale_required(self):
        doc = capture("a")
        doc["rows"][0]["nativeWidthVerified"] = False
        with self.assertRaises(ValueError):
            gui.index_capture(doc, "a")
        docs = [capture("b", run=i) for i in range(3)]
        docs[0]["rows"][0]["pixelsPerPoint"] = 1.25
        with self.assertRaises(ValueError):
            gui.compare([capture("a", run=i) for i in range(3)], docs, "a", "b")

    def test_missing_and_duplicate_rows(self):
        doc = capture("a")
        doc["rows"].append(copy.deepcopy(doc["rows"][0]))
        with self.assertRaises(ValueError):
            gui.index_capture(doc, "a")
        doc = capture("b")
        doc["rows"][0]["state"] = "Collapsed"
        with self.assertRaises(ValueError):
            gui.compare([capture("a", run=i) for i in range(3)], [dict(doc, runId=f"run-{i}") for i in range(3)], "a", "b")

    def test_invalid_times(self):
        for value in (0, -1, float("nan"), float("inf")):
            doc = capture("a")
            doc["rows"][0]["repaintRawMs"][0] = value
            with self.assertRaises(ValueError):
                gui.index_capture(doc, "a")


if __name__ == "__main__":
    unittest.main()
