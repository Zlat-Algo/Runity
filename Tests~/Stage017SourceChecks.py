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
assert hierarchy and all(n < 0 for p, n in hierarchy.items() if p not in {"GameObject/Runity/Найти компонент…", "GameObject/Runity/Редактировать анимацию"})
assert "GameObject/Runity/Эффекты/Источник звука" in hierarchy
assert "GameObject/Runity/Звук/Источник звука" not in hierarchy
for d in ("2D", "3D"):
    sub = sorted(set(n for p, n in hierarchy.items() if p.startswith(f"GameObject/Runity/{d}/")))
    assert sum(b-a >= 10 for a,b in zip(sub,sub[1:])) >= 2, (d, sub)
assert not any(p.startswith(("Assets/Runity/Создать/", "Assets/Runity/Действия/")) for p in paths)
groups = ("Изображения", "Анимация", "Звук", "Персонажи", "Настройки")
priorities = [min(int(n) for p, n in menus if p.startswith(f"Assets/Runity/{group}/")) for group in groups]
assert priorities == sorted(priorities), priorities
for suffix in ("Папка", "Скрипт", "Префаб", "Сцены/Сцена",
               "Материалы/Материал", "Игровые данные/Вещь", "Изображение"):
    assert f"Assets/Create/Runity/{suffix}" in paths, suffix
assert "Assets/Runity/Звук/Редактировать звук" in paths
assert "Assets/Runity/Звук/Открыть редактор звука" not in paths
assert "Runity/Диалоги/Собеседник" not in src
print(f"PASS: {len(hierarchy)} hierarchy paths; grouped Project commands; separators and no duplicates")
