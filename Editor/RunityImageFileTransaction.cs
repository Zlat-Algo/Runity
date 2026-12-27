#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

// The journal lives outside Assets so that Unity cannot import its backups.
// Every destination and its .meta are separate records. Unknown versions are never overwritten.
internal static class RunityImageFileTransaction
{
    const string Missing = "missing";
    const string Preparing = "preparing", Ready = "ready", Restoring = "restoring";
    const string Committed = "committed", Restored = "restored";
    const int Format = 1;

    [Serializable]
    sealed class Journal
    {
        public int format = Format;
        public string id, state;
        public List<Entry> files = new();
    }

    [Serializable]
    sealed class Entry
    {
        public string path, original, current, planned;
        public bool pending, opaque, installing;
    }

    sealed class Transaction
    {
        public Journal journal;
        public string directory;
        public FileStream lease;
    }

    static Transaction active;
    static string Project => Directory.GetParent(Application.dataPath).FullName;
    static string Root => Path.Combine(Project, "Library", "Runity", "ImageTransactions");
    static string ArchiveRoot => Path.Combine(Project, "Library", "Runity", "ImageTransactionsArchive");
    static string JournalPath(Transaction t) => Path.Combine(t.directory, "journal.json");
    static string BackupPath(Transaction t, Entry e)
    {
        string path = Path.Combine(t.directory, "backup", e.path.Replace('/', Path.DirectorySeparatorChar));
        NoLinks(path, Project);
        return path;
    }
    static void Point(string name) => РедакторКартинок.ОтметитьСохранение(name);

    static bool IsId(string id) => Guid.TryParseExact(id, "N", out _);
    static bool IsHash(string hash)
    {
        if (hash == Missing) return true;
        if (string.IsNullOrEmpty(hash)) return false;
        try { return Convert.FromBase64String(hash).Length == 32; }
        catch (FormatException) { return false; }
    }

