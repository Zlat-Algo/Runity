"""Read-only, conservative C# source inventory. No compilation or reflection."""
import argparse
import json
import re
from pathlib import Path

# Mask comments and literals while retaining offsets and line breaks.
LEX = re.compile(r'//[^\n]*|/\*[\s\S]*?\*/|@"(?:""|[^"])*"|\$?"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\'')
def mask(s):
    return LEX.sub(lambda m: re.sub(r'[^\r\n]', ' ', m.group()), s)

CLASS = re.compile(r'\b(?:class|struct)\s+([\w]+)(?:\s*<[^{};]+?>)?\s*(?::\s*([^{};]+))?\s*\{')
MEMBER = re.compile(r'(?m)^[ \t]*(?P<modifiers>(?:(?:public|protected|private|internal|static|virtual|override|new|abstract|sealed|readonly|const|partial|async|extern|event)\s+)+)(?P<type>[\w.]+(?:\s*<[^\n;{}()]+>)?(?:\[,*\])?\??)\s+(?P<name>@?\w+)\s*(?=[({;=]|=>)')

def preceding_metadata(raw, pos):
    """Keep adjacent source documentation/attributes without constructing attributes."""
    lines = raw[:pos].splitlines()
    result = []
    for text in reversed(lines):
        text = text.strip()
        if text.startswith(('///', '[')):
            result.append(text)
        elif not text:
            continue
        else:
            break
    return list(reversed(result))

def line(s, pos):
    return s.count('\n', 0, pos) + 1

def close_brace(s, start):
    depth = 1
    for i in range(start + 1, len(s)):
        depth += (s[i] == '{') - (s[i] == '}')
        if not depth:
            return i
    return len(s)

def inventory(root):
    types, menus = [], []
    for folder in ('Runtime', 'Editor'):
        for path in sorted((root / folder).rglob('*.cs')):
            raw = path.read_text(encoding='utf-8-sig')
            s = mask(raw)
            rel = path.relative_to(root).as_posix()
            for m in re.finditer(r'\[\s*(MenuItem|AddComponentMenu|CreateAssetMenu|ContextMenu|ContextMenuItem)\s*(?:\(|\])', s):
                end = s.find(']', m.end())
                if end >= 0:
                    menus.append(dict(kind=m.group(1), expression=raw[m.start():end+1], source=rel, line=line(raw,m.start())))
            for m in CLASS.finditer(s):
                end = close_brace(s, m.end()-1)
                body = s[m.end():end]
                # Depth at each character excludes nested declarations and method bodies.
                depths = [0]
                for c in body:
                    depths.append(depths[-1] + (c == '{') - (c == '}'))
                members = []
                for n in MEMBER.finditer(body):
                    if depths[n.start()] != 0:
                        continue
                    pos = m.end() + n.start()
                    tail = body[n.end():].lstrip()
                    kind = 'event' if 'event' in n.group('modifiers').split() else 'method' if tail.startswith('(') else 'property' if tail.startswith(('{', '=>')) else 'field'
                    stop = re.search(r'[;{\n]', raw[m.end()+n.end():end])
                    decl = raw[pos:m.end()+n.end()] + (raw[m.end()+n.end():m.end()+n.end()+stop.start()] if stop else '')
                    members.append(dict(name=n.group('name'), kind=kind, type=n.group('type'),
                        modifiers=n.group('modifiers').split(), declaration=decl.strip(),
                        metadata=preceding_metadata(raw, pos), line=line(raw,pos)))
                types.append(dict(name=m.group(1), bases=(m.group(2) or '').strip(), source=rel,
                    line=line(raw,m.start()), metadata=preceding_metadata(raw,m.start()), members=members))
    names = {'Компонент', 'RunityComponent', 'MonoBehaviour'}
    while True:
        extra = {t['name'] for t in types if any(re.split(r'[< ,\n]', b.strip())[0].split('.')[-1] in names for b in t['bases'].split(','))}
        if extra <= names:
            break
        names.update(extra)
    components = [t for t in types if t['name'] in names]
    return dict(schema=1, scope='Source declarations, direct members only; conditional compilation and expressions are not evaluated', components=components, menus=menus)

def main():
    p = argparse.ArgumentParser()
    p.add_argument('--root', type=Path, default=Path(__file__).resolve().parent.parent)
    p.add_argument('--output', type=Path, required=True)
    a = p.parse_args()
    existing = a.output / "components.json"
    if existing.exists() and json.loads(existing.read_text(encoding="utf-8")).get("schema", 1) >= 2:
        raise SystemExit("Используйте technical_inventory.py для каталога схемы 2.")
    data = inventory(a.root)
    a.output.mkdir(parents=True, exist_ok=True)
    (a.output / 'components.json').write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding='utf-8')
    rows = ['# Каталог компонентов Runity', '', 'Извлечено из исходников. Методы включают технический API. Значения указаны только при наличии в объявлении. Полноту и доступность в Inspector проверять отдельно.', '', '| Компонент | Базовые типы | Члены | Исходник |', '| --- | --- | ---: | --- |']
    for t in data['components']:
        rows.append(f"| {t['name']} | {t['bases']} | {len(t['members'])} | {t['source']}:{t['line']} |")
    rows.extend(['', f"Объявлений меню и атрибутов контекста: {len(data['menus'])}. Выражения сохранены в JSON без вычисления.", ''])
    (a.output / 'components.md').write_text('\n'.join(rows), encoding='utf-8')
    menu_rows = ['# Меню Runity', '', 'Иерархии объявлений исходников. Проверочные методы MenuItem также перечислены. Фактическая доступность зависит от контекста Unity и условной компиляции.', '']
    groups, unresolved = {}, []
    for m in data['menus']:
        literal = re.match(r'\[\s*(?:MenuItem|AddComponentMenu|ContextMenu)\s*\(\s*"([^"\\]*)"\s*(?=[,)])', m['expression'])
        if not literal:
            unresolved.append(m)
            continue
        path = literal.group(1)
        if not path.strip():
            path = '(пустой путь)'
        else:
            path = path.strip()
        node = groups.setdefault(m['kind'], {})
        for part in path.split('/'):
            node = node.setdefault(part, {})
        node.setdefault(None, []).append(m)
    def render_tree(node, depth=0):
        for name in sorted(k for k in node if k is not None):
            child = node[name]
            menu_rows.append('  ' * depth + '- ' + name)
            for item in child.get(None, []):
                menu_rows.append('  ' * (depth+1) + f"- `{item['expression']}` — {item['source']}:{item['line']}")
            render_tree(child, depth+1)
    for group, tree in sorted(groups.items()):
        menu_rows.extend([f'## {group}', ''])
        render_tree(tree)
        menu_rows.append('')
    menu_rows.extend(['## Неразрешённые выражения и атрибуты без пути', ''])
    for m in unresolved:
        menu_rows.append(f"- `{m['expression']}` — {m['source']}:{m['line']}")
    (a.output / 'menus.md').write_text('\n'.join(menu_rows), encoding='utf-8')
    print(f"Components: {len(data['components'])}; menu attributes: {len(data['menus'])}")

if __name__ == '__main__':
    main()
