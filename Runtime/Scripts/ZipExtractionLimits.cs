#if UNITY_EDITOR || RUNITY_ZIP_TESTS
using System;
using System.IO;
using System.IO.Compression;
using System.Text;

// Limits apply to the entire ZIP extraction tree, including nested archives.
internal sealed class ZipExtractionBudget
{
    internal const int MaxEntries = 20000;
    internal const long MaxEntryBytes = 1024L * 1024 * 1024; // 1 GiB
    internal const long MaxTotalBytes = 4L * 1024 * 1024 * 1024; // 4 GiB
    internal readonly int EntryLimit;
    internal readonly long EntryBytesLimit, TotalBytesLimit;
    internal int Entries;
    internal long Bytes;

    internal ZipExtractionBudget(int entries = MaxEntries, long entryBytes = MaxEntryBytes, long totalBytes = MaxTotalBytes)
    {
        EntryLimit = entries; EntryBytesLimit = entryBytes; TotalBytesLimit = totalBytes;
    }
}

internal static class SafeZipExtraction
{
    internal static void Extract(string archive, string destination, ZipExtractionBudget budget)
    {
        Encoding encoding;
        try { encoding = Encoding.GetEncoding(866); }
        catch { encoding = Encoding.UTF8; }
        string root = Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        using (FileStream input = File.OpenRead(archive))
        using (ZipArchive zip = new ZipArchive(input, ZipArchiveMode.Read, false, encoding))
        {
            if (zip.Entries.Count > budget.EntryLimit - budget.Entries)
                throw new InvalidDataException("ZIP entry count limit exceeded");
            // Count even skipped paths and failed nested archives, so repeated attempts cannot evade the budget.
            budget.Entries += zip.Entries.Count;
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                string path = Path.GetFullPath(Path.Combine(destination, entry.FullName));
                if (!path.StartsWith(root, Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) continue;
                if (string.IsNullOrEmpty(entry.Name)) { Directory.CreateDirectory(path); continue; }
                if (entry.Length > budget.EntryBytesLimit || entry.Length > budget.TotalBytesLimit - budget.Bytes)
                    throw new InvalidDataException("ZIP uncompressed size limit exceeded");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (Stream source = entry.Open())
                using (FileStream target = File.Create(path))
                    CopyLimited(source, target, budget);
            }
        }
    }

    // Metadata can be wrong: enforce the limits on every actual read, before writing it.
    internal static void CopyLimited(Stream source, Stream target, ZipExtractionBudget budget)
    {
        byte[] buffer = new byte[81920];
        long entryBytes = 0;
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) != 0)
        {
            if (read > budget.EntryBytesLimit - entryBytes || read > budget.TotalBytesLimit - budget.Bytes)
                throw new InvalidDataException("ZIP uncompressed size limit exceeded");
            entryBytes += read;
            budget.Bytes += read;
            target.Write(buffer, 0, read);
        }
    }
}
#endif