    static void NoLinks(string path, string boundary)
    {
        string full = Path.GetFullPath(path), root = Path.GetFullPath(boundary).TrimEnd(Path.DirectorySeparatorChar);
        if (full != root && !full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Путь выходит за пределы проекта.");
        for (string p = full; p != null && p.Length >= root.Length; p = Path.GetDirectoryName(p))
        {
            try
            {
                if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Ссылки на файловые пути не поддерживаются при сохранении. " + p);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            if (string.Equals(p, root, StringComparison.OrdinalIgnoreCase)) break;
        }
    }

    // Disallow traversal and links, including a linked directory under Assets.
    static string Physical(string path)
    {
        if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) ||
            path.Contains('\\') || path.Split('/').Any(s => s.Length == 0 || s == "." || s == ".."))
            throw new IOException("Недопустимый путь транзакции.");
        string full = Path.GetFullPath(Path.Combine(Project, path.Replace('/', Path.DirectorySeparatorChar)));
        string assets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(assets, StringComparison.OrdinalIgnoreCase)) throw new IOException("Путь выходит за пределы Assets.");
        NoLinks(full, Application.dataPath);
        return full;
    }

    static string Hash(Stream stream)
    {
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(stream));
    }

    internal static string HashFile(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Hash(stream);
    }

    static string Version(string path)
    {
        string full = Physical(path);
        if (!File.Exists(full))
        {
            if (Directory.Exists(full)) throw new IOException("Путь занят папкой. " + path);
            return Missing;
        }
        return HashFile(full);
    }

    static void CopyDurable(string source, string destination)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        input.CopyTo(output, 65536);
        output.Flush(true);
    }

    // Replacement is on the destination volume. Never fall back to truncating the original.
    static void Install(string temp, string destination, string expected)
    {
        string current = File.Exists(destination) ? HashFile(destination) : Missing;
        if (current != expected) throw new IOException("Файл изменился перед записью. " + destination);
        if (expected == Missing) File.Move(temp, destination);
        else File.Replace(temp, destination, null);
    }

    static void SaveJournal(Transaction t)
    {
        string path = JournalPath(t), temp = path + ".new";
        NoLinks(temp, Project);
        byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(t.journal, true));
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
        if (File.Exists(path)) File.Replace(temp, path, null);
        else File.Move(temp, path);
    }

    static FileStream Lease()
    {
        NoLinks(Root, Project);
        Directory.CreateDirectory(Root);
        string path = Path.Combine(Root, ".lock");
        NoLinks(path, Project);
        return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    static IEnumerable<string> Directories()
    {
        NoLinks(Root, Project);
        return Directory.Exists(Root)
            ? Directory.GetDirectories(Root).Where(p => IsId(Path.GetFileName(p))) : Array.Empty<string>();
    }

    static void CheckAll(Transaction t)
    {
        foreach (var e in t.journal.files)
            if (Version(e.path) != e.current)
                throw new IOException("Файл изменён другим редактором. Сохранение остановлено. " + e.path);
    }

    static Entry Find(Transaction t, string path) => t.journal.files.SingleOrDefault(e => e.path == path)
        ?? throw new IOException("Файл не зарегистрирован в транзакции. " + path);

    internal static void Run(IEnumerable<string> paths, IEnumerable<string> createdPaths, Action action)
    {
        if (active != null) throw new IOException("Другое сохранение изображения уже выполняется.");
        var existing = (paths ?? Array.Empty<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var created = (createdPaths ?? Array.Empty<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (existing.Intersect(created, StringComparer.OrdinalIgnoreCase).Any())
            throw new IOException("Один путь указан как новый и существующий.");
        var t = new Transaction { lease = Lease() };
        try
        {
            if (Directories().Any()) throw new IOException("Найдено незавершённое сохранение. Используйте меню Tools/Runity/Восстановить сохранение изображений.");
            foreach (string path in existing)
            {
                if (!File.Exists(Physical(path)) || !AssetDatabase.IsOpenForEdit(path))
                    throw new IOException("Ассет недоступен для записи. " + path);
                foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (obj != null && EditorUtility.IsDirty(obj))
                        throw new IOException("Ассет содержит несохранённые изменения Unity. " + path);
                var importer = AssetImporter.GetAtPath(path);
                if (importer != null && EditorUtility.IsDirty(importer))
                    throw new IOException("Импортёр содержит несохранённые изменения. " + path);
            }
            foreach (string path in created)
                if (File.Exists(Physical(path)) || File.Exists(Physical(path + ".meta")) ||
                    !Directory.Exists(Path.GetDirectoryName(Physical(path))) || AssetDatabase.LoadMainAssetAtPath(path) != null)
                    throw new IOException("Выберите новый путь в существующей папке Assets. " + path);

            t.journal = new Journal { id = Guid.NewGuid().ToString("N"), state = Preparing };
            t.directory = Path.Combine(Root, t.journal.id);
            NoLinks(t.directory, Project);
            Directory.CreateDirectory(t.directory);
            // No destination writes are allowed until all originals and backups are durable.
            foreach (string path in existing.Concat(created))
                foreach (string file in new[] { path, path + ".meta" })
                {
                    string version = Version(file);
                    if (created.Contains(path) && version != Missing ||
                        existing.Contains(path) && file == path && version == Missing)
                        throw new IOException("Файл изменился перед созданием копии. " + file);
                    t.journal.files.Add(new Entry { path = file, original = version, current = version, planned = "" });
                }
            SaveJournal(t);
            foreach (var e in t.journal.files.Where(e => e.original != Missing))
            {
                CopyDurable(Physical(e.path), BackupPath(t, e));
                if (HashFile(BackupPath(t, e)) != e.original) throw new IOException("Файл изменился при создании копии. " + e.path);
            }
            CheckAll(t);
            t.journal.state = Ready;
            SaveJournal(t);
            active = t;
            Point("журнал-готов");
            Point("до-записи");
            CheckAll(t);
            action();
            CheckAll(t);
            foreach (string path in existing.Concat(created))
            {
                if (!File.Exists(Physical(path))) throw new IOException("Ассет не был сохранён. " + path);
                foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (obj != null && EditorUtility.IsDirty(obj))
                        throw new IOException("Ассет остался несохранённым в Unity. " + path);
                var importer = AssetImporter.GetAtPath(path);
                if (importer != null && EditorUtility.IsDirty(importer))
                    throw new IOException("Импортёр остался несохранённым в Unity. " + path);
            }
            CheckAll(t);
            t.journal.state = Committed;
            SaveJournal(t);
            Point("транзакция-завершена");
            Cleanup(t);
        }
        catch (Exception original)
        {
            if (t.journal != null && t.directory != null && File.Exists(JournalPath(t)))
            {
                try
                {
                    ClearDirty(t);
                    string problems = Recover(Load(t.directory));
                    if (problems.Length != 0) throw new IOException(problems, original);
                }
                catch (Exception recovery) when (recovery != original)
                {
                    throw new IOException("Восстановление требует внимания. Копии сохранены в " + t.directory + ". " + recovery.Message, original);
                }
            }
            else if (t.directory != null && Directory.Exists(t.directory) &&
                     Directory.GetFileSystemEntries(t.directory).All(p => Path.GetFileName(p) == "journal.json.new"))
                Directory.Delete(t.directory, true);
            throw;
        }
        finally { active = null; t.lease.Dispose(); }
    }

    internal static void Write(string path, byte[] bytes)
    {
        var t = active ?? throw new IOException("Запись выполняется вне транзакции.");
        var e = Find(t, path);
        CheckAll(t);
        string full = Physical(path);
        string temp = TempPath(t, e);
        string intended;
        using (var sha = SHA256.Create()) intended = Convert.ToBase64String(sha.ComputeHash(bytes));
        e.pending = true; e.opaque = false; e.planned = intended;
        SaveJournal(t);
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
            Point("перед-записью");
            CheckAll(t);
            e.installing = true;
            SaveJournal(t);
            Install(temp, full, e.current);
            e.current = intended; e.pending = false; e.installing = false; e.planned = "";
            SaveJournal(t);
            Point("после-записи");
        }
        finally { if (File.Exists(temp) && HashFile(temp) == intended) File.Delete(temp); }
    }

    static string TempPath(Transaction t, Entry e) => Path.Combine(Path.GetDirectoryName(Physical(e.path)),
        ".runity-" + t.journal.id + "-" + t.journal.files.IndexOf(e) + ".tmp");

    // Unity's import and serialization APIs do not expose the output bytes in advance.
    // A crash inside the call leaves an unknown version, which recovery preserves for review.
    internal static void UnityWrite(string path, Action action, bool asset, bool meta)
    {
        var t = active ?? throw new IOException("Запись выполняется вне транзакции.");
        var pair = new[] { Find(t, path), Find(t, path + ".meta") };
        if (!asset && !meta) throw new IOException("Не указан изменяемый файл.");
        var allowed = pair.Where((e, index) => index == 0 ? asset : meta).ToArray();
        CheckAll(t);
        foreach (var e in allowed) { e.pending = true; e.opaque = true; e.planned = ""; }
        SaveJournal(t);
        Point("перед-записью");
        CheckAll(t);
        string error = null;
        void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                error = message;
        }
        Application.logMessageReceived += OnLog;
        try { action(); }
        finally { Application.logMessageReceived -= OnLog; }
        if (error != null) throw new IOException("Unity сообщила об ошибке сохранения. " + error);
        foreach (var e in pair.Except(allowed))
            if (Version(e.path) != e.current)
                throw new IOException("Файл изменился во время сохранения. " + e.path);
        foreach (var e in allowed) { e.current = Version(e.path); e.pending = false; e.opaque = false; }
        SaveJournal(t);
        Point("после-записи");
    }

    static bool Known(Transaction t, Entry e, string now) => now == e.original || now == e.current ||
        e.pending && !e.opaque && e.installing && now == e.planned && !File.Exists(TempPath(t, e));

    static void ClearDirty(Transaction t)
    {
        foreach (string path in t.journal.files.Select(e => e.path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)
                     ? e.path.Substring(0, e.path.Length - 5) : e.path).Distinct())
        {
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                if (obj != null) EditorUtility.ClearDirty(obj);
            var importer = AssetImporter.GetAtPath(path);
            if (importer != null) EditorUtility.ClearDirty(importer);
        }
    }

    static void CheckDirty(Transaction t)
    {
        foreach (string path in t.journal.files.Select(e => e.path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)
                     ? e.path.Substring(0, e.path.Length - 5) : e.path).Distinct())
        {
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                if (obj != null && EditorUtility.IsDirty(obj))
                    throw new IOException("Есть несохранённые изменения Unity. Сохраните копию или отмените правки перед восстановлением. " + path);
            var importer = AssetImporter.GetAtPath(path);
            if (importer != null && EditorUtility.IsDirty(importer))
                throw new IOException("Есть несохранённые настройки импорта. Отмените или сохраните их перед восстановлением. " + path);
        }
    }

    static void PreserveTemporary(Transaction t, Entry e, string source)
    {
        NoLinks(source, Project);
        NoLinks(ArchiveRoot, Project);
        string folder = Path.Combine(ArchiveRoot, t.journal.id + "-temporary");
        NoLinks(folder, Project);
        Directory.CreateDirectory(folder);
        string destination = Path.Combine(folder, t.journal.files.IndexOf(e) + "-" +
            Path.GetFileName(e.path) + "-" + Guid.NewGuid().ToString("N") + ".tmp");
        File.Move(source, destination);
        Debug.LogWarning("Временная копия сохранена для проверки: " + destination);
    }

    static string Recover(Transaction t)
    {
        if (t.journal.state == Committed || t.journal.state == Restored || t.journal.state == Preparing)
        { Cleanup(t); return ""; }
        t.journal.state = Restoring;
        SaveJournal(t);
        var problems = new List<string>();
        foreach (var e in t.journal.files.AsEnumerable().Reverse())
        {
            try
            {
                string now = Version(e.path);
                bool known = Known(t, e, now);
                string leftover = TempPath(t, e);
                if (File.Exists(leftover))
                {
                    NoLinks(leftover, Project);
                    string hash = HashFile(leftover);
                    if (hash != e.original && hash != e.current && hash != e.planned)
                    {
                        if (!e.pending) { problems.Add(e.path + " (неизвестный временный файл " + leftover + ")"); continue; }
                        PreserveTemporary(t, e, leftover);
                    }
                    else File.Delete(leftover);
                }
                if (now == e.original) continue;
                if (!known) { problems.Add(e.path); continue; }
                string full = Physical(e.path);
                if (e.original != Missing && (!File.Exists(BackupPath(t, e)) || HashFile(BackupPath(t, e)) != e.original))
                { problems.Add(e.path + " (копия повреждена)"); continue; }
                // Persist restoration intent before changing the destination. An already restored
                // original is always recognized on the next attempt.
                e.current = now; e.pending = true; e.opaque = false; e.installing = false; e.planned = e.original;
                SaveJournal(t);
                Point("перед-восстановлением");
                if (Version(e.path) != now) { problems.Add(e.path); continue; }
                if (e.original == Missing) File.Delete(full);
                else
                {
                    string temp = TempPath(t, e);
                    if (File.Exists(temp))
                    {
                        string hash = HashFile(temp);
                        if (hash != e.original && hash != e.current && hash != e.planned)
                            throw new IOException("Временный файл имеет неизвестную версию.");
                        File.Delete(temp);
                    }
                    CopyDurable(BackupPath(t, e), temp);
                    e.installing = true;
                    SaveJournal(t);
                    try { Install(temp, full, now); }
                    finally { if (File.Exists(temp) && HashFile(temp) == e.original) File.Delete(temp); }
                }
                e.current = e.original; e.pending = false; e.opaque = false; e.installing = false; e.planned = "";
                SaveJournal(t);
                Point("после-восстановления");
            }
            catch (Exception ex) { problems.Add(e.path + " (" + ex.Message + ")"); }
        }
        if (problems.Count != 0)
            return "Часть файлов изменилась вне редактора или недоступна. Они оставлены без изменений. " + string.Join("; ", problems);
        t.journal.state = Restored;
        SaveJournal(t);
        Cleanup(t);
        // Discard Unity's stale dirty objects before reimporting restored files.
        foreach (string path in t.journal.files.Select(e => e.path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)
                     ? e.path.Substring(0, e.path.Length - 5) : e.path).Distinct())
        {
            if (!File.Exists(Physical(path))) continue;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        }
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        return "";
    }

    static void Cleanup(Transaction t)
    {
        // Only a directory whose id and journal were created or validated here is removed.
        if (!IsId(t.journal.id) || Path.GetFullPath(t.directory) != Path.GetFullPath(Path.Combine(Root, t.journal.id)))
            throw new IOException("Недопустимая папка транзакции.");
        NoLinks(t.directory, Project);
        if (!Directory.Exists(t.directory)) return;
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { Path.GetFullPath(JournalPath(t)), Path.GetFullPath(JournalPath(t) + ".new") };
        foreach (var e in t.journal.files.Where(e => e.original != Missing))
            known.Add(Path.GetFullPath(BackupPath(t, e)));
        // Refuse to remove files that were not created by this transaction.
        var pending = new Stack<string>();
        var directories = new List<string>();
        var files = new List<string>();
        pending.Push(t.directory);
        while (pending.Count != 0)
        {
            string dir = pending.Pop();
            NoLinks(dir, Project);
            directories.Add(dir);
            foreach (string file in Directory.GetFiles(dir))
            {
                NoLinks(file, Project);
                if (!known.Contains(Path.GetFullPath(file))) throw new IOException("В папке транзакции найден неизвестный файл. " + file);
                files.Add(file);
            }
            foreach (string child in Directory.GetDirectories(dir)) { NoLinks(child, Project); pending.Push(child); }
        }
        // Keep the journal until every backup and temporary journal has been removed.
        // If interrupted, a terminal journal can safely finish the cleanup.
        foreach (string file in files.Where(p => !string.Equals(p, JournalPath(t), StringComparison.OrdinalIgnoreCase)))
            File.Delete(file);
        foreach (string dir in directories.Where(p => !string.Equals(p, t.directory, StringComparison.OrdinalIgnoreCase))
                     .OrderByDescending(p => p.Length))
            Directory.Delete(dir);
        if (File.Exists(JournalPath(t))) File.Delete(JournalPath(t));
        Directory.Delete(t.directory);
    }

    static Transaction Load(string directory)
    {
        NoLinks(directory, Project);
        NoLinks(Path.Combine(directory, "journal.json"), Project);
        string id = Path.GetFileName(directory);
        var j = JsonUtility.FromJson<Journal>(File.ReadAllText(Path.Combine(directory, "journal.json"), Encoding.UTF8));
        if (j == null || j.format != Format || j.id != id || !IsId(id) || j.files == null ||
            !(new[] { Preparing, Ready, Restoring, Committed, Restored }).Contains(j.state))
            throw new IOException("Журнал сохранения повреждён.");
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in j.files)
        {
            if (e == null || !paths.Add(e.path) || !IsHash(e.original) || !IsHash(e.current) ||
                e.pending && !e.opaque && !IsHash(e.planned)) throw new IOException("Журнал сохранения повреждён.");
            Physical(e.path);
        }
        return new Transaction { journal = j, directory = directory };
    }

    internal static string RecoverAll()
    {
        if (active != null) return "Сохранение изображения ещё выполняется.";
        var errors = new List<string>();
        using var lease = Lease();
        foreach (string directory in Directories().ToArray())
        {
            try
            {
                NoLinks(directory, Project);
                if (!File.Exists(Path.Combine(directory, "journal.json")))
                {
                    // The initial journal is written before backups or destination changes.
                    string[] contents = Directory.GetFileSystemEntries(directory);
                    if (contents.All(p => Path.GetFileName(p) == "journal.json.new" && File.Exists(p)))
                    { NoLinks(Path.Combine(directory, "journal.json.new"), Project); Directory.Delete(directory, true); continue; }
                    throw new IOException("Начальный журнал отсутствует.");
                }
                var t = Load(directory);
                CheckDirty(t);
                string result = Recover(t);
                if (result.Length != 0) errors.Add(result + " Копии — " + directory);
            }
            catch (Exception ex) { errors.Add("Не удалось восстановить " + directory + ". " + ex.Message); }
        }
        return string.Join("\n", errors);
    }

    [InitializeOnLoadMethod]
    static void ScheduleRecoveryNotice()
    {
        if (!Application.isBatchMode) EditorApplication.delayCall += ShowRecoveryNotice;
    }

    static void ShowRecoveryNotice()
    {
        if (active != null || !Directories().Any()) return;
        if (EditorUtility.DisplayDialog("Редактор картинок", "Найдено незавершённое сохранение изображения. Можно безопасно вернуть исходные файлы. Изменённые извне файлы будут сохранены для проверки.", "Проверить и восстановить", "Позже"))
            ShowRecoveryResult();
    }

    [MenuItem("Runity/Обслуживание/Восстановить сохранение изображений", false, 603)]
    static void RecoveryMenu()
    {
        if (!Directories().Any()) { EditorUtility.DisplayDialog("Редактор картинок", "Незавершённых сохранений нет.", "Закрыть"); return; }
        ShowRecoveryNotice();
    }

    static void ShowRecoveryResult()
    {
        try
        {
            string result = RecoverAll();
            if (result.Length == 0) EditorUtility.DisplayDialog("Редактор картинок", "Исходные файлы восстановлены.", "Закрыть");
            else
            {
                int choice = EditorUtility.DisplayDialogComplex("Конфликт сохранения",
                    result + "\n\nКопии находятся в папке backup. Сравните их с текущими файлами. После ручной проверки повторите восстановление или сохраните журнал в архиве.",
                    "Открыть папку", "Закрыть", "Архивировать");
                if (choice == 0) EditorUtility.RevealInFinder(Root);
                if (choice == 2 && EditorUtility.DisplayDialog("Архивировать журнал?",
                    "Убедитесь, что проверили все файлы. Текущие файлы останутся без изменений, журнал и копии будут сохранены в архиве. После этого новые сохранения станут доступны.",
                    "Архивировать", "Отмена"))
                {
                    ArchiveAll();
                    EditorUtility.RevealInFinder(ArchiveRoot);
                }
            }
        }
        catch (Exception ex) { EditorUtility.DisplayDialog("Редактор картинок", "Не удалось проверить сохранение. " + ex.Message, "Закрыть"); }
    }

    static void ArchiveAll()
    {
        if (active != null) throw new IOException("Сохранение ещё выполняется.");
        using var lease = Lease();
        NoLinks(ArchiveRoot, Project);
        Directory.CreateDirectory(ArchiveRoot);
        foreach (string directory in Directories().ToArray())
        {
            NoLinks(directory, Project);
            string destination = Path.Combine(ArchiveRoot, Path.GetFileName(directory));
            NoLinks(destination, Project);
            if (Directory.Exists(destination)) throw new IOException("Архив уже существует. " + destination);
            Directory.Move(directory, destination);
        }
    }
}
#endif
