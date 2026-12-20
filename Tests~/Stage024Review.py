"""Build the contextual review from the Stage 023 inventory and Stage 024 decisions.

Run with --bindings <Unity Audit output> --report <destination>. The TSV contains
the reviewed use cases and explicit routine and occasional tuning decisions.
"""
import argparse
import collections
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parent


def inventory():
    rows, native, component = {}, [], None
    for line in (ROOT / 'Stage023Inventory.md').read_text(encoding='utf8').splitlines():
        if line.startswith('## '):
            component = line[3:].strip()
        if not line.startswith('| '):
            continue
        cells = [s.strip() for s in line.strip('|').split('|')]
        if component == 'Настройки Unity':
            if len(cells) == 2 and cells[0] != 'Компонент Unity':
                native.append(cells)
        elif len(cells) == 3 and cells[0] != 'Поле' and component:
            rows[component, cells[0]] = (cells[1], cells[2])
    return rows, native


def cases():
    result = {}
    for line in (ROOT / 'Stage024Cases.tsv').read_text(encoding='utf8').splitlines():
        if not line or line.startswith('#'):
            continue
        name, task, routine, fine = line.split('|')
        result[name] = (task, set(routine.split()), set(fine.split()))
    result['ОтображениеЗначения'] = result['ВыводЗначения']
    return result


def clarity_review(fields):
    reviewed, issues = set(), {}
    for line in (ROOT / 'Stage024Clarity.tsv').read_text(encoding='utf8').splitlines():
        if not line or line.startswith('#'):
            continue
        component, *notes = line.split('|')
        if component in reviewed:
            raise ValueError('Повтор оценки ' + component)
        reviewed.add(component)
        for note in notes:
            field, reason = note.split('=', 1)
            if (component, field) not in fields:
                raise ValueError('Нет поля для оценки ' + component + '.' + field)
            issues[component, field] = reason
    return reviewed, issues


def bindings(path):
    if not path:
        return {}
    data = json.loads(path.read_text(encoding='utf8-sig'))
    if data['errors']:
        raise ValueError(data['errors'])
    return {(r['component'], r['member']): r for r in data['items']}


def escape(value):
    return str(value or '—').replace('|', '∣').replace('\n', ' ')


