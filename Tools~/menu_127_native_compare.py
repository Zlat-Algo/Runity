"""Compare Unity GetSubmenus output with the approved leaf sequence."""
import argparse
import json
from pathlib import Path
from menu_127_target_check import ROOT, leaves


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('log', type=Path)
    args = parser.parse_args()
    target = json.loads((ROOT / 'Tools~/MENU_127_TARGET.json').read_text(encoding='utf8'))
    lines = args.log.read_text(encoding='utf-8-sig', errors='replace').splitlines()
    errors = 0
    for section, root in [('Создание объектов', 'GameObject/Runity'), ('Ассеты', 'Assets/Runity'),
                          ('Верхнее меню', 'Runity'), ('Компоненты', 'Component/  Runity')]:
        marker = 'Runity 1.27 native menu ' + root + ': '
        line = next((line for line in lines if line.startswith(marker)), None)
        if line is None:
            print(root, 'no native enumeration')
            errors += 1
            continue
        expected = [root + '/' + name for name in leaves(target[section])]
        actual = line[len(marker):].split(' | ')
        positions = {path: i for i, path in enumerate(expected)}
        found = [path for path in actual if path in positions]
        missing = [path for path in expected if path not in found]
        inversions = [(a, b) for a, b in zip(found, found[1:]) if positions[a] > positions[b]]
        print(root, 'found', len(found), '/', len(expected), 'adjacent inversions', len(inversions))
        for item in missing + inversions:
            print(' ', item)
        errors += len(missing) + len(inversions)
    raise SystemExit(bool(errors))


if __name__ == '__main__':
    main()
