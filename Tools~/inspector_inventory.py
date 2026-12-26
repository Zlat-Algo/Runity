"""Extract Inspector evidence from C# sources without executing Unity code."""
import argparse
import importlib.util
import json
import re
from pathlib import Path

spec = importlib.util.spec_from_file_location("component_inventory", Path(__file__).with_name("component_inventory.py"))
lex = importlib.util.module_from_spec(spec)
spec.loader.exec_module(lex)


def end_pair(code, start, left="(", right=")"):
    depth = 0
    for i in range(start, len(code)):
        depth += (code[i] == left) - (code[i] == right)
        if depth == 0:
            return i
    return len(code) - 1


def location(raw, pos):
    return raw.count("\n", 0, pos) + 1


def extract(root, components):
    editors, lifecycle, dependencies = {}, {}, {}
    policy_path = root / "Runtime/Scripts/Мамыпапы/ПолитикаИнспектора.cs"
    policy = policy_path.read_text(encoding="utf-8-sig")
    policy_source = policy_path.relative_to(root).as_posix()
    quoted = r'"((?:\\.|[^"\\])*)"'
    extra = {}
    labels = {}
    for m in re.finditer(r'\[\s*' + quoted + r'\s*\]\s*=\s*' + quoted, policy):
        extra[m[1]] = dict(fields=m[2].split(), line=location(policy, m.start()))
    for m in re.finditer(r'\[\s*\(\s*' + quoted + r'\s*,\s*' + quoted +
                         r'\s*\)\s*\]\s*=\s*\(\s*' + quoted + r'\s*,\s*' + quoted, policy):
        labels.setdefault(m[1], []).append(dict(member=m[2], label=m[3], tooltip=m[4],
                                                line=location(policy, m.start())))
    names = {}
    name_table = re.search(r"\bназвания\s*=\s*new\(\)\s*\{([\s\S]*?)\n\s*\};", policy)
    if name_table:
        for m in re.finditer(r'\[\s*\(\s*' + quoted + r'\s*,\s*' + quoted +
                             r'\s*\)\s*\]\s*=\s*' + quoted, name_table[1]):
            names.setdefault(m[1], []).append(dict(member=m[2], label=m[3],
                line=location(policy, name_table.start(1) + m.start())))
    class_pattern = lex.CLASS
    calls = re.compile(
        r"\b(?:Синхрополе|Поле|EnumField|НаправлениеПоле|Кнопка|Отобразить\w*|"
        r"НачатьСобытия|ЗакончитьСобытия|Отметить|Пробел|"
        r"(?:EditorGUILayout|EditorGUI|GUILayout)\.\w+)\s*\("
    )
    for folder in ("Runtime", "Editor"):
        for path in sorted((root / folder).rglob("*.cs")):
            raw = path.read_text(encoding="utf-8-sig")
            code = lex.mask(raw)
            rel = path.relative_to(root).as_posix()
            for cls in class_pattern.finditer(code):
                name = cls.group(1)
                start = cls.end() - 1
                end = end_pair(code, start, "{", "}")
                # Only attributes immediately before this declaration belong to it.
                prefix = raw[max(0, cls.start() - 700):cls.start()]
                prefix = re.split(r"[{};]", prefix)[-1]
                custom = re.search(r"\[\s*CustomEditor\s*\(\s*typeof\s*\(\s*(\w+)\s*\)([^\]]*)", prefix)
                if custom:
                    target = custom.group(1)
                    item = dict(source=rel, line=location(raw, cls.start()), editor=name,
                                attribute=custom.group(0) + "]",
                                inherited=bool(re.search(r",\s*true\b", custom.group(2))), methods=[])
                    for method in re.finditer(r"\b(Отрисовать|ОтрисоватьДополнительно|OnInspectorGUI)\s*\([^)]*\)\s*\{", code[start:end]):
                        begin = start + method.end() - 1
                        stop = end_pair(code, begin, "{", "}")
                        body = code[begin:stop + 1]
                        conditions = []
                        for cond in re.finditer(r"\b(if|else|using|foreach|for|switch)\s*(\(|\{)", body):
                            p = begin + cond.end() - 1
                            q = end_pair(code, p, "(", ")") if code[p] == "(" else p
                            after = q + 1
                            while after < stop and code[after].isspace():
                                after += 1
                            if code[after:after+1] == "{":
                                finish = end_pair(code, after, "{", "}")
                            else:
                                finish = code.find(";", after, stop)
                            if finish >= after:
                                conditions.append((begin + cond.start(), finish, raw[begin + cond.start():q + 1].strip()))
                        records = []
                        for call in calls.finditer(body):
                            p = begin + call.start()
                            opening = begin + call.end() - 1
                            close = end_pair(code, opening)
                            expression = raw[p:close + 1]
                            label = re.match(r'\w+(?:\.\w+)?\s*\(\s*"((?:\\.|[^"\\])*)"', expression)
                            records.append(dict(call=expression.split("(")[0].strip(),
                                label=label.group(1) if label else None,
                                expression=expression, line=location(raw, p),
                                member_references=re.findall(r"\b\w+\s*=>\s*\w+\.(\w+)", expression),
                                enclosing_conditions=[c for a, b, c in conditions if a < p < b]))
                        item["methods"].append(dict(name=method.group(1), line=location(raw, begin),
                                                    calls=records))
                    editors.setdefault(target, []).append(item)
                body = code[start:end + 1]
                reset = []
                for m in re.finditer(r"\b(?:Reset|OnValidate)\s*\([^)]*\)\s*(?:\{|=>)", body):
                    pos = start + m.end() - 1
                    stop = end_pair(code, pos, "{", "}") if code[pos] == "{" else code.find(";", pos)
                    if stop >= pos:
                        reset.append(dict(line=location(raw, start + m.start()),
                                          code=raw[start + m.start():stop + 1]))
                if reset:
                    lifecycle.setdefault(name, []).append(dict(source=rel, methods=reset))
                requirements = re.findall(r"\[\s*(?:RequireComponent|DisallowMultipleComponent)\b[^\]]*\]", prefix)
                accesses = []
                for m in re.finditer(r"\b(?:GetComponent(?:s|InChildren|InParent)?(?:<[^>]+>)?|"
                                     r"AddComponent(?:<[^>]+>)?)\s*\([^;\n]*?\)", body):
                    accesses.append(dict(line=location(raw, start + m.start()),
                                         expression=raw[start + m.start():start + m.end()]))
                if requirements or accesses:
                    dependencies.setdefault(name, []).append(dict(source=rel,
                        attributes=requirements, component_accesses=accesses))
    by_name = {c["name"]: c for c in components}
    def lineage(name, seen=None):
        seen = set() if seen is None else seen
        if name in seen:
            return []
        seen.add(name)
        c = by_name.get(name, {})
        bases = re.findall(r"\b\w+\b", c.get("bases", ""))
        return [name] + [n for b in bases if b in by_name for n in lineage(b, seen)]
    result = []
    for c in components:
        chain = lineage(c["name"])
        selected = []
        for n in chain:
            for e in editors.get(n, []):
                if n == c["name"] or e["inherited"]:
                    selected.append(dict(target=n, **e))
        result.append(dict(source=c["source"], type=c["name"], line=c["line"],
            lineage=chain, editors=selected,
            inspector_policy=dict(source=policy_source,
                additional=[dict(type=n, **extra[n]) for n in chain if n in extra],
                labels=[dict(type=n, **label) for n in chain for label in labels.get(n, [])],
                names=[dict(type=n, **label) for n in chain for label in names.get(n, [])]),
            lifecycle=[r for n in chain for r in lifecycle.get(n, [])],
            dependencies=[r for n in chain for r in dependencies.get(n, [])],
            status="source evidence; actual Inspector state requires Unity verification"))
    return dict(schema=1, scope="Syntactic evidence, no code execution. Calls in source order, not guaranteed runtime order.",
                components=result)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[1])
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    components = json.loads((args.output / "components.json").read_text(encoding="utf-8-sig"))["components"]
    result = extract(args.root, components)
    (args.output / "inspector.json").write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding="utf-8")
    lines = ["# Inspector — исходниковые свидетельства", "",
             "Порядок вызовов соответствует исходнику. Ветви, циклы, вспомогательные методы и политика Inspector могут менять фактический порядок и видимость. Значения Unity не считывались.", "",
             "В inspector.json редакторы являются кандидатами по CustomEditor и цепочке базовых типов. Unity выбирает наиболее подходящий редактор. Поля label содержат первый строковый аргумент вызова, а не гарантированную подпись. Поля expression и enclosing_conditions сохраняют исходный код. Вложенные вызовы могут повторять одно поле. Условия else, вычисляемые имена, циклы, вызовы вспомогательных методов и отображение «Прочее» требуют отдельной проверки.", "",
             "inspector_policy содержит явные подписи и подсказки, названия и списки «Прочее» из ПолитикаИнспектора. Для повторных ключей действует последнее присваивание словаря и поиск от производного типа. lifecycle содержит исходники Reset/OnValidate, dependencies — RequireComponent и обращения GetComponent/AddComponent. Обращение в коде не доказывает обязательную зависимость. Значения после Reset и создания объекта остаются неизвестными без проверки Unity.", "",
             "Повторение из корня пакета", "",
             "```powershell",
             "python -B Tools~/inspector_inventory.py --output Tools~/Inventory127",
             "python -B Tests~/test_inspector_inventory.py",
             "```", "",
             f"Компонентов с кандидатами редактора {sum(bool(c['editors']) for c in result['components'])} из {len(result['components'])}. "
             f"С Reset/OnValidate {sum(bool(c['lifecycle']) for c in result['components'])}, "
             f"с исходниковыми зависимостями {sum(bool(c['dependencies']) for c in result['components'])}.", "",
             "| Компонент | Исходник | Редакторы | Вызовы отрисовки | Reset / OnValidate |",
             "| --- | --- | ---: | ---: | ---: |"]
    for c in result["components"]:
        lines.append(f"| {c['type']} | {c['source']}:{c['line']} | {len(c['editors'])} | "
                     f"{sum(len(m['calls']) for e in c['editors'] for m in e['methods'])} | "
                     f"{sum(len(r['methods']) for r in c['lifecycle'])} |")
    (args.output / "inspector.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"Inspector evidence: {len(result['components'])} components")


if __name__ == "__main__":
    main()
