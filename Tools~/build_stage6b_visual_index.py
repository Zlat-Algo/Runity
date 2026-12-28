"""Copy paired Unity captures and build their index. No images are synthesized."""
import argparse
import json
import pathlib
import shutil
import urllib.parse

p = argparse.ArgumentParser()
p.add_argument("--before", required=True, type=pathlib.Path)
p.add_argument("--after", required=True, type=pathlib.Path)
p.add_argument("--out", required=True, type=pathlib.Path)
a = p.parse_args()
a.out.mkdir(parents=True, exist_ok=True)
sets = {}
for label, folder in (("Before", a.before), ("After", a.after)):
    rows = json.loads((folder / "capture.json").read_text(encoding="utf-8-sig"))["rows"]
    sets[label] = {(r["component"], r["width"], r["state"], r["theme"], r["pixelsPerPoint"]): r for r in rows}
    (a.out / label).mkdir(exist_ok=True)
    for r in rows:
        if r.get("file"):
            shutil.copy2(folder / r["file"], a.out / label / r["file"])

def link(label, r):
    if not r or not r.get("file"):
        return "Нет кадра"
    return "[" + label + "](" + label + "/" + urllib.parse.quote(r["file"]) + ")"

lines = ["# Stage 6B — сравнение Inspector", "",
         "Кадры Unity RenderTexture. Ширина означает область GUILayout в окне редактора.",
         "Проверка данных выполняется на временных объектах. Нативный фокус и меню требуют отдельной проверки.", "",
         "| Компонент | Состояние | Ширина | Тема | Масштаб | До | После | SHA до / после | Ошибки |",
         "|---|---|---:|---|---:|---|---|---|---|"]
for key in sorted(sets["Before"].keys() | sets["After"].keys()):
    b, c = sets["Before"].get(key), sets["After"].get(key)
    name, width, state, theme, scale = key
    errors = " / ".join(str(r.get("error") or "") for r in (b, c)).strip(" /").replace("|", "/").replace("\n", " ")
    lines.append(f"| {name} | {state} | {width} | {theme} | {scale} | {link('Before', b)} | {link('After', c)} | `{(b or {}).get('commit', '')}` / `{(c or {}).get('commit', '')}` | {errors} |")
(a.out / "INDEX.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
