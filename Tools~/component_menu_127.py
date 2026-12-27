"""Approved AddComponentMenu paths. Empty attributes hide Unity helper components."""
from pathlib import Path
import json
import re

ROOT = Path(__file__).resolve().parents[1]
GROUPS = {
    'Движение': 'Перемещение|Плавное движение|Вращение|Масштабирование|Следование|Наведение|Покачивание|Перетаскивание',
    'Персонажи': 'Персонаж|Передвижение 2D|Передвижение 3D|Бег|Прыжок|Банни-хоп|Лестница|Тело от первого лица|Крепление к гуманоиду',
    'Навигация': 'Брождение|Патрулирование|Преследователь|Выбор ближайшей цели|Навигационная карта|Навигационный агент|Навигационное брождение|Навигационное патрулирование|Препятствие навигации',
    'Камера': 'Камера|Камера вокруг игрока|Обзор мышкой',
    'Транспорт': 'Машина|Лодка',
    'Физика': 'Физическое тело 2D|Физическое тело 3D|Объём плавучести',
    'Физика/Коллайдеры 2D': 'Прямоугольник|Круг|Капсула|Линия|Полигон',
    'Физика/Коллайдеры 3D': 'Куб|Сфера|Капсула|Модель',
    'Физика/Соединения': 'Пружина 2D|Пружина 3D|Шарнир 2D|Шарнир 3D|Верёвка 2D|Жёсткое соединение 3D',
    'Физика/Зоны': 'Зона силы|Конвейер|Односторонняя платформа|Притяжение 2D',
    'Графика': 'Спрайтер|Моделлер|Тайлер|Свет|Свет 2D|Смена материала|Видео',
    'Анимация': 'Аниматор|Аниматор игрока|Проигрыватель кадров',
    'Окружение': 'Вода 2D|Вода 3D|Ветер|Ткань|Небо|Туман',
    'Эффекты': 'Частицы|Линия|След|Мигание|Эффекты экрана',
    'Звук': 'Источник звука|Слушатель звука',
    'Интерфейс': 'Интерфейс|Группа интерфейса|Группа элементов|Расположение|Прокрутка|Игровое меню|Экран загрузки|Окно диалога',
    'Интерфейс/Элементы': 'Текст|Картинка|Кнопка интерфейса|Ввод текста|Галочка|Слайдер|Выпадающий список|Видео с камеры|Вывод значения',
    'Управление': 'Управление|Реакция на клавишу|Реакция на мышь|Курсор|Читер',
    'Игровые механики': 'Взаимодействие|Касание|Поле зрения|Порог координаты|Чекпоинт|Трасса|Таблица рекордов|Собеседник',
    'Бой и здоровье': 'Здоровье|Аптечка|Зона здоровья|Атакер|Луч|Снаряд',
    'Логика': 'Машина состояний|Таймер|Секундомер|Счётчик',
    'Объекты': 'Спавнер|Разрушитель|Выбор|Слот',
    'Инвентарь': 'Инвентарь|Подбираемое|Проверка предмета|Ячейка инвентаря|Блок инвентаря',
    'Задания': 'Журнал заданий|Отметка задания',
    'Сохранения и сцены': 'Сохраняемый|Префабы сохранений|Сцены',
    'Сеть': 'Сеть|Сетевой объект|Сетевой чат',
    'Оптимизация': 'Скрытие вдали|Скрытие за препятствиями',
}
COLLIDERS = {
    'КоллайдерПрямоугольник2D': ('Коллайдеры 2D', 'Прямоугольник'),
    'КоллайдерКруг2D': ('Коллайдеры 2D', 'Круг'),
    'КоллайдерКапсула2D': ('Коллайдеры 2D', 'Капсула'),
    'КоллайдерЛиния2D': ('Коллайдеры 2D', 'Линия'),
    'КоллайдерПолигональный2D': ('Коллайдеры 2D', 'Полигон'),
    'КоллайдерКуб': ('Коллайдеры 3D', 'Куб'),
    'КоллайдерСфера': ('Коллайдеры 3D', 'Сфера'),
    'КоллайдерКапсула': ('Коллайдеры 3D', 'Капсула'),
    'КоллайдерМодели': ('Коллайдеры 3D', 'Модель'),
}
ORDER = ['Движение', 'Персонажи', 'Навигация', 'Камера', 'Транспорт', 'Физика',
         'Графика', 'Анимация', 'Окружение', 'Эффекты', 'Звук', 'Интерфейс',
         'Управление', 'Игровые механики', 'Бой и здоровье', 'Логика', 'Объекты',
         'Инвентарь', 'Задания', 'Сохранения и сцены', 'Сеть', 'Оптимизация']


def priority(path):
    parts = path.split('/')
    target = json.loads((ROOT / 'Tools~/MENU_127_TARGET.json').read_text(encoding='utf8'))
    def leaves(nodes, prefix=''):
        for node in nodes:
            if isinstance(node, str):
                yield prefix + node
            elif node[1]:
                yield from leaves(node[1], prefix + node[0] + '/')
            else:
                yield prefix + node[0]
    siblings = [p for p in leaves(target['Компоненты']) if p.split('/')[0] == parts[0]]
    # Retained commands absent from the approved tree follow the approved entries.
    index = siblings.index(path) if path in siblings else len(siblings)
    return ORDER.index(parts[0]) * 100 + index


def order_attributes(text):
    def replace(m):
        path = m[2]
        if not path.startswith('  Runity/'):
            return m[0]
        value = priority(path[len('  Runity/'):])
        return m[1] + '"' + path + '", ' + str(value) + ')]'
    return re.sub(r'(?m)^(\s*\[(?:UnityEngine\.)?AddComponentMenu\s*\(\s*)"([^"]+)"(?:\s*,\s*\d+)?\s*\)\]', replace, text)


def paths():
    result = {}
    for group, names in GROUPS.items():
        if group.startswith('Физика/Коллайдеры'):
            continue
        for name in names.split('|'):
            if name in result:
                raise ValueError(name)
            result[name] = group + '/' + name
    return result


def update():
    names = paths()
    changes = []
    for path in (ROOT / 'Runtime').rglob('*.cs'):
        raw = path.read_bytes()
        if b'AddComponentMenu' not in raw:
            continue
        text = raw.decode('utf-8')
        def replace(m):
            old = m[1]
            if not old.strip():
                return m[0]
            if path.stem in COLLIDERS:
                group, name = COLLIDERS[path.stem]
                target = 'Физика/' + group + '/' + name
            else:
                label = old.split('/')[-1]
                matches = [n for n in names if n.casefold().replace(' ', '').replace('-', '') == label.casefold().replace(' ', '').replace('-', '')]
                if len(matches) != 1:
                    raise ValueError((str(path), label, matches))
                target = names[matches[0]]
            return m[0].replace(old, '  Runity/' + target, 1)
        updated = re.sub(r'(?m)^\s*\[(?:UnityEngine\.)?AddComponentMenu\s*\(\s*"([^"]*)"', replace, text)
        updated = order_attributes(updated)
        if updated != text:
            path.write_bytes(updated.encode('utf-8'))
            changes.append(path)
    return changes


if __name__ == '__main__':
    print('Updated files:', len(update()))
