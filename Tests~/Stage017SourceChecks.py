"""Static regression checks for Runity 1.13.3 menus. Does not replace Unity checks."""
import re
from collections import Counter
from pathlib import Path
root = Path(__file__).resolve().parents[1]
src = "\n".join(p.read_text(encoding="utf-8-sig")
                for folder in ("Runtime/Scripts", "Editor") for p in (root / folder).rglob("*.cs"))
menus = re.findall(r'\[MenuItem\("([^"]+)", false, (-?\d+)\)\]', src)
paths = Counter(p for p, _ in menus)
assert not [p for p, n in paths.items() if n > 1], "Duplicate menu registration"
hierarchy = {p: int(n) for p,n in menus if p.startswith("GameObject/Runity/")}
assert hierarchy and max(hierarchy.values()) < 0
assert "GameObject/Runity/Эффекты/Источник звука" in hierarchy
assert "GameObject/Runity/Звук/Источник звука" not in hierarchy
for d in ("2D", "3D"):
    sub = sorted(set(n for p, n in hierarchy.items() if p.startswith(f"GameObject/Runity/{d}/")))
    assert sum(b-a >= 10 for a,b in zip(sub,sub[1:])) >= 2, (d, sub)
assert not any(p.startswith(("Assets/Runity/Создать/", "Assets/Runity/Действия/")) for p in paths)
groups = ("Сцены", "Материалы", "Игровые данные", "Изображения", "Анимация", "Звук", "Персонажи", "Настройки")
priorities = [min(int(n) for p, n in menus if p.startswith(f"Assets/Runity/{group}/")) for group in groups]
last_priorities = [max(int(n) for p, n in menus if p.startswith(f"Assets/Runity/{group}/")) for group in groups]
assert priorities == sorted(priorities), priorities
assert priorities[3] - last_priorities[2] >= 10 and priorities[7] - last_priorities[6] >= 10, priorities
assert all(priorities[i + 1] - last_priorities[i] < 10 for i in (0, 1, 3, 4, 5)), priorities
for suffix in ("Создать папку", "Создать скрипт", "Создать префаб",
               "Сцены/Создать сцену", "Материалы/Создать материал",
               "Игровые данные/Создать вещь", "Изображения/Создать",
               "Звук/Открыть редактор звука", "Персонажи/Создать манекен"):
    assert f"Assets/Runity/{suffix}" in paths, suffix
assert any(p.startswith("Assets/Create/Runity/") for p in paths)
assert "Runity/Диалоги/Собеседник" not in src
print(f"PASS: {len(hierarchy)} hierarchy paths; grouped Project commands; separators and no duplicates")
