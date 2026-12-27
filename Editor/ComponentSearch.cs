using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Runity.ComponentSearch
{
    /// <summary>Описание компонента, доступного в штатном меню Add Component.</summary>
    public sealed class ComponentEntry
    {
        public Type Type { get; }
        public string Name { get; }
        public string Category { get; }
        public string Description { get; }
        public string Hint { get; }
        public string[] Aliases { get; }
        internal readonly string[] ShortNameWords, ShortAliasWords, ShortCategoryWords;

        public ComponentEntry(Type type, string name, string category, string description, string hint, string[] aliases)
        {
            Type = type;
            Name = name;
            Category = category;
            Description = description ?? "";
            Hint = hint ?? "";
            Aliases = aliases ?? Array.Empty<string>();
            ShortNameWords = ComponentSearch.Normalize(name + " " + type.Name).Split(' ');
            ShortAliasWords = Aliases.SelectMany(a => ComponentSearch.Normalize(a).Split(' ')).ToArray();
            ShortCategoryWords = ComponentSearch.Normalize(category).Split(' ');
        }
    }

    /// <summary>Поиск по названию, поисковым фразам, категории и описанию.</summary>
    public static class ComponentSearch
    {
        static readonly Regex Camel = new Regex(@"(?<=[\p{Ll}])(?=\p{Lu})");
        static readonly Regex Words = new Regex(@"[\p{L}\p{N}]+");
        static readonly HashSet<string> EmptyWords = new HashSet<string>(StringComparer.Ordinal)
            { "в", "на", "для", "и", "с", "со", "по", "к", "из", "у", "как", "чтобы", "сделать" };
        static readonly string[] Endings =
        {
            "иями", "ями", "ами", "ого", "ему", "ому", "иях", "ением", "ения", "ение", "ьем", "ать", "ять", "ить",
            "ает", "яет", "ит", "ет", "ют", "ут", "ым", "им", "ой", "ей", "ью", "ья", "ье", "ия", "ии",
            "ах", "ях", "ов", "ев", "ам", "ям", "ом", "ем", "ую", "юю", "ая", "яя", "ое", "ее", "ые", "ие",
            "а", "я", "ы", "и", "у", "ю", "е", "о", "ь"
        };

        // Search fields are immutable strings. Bound caches also cover repeated
        // queries without retaining arbitrary input indefinitely.
        static readonly Dictionary<string, string> normalizedCache = new(StringComparer.Ordinal);
        static readonly Dictionary<string, string[]> termsCache = new(StringComparer.Ordinal);
        static readonly Dictionary<string, string> stemsCache = new(StringComparer.Ordinal);
        const int CacheLimit = 8192;

        public static string Normalize(string text)
        {
            text ??= "";
            if (normalizedCache.TryGetValue(text, out string result)) return result;
            string spaced = Camel.Replace(text, " ").ToLowerInvariant().Replace('ё', 'е');
            result = string.Join(" ", Words.Matches(spaced).Cast<Match>().Select(m => m.Value));
            if (text.Length <= 256)
            {
                if (normalizedCache.Count >= CacheLimit) normalizedCache.Clear();
                normalizedCache[text] = result;
            }
            return result;
        }

        static string Stem(string word)
        {
            if (stemsCache.TryGetValue(word, out string result)) return result;
            result = StemUncached(word);
            if (word.Length <= 64)
            {
                if (stemsCache.Count >= CacheLimit) stemsCache.Clear();
                stemsCache[word] = result;
            }
            return result;
        }

        static string StemUncached(string word)
        {
            // Частые формы глаголов в пользовательских запросах.
            if (Regex.IsMatch(word, @"^(показать|покажи|показыва(ть|ет|ют|й)|покажет|отобразить|отображать|отображает)$")) return "показ";
            if (Regex.IsMatch(word, @"^(открыть|открой|открыва(ть|ет|ют|й)|открывается|открывание)$")) return "откры";
            if (Regex.IsMatch(word, @"^(падать|падает|падают|падение|падения|падал|падала|падай)$")) return "пад";
            if (word.Length < 5) return word;
            foreach (string ending in Endings)
                if (word.Length - ending.Length >= 4 && word.EndsWith(ending, StringComparison.Ordinal))
                    return word.Substring(0, word.Length - ending.Length);
            return word;
        }

        static string[] Terms(string text)
        {
            text ??= "";
            if (termsCache.TryGetValue(text, out string[] result)) return result;
            result = Normalize(text).Split(' ')
                .Where(w => w.Length > 0 && !EmptyWords.Contains(w)).ToArray();
            if (text.Length <= 256)
            {
                if (termsCache.Count >= CacheLimit) termsCache.Clear();
                termsCache[text] = result;
            }
            return result;
        }

        static bool Matches(string query, string candidate, bool allowShortPrefix)
        {
            if (query == candidate) return true;
            if ((query.Length >= 3 || allowShortPrefix && query.Length >= 2) && candidate.StartsWith(query, StringComparison.Ordinal)) return true;
            return Stem(query) == Stem(candidate);
        }

        static bool Covers(string[] query, string field)
        {
            if (query.Length == 0) return false;
            string[] words = Terms(field);
            return query.All(q => words.Any(w => Matches(q, w, query.Length > 1)));
        }

        static bool SameTerms(string[] query, string field) =>
            query.Select(Stem).SequenceEqual(Terms(field).Select(Stem));

        static bool PhrasePrefix(string[] query, string field)
        {
            string[] words = Terms(field);
            return query.Length <= words.Length &&
                query.Select((word, i) => Matches(word, words[i], query.Length > 1)).All(match => match);
        }

        static int Score(ComponentEntry entry, string normalized, string[] terms)
        {
            string name = Normalize(entry.Name), type = Normalize(entry.Type.Name);
            if (normalized == name || normalized == type) return 1000;
            if (entry.Aliases.Any(a => Normalize(a) == normalized)) return 900;
            if (entry.Aliases.Any(a => SameTerms(terms, a))) return 850;
            if (name.StartsWith(normalized + " ", StringComparison.Ordinal) ||
                type.StartsWith(normalized + " ", StringComparison.Ordinal)) return 800;
            if (Covers(terms, entry.Name) || Covers(terms, entry.Type.Name)) return 750;
            if (entry.Aliases.Any(a => PhrasePrefix(terms, a))) return 700;
            if (entry.Aliases.Any(a => Covers(terms, a))) return 650;
            if (terms.Contains("не")) return 0;
            if (Covers(terms, entry.Category)) return 550;
            if (Covers(terms, entry.Description)) return 500;
            return 0;
        }

        static int ShortScore(ComponentEntry entry, string query)
        {
            // Короткий ввод ищем по словам, включая однобуквенные запросы.
            int Match(string[] words, int exact, int prefix, int contains)
            {
                int best = 0;
                foreach (string word in words)
                {
                    if (word == query) best = Math.Max(best, exact);
                    else if (word.StartsWith(query, StringComparison.Ordinal)) best = Math.Max(best, prefix);
                    else if (query.Length == 2 && word.IndexOf(query, StringComparison.Ordinal) >= 0)
                        best = Math.Max(best, contains);
                }
                return best;
            }
            return Math.Max(Match(entry.ShortNameWords, 1000, 800, 450),
                Math.Max(Match(entry.ShortAliasWords, 700, 600, 300),
                    Match(entry.ShortCategoryWords, 500, 400, 200)));
        }

        public static List<ComponentEntry> Find(IEnumerable<ComponentEntry> entries, string query)
        {
            string normalized = Normalize(query);
            if (normalized.Length == 0)
                return entries.OrderBy(e => e.Category, StringComparer.Ordinal).ThenBy(e => e.Name, StringComparer.Ordinal).ToList();
            if (normalized.Length <= 2 && !normalized.Contains(" "))
                return entries.Select(e => (entry: e, score: ShortScore(e, normalized)))
                    .Where(m => m.score > 0).OrderByDescending(m => m.score)
                    .ThenBy(m => m.entry.Name, StringComparer.Ordinal)
                    .ThenBy(m => m.entry.Type.FullName, StringComparer.Ordinal).Select(m => m.entry).ToList();
            string[] terms = Terms(query);
            if (terms.Length == 0) return new List<ComponentEntry>();
            var matches = entries.Select(e => (entry: e, score: Score(e, normalized, terms)))
                .Where(m => m.score > 0).ToList();
            // Точное название или готовая задача дают однозначный ответ.
            int best = matches.Count == 0 ? 0 : matches.Max(m => m.score);
            if (best == 1000 || best >= 850 && terms.Length > 1) matches.RemoveAll(m => m.score != best);
            return matches.OrderByDescending(m => m.score).ThenBy(m => m.entry.Name, StringComparer.Ordinal)
                .ThenBy(m => m.entry.Type.FullName, StringComparer.Ordinal).Select(m => m.entry).ToList();
        }
    }

    /// <summary>Каталог строится из атрибутов штатного меню Runity.</summary>
    public static class ComponentCatalog
    {
        static List<ComponentEntry> entries;
        public static IReadOnlyList<ComponentEntry> Entries => entries ??= Build();

        static List<ComponentEntry> Build()
        {
            var scripts = new Dictionary<Type, MonoScript>();
            foreach (MonoScript script in MonoImporter.GetAllRuntimeMonoScripts())
            {
                if (script == null) continue;
                Type type = script.GetClass();
                if (type != null && IsRunityAssembly(type.Assembly)) scripts[type] = script;
            }
            var result = new List<ComponentEntry>();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
            {
                if (!IsRunityAssembly(type.Assembly) || type.IsAbstract || type.ContainsGenericParameters) continue;
                var menu = (AddComponentMenu)Attribute.GetCustomAttribute(type, typeof(AddComponentMenu), false);
                string path = menu?.componentMenu?.Trim();
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Runity/", StringComparison.Ordinal)) continue;
                string[] parts = path.Split('/');
                if (parts.Length < 2) continue;
                scripts.TryGetValue(type, out MonoScript script);
                string description = script != null ? Справка.КраткоеОписание(type, script) : "";
                description = description.Trim();
                if (description.Length == 0 && type.BaseType != null && scripts.TryGetValue(type.BaseType, out MonoScript parent))
                    description = Справка.КраткоеОписание(type.BaseType, parent).Trim();
                if (description.Length == 0) description = "Компонент Runity из раздела «" + string.Join(" / ", parts.Skip(1).Take(parts.Length - 2)) + "».";
                SearchTerms.TryGetValue(type.Name, out string aliases);
                Hints.TryGetValue(type.Name, out string hint);
                result.Add(new ComponentEntry(type, parts[parts.Length - 1], string.Join(" / ", parts.Skip(1).Take(parts.Length - 2)),
                    description, hint, (aliases ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)));
            }
            return result.OrderBy(e => e.Category, StringComparer.Ordinal).ThenBy(e => e.Name, StringComparer.Ordinal).ToList();
        }

        static bool IsRunityAssembly(System.Reflection.Assembly assembly)
        {
            string name = assembly.GetName().Name;
            return name == "com.zlatalgo.runity" || name == "com.zlatalgo.runity.network";
        }

        static readonly Dictionary<string, string> Hints = new Dictionary<string, string>
        {
            ["Персонаж"] = "Установите «Гравитация» в 0. Уже накопленная скорость падения сохраняется. Чтобы остановить падение, обнулите Y свойства «движение» в коде или отключите гравитацию после приземления.",
            ["ПлавноеДвижение"] = "Для двери настройте поворот или сдвиг. Чтобы открыть её по клавише E, вызовите действие из события «Взаимодействие».",
            ["ОтображениеЗначения"] = "Добавьте компонент к тексту интерфейса. Выберите источник «Здоровье» и нужное поле, например «текущее».",
            ["Шарнир"] = "Для физической двери настройте ось и пределы поворота.",
            ["ФизическоеТело"] = "Чтобы тело не падало, выключите «Гравитация» в настройках.",
            ["ФизическоеТело2D"] = "Чтобы тело не падало, в динамическом режиме установите «Гравитация (множитель)» в 0."
        };

        // Фразы описывают задачу. Названия и категории берутся из AddComponentMenu.
        static readonly Dictionary<string, string> SearchTerms = new Dictionary<string, string>
        {
            ["Персонаж"] = "персонаж не падает|настроить гравитацию персонажа|игрок от третьего лица|ходить и прыгать|контроллер персонажа",
            ["ПлавноеДвижение"] = "открыть дверь|закрыть дверь|дверь|плавно повернуть объект|плавно сдвинуть объект|поднять лифт",
            ["ОтображениеЗначения"] = "показать здоровье|показать здоровье игрока|показать здоровье персонажа|показать хп|вывести здоровье|показать число|показать количество монет|вывести значение в текст|показать значение",
            ["Здоровье"] = "жизни персонажа|получать урон|лечить персонажа|хранить здоровье|очки здоровья|хп hp",
            ["Взаимодействие"] = "нажать E|взаимодействовать с объектом|использовать предмет по клавише|взаимодействие с дверью",
            ["Шарнир"] = "дверная петля|физическая дверь|соединить тела на петле|вращение вокруг оси",
            ["Шарнир2D"] = "дверная петля 2D|физическая дверь 2D|соединить тела на петле 2D",
            ["ФизическоеТело"] = "физика 3D|тело падает|отключить гравитацию|вес и масса|rigidbody",
            ["ФизическоеТело2D"] = "физика 2D|отключить гравитацию 2D|rigidbody2d",
            ["ТелоОтПервогоЛица"] = "скрыть голову|видеть тело от первого лица",
            ["Передвижение3D"] = "двигать объект в 3D|управлять движением 3D",
            ["Передвижение2D"] = "двигать объект в 2D|управлять движением 2D",
            ["Управление"] = "настроить управление игроком|читать ввод с клавиатуры|геймпад",
            ["Прыжок"] = "прыгнуть|заставить объект прыгать|прыжки",
            ["Бег"] = "бежать быстрее|ускорить бег",
            ["БанниХоп"] = "прыгать без остановки|разгон прыжками",
            ["Брождение"] = "случайно бродить|бродить по месту",
            ["Патрулирование"] = "ходить по точкам|патруль по маршруту",
            ["Преследователь"] = "преследовать цель|догнать игрока",
            ["Следование"] = "следовать за объектом|идти за целью",
            ["Наведение"] = "навестись на цель|повернуться к цели",
            ["НавигационныйАгент"] = "ходить по навмешу|обходить препятствия|navmesh agent",
            ["НавигационнаяКарта"] = "создать навмеш|настроить навигацию",
            ["ПрепятствиеНавигации"] = "обходить дверь|препятствие для навигации",
            ["НавигационноеПатрулирование"] = "патрулировать по навмешу",
            ["НавигационноеБрождение"] = "бродить по навмешу",
            ["ОбзорМышкой"] = "осматриваться мышью|поворачивать камеру мышью",
            ["КамераВокругИгрока"] = "камера от третьего лица|облетать игрока",
            ["Камера"] = "настроить камеру|показать сцену камерой",
            ["Вращение"] = "крутить объект|повернуть объект|вращать по кругу",
            ["Перемещение"] = "двигать платформу|сдвинуть объект|двигать туда обратно",
            ["Масштабирование"] = "увеличивать объект|уменьшать объект|менять размер",
            ["Покачивание"] = "покачивать объект|качание",
            ["Расположение"] = "расставить объекты|расположить по сетке",
            ["Перетаскивание"] = "тащить мышью|перетащить объект",
            ["Лестница"] = "лазать по лестнице|подниматься по канату",
            ["ЗонаЗдоровья"] = "лечить в зоне|наносить урон в зоне|аптечная зона",
            ["Аптечка"] = "подобрать аптечку|восстановить здоровье",
            ["Атакер"] = "атаковать врага|нанести урон атакой",
            ["Снаряд"] = "выпустить пулю|летящий снаряд",
            ["Чекпоинт"] = "точка возрождения|сохранить контрольную точку",
            ["ПолеЗрения"] = "видеть игрока|проверить поле зрения",
            ["Луч"] = "пустить луч|raycast|проверить лучом",
            ["Касание"] = "обнаружить касание|при столкновении",
            ["КоллайдерКуб"] = "кубический коллайдер|коробка для столкновений",
            ["КоллайдерСфера"] = "сферический коллайдер|круглое столкновение 3D",
            ["КоллайдерКапсула"] = "капсульный коллайдер",
            ["КоллайдерКруг2D"] = "круглый коллайдер 2D",
            ["КоллайдерПрямоугольник2D"] = "прямоугольный коллайдер 2D",
            ["КоллайдерКапсула2D"] = "капсульный коллайдер 2D",
            ["КоллайдерМодели"] = "коллайдер по модели|столкновение по мешу",
            ["КоллайдерЛиния2D"] = "линия столкновения 2D",
            ["КоллайдерПолигональный2D"] = "полигональный коллайдер 2D",
            ["Пружина"] = "соединить пружиной 3D",
            ["Пружина2D"] = "соединить пружиной 2D",
            ["Верёвка2D"] = "соединить верёвкой 2D|крюк кошка 2D",
            ["ЖёсткоеСоединение"] = "соединить намертво|жесткое соединение",
            ["Притяжение2D"] = "притягивать объекты 2D",
            ["ЗонаСилы"] = "толкать объекты в зоне|поток воздуха",
            ["ОдносторонняяПлатформа"] = "прыгать сквозь платформу снизу",
            ["ОбъёмПлавучести"] = "плавучесть объекта|держаться на воде",
            ["Вода"] = "создать воду|волны на воде",
            ["Вода2D"] = "вода в 2D|волны 2D",
            ["Лодка"] = "управлять лодкой|плыть на лодке",
            ["Ветер"] = "добавить ветер",
            ["Ткань"] = "симуляция ткани|развевающийся флаг",
            ["Спрайтер"] = "показать спрайт в сцене|отрисовать спрайт",
            ["Тайлер"] = "рисовать плитками|тайловая карта",
            ["Моделлер"] = "создать 3D модель|рисовать модель",
            ["Линия"] = "нарисовать линию|соединить точки линией",
            ["Свет"] = "осветить сцену|добавить свет",
            ["Свет2D"] = "осветить сцену 2D|свет для спрайтов",
            ["Небо"] = "создать небо|небесный фон",
            ["Туман"] = "добавить туман",
            ["СменаМатериала"] = "сменить материал|изменить внешний вид",
            ["Частицы"] = "создать частицы|эффект дыма|эффект огня",
            ["След"] = "оставлять шлейф|след за объектом",
            ["Мигание"] = "мигать объектом|мигающий эффект",
            ["ЭффектыЭкрана"] = "постобработка|эффекты камеры",
            ["СкрытиеВдали"] = "скрывать далеко|оптимизация по расстоянию",
            ["СкрытиеЗаПрепятствиями"] = "скрывать за стенами|окклюзия",
            ["Аниматор"] = "проиграть анимацию|управлять анимацией",
            ["АниматорИгрока"] = "анимировать игрока",
            ["ПроигрывательКадров"] = "проиграть кадры|кадровая анимация",
            ["ИсточникЗвука"] = "воспроизвести звук|добавить звук",
            ["СлушательЗвука"] = "слышать звуки|слушатель аудио",
            ["Видео"] = "проиграть видео",
            ["ВидеоСКамеры"] = "показать изображение с камеры",
            ["Интерфейс"] = "создать интерфейс|холст интерфейса",
            ["Картинка"] = "показать картинку|полоска здоровья|показать полоску здоровья|иконка интерфейса|здоровье на экране",
            ["ОтображениеЗначения"] = "показать значение|показать здоровье текстом|здоровье на экране",
            ["Текст"] = "показать текст|надпись интерфейса",
            ["КнопкаИнтерфейса"] = "нажать кнопку интерфейса|кнопка меню",
            ["Слайдер"] = "ползунок интерфейса|полоса прокрутки значения",
            ["Галочка"] = "переключатель интерфейса|флажок",
            ["ВыпадающийСписок"] = "выбрать из списка",
            ["ВводТекста"] = "ввести текст|поле ввода",
            ["ГруппаИнтерфейса"] = "скрыть группу интерфейса",
            ["ГруппаЭлементов"] = "расположить элементы интерфейса",
            ["Прокрутка"] = "прокручивать интерфейс",
            ["Курсор"] = "показать курсор|скрыть курсор",
            ["ОкноДиалога"] = "показать диалог|реплики персонажей",
            ["Собеседник"] = "поговорить с персонажем",
            ["Инвентарь"] = "хранить предметы|рюкзак",
            ["ЯчейкаИнвентаря"] = "слот предмета|ячейка рюкзака",
            ["Подбираемое"] = "подобрать предмет|поднять вещь",
            ["ПроверкаПредмета"] = "проверить предмет в инвентаре",
            ["БлокИнвентаря"] = "блок инвентаря|вместимость рюкзака",
            ["Слот"] = "место для предмета",
            ["Выбор"] = "выбрать один объект|переключить выбранный объект",
            ["ВыборБлижайшейЦели"] = "выбрать ближайшую цель по пути",
            ["КреплениеКГуманоиду"] = "прикрепить предмет к руке|прикрепить к кости",
            ["Конвейер"] = "движущаяся лента|везти по конвейеру",
            ["Машина"] = "ехать на машине|управлять автомобилем",
            ["ПорогКоординаты"] = "проверить падение ниже высоты|пересечь координату",
            ["Трасса"] = "считать круги гонки|проехать по воротам",
            ["Читер"] = "ввести чит код|включить чит код",
            ["Таймер"] = "отсчитать время|задержка по времени",
            ["Секундомер"] = "измерить время|засечь время",
            ["Счётчик"] = "считать очки|увеличить счёт",
            ["ТаблицаРекордов"] = "сохранить рекорды|список рекордов",
            ["Сохраняемый"] = "сохранить объект|сохранить игру",
            ["ПрефабыСохранений"] = "сохранить созданные объекты",
            ["Спавнер"] = "создать объекты|появление врагов",
            ["Разрушитель"] = "удалить объект",
            ["Сцены"] = "загрузить сцену|сменить уровень",
            ["ЭкранЗагрузки"] = "показать загрузку",
            ["ИгровоеМеню"] = "пауза игры|меню паузы",
            ["МашинаСостояний"] = "переключать состояния|конечный автомат",
            ["РеакцияНаКлавишу"] = "нажать клавишу|реагировать на клавиатуру",
            ["РеакцияНаМышь"] = "нажать мышью|реагировать на мышь",
            ["ЖурналЗаданий"] = "список заданий|показать задания",
            ["ОтметкаЗадания"] = "отметить задание",
            ["СетевойОбъект"] = "синхронизировать объект по сети",
            ["Сеть"] = "запустить сетевую игру",
            ["СетевойЧат"] = "писать в сетевой чат"
        };
    }
}
