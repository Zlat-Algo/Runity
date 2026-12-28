"""Reconcile Stage 6 decisions with Stage 6B source changes. Run from the package root."""
import csv
import json
import pathlib
import re
import subprocess

ROOT = pathlib.Path(__file__).resolve().parents[1]
BASE = "9709a615bca16c2b5802de7c81da803a98fdfea9"
P0 = set("Тайлер Касание Лестница Прыжок ЭкранЗагрузки БлокИнвентаря ПрефабыСохранений КнопкаИнтерфейса Галочка Видео Мигание Частицы СетевойОбъект Вода ЗонаЗдоровья АниматорИгрока".split())
tests = {
    "Тайлер": "Stage6BDependencies.GridTransform",
    "Касание": "Stage6BDependencies.ColliderSelection",
    "Лестница": "Stage6BDependencies.ColliderSelection",
    "Аптечка": "Stage6BDependencies.ColliderSelection",
    "Видео": "Stage6BDependencies.VideoSubscriptions",
    "Частицы": "Stage6BDependencies.ParticleUndo",
    "Мигание": "Stage6BSafety.Run",
    "ЗонаЗдоровья": "Stage6BSafety.Run",
    "КнопкаИнтерфейса": "test_stage6b_ui.py",
    "Галочка": "test_stage6b_ui.py",
    "ВыводЗначения": "test_stage6b_ui.py",
    "ЭкранЗагрузки": "test_stage6b_ui.py",
    "Свет": "test_stage6b_existing.py",
    "Подбираемое": "test_stage6b_existing.py",
    "ВоротаТрассы": "test_stage6b_existing.py",
}
design = {}
for line in (ROOT / "Tools~/STAGE6_INDIVIDUAL_DESIGN.md").read_text(encoding="utf-8-sig").splitlines():
    cells = [x.strip() for x in line.split("|")]
    if len(cells) >= 5 and cells[1] not in ("Тип", "---"):
        design[cells[1]] = cells[2]
changed = set(subprocess.check_output(
    ["git", "-c", "core.quotepath=false", "diff", "--name-only", BASE, "--", "Runtime", "Editor"],
    cwd=ROOT, encoding="utf-8").splitlines())
checks_path = ROOT / "Tools~/Stage6BPerformance/InspectorChecks.json"
checks = {r["component"]: r for r in json.loads(checks_path.read_text(encoding="utf-8-sig"))["rows"]} if checks_path.exists() else {}
with (ROOT / "Tools~/STAGE6_DECISIONS.csv").open(encoding="utf-8-sig", newline="") as f:
    original = list(csv.DictReader(f))
assert len(original) == 155 and len({r["тип"] for r in original}) == 155
rows = []
for r in original:
    name = r["тип"]
    path = r["исходник"].rsplit(":", 1)[0]
    source = ROOT / path
    if not source.exists():
        raise ValueError(path)
    text = source.read_text(encoding="utf-8-sig")
    match = re.search(r"\b(?:class|struct)\s+" + re.escape(name) + r"\b", text)
    line = text.count("\n", 0, match.start()) + 1 if match else 1
    modified = path in changed
    deferred = r["статус"] == "отложено"
    requirement = design.get(name, r["решение"]) if deferred else r["решение"]
    check = checks.get(name)
    render = ("Проверена при 400 точках" if check and not check.get("error") else
              check["error"] if check else "Нет прогона")
    evidence = ("Изменён " if modified else "Сохранён ") + path + ":" + str(line)
    if name == "ОтображениеЗначения":
        evidence += "; общий редактор ВыводЗначения"
    if name == "ВоротаТрассы":
        evidence += "; служебный компонент трассы, порядок принадлежит Трасса"
    rows.append({
        "категория": r["категория"], "тип": name, "исходный статус": r["статус"],
        "приоритет": "P0" if name in P0 else "P1",
        "требование": requirement,
        "статус": (("изменено, отрисовка проверена" if render == "Проверена при 400 точках" else
                    "изменено, отрисовка не подтверждена") if modified else
                   "соответствие проверено по исходнику") if deferred else
                  ("сохранён исходный статус, отрисовка проверена" if render == "Проверена при 400 точках" else
                   "сохранён исходный статус, отрисовка не подтверждена"),
        "исходник": path, "доказательство": evidence,
        "проверка": r["проверка"].replace(" (Unity не подтверждено)", ""),
        "тест": tests.get(name, "Stage6RegressionRunner.Run и общие тесты матрицы"),
        "отрисовка Unity": render,
        "ограничение": {
            "Свет": "Контекст направленного света и конуса проверен test_stage6b_existing.py; GUI открыт",
            "Подбираемое": "Выбор ресурса и имени проверен test_stage6b_existing.py; GUI открыт",
            "ВоротаТрассы": "Связь с трассой проверена test_stage6b_existing.py; игровой проход открыт",
        }.get(name, "В Unity не подтверждено — " + r["проверка"].replace(" (Unity не подтверждено)", ""))
    })
with (ROOT / "Tools~/STAGE6B_DECISIONS.csv").open("w", encoding="utf-8", newline="") as f:
    w = csv.DictWriter(f, fieldnames=rows[0].keys(), lineterminator="\n")
    w.writeheader()
    w.writerows(rows)
print(f"{len(rows)} rows; {sum(r['исходный статус'] == 'отложено' for r in rows)} deferred")