def render(linked):
    fields, native = inventory()
    policy = (ROOT.parent / 'Runtime/Scripts/Мамыпапы/ПолитикаИнспектора.cs').read_text(encoding='utf8-sig')
    hints = {(component, field): (label, hint) for component, field, label, hint in re.findall(
        r'\[\("([^"]+)",\s*"([^"]+)"\)\]\s*=\s*\("([^"]+)",\s*"([^"]+)"\)', policy)}
    labels = {(component, field): label for component, field, label in re.findall(
        r'\[\("([^"]+)",\s*"([^"]+)"\)\]\s*=\s*"([^"]+)"', policy)}
    # New settings since the inventory.
    for component in ('ВыводЗначения', 'ОтображениеЗначения'):
        fields[component, 'еслиНедоступно'] = ('Если значение недоступно',
            'Запасная надпись при удалении источника, пустом значении или ошибке чтения.')
    decisions = cases()
    reviewed, issues = clarity_review(fields)
    groups = collections.defaultdict(list)
    native_links = collections.defaultdict(list)
    storage_links = collections.defaultdict(set)
    if linked and set(fields) - set(linked):
        raise ValueError('В данных Unity отсутствуют поля: ' + str(sorted(set(fields) - set(linked))))
    for (component, field), (label, hint) in fields.items():
        if component not in decisions:
            raise ValueError('Нет сценария ' + component)
        task, routine, fine = decisions[component]
        if component not in reviewed:
            raise ValueError('Описание компонента не проверено ' + component)
        label, hint = hints.get((component, field), hints.get(
            ('ВыводЗначения', field) if component == 'ОтображениеЗначения' else (component, field), (label, hint)))
        label = labels.get((component, field), labels.get(
            ('ВыводЗначения', field) if component == 'ОтображениеЗначения' else (component, field), label))
        if routine & fine:
            raise ValueError('Пересечение решений ' + component)
        frequency = 'Часто при настройке' if field in routine else 'Редкая доводка' if field in fine else 'По задаче'
        place = 'Прочее' if field in fine else 'Основные в нужном режиме'
        # Решения по описаниям записаны после просмотра подсказок в сценарии.
        if (component, field) in issues:
            clarity = 'Уточнить — ' + issues[component, field]
        else:
            clarity = 'Результат описан для сценария'
        link = linked.get((component, field))
        if link is None:
            duplicate = 'Связь не проверена'
        else:
            parts = []
            if link['fields']:
                parts.append('Хранение ' + ', '.join(sorted(set(link['fields']))))
                for path in link['fields']:
                    storage_links[component, path].add(field)
            if link['native']:
                parts.append('Связано с Unity ' + ', '.join(sorted(set(link['native']))))
                for path in link['native']:
                    native_links[path].append(component + '.' + field)
                    storage_links[component, path].add(field)
            duplicate = ', '.join(parts) or 'Связь не найдена'
        if (component, field) == ('Прыжок', 'прыжковВВоздухеОсталось'):
            frequency, place = 'Состояние игры', 'Прочее, только чтение'
        if (component, field) == ('Таймер', 'старыеДействия'):
            frequency, place = 'При переносе', 'При наличии старых действий'
        groups[component].append((field, label, frequency, clarity, place, duplicate, hint))
    for component, (task, routine, fine) in decisions.items():
        actual = {field for name, field in fields if name == component}
        unknown = (routine | fine) - actual
        if unknown:
            raise ValueError(f'{component}: неизвестные поля {sorted(unknown)}')
    lines = ['# Контекстный аудит Runity 1.13.12', '',
        'Сценарий задаёт обычную задачу новичка. Частота относится к настройке в этом сценарии. '
        'Доводка нужна при специальных требованиях. Остальные поля нужны при выборе соответствующей возможности или реакции.', '',
        'Ясность оценивается по смыслу подписи и подсказки в сценарии. Для событий проверяется условие '
        'срабатывания. У замечаний указано, какой пример или пояснение требуется. '
        'Наблюдения за новичками не проводились. Раздел показывает рекомендуемое размещение.', '',
        'Связи получены из сериализованных полей и механизма сопоставления Unity. Они показывают возможное '
        'хранение или представление, доступность зависит от режима и конкретного редактора.', '']
    for component, rows in groups.items():
        lines += ['## ' + component, '', 'Задача — ' + decisions[component][0] + '.', '',
            '| Поле | Подпись | Частота | Ясность | Раздел | Связи | Практический смысл |',
            '|---|---|---|---|---|---|---|']
        lines += ['| ' + ' | '.join(map(escape, row)) + ' |' for row in rows]
        lines.append('')
    lines += ['## Общие источники хранения', '',
        'Совпадение пути требует проверки смысла двух полей.', '']
    shared = {(c, p): names for (c, p), names in storage_links.items() if len(names) > 1}
    for (component, path), names in sorted(shared.items()):
        explanation = ('Знак задаёт притяжение, модуль задаёт силу.' if component == 'Притяжение2D'
            and set(names) == {'притягивает', 'сила'} else 'Проверить совместное использование.')
        lines.append('- ' + component + ' · ' + path + ' · ' + ', '.join(sorted(names)) + '. ' + explanation)
    lines.append('')
    lines += ['## Настройки Unity', '',
        'Связанные поля показывают, какие значения уже представлены в Runity. Остальные настройки '
        'доступны через «Прочее» или штатный инспектор Unity. Служебные поля могут быть скрыты Unity. '
        'Сложные модули редактируются в инспекторе Unity.', '',
        '| Компонент Unity | Путь | Связанные поля Runity |', '|---|---|---|']
    for component, path in native:
        names = ', '.join(sorted(set(native_links.get(component + '/' + path, []))))
        lines.append('| ' + ' | '.join(map(escape, (component, path, names or 'Прямой связи нет'))) + ' |')
    return '\n'.join(lines) + '\n'


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--bindings', type=Path)
    parser.add_argument('--report', required=True, type=Path)
    args = parser.parse_args()
    args.report.write_text(render(bindings(args.bindings)), encoding='utf8')
