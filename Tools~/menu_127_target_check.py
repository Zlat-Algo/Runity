"""Check approved menu leaves against literal and constant C# registrations."""
import json
import re
from pathlib import Path
from component_inventory import mask
from menu_inventory import literal

ROOT = Path(__file__).resolve().parents[1]
ATTR = re.compile(r'\[\s*(?:UnityEngine\.|UnityEditor\.)?(MenuItem|AddComponentMenu)\s*\(')
STRING = re.compile(r'"(?:\\.|[^"\\])*"')


def leaves(nodes, prefix=''):
    for node in nodes:
        if isinstance(node, str):
            yield prefix + node
        else:
            name, children = node
            if children:
                yield from leaves(children, prefix + name + '/')
            else:
                yield prefix + name


def registrations():
    result = []
    for folder in ('Runtime', 'Editor'):
        for path in (ROOT / folder).rglob('*.cs'):
            raw = path.read_text(encoding='utf-8-sig')
            if 'MenuItem' not in raw and 'AddComponentMenu' not in raw:
                continue
            masked = mask(raw)
            constants = {}
            for name, expr in re.findall(r'const\s+string\s+(\w+)\s*=\s*([^;]+);', raw):
                value = literal(expr, constants)
                if value is not None:
                    constants[name] = value
            for match in ATTR.finditer(masked):
                end = masked.find(')', match.end())
                if end < 0:
                    continue
                args = raw[match.end():end].split(',')
                if len(args) > 1 and args[1].strip() == 'true':
                    continue
                value = literal(args[0].strip(), constants)
                if value:
                    result.append((match[1], value, path.relative_to(ROOT).as_posix()))
    return result


def check():
    target = json.loads((ROOT / 'Tools~/MENU_127_TARGET.json').read_text(encoding='utf8'))
    actual = registrations()
    expected = []
    for section, prefix in [('Создание объектов', 'GameObject/Runity/'),
                            ('Компоненты', '  Runity/'),
                            ('Ассеты', 'Assets/Runity/'),
                            ('Верхнее меню', 'Runity/')]:
        for leaf in leaves(target[section]):
            expected.append(prefix + leaf)
    paths = {path for _, path, _ in actual}
    return expected, [path for path in expected if path not in paths], actual


if __name__ == '__main__':
    expected, missing, _ = check()
    print('Target leaves:', len(expected), 'Missing:', len(missing))
    for path in missing:
        print(path)
    raise SystemExit(bool(missing))
