"""Проверки структуры этапа 021. Поведение проверяет Stage021Editor в Unity."""
from pathlib import Path
import re
import subprocess
import sys

root = Path(__file__).resolve().parents[1]
subprocess.run([sys.executable, str(root / "Tests~/Stage020SourceChecks.py")], check=True)
editor = root / "Editor"
read = lambda path: path.read_text(encoding="utf-8-sig")
png = read(editor / "ДанныеPNG.cs")
storage = read(editor / "РедакторКартинок.Хранение.cs")
save = read(editor / "РедакторКартинок.Сохранение.cs")
legacy = read(editor / "РедакторКартинок.Проект.cs")
ui = read(editor / "РедакторКартинок.Интерфейс.cs")
modes = read(editor / "РедакторКартинок.Режимы.cs")
animation = read(root / "Runtime/Scripts/Компоненты/КадроваяАнимация.cs")
assert '"ruNi"' in png and "CRC" in png.upper()
assert "отпечаток" in storage and "Упаковать" in storage
assert "ЗаписатьИзображение" in save and "ЗаписатьАнимацию" in save
assert "WriteAllText" not in legacy and "WriteAllText" not in save
assert ".runityimage.json" in legacy and ".frames.json" in legacy
assert "НормалиИзВысот" in modes and "Модуль" in modes
assert "ДлительностьКадра" in animation
assert "ЗаписатьНативную" in read(editor / "РедакторКартинок.Нативные.cs")
names = re.findall(r'=> "([^"]+)"', ui.split("void ВерхняяПанель")[0])
assert names and all((editor / "ImageEditorIcons" / (name + ".png")).is_file() for name in names)
assert all((editor / "ImageEditorIcons" / (name + ".png.meta")).is_file() for name in names)
assert all((editor / "ImageEditorIcons" / ("d_" + name + ".png")).is_file() for name in names)
assert '"версия":' not in read(root / "package.json")
assert '"version": "1.13.8"' in read(root / "package.json")
print("PASS: PNG, хранение, миграция, режимы, иконки и длительности")
