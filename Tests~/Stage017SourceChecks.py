"""Static checks for the approved 1.27 menu hierarchy."""
import sys
from collections import Counter
from pathlib import Path

root = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root / "Tools~"))
from menu_127_target_check import check

expected, missing, registrations = check()
assert not missing, missing
paths = Counter(path for _, path, _ in registrations)
assert not [path for path, count in paths.items() if count > 1], "Duplicate menu registration"
assert "GameObject/Runity/Звук/Источник звука" in paths
assert "GameObject/Runity/Эффекты/Источник звука" not in paths
assert "Assets/Runity/Звук/Редактор звука" in paths
for suffix in ("Папка", "Скрипт", "Префаб", "Сцены/Сцена",
               "Материалы/Материал", "Игровые данные/Вещь", "Изображение"):
    assert f"Assets/Create/Runity/{suffix}" in paths, suffix
print(f"PASS: {len(expected)} approved leaves and standard Create routes")
