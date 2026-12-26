"""Extend Inventory127 with syntax-derived component data. Never load Unity assemblies."""
import argparse
import collections
import html
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
OUT = HERE / "Inventory127"
SCALARS = set("string int bool float String Int32 Boolean Single Строка Число Флажок Дробное Color Цвет Vector2 Vector3 Направление2D Направление3D Sprite Спрайт GameObject Объект Transform Трансформация".split())
UNITY_OBJECTS = set("Object Component Behaviour MonoBehaviour ScriptableObject Rigidbody Rigidbody2D Collider Collider2D Camera Light Renderer Mesh MeshFilter Material Texture Texture2D AudioClip AudioSource Animator Animation ParticleSystem AnimationClip SpriteRenderer RectTransform Canvas GameObject Transform Sprite".split())
STOP = {"Компонент", "RunityComponent", "MonoBehaviour", "Behaviour", "Component", "Object"}
EXTERNAL_COMPONENT_BASES = {"MonoBehaviour", "NetworkBehaviour", "NetworkTransform"}


def simple(t):
    return re.sub(r"<.*>", "", t or "").replace("global::", "").split(".")[-1].strip().rstrip("?")


def description(docs):
    text = " ".join(docs or [])
    text = re.sub(r"^\s*///\s?", "", text, flags=re.M)
    summary = re.search(r"<summary>(.*?)</summary>", text, re.S)
    text = summary.group(1) if summary else text
    return " ".join(html.unescape(re.sub(r"<[^>]*>", "", text)).split())


def write_catalog(path, data):
    # One record per line keeps generated changes reviewable without deeply indented JSON.
    compact = lambda value: json.dumps(value, ensure_ascii=False, separators=(",", ":"))
    fields = []
    for key, value in data.items():
        if isinstance(value, list):
            rendered = "[\n" + ",\n".join("    " + compact(item) for item in value) + "\n  ]"
        else:
            rendered = compact(value)
        fields.append("  " + compact(key) + ": " + rendered)
    path.write_text("{\n" + ",\n".join(fields) + "\n}\n", encoding="utf-8")


