"""Compare menu registrations with the 49de7cf inventory. No Unity execution."""
import csv
import json
import re
import subprocess
from pathlib import Path
from component_inventory import mask
from menu_inventory import arguments, literal as resolve_literal

ROOT = Path(__file__).resolve().parents[1]
BASE = 'Assets/Runity/Tools~/Inventory127/menu_details.json'
ATTR = re.compile(r'\[\s*(?:UnityEngine\.|UnityEditor\.)?(MenuItem|AddComponentMenu)\s*\(')
LITERAL = re.compile(r'"(?:\\.|[^"\\])*"')


def scan(path):
    raw = path.read_text(encoding='utf-8-sig')
    masked = mask(raw)
    constants = dict(re.findall(r'const\s+string\s+(\w+)\s*=\s*"([^"]*)"', raw))
    result = []
    for m in ATTR.finditer(masked):
        start = m.end()
        end = masked.find(')', start)
        if end < 0:
            continue
        args = arguments(raw[start:end])
        if not args:
            continue
        path_value = resolve_literal(args[0], constants)
        close = masked.find(']', end)
        if close < 0:
            continue
        validation = len(args) > 1 and args[1].lower() == 'true'
        tail = masked[close + 1:]
        tail = re.sub(r'^\s*(?:\[[^\]]*\]\s*)*', '', tail)
        method = re.search(r'\b(\w+)\s*\(', tail[:350]) if m[1] == 'MenuItem' else None
        result.append(dict(kind=m[1], path=path_value, validation=validation,
                           method=method[1] if method else None,
                           line=raw.count('\n', 0, m.start()) + 1))
    return result


def compare():
    original = json.loads(subprocess.check_output(
        ['git', 'show', '49de7cf:' + BASE], cwd=ROOT, encoding='utf-8'))['menus']
    by_file = {}
    rows = []
    for old in original:
        source = old['source']
        if source not in by_file:
            by_file[source] = scan(ROOT / source) if (ROOT / source).exists() else []
        candidates = [x for x in by_file[source] if x['kind'] == old['kind']
                      and x['validation'] == bool(old.get('validation'))]
        if old['kind'] == 'MenuItem':
            candidates = [x for x in candidates if x['method'] == old.get('method')]
            same = [x for x in candidates if x['path'] == old.get('path')]
            if same:
                candidates = same
            elif len(candidates) > 1:
                # Prefer the same route family when a method has multiple registrations.
                prefix = (old.get('path') or '').split('/')[0]
                matching = [x for x in candidates if (x['path'] or '').split('/')[0] == prefix]
                if matching:
                    candidates = matching
        else:
            candidates = [x for x in candidates if bool(x['path']) == bool(old.get('path'))]
        new = candidates[0] if len(candidates) == 1 else None
        rows.append(dict(source=source, old_line=old['line'], kind=old['kind'],
                         method=old.get('method') or '', old=old.get('path'),
                         new=new['path'] if new else None,
                         new_line=new['line'] if new else '',
                         status='mapped' if new else 'review'))
    return rows


if __name__ == '__main__':
    rows = compare()
    output = ROOT / 'Tools~/MENU_127_MAPPING.csv'
    with output.open('w', encoding='utf-8-sig', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=rows[0].keys())
        writer.writeheader()
        writer.writerows(rows)
    print('Baseline:', len(rows), 'Review:', sum(x['status'] == 'review' for x in rows))
