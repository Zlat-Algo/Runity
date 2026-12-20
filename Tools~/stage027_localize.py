"""Build a reviewed Russian naming plan for the bundled standalone clips.

Run before the Unity migration in a disposable copy. The plan includes the
original GUIDs. Unity must rename the binary clips through AssetDatabase.
"""
import argparse
import json
import re
from pathlib import Path

PHRASES = {
    "Walk": "Ходьба", "Run": "Бег", "Strafe Run": "Боковой бег",
    "Sprint": "Спринт", "Idle": "Покой", "Idle Idle": "Переход между позами покоя",
    "Object Grip Shoulder": "Удержание предмета у плеча",
    "Death": "Смерть", "Dance": "Танец", "Dance Pose": "Танцевальная поза",
    "Hammering Ground": "Работа молотом по земле", "Magic Attack": "Магическая атака",
    "Attack": "Атака", "Combat Idle": "Боевая стойка",
    "Fishing Pull Out": "Вытягивание при рыбалке", "Jump": "Прыжок",
    "Sheathe": "Убирание снаряжения", "Turn": "Поворот", "Unsheathe": "Извлечение снаряжения",
    "Damage": "Получение урона", "Farming With Plow": "Пахота",
    "Fishing": "Рыбалка", "Gathering": "Сбор", "Idle Action": "Действие в покое",
    "Magic Attack Cast": "Произнесение заклинания атаки", "Bow Idle": "Покой с луком",
    "Bow Shot": "Выстрел из лука", "Casting": "Произнесение заклинания",
    "Combat Damage": "Получение урона в бою", "Fall": "Падение",
    "Gun Aim": "Прицеливание из пистолета", "Gun Aim Shoot": "Выстрел из пистолета",
    "Gun Reload": "Перезарядка пистолета", "Jump Land": "Приземление после прыжка",
    "Magic Attack Call": "Призыв", "Magic Attack Omni": "Круговая магическая атака",
    "Mining Hand Ground": "Добыча одной рукой у земли",
    "Mining Hand Wall": "Добыча одной рукой у стены", "Object Book": "Удержание книги",
    "Talk": "Разговор", "Object Grip Hands": "Удержание предмета двумя руками",
    "Assault Rifle Aim": "Прицеливание из автоматической винтовки",
    "Assault Rifle Aim Shoot": "Выстрел из автоматической винтовки",
    "Assault Rifle Reload": "Перезарядка автоматической винтовки",
    "Attack Polearm": "Атака древковым снаряжением", "Attack Shield": "Атака со щитом",
    "Bazooka Aim": "Прицеливание из пускового снаряжения",
    "Bazooka Aim Shoot": "Выстрел из пускового снаряжения",
    "Bazooka Reload": "Перезарядка пускового снаряжения",
    "Bow Shot Hold": "Удержание натянутого лука",
    "Casting Damage": "Получение урона при заклинании", "Casting Idle": "Стойка заклинателя",
    "Combat Death": "Смерть в бою", "Combat Idle Polearm": "Стойка с древковым снаряжением",
    "Dual Gun Aim": "Прицеливание из двух пистолетов",
    "Dual Gun Aim Shoot": "Выстрел из двух пистолетов",
    "Dual Gun Reload": "Перезарядка двух пистолетов",
    "Fishing Fighting": "Вываживание рыбы", "Fishing Throw": "Заброс удочки",
    "Hands Closed": "Сжатые кисти", "Idle Military Idle": "Переход в военную стойку",
    "Magic Attack Call Cast": "Произнесение заклинания призыва",
    "Magic Attack Omni Cast": "Произнесение кругового заклинания",
    "Military Idle": "Военная стойка", "Military Idle Idle": "Переход в покой",
    "Rifle Aim": "Прицеливание из винтовки", "Rifle Aim Shoot": "Выстрел из винтовки",
    "Rifle Reload": "Перезарядка винтовки", "Sheathe Hips": "Убирание снаряжения у пояса",
    "Throw Ball": "Бросок мяча", "Throw Ball Hold": "Удержание мяча",
    "Throw Boomerang": "Бросок бумеранга", "Throw Boomerang Catch": "Ловля бумеранга",
    "Throw Boomerang Hold": "Удержание бумеранга", "Throw Boomerang Wait": "Ожидание бумеранга",
    "Throw Grenade": "Бросок гранаты", "Throw Spear": "Бросок копья",
    "Throw Spear Hold": "Удержание копья", "Throw Weapon": "Бросок снаряжения",
    "Throw Weapon Hold": "Удержание снаряжения перед броском",
    "Unsheathe Hips": "Извлечение снаряжения у пояса", "Weapon Hold": "Удержание снаряжения",
    "Weapon Hold Assault Rifle": "Удержание автоматической винтовки",
    "Weapon Hold Bazooka": "Удержание пускового снаряжения",
    "Weapon Hold Polearm": "Удержание древкового снаряжения",
    "Weapon Hold Rifle": "Удержание винтовки", "Unarmed Attack": "Атака без оружия",
    "Mining Hand": "Добыча одной рукой", "Ground": "у земли", "Wall": "у стены",
    "Land": "приземление", "Hold": "удержание", "Catch": "ловля",
    "Wait": "ожидание", "Cast": "произнесение", "Action": "действие",
}
PREFIX = {
    "HumanM": "человек, мужчина", "HumanF": "человек, женщина", "Human": "человек",
    "DwarfM": "гном, мужчина", "DwarfF": "гном, женщина", "Dwarf": "гном",
    "Giant": "великан", "Skeleton": "скелет", "Zombie": "зомби",
}
MOD = {
    "L": "слева", "R": "справа", "Left": "влево", "Right": "вправо",
    "Forward": "вперёд", "Backward": "назад", "Back": "сзади",
    "Direct": "прямо", "Begin": "начало", "Loop": "цикл", "Stop": "завершение",
    "Load": "подготовка", "Release": "выпуск", "Enter": "вход", "Exit": "выход",
    "A": "вариант А", "B": "вариант Б", "C": "вариант В", "M": "вариант М",
}
TOKEN = re.compile(r"[A-Z]+(?=[A-Z][a-z]|\d|$)|[A-Z]?[a-z]+|[A-Z]|\d+")
IGNORE = set(MOD) | {"H", "One"}


