"""Проверка регистрации команд Runity 1.13.4. Проверки Unity находятся в Stage018Editor."""
from pathlib import Path
import re
import subprocess
import sys

root = Path(__file__).resolve().parents[1]
subprocess.run([sys.executable, str(root / "Tests~/Stage017SourceChecks.py")], check=True)
sources = "\n".join(p.read_text(encoding="utf-8-sig")
                    for folder in ("Runtime/Scripts", "Editor") for p in (root / folder).rglob("*.cs"))
assert re.search(r'\[MenuItem\("GameObject/Runity/3D/Персонажи/Манекен-мужчина", false, -400\)\]', sources)
assert re.search(r'\[MenuItem\("GameObject/Runity/Интерфейс/Основа/Экран загрузки", false, -330\)\]', sources)
assert 'НарезкаАтласа.Импортировать' in (root / "Editor/РедакторКартинок.Сохранение.cs").read_text(encoding="utf-8-sig")
assert 'НарезкаАтласа.Импортировать' in (root / "Editor/АтласКартинок.cs").read_text(encoding="utf-8-sig")
assert re.search(r'"version": "1\.13\.(?:[4-9]|[1-9][0-9]+)"', (root / "package.json").read_text(encoding="utf-8-sig"))
print("PASS: меню, версия и общий импорт спрайтов")
