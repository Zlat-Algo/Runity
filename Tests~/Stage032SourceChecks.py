"""Проверки структуры интерфейса. Поведение проверяет Stage032Editor в Unity."""
from pathlib import Path
import subprocess
import sys

root = Path(__file__).resolve().parents[1]
subprocess.run([sys.executable, str(root / "Tests~/Stage021SourceChecks.py")], check=True)
editor = root / "Editor"
read = lambda name: (editor / name).read_text(encoding="utf-8-sig")
workspace = read("РедакторКартинок.Интерфейс.cs")
colors = read("РедакторКартинок.Цвета.cs")
preview = read("РедакторКартинок.Просмотр.cs")
timeline = read("РедакторКартинок.Шкала.cs")
canvas = read("РедакторКартинок.cs")
assert "EditorPrefs" in workspace and "ширинаИнструментов" in workspace
assert "ПалитраRunity" in colors and "ИзвлечьПалитру" in colors
assert "палитра.Count >= 16" not in colors
assert "предпросмотрИграет" in preview and "TextureWrapMode.Repeat" in preview
assert "ВидКадра(кадр)" in canvas
assert all(name in timeline for name in ("ПорядокПеремещения", "выбранныеЯчейки", "МенюЯчейки"))
assert (root / "Tests~/Stage032Visual.cs").is_file()
print("PASS: рабочее место, палитры, независимый просмотр и шкала")