def aggregate(index):
    # Partial declarations share a type but retain each member's source location.
    types = []
    partials = {}
    for t in index["types"]:
        if "partial" not in t["modifiers"]:
            types.append(t)
            continue
        key = (t["fullName"], t["kind"], t.get("typeParameters"))
        if key not in partials:
            merged = dict(t, members=list(t["members"]), bases=list(t["bases"]),
                          sourceParts=[{"source": t["source"], "line": t["line"]}])
            partials[key] = merged
            types.append(merged)
        else:
            merged = partials[key]
            merged["members"].extend(t["members"])
            merged["bases"].extend(b for b in t["bases"] if b not in merged["bases"])
            merged["sourceParts"].append({"source": t["source"], "line": t["line"]})
            if t["docs"] and not merged["docs"]: merged["docs"] = t["docs"]
            merged["attributes"] = list(dict.fromkeys(merged["attributes"] + t["attributes"]))
    by_name = collections.defaultdict(list)
    for t in types:
        by_name[t["name"]].append(t)
    def resolve(name, owner):
        options = [t for t in by_name.get(simple(name), []) if t["kind"] == "class"]
        qualified = name.replace("global::", "").split("<")[0].strip()
        exact = [t for t in options if t["fullName"] == qualified]
        if len(exact) == 1: return exact[0]
        prefix = owner["fullName"].rsplit(".", 1)[0] if "." in owner["fullName"] else ""
        local = [t for t in options if t["fullName"] == ".".join(filter(None, (prefix, simple(name))))]
        if len(local) == 1: return local[0]
        same = [t for t in options if t["source"] == owner["source"]]
        if len(same) == 1: return same[0]
        return options[0] if len(options) == 1 else None
    def chain(t, seen=None):
        seen = set() if seen is None else seen
        key = (t["source"], t["fullName"])
        if key in seen: return []
        seen.add(key)
        result = [t]
        for b in t["bases"]:
            parent = resolve(b, t)
            if parent: result.extend(chain(parent, seen))
        return result
    def component(t):
        return any(simple(b) in EXTERNAL_COMPONENT_BASES for parent in chain(t) for b in parent["bases"])
    candidates = [t for t in types if t["kind"] == "class" and t["source"].startswith("Runtime/") and component(t)]
    def supported(name):
        n = simple(name)
        if name in {"object", "System.Object", "System.Delegate", "System.MulticastDelegate"}: return False
        if any(s in (name or "") for s in ("*", "&", "[", "delegate", "Action<", "Func<")): return False
        if n == "Object" and name != "UnityEngine.Object": return None
        if (name or "").endswith("?"):
            return False if n in {"int", "bool", "float", "double", "decimal", "long", "short", "Color", "Vector2", "Vector3"} else None
        if n in SCALARS or n in UNITY_OBJECTS: return True
        matches = by_name.get(n, [])
        if len(matches) == 1 and any(simple(b) in UNITY_OBJECTS for p in chain(matches[0]) for b in p["bases"]): return True
        if n in {"void", "double", "decimal", "long", "short", "byte", "uint", "ulong", "ushort", "sbyte", "char"}: return False
        return None
    def event_access(m):
        mods = m["modifiers"]
        if any("Obsolete" in a for a in m["attributes"]): return "no"
        public = "public" in mods
        if m["kind"] == "method":
            params = m["parameters"] or []
            if not public or m["accessors"] or len(params) > 5 or any(
                set(p["modifiers"]) & {"ref", "out", "in"} for p in params): return "no"
            statuses = [supported(p["type"]) for p in params]
            return "no" if False in statuses else "source-candidate" if None in statuses else "yes-by-type"
        if m["kind"] == "property":
            if not public or "set" not in (m["accessors"] or "").split(", "): return "no"
            status = supported(m["type"])
            return "yes-by-type" if status else "no" if status is False else "source-candidate"
        return "no"
    def readable(m, owner):
        mods = m["modifiers"]
        if "static" in mods or any("Obsolete" in a for a in m["attributes"]): return False
        if m["kind"] == "property":
            return "public" in mods and ("get" in (m["accessors"] or "").split(", ") or m["accessors"] == "=>")
        if m["kind"] == "field":
            if "public" not in mods and any(p["kind"] == "property" and "public" in p["modifiers"]
                and ("get" in (p["accessors"] or "").split(", ") or p["accessors"] == "=>")
                and p["name"].casefold() == m["name"].lstrip("_").casefold() for p in owner["members"]):
                return False
            return ("public" in mods or "SerializeField" in " ".join(m["attributes"])) and "HideInInspector" not in " ".join(m["attributes"])
        return False
    def member_record(m, owner, inherited, event_scope):
        r = dict(m, source=m.get("source", owner["source"]), declaredIn=owner["fullName"], inherited=inherited,
                 description=description(m["docs"]))
        r["surface"] = ("public" if "public" in m["modifiers"] else
                        "serialized" if "SerializeField" in " ".join(m["attributes"]) else "implementation")
        r["eventAction"] = event_access(m) if event_scope else "outside-runity-event-base-scope"
        r["eventSource"] = ("candidate" if readable(m, owner) and event_scope else "no")
        r["defaultEvidence"] = {"initializer": m["initializer"],
            "status": "source-expression" if m["initializer"] is not None else "not-established",
            "lifecycle": []}
        return r
    components = []
    for t in sorted(candidates, key=lambda x: (x["source"], x["line"])):
        lineage = chain(t)
        members, event_scope = [], True
        for i, parent in enumerate(lineage):
            if i and parent["name"] in STOP: event_scope = False
            members.extend(member_record(m, parent, i > 0, event_scope) for m in parent["members"] if m["kind"] != "constructor" or i == 0)
        # Record assignments as evidence, without assuming that a lifecycle method ran.
        assignments = collections.defaultdict(list)
        for parent in lineage:
            for m in parent["members"]:
                if m["kind"] != "constructor" and m["name"] not in {"Reset", "OnValidate", "Awake"}: continue
                for a in m.get("assignments") or []:
                    match = re.match(r"(?:this\.)?([\w@]+)\s*=(?!=)", a["expression"])
                    if match:
                        assignments[match.group(1)].append(dict(a, source=m.get("source", parent["source"]), method=m["name"]))
        for m in members:
            if m["name"] in assignments:
                m["defaultEvidence"]["lifecycle"] = assignments[m["name"]]
            if m["kind"] == "property":
                backing = [re.match(r"(?:this\.)?([\w@]+)\s*=(?!=)", a["expression"])
                           for a in m.get("assignments") or []]
                for match in backing:
                    if match and match.group(1) != m["name"]:
                        for field in members:
                            if field["name"] == match.group(1) and field["kind"] == "field":
                                m["defaultEvidence"].setdefault("backingFields", []).append({
                                    "name": field["name"], "source": field["source"],
                                    "line": field["line"], "initializer": field["initializer"]})
        menu = next((a for a in t["attributes"] if "AddComponentMenu" in a), "")
        path = re.search(r'"([^"]*)"', menu)
        parts = path.group(1).strip().split("/") if path else []
        category = parts[1] if len(parts) > 2 and parts[0] == "Runity" else "Основа и прочее"
        components.append(dict(name=t["name"], fullName=t["fullName"], source=t["source"], line=t["line"],
            bases=", ".join(t["bases"]), baseTypes=t["bases"], category=category, kind=t["kind"],
            modifiers=t["modifiers"], attributes=t["attributes"], docs=t["docs"], description=description(t["docs"]),
            typeParameters=t.get("typeParameters"), constraints=t.get("constraints", []),
            sourceParts=t.get("sourceParts", [{"source": t["source"], "line": t["line"]}]),
            condition=t["condition"], ancestry=[p["fullName"] for p in lineage],
            unresolvedBases=sorted({b for p in lineage for b in p["bases"] if resolve(b, p) is None}),
            members=members))
    return components


