// Copy into Assets/Editor in a disposable Unity project only.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class UnitySerializationProbe
{
    public static void Run()
    {
        EditorSettings.serializationMode = SerializationMode.ForceText;
        var root = Directory.GetParent(Application.dataPath).FullName;
        var paths = File.ReadAllLines(Path.Combine(root, "probe-paths.txt"));
        using (var report = new StreamWriter(Path.Combine(root, "probe-status.tsv"), false))
        {
            foreach (var path in paths)
            {
                try
                {
                    if (!path.StartsWith("Assets/Runity/", StringComparison.Ordinal))
                        throw new Exception("Path outside probe scope");
                    AssetDatabase.ForceReserializeAssets(new[] { path },
                        ForceReserializeAssetsOptions.ReserializeAssets);
                    var text = File.ReadAllText(Path.Combine(root, path));
                    var missing = Regex.Matches(text, @"guid: ([0-9a-fA-F]{32})")
                        .Cast<Match>().Select(m => m.Groups[1].Value.ToLowerInvariant())
                        .Distinct().Where(g => g != new string('0', 32) &&
                            string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(g))).ToArray();
                    report.WriteLine(path + "\t" + (missing.Length == 0 ? "ok" : "missing-guid") +
                        "\t" + string.Join(",", missing));
                }
                catch (Exception e)
                {
                    report.WriteLine(path + "\terror\t" + e.GetType().Name);
                }
            }
        }
    }
}
