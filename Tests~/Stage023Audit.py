"""Audit Runity inspector settings.

Requires tree-sitter and tree-sitter-c-sharp. Run from any directory:
python Tests~/Stage023Audit.py --inventory <file.json> [--native <native.json>] [--report <file.md>]
Unity produces native.json with Stage023Editor.AuditNative.
"""
import argparse
import collections
import json
import pathlib
import re

from tree_sitter import Language, Parser
import tree_sitter_c_sharp

ROOT = pathlib.Path(__file__).resolve().parents[1]
PARSER = Parser(Language(tree_sitter_c_sharp.language()))


def nodes(node, kind):
    if node.type == kind:
        yield node
    for child in node.named_children:
        yield from nodes(child, kind)


def text(node):
    return node.text.decode("utf-8") if node else ""


def docs(source, node):
    lines = []
    for line in reversed(source[:node.start_byte].decode("utf-8").splitlines()):
        if line.strip().startswith("///"):
            lines.append(line.strip()[3:].strip())
        elif not line.strip() and not lines:
            continue
        else:
            break
    return re.sub(r"\s+", " ", re.sub(r"<[^>]+>", "", " ".join(reversed(lines)))).strip()


def inspect():
    classes, editors, editor_types, helpers, called_helpers = {}, {}, {}, {}, {}
    helper_names = {"ОбщиеНастройки", "ОбщиеНастройкиЗапуска", "ОбщиеСобытия", "ОтрисоватьДополнительно"}
    for path in (ROOT / "Runtime/Scripts").rglob("*.cs"):
        source = path.read_text(encoding="utf-8-sig").replace("\r\n", "\n").encode()
        tree = PARSER.parse(source)
        for node in nodes(tree.root_node, "class_declaration"):
            name, body = text(node.child_by_field_name("name")), node.child_by_field_name("body")
            if not body:
                continue
            bases = next((text(c) for c in node.named_children if c.type == "base_list"), "")
            members = {}
            for member in body.named_children:
                if member.type == "property_declaration":
                    key = text(member.child_by_field_name("name"))
                    members[key] = dict(kind="property", type=text(member.child_by_field_name("type")),
                        doc=docs(source, member), src=text(member), line=member.start_point.row + 1)
                elif member.type == "field_declaration":
                    var = next((c for c in member.named_children if c.type == "variable_declaration"), None)
                    if not var:
                        continue
                    typ, raw = text(var.child_by_field_name("type")), text(member)
                    prefix = raw.split(typ)[0]
                    if not ("SerializeField" in prefix or re.search(r"\bpublic\b", prefix)) or re.search(r"\b(static|readonly|const)\b", prefix):
                        continue
                    for child in var.named_children:
                        if child.type == "variable_declarator":
                            key = text(child.named_children[0])
                            members[key] = dict(kind="field", type=typ, doc=docs(source, member),
                                src=raw, line=member.start_point.row + 1, hidden="HideInInspector" in prefix)
            classes[name] = dict(bases=re.findall(r"\w+", bases), members=members,
                source=str(path.relative_to(ROOT)), abstract=bool(re.search(r"\babstract\s+class\b", text(node)[:200])))
            match = re.search(r"CustomEditor\(typeof\((\w+)\)", text(node)[:300])
            methods = [m for m in body.named_children if m.type == "method_declaration"
                       and text(m.child_by_field_name("name")) in helper_names]
            if not match and not methods:
                continue
            def read_fields(scope):
                result = collections.defaultdict(list)
                for call in nodes(scope, "invocation_expression"):
                    fun = text(call.child_by_field_name("function"))
                    if fun not in {"Поле", "Синхрополе", "EnumField", "НаправлениеПоле", "ПолеСДиапазоном",
                                   "СинхрополеСДвойнымBool", "ОтобразитьСобытие", "ОтобразитьСвойство", "ОтобразитьТеги"}:
                        continue
                    raw = text(call)
                    label = re.search(r'\(\s*"([^"]*)"', raw)
                    if fun.startswith("Отобразить"):
                        names = re.findall(r'"([^"]+)"', raw)[1:]
                    else:
                        names = [b for a, b in re.findall(r"\b(\w+)\s*=>\s*\w+\.(\w+)", raw)]
                    parent = call.parent
                    conditional = False
                    while parent and parent != scope:
                        if parent.type in {"if_statement", "switch_section", "conditional_expression"}:
                            conditional = True
                        parent = parent.parent
                    for key in names:
                        result[key.lstrip("_")].append((label.group(1) if label else "", conditional))
                return result
            for method in methods:
                helpers[(name, text(method.child_by_field_name("name")))] = read_fields(method)
            if not match:
                continue
            fields = read_fields(body)
            editor_types[match.group(1)] = name
            called_helpers[match.group(1)] = {text(c.child_by_field_name("function")) for c in nodes(body, "invocation_expression")} & helper_names
            for call in nodes(body, "invocation_expression"):
                raw = text(call)
                if "PropertyField" not in raw:
                    continue
                match_field = re.search(r'FindProperty\("([^"]+)"\)[\s\S]{0,100}?new GUIContent\(\s*"([^"]+)"', raw)
                if match_field:
                    fields[match_field.group(1).lstrip("_")].append((match_field.group(2), False))
            editors[match.group(1)] = dict(fields)

    def lineage(name, seen=None):
        seen = seen if seen is not None else set()
        if name in seen:
            return []
        seen.add(name)
        return [name] + [v for base in classes.get(name, {}).get("bases", []) for v in lineage(base, seen)]

    records = []
    for name in sorted(classes):
        chain = lineage(name)
        if name in {"RunityComponent", "Компонент"} or "Компонент" not in chain or classes[name]["abstract"] or name.endswith(("Editor", "Drawer")):
            continue
        members = {}
        for parent in reversed(chain):
            members.update(classes.get(parent, {}).get("members", {}))
        editor_target = next((p for p in chain if p in editors), None)
        editor = {k: list(v) for k, v in editors.get(editor_target, {}).items()}
        advanced_helpers = set()
        if editor_target:
            editor_chain = lineage(editor_types[editor_target])
            for helper in called_helpers.get(editor_target, set()) | {"ОтрисоватьДополнительно"}:
                values = next((helpers[(p, helper)] for p in editor_chain if (p, helper) in helpers), {})
                for key, labels in values.items():
                    if helper == "ОтрисоватьДополнительно":
                        advanced_helpers.add(key)
                        editor.setdefault(key, []).extend(labels)
                    else:
                        editor.setdefault(key, []).extend(labels)
        backing = {}
        for key, member in members.items():
            if member["kind"] != "property":
                continue
            match = re.search(r"\bget\s*=>\s*(_\w+)", member["src"]) or re.search(r"\bget\s*\{[^{}]*?\breturn\s+(_\w+)", member["src"])
            field = match.group(1) if match else "_" + key
            if field in members:
                backing[field] = key
                if not member["doc"]:
                    member["doc"] = members[field]["doc"]
        seen = set()
        for key, labels in editor.items():
            member = members.get(key) or members.get("_" + key)
            if not member or member["kind"] == "field" and key in backing:
                continue
            seen.add(key)
            seen.update(f.lstrip("_") for f, p in backing.items() if p == key)
            field = next((f for f, p in backing.items() if p == key), "")
            records.append(dict(component=name, member=key, kind=member["kind"], label=labels[0][0],
                place="Прочее" if key in advanced_helpers else "Основные", doc=member["doc"], backing=field, conditional=all(c for _, c in labels),
                source=classes[name]["source"], line=member["line"]))
        for key, member in members.items():
            if member["kind"] == "field" and not member.get("hidden") and key.lstrip("_") not in seen:
                prop = backing.get(key)
                place = "Прочее" if "RunityComponent" in chain else "Основные"
                records.append(dict(component=name, member=prop or key, kind="field", label=(prop or key).lstrip("_"),
                    place=place, doc=members.get(prop, member)["doc"] if prop else member["doc"], backing="", conditional=False,
                    source=classes[name]["source"], line=member["line"]))
    return records, classes


