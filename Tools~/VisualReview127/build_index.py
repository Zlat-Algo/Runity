"""Build the review index from Unity capture manifests, preserving missing cases."""
import json
from pathlib import Path
from urllib.parse import quote

ROOT = Path(__file__).resolve().parent
INVENTORY = ROOT.parent / "Inventory127/components.json"


def main():
    inventory = json.loads(INVENTORY.read_text(encoding="utf8"))["components"]
    service = {"ComponentKiller": "Удаляет связанную пару компонентов",
               "ЗагрузкаИгры": "Внутреннее состояние загрузки",
               "ВоротаТрассы": "Внутренний элемент трассы",
               "ВладельческаяСинхронизация": "Служебная сетевая синхронизация",
               "СетевойМост": "Связь с сетевой подсистемой",
               "СторожСохранений": "Служебное сохранение"}
    lines = ["# Материалы визуальной оценки Runity 1.27", "",
             "Снимки созданы Unity из зарегистрированных Inspector. Состояние, тема,",
             "ширина и масштаб записываются во время захвата. Независимая оценка ожидается.",
             "", "Исходники пакета в монорепозитории проверялись на `5e0020c`.",
             "Соответствующий снимок с корнем пакета в GitHub —",
             "`f1fca90cc50abf0a97743c2ded2671d39a57764e`.",
             "Исходная точка `a6509ee` соответствует снимку",
             "`83d746c33395095f20d9918b7b484c73751136e6`.",
             "", "[Запрос независимой оценки](REVIEW_PROMPT.md) · [Методика](README.md) · [Каталог событий](EVENT_CATALOG.md) · [Подробный каталог](EVENT_CATALOG_DETAILS.md)", "",
             "## Раскрытые нативные меню", "",
             "Исходные снимки окна сохранены в JPEG. PNG рядом получены без изменения",
             "размеров из JPEG, поэтому не являются исходными PNG захвата.", ""]
    for name in ("GameObject", "Component", "Assets", "Context", "Top", "Component-Characters"):
        if (ROOT / "Menus" / (name + ".png")).is_file():
            lines.append(f"- [{name}](Menus/{name}.png) · [исходный JPEG](Menus/{name}.jpg)")
    lines += ["", "В нативном Component/Runity первая группа — «Анимация», затем",
              "«Бой и здоровье» и «Персонажи». Целевое дерево начинается с «Движение».",
              "Нативный AddComponentMenu определяет группировку Unity; заданные приоритеты",
              "не обеспечили целевой порядок корневых групп. Снимок показывает фактические разделители.", ""]
    covered = set()
    for folder in ("After", "Supplement", "AfterLight", "After125", "Before"):
        manifest = ROOT / folder / "capture.json"
        if not manifest.exists():
            continue
        rows = json.loads(manifest.read_text(encoding="utf8"))["rows"]
        titles = {"After": "После", "Supplement": "Связанные данные после",
                  "AfterLight": "Светлая тема", "After125": "Масштаб 125%",
                  "Before": "До"}
        lines += ["## " + titles[folder], "",
                  "| Компонент | Состояние | Ширина | Тема | Масштаб | Коммит | Снимок / причина |",
                  "|---|---|---:|---|---:|---|---|"]
        for r in rows:
            name = r["component"]
            if folder == "After":
                covered.add(name)
            file = r.get("file")
            reasons = {"Коллайдер2D": "Базовый класс требует абстрактный Collider2D. См. конкретные коллайдеры 2D.",
                       "Коллайдер3D": "Базовый класс требует абстрактный Collider. См. конкретные коллайдеры 3D.",
                       "ComponentKiller": "Служебный компонент удаления связанной пары."}
            link = ("[PNG](" + quote(folder + "/" + file, safe="/") + ")"
                    if file and (ROOT / folder / file).is_file()
                    else (reasons.get(name) or r.get("error") or "Снимок отсутствует").splitlines()[0].replace("|", "/"))
            if name in service:
                link += " · служебный, скрыт из Add Component. " + service[name]
            scale = round(r.get("pixelsPerPoint", 1) * 100)
            width = r.get("viewWidth") or r["width"]
            lines.append(f"| {name} | {r['state']} | {width:g} | {r['theme']} | {scale}% | `{r['commit'][:12]}` | {link} |")
        lines.append("")
    missing = [c for c in inventory if c["name"] not in covered]
    if missing:
        lines += ["## Компоненты без итогового снимка", ""]
        for c in missing:
            why = ("Абстрактный тип. Проверять в составе конкретного наследника."
                   if "abstract" in c["modifiers"] else
                   "Служебный компонент." if c["name"] == "ComponentKiller" else
                   "Снимок ещё не получен.")
            lines.append(f"- {c['name']} — {why}")
        lines.append("")
    before_path = ROOT / "Before/capture.json"
    after_path = ROOT / "After/capture.json"
    if before_path.is_file() and after_path.is_file():
        before = json.loads(before_path.read_text(encoding="utf8"))["rows"]
        after = json.loads(after_path.read_text(encoding="utf8"))["rows"]
        lines += ["## Сравнение при ширине 800", "", "| Компонент | До | После |",
                  "|---|---|---|"]
        for old in before:
            if old["width"] != 800 or not old.get("file"):
                continue
            new = next((r for r in after if r["component"] == old["component"]
                        and r["width"] == 800 and r["state"] == old["state"]
                        and r.get("file")), None)
            if new:
                a = quote("Before/" + old["file"], safe="/")
                b = quote("After/" + new["file"], safe="/")
                lines.append(f"| {old['component']} | [PNG]({a}) | [PNG]({b}) |")
        lines.append("")
    lines += ["## Ограничения", "",
              "Графический захват и независимая оценка имеют отдельные статусы.",
              "Отсутствующие темы, режимы, масштаб и раскрытые меню перечисляются в README.md."]
    (ROOT / "INDEX.md").write_text("\n".join(lines) + "\n", encoding="utf8")


if __name__ == "__main__":
    main()
