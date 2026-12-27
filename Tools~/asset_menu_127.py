"""Set Project menu priorities from the approved hierarchy."""
import json
import re
from pathlib import Path
from menu_127_target_check import leaves

ROOT = Path(__file__).resolve().parents[1]


def priorities():
    target = json.loads((ROOT / 'Tools~/MENU_127_TARGET.json').read_text(encoding='utf8'))
    nodes = target['Ассеты']
    result = {}
    group = 0
    root_index = 0
    for node in nodes:
        if isinstance(node, str) or not node[1]:
            name = node if isinstance(node, str) else node[0]
            result['Assets/Runity/' + name] = -1500 + group * 30 + root_index
            root_index += 1
        else:
            for index, name in enumerate(leaves([node])):
                result['Assets/Runity/' + name] = -1500 + group * 30 + index
            group += 1
    return result


def update():
    values = priorities()
    pattern = re.compile(r'\[MenuItem\("(Assets/Runity/[^"]+)"(?:,\s*(true|false)(?:,\s*-?\d+)?)?\)\]')
    for folder in ('Runtime', 'Editor'):
        for path in (ROOT / folder).rglob('*.cs'):
            raw = path.read_bytes()
            if b'Assets/Runity/' not in raw:
                continue
            text = raw.decode('utf8')
            def replace(match):
                name, validation = match.groups()
                if validation == 'true':
                    return match[0]
                value = values.get(name, -1000)
                return '[MenuItem("' + name + '", false, ' + str(value) + ')]'
            updated = pattern.sub(replace, text)
            if updated != text:
                path.write_bytes(updated.encode('utf8'))


if __name__ == '__main__':
    update()
