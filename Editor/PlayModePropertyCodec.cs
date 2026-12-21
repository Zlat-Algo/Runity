using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Runity.PlayModeChanges.Editor
{
    [Serializable]
    public sealed class PlayModeValue
    {
        public string Path, Data, Display, Problem, Label, ManagedType, ManagedContext;
        public bool IsArray, IsManaged;
        public int ArraySize;
    }

    /// <summary>Снимки сериализованных полей без ссылок на живые объекты Unity.</summary>
    public static class PlayModePropertyCodec
    {
        const int MaxDepth = 24, MaxNodes = 2048, MaxText = 1024 * 1024;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        [Serializable]
        sealed class Node
        {
            public string path, type, raw;
            public int kind, size, depth;
            [NonSerialized] public List<Node> children;
        }

        [Serializable]
        sealed class Nodes { public List<Node> nodes = new(); }

        static void Flatten(Node node, List<Node> nodes)
        {
            nodes.Add(node);
            if (node.children != null)
                foreach (var child in node.children) Flatten(child, nodes);
        }

        static bool Skip(SerializedProperty p) => p.depth == 0 &&
            (p.name == "m_Script" || p.name == "m_GameObject" || p.name == "m_ObjectHideFlags" ||
             p.name == "m_CorrespondingSourceObject" || p.name == "m_PrefabInstance" ||
             p.name == "m_PrefabAsset" || p.name == "m_EditorHideFlags" ||
             p.name == "m_EditorClassIdentifier" || p.name == "m_Name");

        static bool Array(SerializedProperty p) => p.isArray && p.propertyType != SerializedPropertyType.String;

        // Вызов на копии сохраняет позицию исходного итератора.
        static IEnumerable<SerializedProperty> Children(SerializedProperty p)
        {
            var it = p.Copy();
            if (!it.NextVisible(true)) yield break;
            int depth = p.depth;
            do
            {
                if (it.depth <= depth) yield break;
                yield return it.Copy();
            } while (it.NextVisible(false));
        }

        public static List<PlayModeValue> Read(SerializedObject so, Func<Object, string> identify)
        {
            var result = new List<PlayModeValue>();
            var p = so.GetIterator();
            if (!p.NextVisible(true)) return result;
            do
            {
                if (!Skip(p)) ReadField(p, identify, result, 0, "", new HashSet<long>());
            } while (p.NextVisible(false));
            return result;
        }

        static void ReadField(SerializedProperty p, Func<Object, string> identify, List<PlayModeValue> result,
            int depth, string context, HashSet<long> managed)
        {
            void Add()
            {
                var value = Capture(p, identify);
                value.ManagedContext = context;
                result.Add(value);
            }
            if (Array(p))
            {
                // Размер меняет индексы. Снимок массива позволяет перенести его целиком,
                // а при неизменном размере элементы доступны для отдельного выбора.
                Add();
                if (p.arraySize <= MaxNodes && depth < MaxDepth)
                    for (int i = 0; i < p.arraySize; i++)
                        ReadField(p.GetArrayElementAtIndex(i), identify, result, depth + 1, context, managed);
                return;
            }
            if (p.propertyType == SerializedPropertyType.ManagedReference)
            {
                Add();
                long id = p.managedReferenceId;
                if (id >= 0 && depth < MaxDepth && managed.Add(id))
                {
                    string childContext = context + "|" + p.propertyPath + "=" + p.managedReferenceFullTypename;
                    foreach (var child in Children(p))
                        ReadField(child, identify, result, depth + 1, childContext, managed);
                    managed.Remove(id);
                }
                return;
            }
            if (p.propertyType == SerializedPropertyType.Generic && !Array(p) && depth < MaxDepth)
            {
                var children = Children(p).ToList();
                if (children.Count > 0)
                {
                    foreach (var child in children) ReadField(child, identify, result, depth + 1, context, managed);
                    return;
                }
            }
            Add();
        }

        public static bool Equal(PlayModeValue a, PlayModeValue b) =>
            a != null && b != null && a.Data == b.Data && a.Problem == b.Problem &&
            (a.ManagedContext ?? "") == (b.ManagedContext ?? "");

        public static PlayModeValue Capture(SerializedProperty p, Func<Object, string> identify)
        {
            var value = new PlayModeValue
            {
                Path = p.propertyPath, Label = p.displayName, Problem = "",
                IsArray = Array(p), ArraySize = Array(p) ? p.arraySize : 0,
                IsManaged = p.propertyType == SerializedPropertyType.ManagedReference,
                ManagedType = p.propertyType == SerializedPropertyType.ManagedReference ? p.managedReferenceFullTypename : ""
            };
            try
            {
                int count = 0;
                var node = CaptureNode(p, p.propertyPath, identify, 0, ref count, ref value.Problem,
                    new HashSet<long>());
                var flat = new Nodes();
                Flatten(node, flat.nodes);
                value.Data = JsonUtility.ToJson(flat);
                if (value.Data.Length > MaxText)
                {
                    value.Data = "large:" + value.Data.Length;
                    value.Problem = "Поле слишком велико для снимка.";
                }
                value.Display = Describe(p, node);
                if (!p.editable && string.IsNullOrEmpty(value.Problem)) value.Problem = "Поле доступно только для чтения.";
            }
            catch (Exception e)
            {
                value.Data = "error:" + p.type;
                value.Display = "Недоступно";
                value.Problem = "Не удалось прочитать поле: " + e.Message;
            }
            return value;
        }

        static void Problem(ref string problem, string message)
        {
            if (string.IsNullOrEmpty(problem)) problem = message;
        }

        static Node CaptureNode(SerializedProperty p, string root, Func<Object, string> identify, int depth,
            ref int count, ref string problem, HashSet<long> references)
        {
            var n = new Node { path = p.propertyPath.Substring(root.Length), type = p.type, kind = (int)p.propertyType, depth = depth };
            if (++count > MaxNodes || depth > MaxDepth)
            {
                Problem(ref problem, "Поле превышает допустимый размер или глубину.");
                n.raw = "limit";
                return n;
            }
            if (!p.editable) Problem(ref problem, "Поле доступно только для чтения.");
            if (p.isFixedBuffer)
            {
                Problem(ref problem, "Фиксированный буфер нельзя безопасно восстановить.");
                n.raw = "fixed:" + p.fixedBufferSize;
                return n;
            }
            if (Array(p))
            {
                n.size = p.arraySize;
                if (n.size > MaxNodes - count)
                {
                    Problem(ref problem, "Массив слишком велик для снимка.");
                    return n;
                }
                n.children = new List<Node>();
                for (int i = 0; i < n.size && count <= MaxNodes; i++)
                    n.children.Add(CaptureNode(p.GetArrayElementAtIndex(i), root, identify, depth + 1,
                        ref count, ref problem, references));
                return n;
            }
            if (p.propertyType == SerializedPropertyType.Generic || p.propertyType == SerializedPropertyType.ManagedReference)
            {
                bool managed = p.propertyType == SerializedPropertyType.ManagedReference;
                long id = managed ? p.managedReferenceId : 0;
                if (managed)
                {
                    n.raw = p.managedReferenceFullTypename;
                    Problem(ref problem, "Ссылочный тип SerializeReference требует ручного редактирования.");
                    if (id < 0 || !references.Add(id)) return n;
                }
                n.children = new List<Node>();
                foreach (var child in Children(p))
                {
                    n.children.Add(CaptureNode(child, root, identify, depth + 1, ref count, ref problem, references));
                    if (count >= MaxNodes) break;
                }
                if (managed) references.Remove(id);
                if (!managed && n.children.Count == 0) Problem(ref problem, "У структуры нет доступных полей.");
                return n;
            }
            n.raw = ReadRaw(p, identify, ref problem);
            if (n.raw != null && n.raw.Length > MaxText)
            {
                Problem(ref problem, "Строка слишком велика для снимка.");
                n.raw = "large:" + n.raw.Length;
            }
            return n;
        }

        static string F(float x) => x.ToString("R", Inv);
        static string D(double x) => x.ToString("R", Inv);
        static string I(long x) => x.ToString(Inv);
        static string V(params float[] xs) => string.Join(",", xs.Select(F));
        static string VI(params int[] xs) => string.Join(",", xs.Select(x => x.ToString(Inv)));
        static float[] Floats(string s) => s.Split(',').Select(x => float.Parse(x, NumberStyles.Float, Inv)).ToArray();
        static int[] Ints(string s) => s.Split(',').Select(x => int.Parse(x, Inv)).ToArray();

        static string ReadRaw(SerializedProperty p, Func<Object, string> identify, ref string problem)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer:
                    return p.numericType == SerializedPropertyNumericType.UInt64 ? p.ulongValue.ToString(Inv) : I(p.longValue);
                case SerializedPropertyType.Boolean: return p.boolValue ? "1" : "0";
                case SerializedPropertyType.Float: return p.numericType == SerializedPropertyNumericType.Double ? D(p.doubleValue) : F(p.floatValue);
                case SerializedPropertyType.String: return p.stringValue;
                case SerializedPropertyType.Enum:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.Character: return I(p.intValue);
                case SerializedPropertyType.ObjectReference:
                    var obj = p.objectReferenceValue;
                    if (obj == null)
                    {
                        if (p.objectReferenceEntityIdValue.IsValid()) Problem(ref problem, "Ссылка указывает на отсутствующий объект.");
                        return "";
                    }
                    string id = identify(obj);
                    if (string.IsNullOrEmpty(id)) Problem(ref problem, "Ссылка указывает на временный или недоступный объект.");
                    return id ?? "";
                case SerializedPropertyType.Color:
                    var c = p.colorValue; return V(c.r, c.g, c.b, c.a);
                case SerializedPropertyType.Vector2:
                    var v2 = p.vector2Value; return V(v2.x, v2.y);
                case SerializedPropertyType.Vector3:
                    var v3 = p.vector3Value; return V(v3.x, v3.y, v3.z);
                case SerializedPropertyType.Vector4:
                    var v4 = p.vector4Value; return V(v4.x, v4.y, v4.z, v4.w);
                case SerializedPropertyType.Quaternion:
                    var q = p.quaternionValue; return V(q.x, q.y, q.z, q.w);
                case SerializedPropertyType.Rect:
                    var r = p.rectValue; return V(r.x, r.y, r.width, r.height);
                case SerializedPropertyType.Bounds:
                    var b = p.boundsValue; return V(b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z);
                case SerializedPropertyType.Vector2Int:
                    var i2 = p.vector2IntValue; return VI(i2.x, i2.y);
                case SerializedPropertyType.Vector3Int:
                    var i3 = p.vector3IntValue; return VI(i3.x, i3.y, i3.z);
                case SerializedPropertyType.RectInt:
                    var ri = p.rectIntValue; return VI(ri.x, ri.y, ri.width, ri.height);
                case SerializedPropertyType.BoundsInt:
                    var bi = p.boundsIntValue; return VI(bi.position.x, bi.position.y, bi.position.z, bi.size.x, bi.size.y, bi.size.z);
                case SerializedPropertyType.AnimationCurve: return Curve(p.animationCurveValue);
                case SerializedPropertyType.Gradient: return GradientData(p.gradientValue);
                case SerializedPropertyType.Hash128: return p.hash128Value.ToString();
                default:
                    Problem(ref problem, "Тип поля " + p.propertyType + " не поддерживается.");
                    return p.propertyType.ToString();
            }
        }

        static string Curve(AnimationCurve curve)
        {
            if (curve == null) return "";
            var parts = new List<string> { VI((int)curve.preWrapMode, (int)curve.postWrapMode) };
            foreach (var k in curve.keys)
                parts.Add(V(k.time, k.value, k.inTangent, k.outTangent, k.inWeight, k.outWeight) + "," + (int)k.weightedMode);
            return string.Join(";", parts);
        }

        static AnimationCurve ParseCurve(string s)
        {
            if (string.IsNullOrEmpty(s)) return new AnimationCurve();
            var parts = s.Split(';'); var wrap = Ints(parts[0]); var keys = new Keyframe[parts.Length - 1];
            for (int i = 1; i < parts.Length; i++)
            {
                var f = Floats(parts[i]);
                keys[i - 1] = new Keyframe(f[0], f[1], f[2], f[3], f[4], f[5]) { weightedMode = (WeightedMode)(int)f[6] };
            }
            return new AnimationCurve(keys) { preWrapMode = (WrapMode)wrap[0], postWrapMode = (WrapMode)wrap[1] };
        }

        static string GradientData(Gradient gradient)
        {
            if (gradient == null) return "";
            var parts = new List<string> { VI((int)gradient.mode, (int)gradient.colorSpace),
                string.Join(";", gradient.colorKeys.Select(k => V(k.time, k.color.r, k.color.g, k.color.b, k.color.a))),
                string.Join(";", gradient.alphaKeys.Select(k => V(k.time, k.alpha))) };
            return string.Join("|", parts);
        }

        static Gradient ParseGradient(string s)
        {
            var parts = s.Split('|'); var mode = Ints(parts[0]);
            var colors = string.IsNullOrEmpty(parts[1]) ? new GradientColorKey[0] : parts[1].Split(';').Select(x =>
            { var f = Floats(x); return new GradientColorKey(new Color(f[1], f[2], f[3], f[4]), f[0]); }).ToArray();
            var alphas = string.IsNullOrEmpty(parts[2]) ? new GradientAlphaKey[0] : parts[2].Split(';').Select(x =>
            { var f = Floats(x); return new GradientAlphaKey(f[1], f[0]); }).ToArray();
            var gradient = new Gradient { mode = (GradientMode)mode[0], colorSpace = (ColorSpace)mode[1] };
            gradient.SetKeys(colors, alphas);
            return gradient;
        }

        static string Describe(SerializedProperty p, Node n)
        {
            if (Array(p))
            {
                if (n.children == null) return "Элементов: " + n.size;
                var text = new StringBuilder("Элементов: ").Append(n.size);
                DescribeNode(n, text);
                if (text.Length > 16000) { text.Length = 16000; text.Append("\n…"); }
                return text.ToString();
            }
            if (p.propertyType == SerializedPropertyType.ObjectReference)
                return p.objectReferenceValue != null ? p.objectReferenceValue.name : "Нет ссылки";
            if (p.propertyType == SerializedPropertyType.Enum)
            {
                int i = p.enumValueIndex;
                if (i >= 0 && i < p.enumDisplayNames.Length) return p.enumDisplayNames[i];
            }
            if (p.propertyType == SerializedPropertyType.Boolean) return p.boolValue ? "Да" : "Нет";
            if (p.propertyType == SerializedPropertyType.AnimationCurve) return "Кривая " + (n.raw ?? "");
            if (p.propertyType == SerializedPropertyType.Gradient) return "Градиент " + (n.raw ?? "");
            string s = n.raw ?? p.displayName;
            return s.Length > 16000 ? s.Substring(0, 16000) + "…" : s;
        }

        static void DescribeNode(Node n, StringBuilder text)
        {
            if (n == null || text.Length > 16000) return;
            if (n.children != null && n.children.Count > 0)
            {
                foreach (var child in n.children) DescribeNode(child, text);
                return;
            }
            if (string.IsNullOrEmpty(n.path)) return;
            string path = n.path.Replace(".Array.data[", "[").TrimStart('.');
            string value = string.IsNullOrEmpty(n.raw) ? "—" : n.raw;
            text.Append('\n').Append(path).Append(" = ").Append(value.Length > 1000 ? value.Substring(0, 1000) + "…" : value);
        }

        /// <summary>Записывает в буфер SerializedObject. При ошибке буфер следует отбросить через Update.</summary>
        public static bool TryWrite(SerializedObject so, PlayModeValue value, Func<string, Object> resolve, out string error)
        {
            error = "";
            if (value == null || !string.IsNullOrEmpty(value.Problem) || string.IsNullOrEmpty(value.Path) ||
                string.IsNullOrEmpty(value.Data) || value.Data.Length > MaxText)
            {
                error = value?.Problem ?? "Нет данных для поля.";
                return false;
            }
            try
            {
                var nodes = JsonUtility.FromJson<Nodes>(value.Data)?.nodes;
                if (nodes == null || nodes.Count == 0 || nodes.Count > MaxNodes || nodes[0].path != "")
                    throw new InvalidOperationException("Нет данных поля.");
                foreach (var node in nodes) WriteNode(so, value.Path, node, resolve);
                return true;
            }
            catch (Exception e)
            {
                error = "Не удалось восстановить поле: " + e.Message;
                return false;
            }
        }

        static void WriteNode(SerializedObject so, string root, Node n, Func<string, Object> resolve)
        {
            if (n == null || n.depth > MaxDepth || n.path == null ||
                (n.path.Length != 0 && n.path[0] != '.')) throw new InvalidOperationException("Некорректный снимок поля.");
            var p = so.FindProperty(root + n.path);
            if (p == null || (int)p.propertyType != n.kind || p.type != n.type || !p.editable || p.isFixedBuffer)
                throw new InvalidOperationException("Тип или доступность поля изменились: " + root + n.path);
            if (p.propertyType == SerializedPropertyType.ManagedReference)
                throw new InvalidOperationException("SerializeReference нельзя безопасно восстановить.");
            if (Array(p))
            {
                if (n.size < 0 || n.size > MaxNodes)
                    throw new InvalidOperationException("Некорректный размер массива.");
                p.arraySize = n.size;
            }
            else if (p.propertyType == SerializedPropertyType.Generic) { }
            else
            {
                WriteRaw(p, n.raw ?? "", resolve);
            }
        }

        static void WriteRaw(SerializedProperty p, string raw, Func<string, Object> resolve)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer:
                    if (p.numericType == SerializedPropertyNumericType.UInt64) p.ulongValue = ulong.Parse(raw, Inv);
                    else p.longValue = long.Parse(raw, Inv);
                    return;
                case SerializedPropertyType.Boolean: p.boolValue = raw == "1"; return;
                case SerializedPropertyType.Float:
                    if (p.numericType == SerializedPropertyNumericType.Double) p.doubleValue = double.Parse(raw, NumberStyles.Float, Inv);
                    else p.floatValue = float.Parse(raw, NumberStyles.Float, Inv);
                    return;
                case SerializedPropertyType.String: p.stringValue = raw; return;
                case SerializedPropertyType.Enum:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.Character: p.intValue = int.Parse(raw, Inv); return;
                case SerializedPropertyType.ObjectReference:
                    if (raw.Length == 0) { p.objectReferenceValue = null; return; }
                    Object obj = resolve?.Invoke(raw);
                    if (obj == null) throw new InvalidOperationException("Объект по ссылке больше недоступен.");
                    p.objectReferenceValue = obj;
                    if (p.objectReferenceValue != obj) throw new InvalidOperationException("Тип ссылки не подходит полю.");
                    return;
                case SerializedPropertyType.Color:
                    var c = Floats(raw); p.colorValue = new Color(c[0], c[1], c[2], c[3]); return;
                case SerializedPropertyType.Vector2:
                    var v2 = Floats(raw); p.vector2Value = new Vector2(v2[0], v2[1]); return;
                case SerializedPropertyType.Vector3:
                    var v3 = Floats(raw); p.vector3Value = new Vector3(v3[0], v3[1], v3[2]); return;
                case SerializedPropertyType.Vector4:
                    var v4 = Floats(raw); p.vector4Value = new Vector4(v4[0], v4[1], v4[2], v4[3]); return;
                case SerializedPropertyType.Quaternion:
                    var q = Floats(raw); p.quaternionValue = new Quaternion(q[0], q[1], q[2], q[3]); return;
                case SerializedPropertyType.Rect:
                    var r = Floats(raw); p.rectValue = new Rect(r[0], r[1], r[2], r[3]); return;
                case SerializedPropertyType.Bounds:
                    var b = Floats(raw); p.boundsValue = new Bounds(new Vector3(b[0], b[1], b[2]), new Vector3(b[3], b[4], b[5])); return;
                case SerializedPropertyType.Vector2Int:
                    var i2 = Ints(raw); p.vector2IntValue = new Vector2Int(i2[0], i2[1]); return;
                case SerializedPropertyType.Vector3Int:
                    var i3 = Ints(raw); p.vector3IntValue = new Vector3Int(i3[0], i3[1], i3[2]); return;
                case SerializedPropertyType.RectInt:
                    var ri = Ints(raw); p.rectIntValue = new RectInt(ri[0], ri[1], ri[2], ri[3]); return;
                case SerializedPropertyType.BoundsInt:
                    var bi = Ints(raw); p.boundsIntValue = new BoundsInt(bi[0], bi[1], bi[2], bi[3], bi[4], bi[5]); return;
                case SerializedPropertyType.AnimationCurve: p.animationCurveValue = ParseCurve(raw); return;
                case SerializedPropertyType.Gradient: p.gradientValue = ParseGradient(raw); return;
                case SerializedPropertyType.Hash128: p.hash128Value = Hash128.Parse(raw); return;
                default: throw new InvalidOperationException("Тип поля " + p.propertyType + " не поддерживается.");
            }
        }
    }
}
