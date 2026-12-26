"""Enrich Inventory127 with source evidence for Unity menu registrations.

No Unity code is executed. Unknown expressions and runtime conditions stay
unresolved. Run with python -B menu_inventory.py from any directory.
"""
import argparse
import json
import re
from pathlib import Path
import component_inventory as source

ROOT = Path(__file__).resolve().parent.parent
STRING = re.compile(r'"(?:\\.|[^"\\])*"')
METHOD = re.compile(r'(?m)(?:^[ \t]*|(?<=[\]{}])[ \t]*)(?:(?:static|public|private|internal|protected|virtual|override|sealed|async|new|partial|unsafe)\s+)*(?:[\w.]+(?:<[^{};()\n]+>)?\??(?:\[\])?)\s+(?P<name>\w+)\s*\((?P<args>[^{};]*)\)\s*(?P<body>\{|=>)')
ATTRIBUTE = re.compile(r'\[\s*(MenuItem|AddComponentMenu|CreateAssetMenu|ContextMenu|ContextMenuItem)(?=\s*[(\]])')
DYNAMIC = re.compile(r'\b(?:AddItem|AddDisabledItem|AddSeparator|ShowAsContext|DropDown|AppendAction|AppendSeparator)\s*\(')


def arguments(text):
    """Split comma-separated expressions, respecting strings and nesting."""
    result, start, depth, i = [], 0, 0, 0
    while i < len(text):
        if text[i] == '"':
            m = STRING.match(text, i)
            if not m:
                return [text]
            i = m.end()
            continue
        if text[i] in '([{':
            depth += 1
        elif text[i] in ')]}':
            depth -= 1
        elif text[i] == ',' and depth == 0:
            result.append(text[start:i].strip())
            start = i + 1
        i += 1
    if text[start:].strip():
        result.append(text[start:].strip())
    return result


def literal(expr, constants):
    """Resolve only quoted strings and simple same-file const concatenation."""
    parts = re.findall(r'"(?:\\.|[^"\\])*"|[\w.]+|\S', expr)
    result = []
    for i, part in enumerate(parts):
        if i % 2:
            if part != '+':
                return None
        elif part.startswith('"'):
            try:
                result.append(json.loads(part))
            except ValueError:
                return None
        elif part in constants:
            result.append(constants[part])
        else:
            return None
    return ''.join(result) if parts and len(parts) % 2 else None


def close_paren(masked, start):
    depth = 1
    for i in range(start + 1, len(masked)):
        depth += (masked[i] == '(') - (masked[i] == ')')
        if depth == 0:
            return i
    return len(masked)


def guards(raw, pos):
    stack = []
    for line in raw[:pos].splitlines():
        s = line.strip()
        if s.startswith('#if '):
            stack.append(s)
        elif s.startswith(('#else', '#elif ')) and stack:
            stack[-1] = stack[-1].split(' [')[0] + ' [' + s + ']'
        elif s.startswith('#endif') and stack:
            stack.pop()
    return stack


