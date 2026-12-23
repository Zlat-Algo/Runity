#if UNITY_EDITOR
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

// Версия файла включает .meta, поскольку смена GUID тоже создаёт конфликт.
internal static class RunityAssetVersion
{
    static string Hash(Stream stream)
    {
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(stream));
    }

    internal static string Text(string value)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(value ?? ""));
        return Hash(stream);
    }

    internal static string FileVersion(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath)) return null;
        string path = Absolute(assetPath);
        if (!File.Exists(path) || !File.Exists(path + ".meta")) return null;
        using var file = File.OpenRead(path);
        using var meta = File.OpenRead(path + ".meta");
        return Hash(file) + ":" + Hash(meta);
    }

    internal static string Absolute(string assetPath)
        => Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));

    internal static void RestoreFile(string assetPath, string expected, string original, byte[] bytes)
    {
        string current = FileVersion(assetPath);
        if (current != expected || current == null || original == null ||
            current.Substring(current.IndexOf(':') + 1) != original.Substring(original.IndexOf(':') + 1))
            throw new IOException("Файл или его .meta изменены другим процессом. Внешняя версия сохранена.");
        if (current == original) return;
        string path = Absolute(assetPath);
        string temp = Path.Combine(Path.GetDirectoryName(path), "." + Guid.NewGuid().ToString("N") + ".tmp~");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
            if (FileVersion(assetPath) != expected)
                throw new IOException("Файл изменился перед откатом. Внешняя версия сохранена.");
            File.Replace(temp, path, null);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
#endif
