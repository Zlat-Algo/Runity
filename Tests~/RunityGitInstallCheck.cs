#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor.PackageManager;
using UnityEngine;

// Copy into Assets/Editor in a separate project under RunityTemp. Install Runity
// from its Git URL, set RUNITY_EXPECTED_VERSION, then invoke Run with -executeMethod.
public static class RunityGitInstallCheck
{
    public static void Run()
    {
        string path = Application.dataPath.Replace('\\', '/');
        if (!Application.isBatchMode || !path.Contains("/RunityTemp/"))
            throw new InvalidOperationException("Use a separate batch project under RunityTemp.");

        string expected = Environment.GetEnvironmentVariable("RUNITY_EXPECTED_VERSION");
        if (string.IsNullOrEmpty(expected))
            throw new InvalidOperationException("Set RUNITY_EXPECTED_VERSION.");

        var package = PackageInfo.GetAllRegisteredPackages().Single(p => p.name == "com.zlatalgo.runity");
        if (package.source != PackageSource.Git || package.version != expected)
            throw new InvalidOperationException("Unexpected Runity source or version: " + package.version);

        foreach (string name in new[] { "AGENTS.md", "AUDIT.md", "UX.md", "Tests~", "Tools~",
                     "AGENTS.md.meta", "AUDIT.md.meta", "UX.md.meta" })
            if (File.Exists(Path.Combine(package.resolvedPath, name)) || Directory.Exists(Path.Combine(package.resolvedPath, name)))
                throw new InvalidOperationException("Development file in installed package: " + name);

        if (Resources.Load<Material>("Runity/Вода") == null || Resources.Load<Material>("Runity/Корпус лодки") == null ||
            Type.GetType("АтласКартинок, Runity.Editor") == null)
            throw new InvalidOperationException("Runity resources are missing.");

        Debug.Log("RUNITY_GIT_INSTALL_PASS " + package.version);
    }
}
#endif