def scan_file(path, root):
    raw = path.read_text(encoding='utf-8-sig')
    masked = source.mask(raw)
    rel = path.relative_to(root).as_posix()
    constants = {}
    for m in re.finditer(r'\bconst\s+string\s+(\w+)\s*=\s*("(?:\\.|[^"\\])*")\s*;', raw):
        try:
            constants[m[1]] = json.loads(m[2])
        except ValueError:
            pass
    methods = []
    for m in METHOD.finditer(masked):
        if m['name'] in {'if', 'for', 'while', 'switch', 'catch', 'using', 'return'}:
            continue
        if any(n['start'] <= m.start() < n['end'] for n in methods):
            continue
        start = m.start() + len(m[0]) - len(m[0].lstrip())
        b = m.end() - len(m['body'])
        if m['body'] == '{':
            end = source.close_brace(masked, b) + 1
        else:
            end = masked.find(';', b) + 1
        if end <= b or end > len(raw):
            continue
        methods.append(dict(name=m['name'], start=start, end=end,
                            line=source.line(raw, start), code=raw[start:end]))
    def following(pos):
        # Skip adjacent attributes and whitespace before the declaration.
        tail = masked[pos:]
        skip = re.match(r'\s*(?:\[[^\]]*\]\s*)*', tail).end()
        return next((m for m in methods if m['start'] >= pos + skip
                     and not masked[pos + skip:m['start']].strip()), None)
    def evidence(method):
        if not method:
            return None
        seen, todo, result = set(), [method], []
        while todo and len(seen) < 80:
            m = todo.pop(0)
            if m['start'] in seen:
                continue
            seen.add(m['start'])
            # Keep complete method text as evidence for assignments, branches,
            # helper calls and inherited Unity component creation.
            facts = []
            for offset, line in enumerate(m['code'].splitlines()):
                if re.search(r'\b(?:AddComponent|GetComponent|CreatePrimitive|new\s+GameObject|SetParent|FindOrCreate|Создать\w*)\b|(?<![=!<>])=(?!=|>)', line):
                    facts.append(dict(line=m['line'] + offset, text=line.strip()))
            result.append({**{k: m[k] for k in ('name', 'line', 'code')},
                           'creation_and_assignment_evidence': facts})
            body_mask = source.mask(m['code'])
            calls = set(re.findall(r'(?<![.\w])(\w+)\s*\(', body_mask))
            calls.update(re.findall(r'\b(?:RunityCustomObjects|МанекенRunity|ИгрокиRunity|ГотовыеОбъекты|СетьМеню)\.(\w+)\s*\(', body_mask))
            todo.extend(n for n in methods if n['name'] in calls and n['start'] not in seen)
        return result
    items = []
    for m in ATTRIBUTE.finditer(masked):
        pos = m.end()
        while pos < len(masked) and masked[pos].isspace():
            pos += 1
        args = []
        if pos < len(masked) and masked[pos] == '(':
            end = close_paren(masked, pos)
            args = arguments(raw[pos+1:end])
        else:
            end = pos
        bracket = masked.find(']', end)
        if bracket < 0:
            continue
        path_expr = args[0] if args else None
        path_value = literal(path_expr, constants) if path_expr else None
        method = following(bracket + 1)
        item = dict(kind=m[1], path=path_value, path_expression=path_expr,
                    arguments=args, source=rel, line=source.line(raw, m.start()),
                    guards=guards(raw, m.start()),
                    method=method['name'] if method else None,
                    method_line=method['line'] if method else None)
        if m[1] == 'AddComponentMenu' and len(args) > 1:
            try:
                item['priority'] = int(args[1])
            except ValueError:
                item['priority'] = None
        if m[1] == 'MenuItem':
            item['validation'] = args[1].lower() == 'true' if len(args) > 1 else False
            try:
                item['priority'] = int(args[2]) if len(args) > 2 else None
            except ValueError:
                item['priority'] = None
            if not item['validation'] and method:
                item['implementation_evidence'] = evidence(method)
            elif method:
                item['validation_evidence'] = method['code']
        items.append(item)
    dynamic = []
    dynamic_owners = {}
    for m in DYNAMIC.finditer(masked):
        end = close_paren(masked, masked.index('(', m.start()))
        enclosing = [n for n in methods if n['start'] <= m.start() < n['end']]
        owner = min(enclosing, key=lambda n: n['end'] - n['start']) if enclosing else None
        if owner:
            dynamic_owners[str(owner['line'])] = {k: owner[k] for k in ('name', 'line', 'code')}
        dynamic.append(dict(api=m[0].split('(')[0].strip(), source=rel,
                            line=source.line(raw, m.start()), guards=guards(raw, m.start()),
                            expression=raw[m.start():end+1],
                            owner=owner['name'] if owner else None,
                            owner_line=owner['line'] if owner else None))
    return items, dynamic, {rel + ':' + k: v for k, v in dynamic_owners.items()}


