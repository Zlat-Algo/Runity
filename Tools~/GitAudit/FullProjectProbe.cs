using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class FullProjectProbe
{
    static string Identity(Object obj)
    {
        if (obj == null) return "null";
        return GlobalObjectId.GetGlobalObjectIdSlow(obj).ToString();
    }

    static bool limited;

    static string Value(SerializedProperty p)
    {
        switch (p.propertyType)
        {
            case SerializedPropertyType.Integer: return p.longValue.ToString(CultureInfo.InvariantCulture);
            case SerializedPropertyType.Boolean: return p.boolValue.ToString();
            case SerializedPropertyType.Float: return p.doubleValue.ToString("R", CultureInfo.InvariantCulture);
            case SerializedPropertyType.String: return p.stringValue;
            case SerializedPropertyType.Enum: return p.intValue.ToString(CultureInfo.InvariantCulture);
            case SerializedPropertyType.ObjectReference:
                if (p.objectReferenceValue == null && p.objectReferenceEntityIdValue.ToString() != "0")
                    return "MISSING:" + p.objectReferenceEntityIdValue.ToString();
                return Identity(p.objectReferenceValue);
            case SerializedPropertyType.ManagedReference:
                return p.managedReferenceFullTypename + "|" + p.managedReferenceId;
            case SerializedPropertyType.Generic: return p.isArray ? "array:" + p.arraySize : "object";
            case SerializedPropertyType.Vector2: return p.vector2Value.ToString("R");
            case SerializedPropertyType.Vector3: return p.vector3Value.ToString("R");
            case SerializedPropertyType.Vector4: return p.vector4Value.ToString("R");
            case SerializedPropertyType.Quaternion: return p.quaternionValue.ToString("R");
            case SerializedPropertyType.Color: return p.colorValue.ToString("R");
            case SerializedPropertyType.Rect: return p.rectValue.ToString("R");
            case SerializedPropertyType.Bounds: return p.boundsValue.ToString("R");
            case SerializedPropertyType.LayerMask: return p.intValue.ToString(CultureInfo.InvariantCulture);
            case SerializedPropertyType.Character: return p.intValue.ToString(CultureInfo.InvariantCulture);
            case SerializedPropertyType.ArraySize: return p.intValue.ToString(CultureInfo.InvariantCulture);
            default: limited = true; return "UNSUPPORTED:" + p.propertyType;
        }
    }

    static void Capture(Object obj, List<string> lines)
    {
        if (obj == null) { lines.Add("MISSING_OBJECT"); return; }
        lines.Add("OBJECT|" + Identity(obj) + "|" + obj.GetType().AssemblyQualifiedName);
        using (var serialized = new SerializedObject(obj))
        {
            var p = serialized.GetIterator();
            int count = 0;
            bool enter = true;
            var managed = new HashSet<long>();
            while (p.Next(enter))
            {
                if (++count > 200000) throw new Exception("Property limit");
                enter = p.propertyType != SerializedPropertyType.ObjectReference && p.propertyType != SerializedPropertyType.String;
                if (p.propertyType == SerializedPropertyType.ManagedReference && !managed.Add(p.managedReferenceId)) enter = false;
                string v = Value(p) ?? "";
                lines.Add(p.propertyPath + "|" + p.propertyType + "|" +
                    Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(v)));
            }
        }
        if (obj is GameObject go && PrefabUtility.IsAnyPrefabInstanceRoot(go))
        {
            var mods = PrefabUtility.GetPropertyModifications(obj);
            if (mods != null)
                foreach (var m in mods.OrderBy(m => Identity(m.target)).ThenBy(m => m.propertyPath))
                    lines.Add("OVERRIDE|" + Identity(m.target) + "|" + m.propertyPath + "|" +
                        m.value + "|" + Identity(m.objectReference));
        }
    }

    static void Hierarchy(GameObject root, List<string> lines)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            Capture(t.gameObject, lines);
            foreach (var c in t.GetComponents<Component>()) Capture(c, lines);
        }
    }

    public static void Run()
    {
        var root = Directory.GetParent(Application.dataPath).FullName;
        var phase = File.ReadAllText(Path.Combine(root, "probe-phase.txt")).Trim();
        if (phase != "baseline" && phase != "candidate") throw new Exception("Invalid phase");
        var output = Path.Combine(root, "probe-output", phase);
        Directory.CreateDirectory(output);
        var paths = File.ReadAllLines(Path.Combine(root, "probe-paths.txt"));
        var status = new List<string>();
        for (int i = 0; i < paths.Length; i++)
        {
            var path = paths[i];
            limited = false;
            var lines = new List<string>();
            try
            {
                if (!path.StartsWith("Assets/Runity/", StringComparison.Ordinal)) throw new Exception("Invalid path");
                if (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    foreach (var go in scene.GetRootGameObjects()) Hierarchy(go, lines);
                }
                else if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                {
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (go == null) throw new Exception("Prefab unavailable");
                    Hierarchy(go, lines);
                }
                else
                {
                    var objects = AssetDatabase.LoadAllAssetsAtPath(path);
                    if (objects.Length == 0) throw new Exception("No assets");
                    foreach (var obj in objects.OrderBy(Identity)) Capture(obj, lines);
                }
                var deps = AssetDatabase.GetDependencies(path, true).OrderBy(x => x);
                lines.AddRange(deps.Select(d => "DEPENDENCY|" + d + "|" + AssetDatabase.AssetPathToGUID(d)));
                status.Add(i + "\t" + path + "\t" + (lines.Any(l => l == "MISSING_OBJECT" || l.Contains("MISSING:")) ? "missing-reference" : limited ? "captured-limited" : "captured"));
            }
            catch (Exception e) { status.Add(i + "\t" + path + "\terror:" + e.GetType().Name + ":" + e.Message.Replace("\n", " ")); }
            File.WriteAllLines(Path.Combine(output, i.ToString("D2") + ".txt"), lines);
        }
        File.WriteAllLines(Path.Combine(output, "status.tsv"), status);
    }

    public static void Serialize()
    {
        var root = Directory.GetParent(Application.dataPath).FullName;
        if (File.ReadAllText(Path.Combine(root, "probe-phase.txt")).Trim() != "candidate")
            throw new Exception("Candidate phase required");
        EditorSettings.serializationMode = SerializationMode.ForceText;
        var output = Path.Combine(root, "probe-output", "reserialized");
        Directory.CreateDirectory(output);
        var paths = File.ReadAllLines(Path.Combine(root, "probe-paths.txt"));
        var status = new List<string>();
        for (int i = 0; i < paths.Length; i++)
        {
            try
            {
                var path = paths[i];
                if (!path.StartsWith("Assets/Runity/", StringComparison.Ordinal)) throw new Exception("Invalid path");
                AssetDatabase.ForceReserializeAssets(new[] { path }, ForceReserializeAssetsOptions.ReserializeAssets);
                File.Copy(Path.Combine(root, path), Path.Combine(output, i.ToString("D2") + ".yaml"), true);
                status.Add(i + "\t" + path + "\tok");
            }
            catch (Exception e) { status.Add(i + "\t" + paths[i] + "\terror:" + e.GetType().Name); }
        }
        File.WriteAllLines(Path.Combine(output, "status.tsv"), status);
    }
}