def translate_part(part):
    tokens = TOKEN.findall(part)
    words = [t for t in tokens if not t.isdigit() and t not in IGNORE]
    phrase = " ".join(words)
    if not phrase:
        return " ".join(MOD[t] if t in MOD else t for t in tokens)
    if phrase not in PHRASES:
        raise ValueError(f"Unknown phrase {phrase!r} in {part!r}")
    numbers, modifiers = [], []
    for i, t in enumerate(tokens):
        if t.isdigit():
            if i + 1 < len(tokens) and tokens[i + 1] == "H":
                modifiers.append(f"{int(t)} " + ("рука" if int(t) == 1 else "руки"))
            else:
                numbers.append(t)
        elif t in MOD:
            modifiers.append(MOD[t])
    return " ".join([PHRASES[phrase], *numbers, *modifiers])


def translate(stem):
    prefix, name = stem.split("@", 1)
    parts = re.split(r"\s+-\s+|(?<=\d)-(?=[A-Z])", name)
    title = " — ".join(translate_part(p) for p in parts)
    return f"{title} ({PREFIX[prefix]})"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("root", type=Path, help="Runity package root")
    parser.add_argument("plan", type=Path, help="Output plan outside the package")
    parser.add_argument("catalog", type=Path, help="Output runtime alias catalog")
    args = parser.parse_args()
    entries, aliases, names = [], [], set()
    for path in sorted((args.root / "Runtime" / "Персонажи").rglob("*.anim")):
        old = path.stem
        if "@" not in old:
            raise ValueError(f"Unexpected clip name: {path}")
        name = translate(old)
        if name in names:
            raise ValueError(f"Duplicate translated name: {name}")
        names.add(name)
        guid = re.search(r"^guid:\s*([0-9a-f]{32})", Path(str(path) + ".meta").read_text(encoding="utf-8-sig"), re.M).group(1)
        target = path.with_name(name + ".anim")
        if target.exists():
            raise ValueError(f"Target exists: {target}")
        entries.append({"from": path.relative_to(args.root).as_posix(), "to": target.relative_to(args.root).as_posix(),
                        "old": old, "name": name, "guid": guid})
        aliases.append({"old": old, "name": name, "guid": guid})
    if not entries:
        raise ValueError("No clips found")
    args.plan.write_text(json.dumps({"entries": entries}, ensure_ascii=False, indent=2), encoding="utf-8")
    args.catalog.write_text(json.dumps({"entries": aliases}, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Planned {len(entries)} clips")


if __name__ == "__main__":
    main()