def helper_catalog(root):
    """Source references for cross-file object factories; never execute them."""
    names = {'RunityCustomObjects', 'МанекенRunity', 'ИгрокиRunity', 'ГотовыеОбъекты', 'СетьМеню'}
    result = {}
    for folder in ('Runtime', 'Editor'):
        for path in sorted((root / folder).rglob('*.cs')):
            if path.stem not in names:
                continue
            raw = path.read_text(encoding='utf-8-sig')
            masked = source.mask(raw)
            methods = []
            for m in METHOD.finditer(masked):
                start = m.start() + len(m[0]) - len(m[0].lstrip())
                if any(a <= start < b for a, b in methods):
                    continue
                b = m.end() - len(m['body'])
                end = source.close_brace(masked, b) + 1 if m['body'] == '{' else masked.find(';', b) + 1
                if end <= b:
                    continue
                methods.append((start, end))
                key = path.stem + '.' + m['name']
                result.setdefault(key, []).append(dict(source=path.relative_to(root).as_posix(),
                    line=source.line(raw, start), code=raw[start:end]))
    return result


def collect(root):
    items, dynamic, owners = [], [], {}
    for folder in ('Runtime', 'Editor'):
        for path in sorted((root / folder).rglob('*.cs')):
            a, b, c = scan_file(path, root)
            items.extend(a)
            dynamic.extend(b)
            owners.update(c)
    validators = {}
    for item in items:
        if item.get('validation') and item['path'] is not None:
            validators.setdefault(item['path'], []).append(
                {k: item.get(k) for k in ('source', 'line', 'method', 'validation_evidence')})
    for item in items:
        if item['kind'] == 'MenuItem' and not item.get('validation'):
            item['validators_by_path'] = validators.get(item['path'], [])
    return dict(schema=1, scope='Static source evidence; null means unresolved. Priorities are declared values, not Unity-rendered order. Creation evidence includes conditional branches and helper bodies, not a realized object snapshot.', menus=items, dynamic_calls=dynamic, dynamic_owners=owners, object_factory_methods=helper_catalog(root))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--root', type=Path, default=ROOT)
    parser.add_argument('--output', type=Path, default=ROOT / 'Tools~/Inventory127')
    args = parser.parse_args()
    data = collect(args.root)
    args.output.mkdir(parents=True, exist_ok=True)
    (args.output / 'menu_details.json').write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding='utf-8')
    rows = ['# Меню Runity — технические сведения', '',
            'Дерево отражает пути из исходников. Приоритеты приведены из атрибутов, фактический порядок и разделители Unity могут зависеть от версии и других пакетов. Проверочные методы перечислены отдельно в JSON. Условия и код создания доступны в `menu_details.json`. Вызовы динамических меню содержат выражения и строки исходников, их результаты зависят от состояния редактора.', '']
    groups = {}
    for item in data['menus']:
        if item.get('validation'):
            continue
        path = item['path']
        group = (path.split('/')[0] if path else item['kind'] + ' · без пути')
        groups.setdefault(group, []).append(item)
    for group, items in sorted(groups.items()):
        rows.extend(['## ' + group, '', '| Путь | Приоритет | Источник |', '| --- | ---: | --- |'])
        for item in sorted(items, key=lambda i: (i['path'] or '', i['priority'] if i.get('priority') is not None else 10000)):
            path = item['path'] if item['path'] is not None else item['path_expression'] or '(по умолчанию Unity)'
            rows.append(f"| {path.replace('|', '/')} | {item.get('priority') if item.get('priority') is not None else '—'} | {item['source']}:{item['line']} |")
        rows.append('')
    rows.extend(['## Динамические вызовы', ''])
    for item in data['dynamic_calls']:
        rows.append(f"- {item['api']} — {item['source']}:{item['line']} ({item['owner'] or 'не установлено'})")
    (args.output / 'menu_details.md').write_text('\n'.join(rows) + '\n', encoding='utf-8')
    print('Menu attributes:', len(data['menus']), 'dynamic calls:', len(data['dynamic_calls']))


if __name__ == '__main__':
    main()
