import importlib.util
import pathlib
import tempfile
import unittest


ROOT = pathlib.Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("build_upm", ROOT / "Tools~/build_upm.py")
build_upm = importlib.util.module_from_spec(spec)
spec.loader.exec_module(build_upm)


class ReadmeLinks(unittest.TestCase):
    def test_links_to_excluded_files_fail(self):
        with tempfile.TemporaryDirectory(dir="D:/UnityProject/RunityTemp") as folder:
            root = pathlib.Path(folder)
            (root / "README.md").write_text("[документ](UX.md)", encoding="utf-8")
            with self.assertRaises(SystemExit):
                build_upm.validate_readme(root, {"README.md", "UX.md"}, {"README.md"})

    def test_github_links_and_local_anchors(self):
        with tempfile.TemporaryDirectory(dir="D:/UnityProject/RunityTemp") as folder:
            root = pathlib.Path(folder)
            (root / "README.md").write_text(
                "[документ](https://github.com/Zlat-Algo/Runity/blob/main/UX.md#раздел) "
                "[якорь](#раздел) [пакет](package.json)", encoding="utf-8")
            build_upm.validate_readme(root, {"README.md", "UX.md", "package.json"}, {"README.md", "package.json"})
            with self.assertRaises(SystemExit):
                build_upm.validate_readme(root, {"README.md", "package.json"}, {"README.md", "package.json"})

    def test_parent_paths_fail(self):
        with tempfile.TemporaryDirectory(dir="D:/UnityProject/RunityTemp") as folder:
            root = pathlib.Path(folder)
            (root / "README.md").write_text("[ссылка](../outside)", encoding="utf-8")
            with self.assertRaises(SystemExit):
                build_upm.validate_readme(root, set(), set())


if __name__ == "__main__":
    unittest.main()
