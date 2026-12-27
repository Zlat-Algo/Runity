"""Проверка регистрации команд Runity 1.13.4. Проверки Unity находятся в Stage018Editor."""
from pathlib import Path
import json
import re
import subprocess
import sys

root = Path(__file__).resolve().parents[1]
subprocess.run([sys.executable, str(root / "Tests~/Stage017SourceChecks.py")], check=True)
sources = "\n".join(p.read_text(encoding="utf-8-sig")
                    for folder in ("Runtime/Scripts", "Editor") for p in (root / folder).rglob("*.cs"))
assert re.search(r'\[MenuItem\("GameObject/Runity/3D/Персонажи/Манекен-мужчина", false, -?\d+\)\]', sources)
assert re.search(r'\[MenuItem\("GameObject/Runity/Интерфейс/Готовые интерфейсы/Экран загрузки", false, -?\d+\)\]', sources)
assert 'ПрименитьУпаковку' in (root / "Editor/РедакторКартинок.Сохранение.cs").read_text(encoding="utf-8-sig")
assert 'НарезкаАтласа.Импортировать' in (root / "Editor/АтласКартинок.cs").read_text(encoding="utf-8-sig")
version = json.loads((root / "package.json").read_text(encoding="utf-8-sig"))["version"]
assert tuple(map(int, version.split("."))) >= (1, 13, 4)
print("PASS: меню, версия и общий импорт спрайтов")
