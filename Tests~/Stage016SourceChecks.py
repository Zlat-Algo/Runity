"""Static regression checks for Runity 1.13.2 menus. Does not replace Unity checks."""
import re
from collections import Counter
from pathlib import Path
root = Path(__file__).resolve().parents[1]
src = "\n".join(p.read_text(encoding="utf-8-sig") for p in (root / "Runtime/Scripts").rglob("*.cs"))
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
for p,n in menus:
    if p.startswith("Assets/Create/Runity/"):
        suffix = p.removeprefix("Assets/Create/Runity/")
        suffix = {"Анимация/Кадровая анимация":"Кадровая анимация",
                  "Интерфейс/Экран загрузки":"Экран загрузки"}.get(suffix, suffix)
        assert f"Assets/Runity/Создать/{suffix}" in paths, p
assert "Runity/Диалоги/Собеседник" not in src
print(f"PASS: {len(hierarchy)} hierarchy paths; direct aliases for all Create/Runity entries; separators and no duplicates")
