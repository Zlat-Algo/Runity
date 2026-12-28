import importlib.util
import unittest
from pathlib import Path

try:
    import yaml
except ImportError:
    yaml = None

if yaml:
    spec = importlib.util.spec_from_file_location(
        "compare_unity_yaml", Path(__file__).resolve().parents[1] /
        "Tools~/GitAudit/compare_unity_yaml.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)


@unittest.skipUnless(yaml, "PyYAML required")
class UnityYamlTests(unittest.TestCase):
    def test_structure(self):
        prefix = b"%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!74 &1\n"
        a = prefix + b"AnimationClip:\n  x: 1\n  y: [a, b]\n"
        b = prefix + b"AnimationClip:\n  y: [a, b]\n  x: 1\n"
        c = prefix + b"AnimationClip:\n  y: [b, a]\n  x: 1\n"
        self.assertEqual(module.fingerprint(a), module.fingerprint(b))
        self.assertNotEqual(module.fingerprint(a), module.fingerprint(c))

    def test_duplicate_keys_rejected(self):
        with self.assertRaises(ValueError):
            module.graph(b"%YAML 1.1\n--- !u!74 &1\nClip:\n  x: 1\n  x: 2\n")

    def test_alias_rejected(self):
        with self.assertRaises(ValueError):
            module.graph(b"%YAML 1.1\n--- !u!74 &1\nClip:\n  x: [*alias]\n")


if __name__ == "__main__":
    unittest.main()