def render(records, classes, native):
    policy = (ROOT / "Runtime/Scripts/Мамыпапы/ПолитикаИнспектора.cs").read_text(encoding="utf-8-sig")
    extra = {name: set(fields.split()) for name, fields in re.findall(r'\["([^"]+)"\]\s*=\s*"([^"]*)"', policy)}
    labels = {(a, b): title for a, b, title in re.findall(r'\[\("([^"]+)",\s*"([^"]+)"\)\]\s*=\s*"([^"]+)"', policy)}
    hints = {(a, b): (title, hint) for a, b, title, hint in re.findall(r'\[\("([^"]+)",\s*"([^"]+)"\)\]\s*=\s*\("([^"]+)",\s*"([^"]+)"\)', policy)}
    def chain(name, seen=None):
        seen = seen if seen is not None else set()
        if name in seen:
            return []
        seen.add(name)
        return [name] + [v for base in classes.get(name, {}).get("bases", []) for v in chain(base, seen)]
    def esc(s):
        return str(s or "—").replace("|", "∣").replace("\n", " ")
    lines = ["# Аудит инспекторов Runity 1.13.11", "",
        "Оценки частоты и ясности предварительные. Основные поля показываются в подходящем режиме. "
        "Поля, связанные с одним значением, объединяются. Условные поля могут появляться только после выбора режима.", "",
        "Источник списка — объявления компонентов и их редакторов. Автоматический разбор может пропускать "
        "динамически создаваемые элементы. Настройки Unity проверены отдельно в редакторе.", ""]
    grouped = collections.defaultdict(list)
    for item in records:
        name, member = item["component"], item["member"].lstrip("_")
        parents = chain(name)
        hint = next((hints[(p, member)] for p in parents if (p, member) in hints), None)
        label = hint[0] if hint else next((labels[(p, member)] for p in parents if (p, member) in labels), item["label"])
        doc = hint[1] if hint else item["doc"]
        advanced = item["place"] == "Прочее" or any(member in extra.get(p, set()) for p in parents)
        event = member.startswith(("при", "когда", "пока"))
        frequency = "Редко" if advanced else "По ситуации" if event or item.get("conditional") else "Обычно"
        clarity = "С подсказкой" if label.lower() in {"режим", "тип", "сила", "скорость", "дальность", "значение", "угол", "источник"} else "Понятно"
        native_links = [n for n in (native or {}).get("items", [])
                        if name + "." + member in (n.get("representedBy") or "").split(", ")]
        duplicate = "Настройка Unity скрыта" if native_links else "Поле хранения скрыто" if item.get("backing") else "Не выявлен"
        grouped[name].append((member, label, frequency, clarity, "Прочее" if advanced else "Основные",
                              duplicate, doc))
    for name, rows in grouped.items():
        lines += ["## " + name, "", "| Поле | Подпись | Частота | Новичку | Раздел | Повтор | Подсказка |",
                  "|---|---|---|---|---|---|---|"]
        lines += ["| " + " | ".join(map(esc, row)) + " |" for row in rows]
        lines.append("")
    if native:
        lines += ["## Настройки Unity", "",
            "Пути получены через SerializedObject. Представленные полями Runity настройки скрыты в «Прочее». "
            "Модули частиц редактируются в штатном инспекторе Unity. Служебные поля Unity могут быть скрыты.", "",
            "| Компонент Unity | Путь | Решение |", "|---|---|---|"]
        for item in sorted(native["items"], key=lambda x: (x["component"], x["path"])):
            decision = "Повтор: " + item["representedBy"] if item.get("representedBy") else (
                "Модуль Unity" if item["component"] == "ParticleSystem" else
                "Служебное или скрытое" if not item.get("description") else "Прочее")
            lines.append("| " + " | ".join(map(esc, (item["component"], item["path"], decision))) + " |")
    return "\n".join(lines) + "\n"


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--inventory", required=True, type=pathlib.Path)
    parser.add_argument("--native", type=pathlib.Path)
    parser.add_argument("--report", type=pathlib.Path)
    args = parser.parse_args()
    records, classes = inspect()
    args.inventory.write_text(json.dumps(records, ensure_ascii=False, indent=2), encoding="utf-8")
    if args.report:
        native = json.loads(args.native.read_text(encoding="utf-8-sig")) if args.native else None
        args.report.write_text(render(records, classes, native), encoding="utf-8")
    print(f"Settings: {len(records)}, components: {len(set(r['component'] for r in records))}")