def attach_inspector(components, out):
    path = out / "inspector.json"
    if not path.exists(): return
    records = json.loads(path.read_text(encoding="utf-8"))["components"]
    lookup = {(r["source"], r["type"]): r for r in records}
    for c in components:
        record = lookup.get((c["source"], c["name"]))
        if not record: continue
        c["inspectorEvidence"] = {"document": "inspector.json", "type": record["type"],
                                  "status": record["status"]}
        policy = record.get("inspector_policy", {})
        labels = policy.get("labels", []) + policy.get("names", [])
        for m in c["members"]:
            matches = [label for label in labels if label["type"] == c["name"]
                       and label["member"] in {m["name"], m["name"].lstrip("_")}]
            if matches:
                m["inspectorLabels"] = [dict(label, source=policy["source"]) for label in matches]


def markdown(components, index, out):
    folder = out / "categories"
    folder.mkdir(exist_ok=True)
    inspector_path = out / "inspector.json"
    inspector = json.loads(inspector_path.read_text(encoding="utf-8"))["components"] if inspector_path.exists() else []
    inspector = {(r["source"], r["type"]): r for r in inspector}
    groups = collections.defaultdict(list)
    for c in components: groups[c["category"]].append(c)
    links = []
    for category, items in sorted(groups.items()):
        filename = re.sub(r"[^\w-]+", "-", category).strip("-") + ".md"
        links.append(f"- [{category}](categories/{filename}) — {len(items)}")
        rows = [f"# {category}", "", "Данные исходников. Условия и события требуют проверки в конкретном проекте. Сведения Inspector — в [inspector.md](../inspector.md).", ""]
        for c in items:
            rows.extend([f"## {c['name']}", "", f"`{c['source']}:{c['line']}`", "",
                         c["description"] or "Описание в XML-комментарии не найдено.", "",
                         "Базы — " + (", ".join(c["ancestry"][1:]) or "нет в исходниковом индексе") + ".", ""])
            own = [m for m in c["members"] if not m["inherited"] and m["surface"] != "implementation"]
            rows.append("| Член и строка | Тип / параметры | Описание / явная подпись | Событие |")
            rows.append("| --- | --- | --- | --- |")
            def esc(s): return str(s or "—").replace("|", "\\|").replace("\n", " ")
            for m in own:
                params = ", ".join((p["type"] or "?") + " " + p["name"] for p in (m["parameters"] or [])) if isinstance(m["parameters"], list) else ""
                typ = (m["type"] or "") + (" (" + params + ")" if m["kind"] == "method" else "")
                action = {"yes-by-type": "действие по типу", "source-candidate": "действие требует проверки",
                          "outside-runity-event-base-scope": "вне баз каталога событий"}
                event = action.get(m["eventAction"], "чтение: кандидат" if m["eventSource"] == "candidate" else "—")
                label = "; ".join(x["label"] for x in m.get("inspectorLabels", []) if x.get("label"))
                desc = " · ".join(x for x in [m["description"], label] if x)
                rows.append(f"| `{esc(m['name'])}` {m['kind']} L{m['line']} | {esc(typ)} | {esc(desc)} | {esc(event)} |")
            inherited = collections.Counter(m["declaredIn"] for m in c["members"] if m["inherited"] and m["surface"] != "implementation")
            rows.extend(["", "Унаследованные объявления — " + (", ".join(f"{n} ({v})" for n, v in inherited.items()) or "нет в индексе") + ".", ""])
            evidence = inspector.get((c["source"], c["name"]))
            if evidence:
                rows.extend(["### Inspector и зависимости", "",
                             "Порядок ниже соответствует вызовам в исходниках. Условия выполнения могут менять видимость.", ""])
                for editor in evidence["editors"]:
                    rows.append(f"- `{editor['editor']}` — {editor['source']}:{editor['line']}")
                    for method in editor["methods"]:
                        for call in method["calls"]:
                            if not call.get("label") and not call.get("member_references"): continue
                            label = esc(call.get("label"))
                            refs = ", ".join(call.get("member_references", []))
                            condition = " / ".join(call.get("enclosing_conditions", []))
                            rows.append(f"  - L{call['line']} `{label}` {esc(refs)} — {esc(condition)}")
                for dep in evidence["dependencies"]:
                    attrs = ", ".join(dep.get("attributes", []))
                    accesses = ", ".join(f"{a['expression']} L{a['line']}" for a in dep.get("component_accesses", []))
                    if attrs or accesses:
                        rows.append(f"- {dep['source']} — {esc(attrs)} {esc(accesses)}")
                for life in evidence["lifecycle"]:
                    for method in life["methods"]:
                        rows.append(f"- {life['source']}:{method['line']} — `{esc(method['code'])}`")
                rows.append("")
        (folder / filename).write_text("\n".join(rows).rstrip() + "\n", encoding="utf-8")
    (out / "components.md").write_text("# Компоненты Runity\n\n" + "\n".join(links) +
        "\n\nПолные объявления, наследование, параметры, инициализаторы и исходники находятся в [components.json](components.json).\n", encoding="utf-8")
    kinds = collections.Counter(m["kind"] for c in components for m in c["members"] if not m["inherited"])
    public = sum(m["surface"] != "implementation" for c in components for m in c["members"])
    direct = [m for c in components for m in c["members"] if not m["inherited"]]
    actions = collections.Counter(m["eventAction"] for m in direct if m["surface"] == "public")
    labeled = sum(bool(m.get("inspectorLabels")) for m in direct)
    with_init = sum(m["kind"] == "field" and m["initializer"] is not None for m in direct)
    lifecycle = sum(bool(m["defaultEvidence"]["lifecycle"]) for m in direct)
    report = ["# Покрытие технической инвентаризации", "", f"- Типов компонентов — {len(components)}.",
              f"- Категорий — {len(groups)}.", f"- Прямых объявлений по видам — {dict(kinds)}.",
              f"- Публичных и сериализованных записей с учётом наследования — {public}.",
              f"- Прямых членов с явной подписью политики Inspector — {labeled}.",
              f"- Прямых полей с инициализатором — {with_init}.",
              f"- Прямых членов с присваиваниями в методах жизненного цикла — {lifecycle}.",
              f"- Публичные объявления по статусу действия события — {dict(actions)}.",
              f"- Компонентов со сведениями Inspector — {len(inspector)}.",
              f"- Синтаксических ошибок Roslyn — {len(index['diagnostics'])}.",
              f"- Неактивных фрагментов в конфигурации без UNITY_EDITOR — {len(index['disabled'])}.",
              "", "Проверены синтаксические объявления в двух конфигурациях с UNITY_EDITOR и без него. Другие символы платформ и пакетов могут скрывать объявления. Внешние базы и неоднозначные имена не разрешаются. NetworkBehaviour и NetworkTransform учитываются как основания для включения сетевых компонентов. Их члены из внешнего пакета в каталог не входят.",
              "", "Инициализатор означает выражение в исходнике. Reset, OnValidate, конструкторы и команды создания могут менять значение. Присваивания и вызовы сохранены как свидетельства, вычисления и getter не выполнялись.",
              "", "Доступность событий по типам является статической оценкой правил Runity. Наследование внешних типов, перегрузки, динамические ссылки и условия конкретной сцены требуют проверки в Unity. Видимость Inspector и меню описаны отдельными исходниковыми свидетельствами. Фактический GUI и созданные объекты не проверялись."]
    (out / "coverage.md").write_text("\n".join(report) + "\n", encoding="utf-8")


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--temp", type=Path, default=Path(os.environ.get("RUNITY_TEMP", "D:/UnityProject/RunityTemp")) / "Inventory127Build")
    p.add_argument("--index", type=Path, help="Reuse a previously generated Roslyn index")
    p.add_argument("--components-only", action="store_true", help="Skip Inspector and menu evidence regeneration")
    args = p.parse_args()
    temp = args.temp.resolve()
    temp.mkdir(parents=True, exist_ok=True)
    index_path = args.index
    if not index_path:
        subprocess.run(["dotnet", "build", str(HERE / "SourceInventory/SourceInventory.csproj"),
                        "-p:BaseIntermediateOutputPath=" + (temp / "obj").as_posix() + "/",
                        "-p:RestoreIgnoreFailedSources=true", "-o", str(temp / "bin")], check=True)
        index_path = temp / "source-index.json"
        subprocess.run(["dotnet", str(temp / "bin/SourceInventory.dll"), str(ROOT), str(index_path)], check=True)
    index = json.loads(index_path.read_text(encoding="utf-8"))
    hashes = index.get("sourceHashes", {})
    current = {p.relative_to(ROOT).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest().upper()
               for folder in ("Runtime", "Editor") for p in (ROOT / folder).rglob("*.cs")}
    if hashes != current:
        raise SystemExit("Индекс устарел или создан для другого пакета. Запустите без --index.")
    components = aggregate(index)
    # Keep the existing menu records, maintained by the menu inventory.
    old = json.loads((OUT / "components.json").read_text(encoding="utf-8"))
    data = dict(schema=2, scope="Static source evidence; no code execution", components=components, menus=old.get("menus", []),
                diagnostics=index["diagnostics"], disabled=index["disabled"])
    write_catalog(OUT / "components.json", data)
    if not args.components_only:
        for script in ("inspector_inventory.py", "menu_inventory.py"):
            subprocess.run([sys.executable, "-B", str(HERE / script), "--output", str(OUT)], check=True)
    attach_inspector(components, OUT)
    write_catalog(OUT / "components.json", data)
    markdown(components, index, OUT)
    print(f"Components: {len(components)}")


if __name__ == "__main__":
    main()
