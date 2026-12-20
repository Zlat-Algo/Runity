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

/// <summary>Поколения рабочих копий. Описание публикуется после полной записи данных.</summary>
[InitializeOnLoad]
public static class ВосстановлениеАнимаций
{
    [Serializable]
    public sealed class Запись
    {
        public string id, поколение, источник, имя, время, sha256;
        public int кадр;
    }

    static string Папка => Path.Combine(Directory.GetParent(Application.dataPath).FullName,
        "Library", "Runity", "AnimationRecovery");
    static bool Id(string s) => Guid.TryParseExact(s, "N", out _);
    static string Описание(string id) => Path.Combine(Папка, id + ".json");
    static string Данные(Запись r) => Path.Combine(Папка, r.id + "." + r.поколение + ".bin");
    static string Удалено(string id) => Path.Combine(Папка, id + ".deleted");
    static bool Верна(Запись r) => r != null && Id(r.id) && Id(r.поколение);
    public static string НовыйId() => Guid.NewGuid().ToString("N");

    // Блокировка общая для процессов одного проекта. При завершении процесса ОС её освобождает.
    static FileStream Блокировка()
    {
        Directory.CreateDirectory(Папка);
        return new FileStream(Path.Combine(Папка, ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }
    static string Хеш(string path)
    {
        using var stream = File.OpenRead(path);
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }
    static void СброситьНаДиск(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
        stream.Flush(true);
    }
    static void ЗаписатьТекст(string path, string value)
    {
        File.WriteAllText(path, value);
        СброситьНаДиск(path);
    }
    static void Опубликовать(string temp, string path)
    {
        if (!File.Exists(path)) { File.Move(temp, path); return; }
        bool valid;
        try { valid = ПрочитатьФайл(path, Path.GetFileNameWithoutExtension(path)) != null; }
        catch { valid = false; }
        // Повреждённое основное описание не должно затереть исправный резерв.
        File.Replace(temp, path, valid ? path + ".bak" : null);
    }
    static Запись ПрочитатьФайл(string path, string id)
    {
        if (!File.Exists(path)) return null;
        var r = JsonUtility.FromJson<Запись>(File.ReadAllText(path));
        if (!Верна(r) || r.id != id || !File.Exists(Данные(r)) || new FileInfo(Данные(r)).Length == 0 ||
            (!string.IsNullOrEmpty(r.sha256) && Хеш(Данные(r)) != r.sha256))
            throw new IOException("Повреждены данные рабочей копии " + id);
        return r;
    }
    static Запись ПрочитатьБезБлокировки(string id)
    {
        if (!Id(id) || File.Exists(Удалено(id))) return null;
        Exception ошибка = null;
        foreach (string path in new[] { Описание(id), Описание(id) + ".bak" })
        {
            try { var r = ПрочитатьФайл(path, id); if (r != null) return r; }
            catch (Exception e) { ошибка = e; }
        }
        if (ошибка != null) throw new IOException("Не удалось прочитать рабочую копию.", ошибка);
        return null;
    }
    public static Запись Прочитать(string id)
    {
        if (!Id(id)) return null;
        using var guard = Блокировка();
        return ПрочитатьБезБлокировки(id);
    }
    public static IEnumerable<Запись> Список()
    {
        using var guard = Блокировка();
        var result = new List<Запись>();
        foreach (string id in Directory.GetFiles(Папка, "*.json*").Select(p => Path.GetFileName(p).Split('.')[0]).Where(Id).Distinct())
            try { var r = ПрочитатьБезБлокировки(id); if (r != null) result.Add(r); }
            catch (Exception e) { Debug.LogWarning("Runity: " + e.Message); }
        return result;
    }
    public static void Записать(string id, РедактированиеКлипа doc, int frame)
    {
        if (!Id(id) || doc == null || !doc.Изменён) throw new ArgumentException();
        using var guard = Блокировка();
        if (File.Exists(Удалено(id))) throw new IOException("Копия уже удалена.");
        var r = new Запись { id = id, поколение = НовыйId(), кадр = Mathf.Max(0, frame), имя = doc.Клип.name,
            время = DateTime.UtcNow.ToString("o"), источник = doc.Исходный != null
                ? GlobalObjectId.GetGlobalObjectIdSlow(doc.Исходный).ToString() : "" };
        string data = Данные(r), temp = Описание(id) + "." + r.поколение + ".tmp";
        var clip = Object.Instantiate(doc.Клип);
        var ik = Object.Instantiate(doc.ИК);
        bool published = false;
        try
        {
            clip.hideFlags = HideFlags.None; ik.hideFlags = HideFlags.None;
            InternalEditorUtility.SaveToSerializedFileAndForget(new Object[] { clip, ik }, data, false);
            if (!File.Exists(data) || new FileInfo(data).Length == 0) throw new IOException("Не удалось записать клип.");
            СброситьНаДиск(data);
            r.sha256 = Хеш(data);
            ЗаписатьТекст(temp, JsonUtility.ToJson(r));
            Опубликовать(temp, Описание(id));
            published = true;
        }
        finally
        {
            Object.DestroyImmediate(clip); Object.DestroyImmediate(ik);
            if (!published)
            {
                // После прерывания эти же файлы подберёт сборщик старых поколений.
                if (File.Exists(temp)) File.Delete(temp);
                if (File.Exists(data)) File.Delete(data);
            }
        }
    }
    public static void ОбновитьКадр(string id, int frame)
    {
        if (!Id(id)) return;
        using var guard = Блокировка();
        var r = ПрочитатьБезБлокировки(id);
        if (r == null || r.кадр == Mathf.Max(0, frame)) return;
        r.кадр = Mathf.Max(0, frame);
        string temp = Описание(id) + "." + НовыйId() + ".tmp";
        try
        {
            ЗаписатьТекст(temp, JsonUtility.ToJson(r));
            // Сохраняем резерв предыдущего поколения данных.
            File.Replace(temp, Описание(id), null);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public static void Удалить(string id)
    {
        if (!Id(id)) return;
        using var guard = Блокировка();
        if (!File.Exists(Удалено(id)))
        {
            string temp = Path.Combine(Папка, id + "." + НовыйId() + ".tmp");
            ЗаписатьТекст(temp, "deleted");
            File.Move(temp, Удалено(id));
        }
        УдалитьФайлы(id);
    }
    static void УдалитьФайлы(string id)
    {
        foreach (string path in Directory.GetFiles(Папка, id + ".*"))
        {
            string name = Path.GetFileName(path);
            string[] parts = name.Split('.');
            if (name == id + ".json" || name == id + ".json.bak" ||
                parts.Length == 3 && Id(parts[1]) && (parts[2] == "bin" || parts[2] == "tmp") ||
                parts.Length == 4 && parts[1] == "json" && Id(parts[2]) && parts[3] == "tmp")
                File.Delete(path);
        }
        // Маркер остаётся до сборки мусора, чтобы прерванное удаление не восстановило резерв.
    }

    [InitializeOnLoadMethod]
    static void ЗапланироватьОчистку() => EditorApplication.delayCall += ОчиститьСтарые;
    public static void ОчиститьСтарые()
    {
        if (!Directory.Exists(Папка)) return;
        try
        {
            using var guard = Блокировка();
            var cutoff = DateTime.UtcNow.AddDays(-1);
            foreach (string marker in Directory.GetFiles(Папка, "*.deleted"))
            {
                string id = Path.GetFileNameWithoutExtension(marker);
                if (!Id(id)) continue;
                УдалитьФайлы(id);
                if (File.GetLastWriteTimeUtc(marker) < cutoff) File.Delete(marker);
            }
            foreach (var group in Directory.GetFiles(Папка).Select(p => (path: p, parts: Path.GetFileName(p).Split('.')))
                .Where(x => x.parts.Length >= 3 && Id(x.parts[0])).GroupBy(x => x.parts[0]))
            {
                if (File.Exists(Удалено(group.Key))) continue;
                var keep = new HashSet<string>();
                bool unknown = false;
                foreach (string manifest in new[] { Описание(group.Key), Описание(group.Key) + ".bak" })
                {
                    if (!File.Exists(manifest)) continue;
                    try { var r = ПрочитатьФайл(manifest, group.Key); if (r != null) keep.Add(r.поколение); }
                    catch { unknown = true; }
                }
                // При повреждённом описании оставляем поколения для ручного восстановления.
                if (unknown) continue;
                foreach (var x in group)
                {
                    bool data = x.parts.Length == 3 && Id(x.parts[1]) && x.parts[2] == "bin" && !keep.Contains(x.parts[1]);
                    bool temp = x.parts.Length == 3 && Id(x.parts[1]) && x.parts[2] == "tmp" ||
                        x.parts.Length == 4 && x.parts[1] == "json" && Id(x.parts[2]) && x.parts[3] == "tmp";
                    if ((data || temp) && File.GetLastWriteTimeUtc(x.path) < cutoff) File.Delete(x.path);
                }
            }
        }
        catch (IOException e) { Debug.LogWarning("Runity: очистка копий отложена. " + e.Message); }
        catch (UnauthorizedAccessException e) { Debug.LogWarning("Runity: " + e.Message); }
    }
    public static РедактированиеКлипа Восстановить(Запись r)
    {
        if (!Верна(r)) throw new ArgumentException();
        using var guard = Блокировка();
        if (File.Exists(Удалено(r.id))) throw new IOException("Копия удалена.");
        try { return Загрузить(r); }
        catch (Exception original)
        {
            // У копий 1.14.0 нет контрольной суммы. Ошибка чтения обнаруживается при загрузке Unity.
            var backup = ПрочитатьФайл(Описание(r.id) + ".bak", r.id);
            if (backup == null || backup.поколение == r.поколение)
                throw new IOException("Не удалось восстановить рабочую копию.", original);
            var doc = Загрузить(backup);
            r.поколение = backup.поколение; r.кадр = backup.кадр; r.источник = backup.источник;
            r.имя = backup.имя; r.время = backup.время; r.sha256 = backup.sha256;
            return doc;
        }
    }
    static РедактированиеКлипа Загрузить(Запись r)
    {
        if (!File.Exists(Данные(r)) || (!string.IsNullOrEmpty(r.sha256) && Хеш(Данные(r)) != r.sha256))
            throw new IOException("Повреждены данные рабочей копии.");
        Object[] objects = InternalEditorUtility.LoadSerializedFileAndForget(Данные(r));
        try
        {
            var clip = objects?.OfType<AnimationClip>().SingleOrDefault();
            var ik = objects?.OfType<НастройкиИКАнимации>().SingleOrDefault();
            if (clip == null || ik == null) throw new IOException("Рабочая копия неполна.");
            AnimationClip source = null;
            if (!string.IsNullOrEmpty(r.источник) && GlobalObjectId.TryParse(r.источник, out var id))
                source = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as AnimationClip;
            return РедактированиеКлипа.ВосстановитьКопию(source, clip, ik);
        }
        finally
        {
            if (objects != null)
                foreach (var obj in objects) if (obj != null && !EditorUtility.IsPersistent(obj)) Object.DestroyImmediate(obj);
        }
    }
}
#endif
