"""Approved top menu paths and retained commands for Runity 1.27."""
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
PATHS = {
    'Runity/Поиск компонентов': 'Runity/Поиск компонентов',
    'Runity/Изображения/Редактор картинок': 'Runity/Редакторы/Редактор картинок',
    'Runity/Изображения/Атлас картинок': 'Runity/Редакторы/Атлас картинок',
    'Runity/Звук/Редактор звука': 'Runity/Редакторы/Редактор звука',
    'Runity/Игровые данные/Редактор': 'Runity/Редакторы/Редактор игровых данных',
    'Window/Runity/Редактор анимаций гуманоидов': 'Runity/Редакторы/Редактор анимаций гуманоидов',
    'Window/Runity/Редактор поз гуманоидов': 'Runity/Редакторы/Редактор поз гуманоидов',
    'Runity/Анимация/Нарезка анимации': 'Runity/Редакторы/Нарезка анимации',
    'Runity/Редакторы/Модели и ProBuilder': 'Runity/Редакторы/Модели и ProBuilder',
    'Runity/Проект/Список сцен': 'Runity/Проект/Список сцен',
    'Runity/Проект/Пакеты и зависимости': 'Runity/Проект/Пакеты и зависимости',
    'Runity/Подготовка и сборка игры': 'Runity/Проект/Подготовка и сборка игры',
    'Runity/Обновить каталог вещей': 'Runity/Проект/Обновить каталог вещей',
    'Runity/Подготовить префабы сохранений': 'Runity/Проект/Подготовить префабы сохранений',
    'Runity/Настройки/Графика': 'Runity/Настройки/Графика',
    'Runity/Настройки/Проект': 'Runity/Настройки/Проект',
    'Runity/Распаковывать архивы в проекте': 'Runity/Настройки/Автоматизация/Распаковывать архивы',
    'Runity/Распаковывать модели в проекте': 'Runity/Настройки/Автоматизация/Распаковывать модели',
    'Runity/Переводить webp и webm в понятные Unity форматы': 'Runity/Настройки/Автоматизация/Конвертировать WebP и WebM',
    'Runity/Сами ставить нужные пакеты Unity': 'Runity/Настройки/Автоматизация/Устанавливать нужные пакеты Unity',
    'Runity/Диагностика/Проверить сцену': 'Runity/Диагностика/Проверить сцену',
    'Runity/Диагностика/Советник по оптимизации': 'Runity/Диагностика/Советник по оптимизации',
    'Runity/Изменения Play Mode': 'Runity/Диагностика/Изменения Play Mode',
    'Runity/Проверить зависимости Unity': 'Runity/Диагностика/Проверить зависимости Unity',
    'Runity/Проект/Обновить проект': 'Runity/Обслуживание/Обновить проект',
    'Runity/Проект/Повторить обновление версии': 'Runity/Обслуживание/Повторить обновление версии',
    'Runity/Аналоги Runity/Добавить выделенным объектам': 'Runity/Обслуживание/Аналоги Runity/Добавить выделенным объектам',
    'Runity/Аналоги Runity/Добавить на всю сцену': 'Runity/Обслуживание/Аналоги Runity/Добавить на всю сцену',
    'Tools/Runity/Восстановить сохранение изображений': 'Runity/Обслуживание/Восстановить сохранение изображений',
    'Window/Runity/Восстановить анимацию': 'Runity/Обслуживание/Восстановить анимацию',
    'Runity/Проект/Стереть сохранения': 'Runity/Обслуживание/Стереть сохранения',
    'Runity/Справка': 'Runity/Справка',
}

# Unity sorts siblings by priority and inserts separators across priority gaps.
ORDER = ['Поиск компонентов', 'Редакторы', 'Проект', 'Настройки', 'Диагностика', 'Обслуживание', 'Справка']
CHILDREN = {
    'Редакторы': ['Редактор картинок', 'Атлас картинок', 'Редактор звука', 'Редактор игровых данных', 'Редактор анимаций гуманоидов', 'Редактор поз гуманоидов', 'Нарезка анимации', 'Модели и ProBuilder'],
    'Проект': ['Список сцен', 'Пакеты и зависимости', 'Подготовка и сборка игры', 'Обновить каталог вещей', 'Подготовить префабы сохранений'],
    'Настройки': ['Графика', 'Проект', 'Автоматизация'],
    'Автоматизация': ['Распаковывать архивы', 'Распаковывать модели', 'Конвертировать WebP и WebM', 'Устанавливать нужные пакеты Unity'],
    'Диагностика': ['Проверить сцену', 'Советник по оптимизации', 'Изменения Play Mode', 'Проверить зависимости Unity'],
    'Обслуживание': ['Обновить проект', 'Повторить обновление версии', 'Аналоги Runity', 'Восстановить сохранение изображений', 'Восстановить анимацию', 'Стереть сохранения'],
    'Аналоги Runity': ['Добавить выделенным объектам', 'Добавить на всю сцену'],
}


def priority(path):
    parts = path.split('/')
    if len(parts) < 2 or parts[0] != 'Runity' or parts[1] not in ORDER:
        return None
    value = (ORDER.index(parts[1]) + 1) * 100
    if len(parts) > 2 and parts[1] in CHILDREN:
        value += CHILDREN[parts[1]].index(parts[2])
    if len(parts) > 3 and parts[2] in CHILDREN:
        value += CHILDREN[parts[2]].index(parts[3])
    return value


def order_attributes(text):
    constants = dict(re.findall(r'const\s+string\s+(\w+)\s*=\s*"([^"]+)"', text))
    def replace(match):
        expression, validation = match[1], match[2]
        if validation == 'true':
            return match[0]
        path = expression[1:-1] if expression.startswith('"') else constants.get(expression)
        if not path or path not in PATHS.values():
            return match[0]
        value = priority(path)
        if value is None:
            return match[0]
        return '[MenuItem(' + expression + ', false, ' + str(value) + ')]'
    return re.sub(r'\[MenuItem\(("[^"]+"|\w+)(?:,\s*(true|false)(?:,\s*\d+)?)?\)\]', replace, text)


def update():
    for folder in ('Runtime', 'Editor'):
        for path in (ROOT / folder).rglob('*.cs'):
            raw = path.read_bytes()
            text = raw.decode('utf-8')
            for old, new in PATHS.items():
                if old != new:
                    text = text.replace('"' + old + '"', '"' + new + '"')
            text = order_attributes(text)
            if text.encode('utf-8') != raw:
                path.write_bytes(text.encode('utf-8'))


if __name__ == '__main__':
    update()
