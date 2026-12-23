#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Три переиспользуемых слота и два описания опубликованных поколений.</summary>
public static class ВосстановлениеАнимаций
{
    [Serializable]
    public sealed class Запись
    {
        public string id, поколение, источник, имя, время, sha256, версияИсходника;
        public int кадр;
        public long номер;
    }

    // Имена совместимы с GUID поколений старого формата.
    static readonly string[] Слоты = {
        "00000000000000000000000000000001", "00000000000000000000000000000002", "00000000000000000000000000000003"
    };
    static string Папка => Path.Combine(Directory.GetParent(Application.dataPath).FullName,
        "Library", "Runity", "AnimationRecovery");
    static bool Id(string s) => Guid.TryParseExact(s, "N", out _);
    static string Путь(string name) => Path.Combine(Папка, name);
    static string Описание(string id) => Путь(id + ".json");
    static string Данные(string id, string generation) => Путь(id + "." + generation + ".bin");
    static string Паспорт(string id, string generation) => Путь(id + "." + generation + ".info");
    static string Удалено(string id) => Путь(id + ".deleted");
    static bool Верна(Запись r, string id) => r != null && Id(id) && r.id == id && Id(r.поколение);
    public static string НовыйId() => Guid.NewGuid().ToString("N");

    static FileStream Блокировка()
    {
        Directory.CreateDirectory(Папка);
        return new FileStream(Путь(".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }
    static string Хеш(string path)
    {
        using var stream = File.OpenRead(path);
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }
    static void Сбросить(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
        stream.Flush(true);
    }
    // У каждого назначения одно временное имя. Прерванные записи не создают новые файлы.
    static void ЗаписатьФайл(string path, Запись r, string backup = null)
    {
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonUtility.ToJson(r));
        Сбросить(temp);
        if (File.Exists(path)) File.Replace(temp, path, backup);
        else File.Move(temp, path);
    }
    static Запись ПрочитатьФайл(string path, string id)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var r = JsonUtility.FromJson<Запись>(File.ReadAllText(path));
            if (!Верна(r, id)) return null;
            string data = Данные(id, r.поколение);
            if (!File.Exists(data) || new FileInfo(data).Length == 0) return null;
            string hash = Хеш(data);
            if (!string.IsNullOrEmpty(r.sha256) && r.sha256 != hash) return null;
            if (string.IsNullOrEmpty(r.sha256))
            {
                if (!ПроверитьСтарыеДанные(data, out _)) return null;
                r.sha256 = hash;
            }
            return r;
        }
        catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException)
        { return null; }
    }
    static bool ПроверитьСтарыеДанные(string path, out string name)
    {
        name = "";
        Object[] objects = null;
        try
        {
            objects = InternalEditorUtility.LoadSerializedFileAndForget(path);
            var clip = objects?.OfType<AnimationClip>().SingleOrDefault();
            if (clip == null || objects.OfType<НастройкиИКАнимации>().Count() != 1) return false;
            name = clip.name;
            return true;
        }
        catch (Exception) { return false; }
        finally
        {
            if (objects != null)
                foreach (var obj in objects) if (obj != null && !EditorUtility.IsPersistent(obj)) Object.DestroyImmediate(obj);
        }
    }
    static IEnumerable<string> Поколения(string id) => Directory.GetFiles(Папка, id + ".*")
        .Select(p => Path.GetFileName(p).Split('.'))
        .Where(p => p.Length == 3 && Id(p[1]) && (p[2] == "bin" || p[2] == "info"))
        .Select(p => p[1]).Distinct();
    static bool Временный(string[] p) => p.Length == 3 && p[2] == "tmp" &&
        (Id(p[1]) || p[1] == "json" || p[1] == "deleted") ||
        p.Length == 4 && p[3] == "tmp" &&
        (p[1] == "json" && (Id(p[2]) || p[2] == "bak") || Id(p[1]) && p[2] == "info");
    static Запись ОписаниеБезДанных(string path, string id)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var r = JsonUtility.FromJson<Запись>(File.ReadAllText(path));
            return Верна(r, id) ? r : null;
        }
        catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException)
        { return null; }
    }
    static void ОбеспечитьПаспорт(Запись r)
    {
        if (r == null) return;
        try
        {
            string path = Паспорт(r.id, r.поколение);
            var stored = ОписаниеБезДанных(path, r.id);
            if (stored == null || JsonUtility.ToJson(stored) != JsonUtility.ToJson(r))
                ЗаписатьФайл(path, r);
        }
        catch (IOException e) { Debug.LogWarning("Runity: паспорт копии не обновлён. " + e.Message); }
        catch (UnauthorizedAccessException e) { Debug.LogWarning("Runity: " + e.Message); }
    }

    // Выбор одинаков для чтения, записи кадра, записи клипа и восстановления.
    // Опубликованное описание имеет приоритет над подготовленным, но ещё не опубликованным слотом.
    static Запись Разрешить(string id, string исключить = null)
    {
        if (!Id(id) || File.Exists(Удалено(id))) return null;
        string path = Описание(id), bak = path + ".bak";
        var published = ПрочитатьФайл(path, id);
        var current = published?.поколение == исключить && исключить != null ? null : published;
        var previous = ПрочитатьФайл(bak, id);
        if (previous?.поколение == исключить && исключить != null) previous = null;
        if (current != null && previous != null && current.поколение != previous.поколение)
        {
            ОбеспечитьПаспорт(current); ОбеспечитьПаспорт(previous);
            return current;
        }

        var candidates = new List<Запись>();
        foreach (string generation in Поколения(id))
        {
            var r = ПрочитатьФайл(Паспорт(id, generation), id);
            if (r != null && r.поколение == generation && generation != исключить) candidates.Add(r);
        }
        // Если резервного поколения нет, пробуем старые данные без описания.
        // Кадр и источник восстановить невозможно.
        var known = current ?? previous ?? candidates.FirstOrDefault();
        if (known == null || !candidates.Any(r => r.поколение != known.поколение))
        {
            var descriptions = new[] { ОписаниеБезДанных(path, id), ОписаниеБезДанных(bak, id) };
            foreach (string generation in Поколения(id).Where(g => File.Exists(Данные(id, g)))
                .OrderByDescending(g => File.GetLastWriteTimeUtc(Данные(id, g))))
            {
                string data = Данные(id, generation);
                var passport = ОписаниеБезДанных(Паспорт(id, generation), id);
                var checks = descriptions.Concat(new[] { passport }).Where(r => r != null &&
                    r.поколение == generation && !string.IsNullOrEmpty(r.sha256)).ToArray();
                if (checks.Length > 0 && !checks.Any(r => r.sha256 == Хеш(data))) continue;
                if (generation != исключить && generation != known?.поколение &&
                    !candidates.Any(r => r.поколение == generation) && ПроверитьСтарыеДанные(data, out string name))
                    candidates.Add(new Запись { id = id, поколение = generation, имя = name, кадр = 0,
                        время = File.GetLastWriteTimeUtc(data).ToString("o"), sha256 = Хеш(data), источник = "" });
                if (candidates.Count(r => r.поколение != known?.поколение) >= 1) break;
            }
        }
        var ordered = candidates.OrderByDescending(r => r.номер).ThenByDescending(r => r.время, StringComparer.Ordinal).ToArray();
        // При утрате основного описания паспорт может содержать более свежие
        // полностью записанные данные, чем резервное описание.
        current ??= ordered.Concat(previous != null ? new[] { previous } : Array.Empty<Запись>())
            .OrderByDescending(r => r.номер).ThenByDescending(r => r.время, StringComparer.Ordinal).FirstOrDefault();
        if (current == null)
        {
            // Неполные новые слоты не содержат опубликованной копии и могут быть переиспользованы.
            if (Поколения(id).Any(g => !Слоты.Contains(g)) || File.Exists(path) || File.Exists(bak))
                throw new IOException("Нет читаемого поколения рабочей копии " + id);
            return null;
        }
        if (published == null || published.поколение == исключить && исключить != null)
            ЗаписатьФайл(path, current);
        if (previous == null || previous.поколение == current.поколение)
        {
            var alternate = ordered.FirstOrDefault(r => r.поколение != current.поколение);
            if (alternate != null) ЗаписатьФайл(bak, alternate);
            previous = alternate;
        }
        ОбеспечитьПаспорт(current); ОбеспечитьПаспорт(previous);
        return current;
    }
    public static Запись Прочитать(string id)
    {
        if (!Id(id)) return null;
        using var guard = Блокировка();
        return Разрешить(id);
    }
    static string[] Идентификаторы() => Directory.GetFiles(Папка).Select(p => Path.GetFileName(p).Split('.')[0])
        .Where(Id).Distinct().ToArray();
    public static IEnumerable<Запись> Список()
    {
        using var guard = Блокировка();
        var result = new List<Запись>();
        foreach (string id in Идентификаторы())
            try { var r = Разрешить(id); if (r != null) result.Add(r); }
            catch (Exception e) { Debug.LogWarning("Runity: " + e.Message); }
        return result;
    }
    public static void Записать(string id, РедактированиеКлипа doc, int frame)
    {
        if (!Id(id) || doc == null || !doc.Изменён) throw new ArgumentException();
        using var guard = Блокировка();
        if (File.Exists(Удалено(id))) throw new IOException("Копия уже удалена.");
        var current = Разрешить(id);
        var previous = ОписаниеБезДанных(Описание(id) + ".bak", id);
        string slot = Слоты.First(s => s != current?.поколение && s != previous?.поколение);
        var r = new Запись { id = id, поколение = slot, номер = checked((current?.номер ?? 0) + 1),
            кадр = Mathf.Max(0, frame), имя = doc.Клип.name,
            время = DateTime.UtcNow.ToString("o"), версияИсходника = doc.ВерсияИсходника, источник = doc.Исходный != null
                ? GlobalObjectId.GetGlobalObjectIdSlow(doc.Исходный).ToString() : "" };
        string data = Данные(id, slot), passport = Паспорт(id, slot);
        // Слот не используется ни одним опубликованным описанием.
        if (File.Exists(passport)) File.Delete(passport);
        if (File.Exists(data)) File.Delete(data);
        var clip = Object.Instantiate(doc.Клип);
        var ik = Object.Instantiate(doc.ИК);
        try
        {
            clip.hideFlags = HideFlags.None; ik.hideFlags = HideFlags.None;
            InternalEditorUtility.SaveToSerializedFileAndForget(new Object[] { clip, ik }, data, false);
            if (!File.Exists(data) || new FileInfo(data).Length == 0) throw new IOException("Не удалось записать клип.");
            Сбросить(data);
            r.sha256 = Хеш(data);
            ЗаписатьФайл(passport, r);
            ЗаписатьФайл(Описание(id), r, Описание(id) + ".bak");
        }
        finally { Object.DestroyImmediate(clip); Object.DestroyImmediate(ik); }
        ОчиститьБезопасно(id);
    }
    public static void ОбновитьКадр(string id, int frame)
    {
        if (!Id(id)) return;
        using var guard = Блокировка();
        var r = Разрешить(id);
        if (r == null || r.кадр == Mathf.Max(0, frame)) return;
        r.кадр = Mathf.Max(0, frame);
        ЗаписатьФайл(Паспорт(id, r.поколение), r);
        ЗаписатьФайл(Описание(id), r);
    }
    static void ОчиститьБезопасно(string id)
    {
        try
        {
            // Очистке достаточно ссылок на слоты. Повторно читать большие клипы не требуется.
            var a = ОписаниеБезДанных(Описание(id), id);
            var b = ОписаниеБезДанных(Описание(id) + ".bak", id);
            if (a == null) return;
            var keep = new HashSet<string>(Слоты) { a.поколение };
            if (b != null) keep.Add(b.поколение);
            foreach (string generation in Поколения(id).ToArray())
                if (!keep.Contains(generation))
                {
                    File.Delete(Данные(id, generation));
                    File.Delete(Паспорт(id, generation));
                }
            foreach (string path in Directory.GetFiles(Папка, id + ".*.tmp"))
            {
                string[] p = Path.GetFileName(path).Split('.');
                if (Временный(p)) File.Delete(path);
            }
        }
        catch (IOException e) { Debug.LogWarning("Runity: очистка копий отложена. " + e.Message); }
        catch (UnauthorizedAccessException e) { Debug.LogWarning("Runity: " + e.Message); }
    }
    public static void Удалить(string id)
    {
        if (!Id(id)) return;
        using var guard = Блокировка();
        if (!File.Exists(Удалено(id)))
        {
            string temp = Удалено(id) + ".tmp";
            File.WriteAllText(temp, "deleted"); Сбросить(temp);
            File.Move(temp, Удалено(id));
        }
        УдалитьФайлы(id);
    }
    static void УдалитьФайлы(string id)
    {
        foreach (string path in Directory.GetFiles(Папка, id + ".*"))
        {
            string[] p = Path.GetFileName(path).Split('.');
            if (p.Length == 2 && p[1] == "json" ||
                p.Length == 3 && (p[1] == "json" && (p[2] == "bak" || p[2] == "tmp") ||
                    Id(p[1]) && (p[2] == "bin" || p[2] == "info" || p[2] == "tmp")) ||
                Временный(p))
                File.Delete(path);
        }
    }
    static double следующаяОчистка;
    [InitializeOnLoadMethod]
    static void ЗапланироватьОчистку()
    {
        EditorApplication.delayCall += ОчиститьСтарые;
        следующаяОчистка = EditorApplication.timeSinceStartup + 600;
        EditorApplication.update += ПериодическаяОчистка;
    }
    static void ПериодическаяОчистка()
    {
        if (EditorApplication.timeSinceStartup < следующаяОчистка) return;
        следующаяОчистка = EditorApplication.timeSinceStartup + 600;
        ОчиститьСтарые();
    }
    public static void ОчиститьСтарые()
    {
        if (!Directory.Exists(Папка)) return;
        try
        {
            using var guard = Блокировка();
            foreach (string id in Идентификаторы())
            {
                try
                {
                    string marker = Удалено(id);
                    if (File.Exists(marker))
                    {
                        УдалитьФайлы(id);
                        if (File.GetLastWriteTimeUtc(marker) < DateTime.UtcNow.AddDays(-1)) File.Delete(marker);
                    }
                    else if (Разрешить(id) != null) ОчиститьБезопасно(id);
                    else foreach (string path in Directory.GetFiles(Папка, id + ".*.tmp"))
                        if (Временный(Path.GetFileName(path).Split('.'))) File.Delete(path);
                }
                catch (Exception e) { Debug.LogWarning("Runity: очистка копии " + id + ": " + e.Message); }
            }
        }
        catch (IOException e) { Debug.LogWarning("Runity: очистка копий отложена. " + e.Message); }
        catch (UnauthorizedAccessException e) { Debug.LogWarning("Runity: " + e.Message); }
    }
    public static РедактированиеКлипа Восстановить(Запись r)
    {
        if (r == null || !Id(r.id)) throw new ArgumentException();
        using var guard = Блокировка();
        var current = Разрешить(r.id) ?? throw new IOException("Копия удалена или отсутствует.");
        РедактированиеКлипа doc;
        try { doc = Загрузить(current); }
        catch (Exception original)
        {
            var backup = Разрешить(r.id, current.поколение);
            if (backup == null) throw new IOException("Не удалось загрузить рабочую копию.", original);
            current = backup;
            doc = Загрузить(current);
        }
        r.поколение = current.поколение; r.кадр = current.кадр; r.источник = current.источник;
        r.имя = current.имя; r.время = current.время; r.sha256 = current.sha256; r.номер = current.номер;
        r.версияИсходника = current.версияИсходника;
        return doc;
    }
    static РедактированиеКлипа Загрузить(Запись current)
    {
        Object[] objects = InternalEditorUtility.LoadSerializedFileAndForget(Данные(current.id, current.поколение));
        try
        {
            var clip = objects?.OfType<AnimationClip>().SingleOrDefault();
            var ik = objects?.OfType<НастройкиИКАнимации>().SingleOrDefault();
            if (clip == null || ik == null) throw new IOException("Рабочая копия неполна.");
            AnimationClip source = null;
            if (!string.IsNullOrEmpty(current.источник) && GlobalObjectId.TryParse(current.источник, out var id))
                source = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as AnimationClip;
            var doc = РедактированиеКлипа.ВосстановитьКопию(source, clip, ik);
            // Старые копии без версии можно сохранить в новый файл.
            doc.ВосстановитьВерсиюИсходника(current.версияИсходника);
            return doc;
        }
        finally
        {
            if (objects != null)
                foreach (var obj in objects) if (obj != null && !EditorUtility.IsPersistent(obj)) Object.DestroyImmediate(obj);
        }
    }
}
#endif
