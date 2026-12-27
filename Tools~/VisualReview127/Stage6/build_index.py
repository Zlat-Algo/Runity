"""Index Unity capture manifests. Usage: python build_index.py Dark/capture.json Light/capture.json"""
import json
import sys
from pathlib import Path
from urllib.parse import quote

ROOT = Path(__file__).resolve().parent
BASELINE = ROOT.parent


def link(path, label):
    return f"[{label}]({quote(path.as_posix(), safe='/.-_')})"


def main():
    lines = ["# Этап 6 — визуальные материалы", "",
             "Unity 6000.5.5f1, Windows. PNG получены из RenderTexture при отрисовке зарегистрированного Inspector "
             "на демонстрационных объектах. Это вспомогательный захват. Ширина означает выделенную область GUILayout "
             "в окне Unity шириной 800, а не ширину нативной панели Inspector. Высота области 700 точек, при 125% кадр имеет 875 px. "
             "Состояния вне показанных кадров и интерактивные меню требуют отдельной проверки. "
             "Ссылки базы подбираются по имени и ширине, совпадение данных и состояния не подтверждено.", "",
             "| Компонент | Состояние | Область | Тема | Масштаб, px/point | SHA | PNG | Кандидат базы |",
             "|---|---|---:|---|---:|---|---|---|"]
    baseline = {}
    for path in BASELINE.rglob("*.png"):
        if ROOT in path.parents:
            continue
        baseline.setdefault(path.name, path)
    for manifest in sys.argv[1:]:
        path = ROOT / manifest
        for row in json.loads(path.read_text(encoding="utf-8-sig"))["rows"]:
            filename = row.get("file")
            capture = link((path.parent / filename).relative_to(ROOT), "PNG") if filename else row.get("error", "нет снимка")
            name = row["component"]
            original = baseline.get(f"{name}-{row['width']}-main-dark.png")
            previous = link(Path("..") / original.relative_to(BASELINE), "база") if original else "нет кадра с таким именем"
            lines.append(f"| {name} | {row['state']} | {row['width']} | {row['theme']} | "
                         f"{row.get('pixelsPerPoint', 0):g} | `{row['commit']}` | {capture} | {previous} |")
    (ROOT / "INDEX.md").write_text("\n".join(lines) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
