#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Рабочая копия клипа в памяти. Все изменения применяются к ассету только при сохранении.</summary>
public sealed class РедактированиеКлипа : IDisposable
{
    public sealed class БуферКадра
    {
        internal int кадр;
        internal НастройкиИКАнимации.Ключ ик;
        internal bool безЗапекания;
        internal readonly Dictionary<EditorCurveBinding, Keyframe[]> числа = new();
        internal readonly Dictionary<EditorCurveBinding, ObjectReferenceKeyframe[]> объекты = new();
    }
    sealed class Снимок : IDisposable
    {
        public AnimationClip клип;
        public НастройкиИКАнимации ик;
        public int версия;
        public void Dispose()
        {
            if (клип != null) Object.DestroyImmediate(клип);
            if (ик != null) Object.DestroyImmediate(ик);
        }
    }

    readonly List<Снимок> назад = new(), вперёд = new();
    int версия, сохранённая, следующая;
    public AnimationClip Исходный { get; private set; }
    public AnimationClip Клип { get; private set; }
    public НастройкиИКАнимации ИК { get; private set; }
    internal string ВерсияИсходника { get; private set; }
    public bool Изменён => версия != сохранённая;
    public int Версия => версия;
    public bool МожноОтменить => назад.Count > 0;
    public bool МожноПовторить => вперёд.Count > 0;
    public float Частота => Mathf.Max(1, Клип != null ? Клип.frameRate : 30);
    public int Кадр(float время) => Mathf.Max(0, Mathf.RoundToInt(время * Частота));
    public float Время(int кадр) => Mathf.Max(0, кадр) / Частота;
    public int ПоследнийКадр => Mathf.Max(Клип != null ? Кадр(Клип.length) : 0,
        ИК != null && ИК.ключи.Count > 0 ? ИК.ключи.Max(k => k.кадр) : 0);

    static T Копия<T>(T obj) where T : Object
    {
        T copy = Object.Instantiate(obj);
        copy.hideFlags = HideFlags.HideAndDontSave;
        return copy;
    }

    public РедактированиеКлипа(AnimationClip source)
    {
        Исходный = source;
        Клип = source != null ? Копия(source) : new AnimationClip { name = "Новая анимация", frameRate = 30, hideFlags = HideFlags.HideAndDontSave };
        var stored = source != null
            ? AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(source)).OfType<НастройкиИКАнимации>().FirstOrDefault()
            : null;
        ИК = stored != null ? Копия(stored) : ScriptableObject.CreateInstance<НастройкиИКАнимации>();
        ИК.hideFlags = HideFlags.HideAndDontSave;
        ВерсияИсходника = ВерсияАссета(source);
    }

    static string ВерсияАссета(AnimationClip source)
    {
        if (source == null) return null;
        string path = AssetDatabase.GetAssetPath(source);
        if (!path.StartsWith("Assets/", StringComparison.Ordinal) || !path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase)) return null;
        string file = RunityAssetVersion.FileVersion(path);
        if (file == null) return null;
        var ik = AssetDatabase.LoadAllAssetsAtPath(path).OfType<НастройкиИКАнимации>().ToArray();
        return file + ":" + RunityAssetVersion.Text(EditorJsonUtility.ToJson(source) +
            string.Concat(ik.Select(x => EditorJsonUtility.ToJson(x))));
    }

    // Восстановленная рабочая копия остаётся изменённой до явного сохранения.
    public static РедактированиеКлипа ВосстановитьКопию(AnimationClip source, AnimationClip clip, НастройкиИКАнимации ik)
    {
        if (clip == null || ik == null) throw new ArgumentNullException();
        var doc = new РедактированиеКлипа(null);
        Object.DestroyImmediate(doc.Клип); Object.DestroyImmediate(doc.ИК);
        doc.Исходный = source; doc.Клип = Копия(clip); doc.ИК = Копия(ik);
        doc.версия = doc.следующая = 1;
        return doc;
    }

    internal void ВосстановитьВерсиюИсходника(string version) => ВерсияИсходника = version;

    Снимок Снять() => new() { клип = Копия(Клип), ик = Копия(ИК), версия = версия };
    void Восстановить(Снимок s)
    {
        Object.DestroyImmediate(Клип); Object.DestroyImmediate(ИК);
        Клип = s.клип; ИК = s.ик; версия = s.версия;
        s.клип = null; s.ик = null;
    }
    static void Очистить(List<Снимок> список)
    {
        foreach (var s in список) s.Dispose();
        список.Clear();
    }
    public void НачатьИзменение()
    {
        назад.Add(Снять());
        if (назад.Count > 24) { назад[0].Dispose(); назад.RemoveAt(0); }
        Очистить(вперёд);
        версия = ++следующая;
    }
    public void Отменить()
    {
        if (!МожноОтменить) return;
        вперёд.Add(Снять());
        var s = назад[назад.Count - 1]; назад.RemoveAt(назад.Count - 1); Восстановить(s);
    }
    public void Повторить()
    {
        if (!МожноПовторить) return;
        назад.Add(Снять());
        var s = вперёд[вперёд.Count - 1]; вперёд.RemoveAt(вперёд.Count - 1); Восстановить(s);
    }
    public void ОтметитьСохранённым(AnimationClip source)
    { Исходный = source; ВерсияИсходника = ВерсияАссета(source); сохранённая = версия; }

    public int[] КлючевыеКадры()
    {
        var frames = new SortedSet<int>();
        foreach (var b in AnimationUtility.GetCurveBindings(Клип))
        {
            var curve = AnimationUtility.GetEditorCurve(Клип, b);
            if (curve != null) foreach (var k in curve.keys) frames.Add(Кадр(k.time));
        }
        foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(Клип))
            foreach (var k in AnimationUtility.GetObjectReferenceCurve(Клип, b)) frames.Add(Кадр(k.time));
        foreach (var k in ИК.ключи) if (k.кадр >= 0) frames.Add(k.кадр);
        return frames.ToArray();
    }

    static AnimationCurve ИзКлючей(AnimationCurve original, IEnumerable<Keyframe> keys)
    {
        var result = new AnimationCurve(keys.OrderBy(k => k.time).ToArray());
        result.preWrapMode = original.preWrapMode; result.postWrapMode = original.postWrapMode;
        return result;
    }

    public БуферКадра КопироватьКадр(int кадр)
    {
        if (!КлючевыеКадры().Contains(кадр)) return null;
        var buffer = new БуферКадра { кадр = кадр };
        foreach (var b in AnimationUtility.GetCurveBindings(Клип))
        {
            var keys = AnimationUtility.GetEditorCurve(Клип, b).keys.Where(k => Кадр(k.time) == кадр).ToArray();
            if (keys.Length > 0) buffer.числа.Add(b, keys);
        }
        foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(Клип))
        {
            var keys = AnimationUtility.GetObjectReferenceCurve(Клип, b).Where(k => Кадр(k.time) == кадр).ToArray();
            if (keys.Length > 0) buffer.объекты.Add(b, keys);
        }
        var meta = ИК.ключи.Find(k => k.кадр == кадр);
        if (meta != null)
        {
            buffer.ик = КопияКлюча(meta);
            buffer.безЗапекания = КлючиБезЗапекания().Contains(кадр);
        }
        return buffer;
    }

    // Буфер независим от последующих изменений исходного кадра.
    public bool ВставитьКадр(БуферКадра buffer, int кадр)
    {
        if (buffer == null || кадр < 0) return false;
        float delta = Время(кадр) - Время(buffer.кадр);
        var bs = new List<EditorCurveBinding>(); var cs = new List<AnimationCurve>();
        var current = AnimationUtility.GetCurveBindings(Клип);
        foreach (var b in current.Concat(buffer.числа.Keys).Distinct())
        {
            var curve = AnimationUtility.GetEditorCurve(Клип, b) ?? new AnimationCurve();
            var keys = curve.keys.Where(k => Кадр(k.time) != кадр).ToList();
            if (buffer.числа.TryGetValue(b, out var copied))
                foreach (var original in copied) { var k = original; k.time = Mathf.Max(0, k.time + delta); keys.Add(k); }
            if (keys.Count == curve.length && !buffer.числа.ContainsKey(b)) continue;
            bs.Add(b); cs.Add(keys.Count == 0 ? null : ИзКлючей(curve, keys));
        }
        var rs = new List<EditorCurveBinding>(); var vs = new List<ObjectReferenceKeyframe[]>();
        foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(Клип).Concat(buffer.объекты.Keys).Distinct())
        {
            var original = AnimationUtility.GetObjectReferenceCurve(Клип, b) ?? Array.Empty<ObjectReferenceKeyframe>();
            var keys = original.Where(k => Кадр(k.time) != кадр).ToList();
            if (buffer.объекты.TryGetValue(b, out var copied))
                foreach (var item in copied) { var k = item; k.time = Mathf.Max(0, k.time + delta); keys.Add(k); }
            if (keys.Count == original.Length && !buffer.объекты.ContainsKey(b)) continue;
            rs.Add(b); vs.Add(keys.Count == 0 ? null : keys.OrderBy(k => k.time).ToArray());
        }
        НачатьИзменение();
        if (bs.Count > 0) AnimationUtility.SetEditorCurves(Клип, bs.ToArray(), cs.ToArray());
        if (rs.Count > 0) AnimationUtility.SetObjectReferenceCurves(Клип, rs.ToArray(), vs.ToArray());
        ИК.ключи.RemoveAll(k => k.кадр == кадр);
        if (buffer.ик != null) { var k = КопияКлюча(buffer.ик); k.кадр = кадр; ИК.ключи.Add(k); }
        return true;
    }

    // Группа содержит все кривые, включая движение корня и ссылки на объекты. События остаются на своих кадрах.
    public bool ПеренестиКадр(int от, int куда, bool копировать)
    {
        if (от < 0 || куда < 0 || от == куда) return false;
        int[] frames = КлючевыеКадры();
        if (!frames.Contains(от)) return false;
        bool занят = frames.Contains(куда);
        float delta = Время(куда) - Время(от);
        var bindings = AnimationUtility.GetCurveBindings(Клип);
        var changed = new List<EditorCurveBinding>(); var curves = new List<AnimationCurve>();
        foreach (var b in bindings)
        {
            var curve = AnimationUtility.GetEditorCurve(Клип, b);
            if (curve == null || !curve.keys.Any(k => Кадр(k.time) == от || (занят && Кадр(k.time) == куда))) continue;
            var keys = new List<Keyframe>();
            foreach (var original in curve.keys)
            {
                var k = original;
                if (Кадр(k.time) == от)
                {
                    if (копировать) keys.Add(k);
                    k.time = Mathf.Max(0, k.time + delta);
                }
                else if (занят && Кадр(k.time) == куда)
                {
                    if (копировать) continue;
                    k.time = Mathf.Max(0, k.time - delta);
                }
                keys.Add(k);
            }
            changed.Add(b); curves.Add(ИзКлючей(curve, keys));
        }
        var refs = new List<EditorCurveBinding>(); var values = new List<ObjectReferenceKeyframe[]>();
        foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(Клип))
        {
            var keys = AnimationUtility.GetObjectReferenceCurve(Клип, b);
            if (!keys.Any(k => Кадр(k.time) == от || (занят && Кадр(k.time) == куда))) continue;
            var result = new List<ObjectReferenceKeyframe>();
            foreach (var original in keys)
            {
                var k = original;
                if (Кадр(k.time) == от)
                {
                    if (копировать) result.Add(k);
                    k.time = Mathf.Max(0, k.time + delta);
                }
                else if (занят && Кадр(k.time) == куда)
                {
                    if (копировать) continue;
                    k.time = Mathf.Max(0, k.time - delta);
                }
                result.Add(k);
            }
            refs.Add(b); values.Add(result.OrderBy(k => k.time).ToArray());
        }
        НачатьИзменение();
        if (changed.Count > 0) AnimationUtility.SetEditorCurves(Клип, changed.ToArray(), curves.ToArray());
        if (refs.Count > 0) AnimationUtility.SetObjectReferenceCurves(Клип, refs.ToArray(), values.ToArray());
        var meta = ИК.ключи.Find(k => k.кадр == от);
        var target = ИК.ключи.Find(k => k.кадр == куда);
        if (target != null)
        {
            if (копировать) ИК.ключи.Remove(target);
            else target.кадр = от;
        }
        if (meta != null)
        {
            if (копировать) { meta = КопияКлюча(meta); ИК.ключи.Add(meta); }
            meta.кадр = куда;
        }
        return true;
    }

    public bool УдалитьКадр(int кадр)
    {
        if (!КлючевыеКадры().Contains(кадр)) return false;
        НачатьИзменение();
        var bs = new List<EditorCurveBinding>(); var cs = new List<AnimationCurve>();
        foreach (var b in AnimationUtility.GetCurveBindings(Клип))
        {
            var c = AnimationUtility.GetEditorCurve(Клип, b);
            if (c == null || !c.keys.Any(k => Кадр(k.time) == кадр)) continue;
            var keys = c.keys.Where(k => Кадр(k.time) != кадр).ToArray();
            bs.Add(b); cs.Add(keys.Length == 0 ? null : ИзКлючей(c, keys));
        }
        if (bs.Count > 0) AnimationUtility.SetEditorCurves(Клип, bs.ToArray(), cs.ToArray());
        bs.Clear();
        var rs = new List<ObjectReferenceKeyframe[]>();
        foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(Клип))
        {
            var keys = AnimationUtility.GetObjectReferenceCurve(Клип, b);
            if (!keys.Any(k => Кадр(k.time) == кадр)) continue;
            var rest = keys.Where(k => Кадр(k.time) != кадр).ToArray();
            bs.Add(b); rs.Add(rest.Length == 0 ? null : rest);
        }
        if (bs.Count > 0) AnimationUtility.SetObjectReferenceCurves(Клип, bs.ToArray(), rs.ToArray());
        ИК.ключи.RemoveAll(k => k.кадр == кадр);
        return true;
    }

    static НастройкиИКАнимации.Ключ КопияКлюча(НастройкиИКАнимации.Ключ k) =>
        new() { кадр = k.кадр, цели = new List<НастройкиИКАнимации.Цель>(k.цели),
            отпечатокЗапекания = k.отпечатокЗапекания };

    // Меняет только выбранные мышцы. Корень, события и остальные кривые остаются в рабочем клипе.
    public void ЗаписатьПозу(int кадр, float[] muscles, float[] before = null, НастройкиИКАнимации.Цель? цель = null) =>
        ЗаписатьПозу(кадр, muscles, before, цель, true);

    internal void ЗаписатьПолнуюПозу(int кадр, float[] muscles, float[] before) =>
        ЗаписатьПозу(кадр, muscles, before, null, true, false);

    internal void ЗаписатьПозу(int кадр, float[] muscles, float[] before, НастройкиИКАнимации.Цель? цель, bool начать,
        bool толькоИзменённые = true)
    {
        if (muscles == null || muscles.Length != HumanTrait.MuscleCount ||
            before != null && before.Length != muscles.Length) throw new ArgumentException("Неверная поза.");
        if (начать) НачатьИзменение();
        float конецКлипа = Клип.length;
        var существующие = new HashSet<EditorCurveBinding>(AnimationUtility.GetCurveBindings(Клип));
        var bs = new List<EditorCurveBinding>(); var cs = new List<AnimationCurve>();
        for (int i = 0; i < muscles.Length; i++)
        {
            if (толькоИзменённые && before != null && Mathf.Abs(muscles[i] - before[i]) < .0005f) continue;
            var b = EditorCurveBinding.FloatCurve("", typeof(Animator), ГуманоидныеКости.ИмяКривойМышцы(i));
            var c = существующие.Contains(b) ? AnimationUtility.GetEditorCurve(Клип, b) : null;
            if (c == null || c.length == 0)
            {
                c = new AnimationCurve();
                if (before != null)
                {
                    float время = Время(кадр);
                    if (время > 0) c.AddKey(new Keyframe(0, before[i]));
                    if (конецКлипа > время && конецКлипа > 0)
                        c.AddKey(new Keyframe(конецКлипа, before[i]));
                }
            }
            Вставить(c, кадр, muscles[i]);
            bs.Add(b); cs.Add(c);
        }
        if (bs.Count > 0) AnimationUtility.SetEditorCurves(Клип, bs.ToArray(), cs.ToArray());
        if (цель.HasValue) ЗаписатьЦель(кадр, цель.Value);
    }

    // Отметка подтверждает результат операции запекания. Изменения целей или
    // вычисленной позы делают её недействительной, включая правки отдельных мышц.
    string Отпечаток(НастройкиИКАнимации.Ключ key)
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer, System.Text.Encoding.UTF8, true))
        {
            void Number(float value)
            {
                if (float.IsNaN(value) || float.IsInfinity(value)) throw new ArgumentException("Некорректная поза IK.");
                writer.Write((long)Math.Round((double)value * 100000));
            }
            void Vector(Vector3 v) { Number(v.x); Number(v.y); Number(v.z); }
            void Rotation(Quaternion q) { Number(q.x); Number(q.y); Number(q.z); Number(q.w); }
            writer.Write(key.кадр); Number(Частота);
            var settings = AnimationUtility.GetAnimationClipSettings(Клип);
            writer.Write(settings.mirror); writer.Write(settings.loopTime);
            writer.Write(settings.loopBlendOrientation); writer.Write(settings.loopBlendPositionY);
            writer.Write(settings.loopBlendPositionXZ); writer.Write(settings.keepOriginalOrientation);
            writer.Write(settings.keepOriginalPositionY); writer.Write(settings.keepOriginalPositionXZ);
            Number(settings.cycleOffset);
            writer.Write(key.цели.Count);
            foreach (var g in key.цели.OrderBy(g => (int)g.конец))
            {
                writer.Write((int)g.конец); Vector(g.положение); Vector(g.подсказка); Rotation(g.поворот); Number(g.вес);
            }
            var bindings = AnimationUtility.GetCurveBindings(Клип)
                .Where(b => b.type == typeof(Animator) && b.path == "")
                .OrderBy(b => b.propertyName, StringComparer.Ordinal);
            foreach (var b in bindings)
            {
                var curve = AnimationUtility.GetEditorCurve(Клип, b);
                if (curve == null) continue;
                writer.Write(b.propertyName); Number(curve.Evaluate(Время(key.кадр)));
            }
        }
        buffer.Position = 0;
        using var sha = SHA256.Create();
        return "v1:" + Convert.ToBase64String(sha.ComputeHash(buffer));
    }

    internal void ОтметитьЗапечённым(int frame)
    {
        var key = ИК.ключи.Find(k => k != null && k.кадр == frame);
        if (key != null && key.цели != null) key.отпечатокЗапекания = Отпечаток(key);
    }

    public int[] КлючиБезЗапекания()
    {
        return ИК.ключи.Where(k => k != null && k.цели != null && k.цели.Any(g => g.вес > 0) &&
            (string.IsNullOrEmpty(k.отпечатокЗапекания) || k.отпечатокЗапекания != Отпечаток(k)))
            .Select(k => k.кадр).Distinct().OrderBy(k => k).ToArray();
    }

    void Вставить(AnimationCurve curve, int кадр, float value)
    {
        var keys = curve.keys;
        for (int i = 0; i < keys.Length; i++)
            if (Кадр(keys[i].time) == кадр)
            {
                var k = keys[i]; k.value = value; curve.MoveKey(i, k); return;
            }
        int index = curve.AddKey(new Keyframe(Время(кадр), value));
        if (index >= 0 && curve.length > 2) curve.SmoothTangents(index, 0);
    }

    public void ЗаписатьКорень(int кадр, Vector3 смещение, Quaternion поворот, bool позиция, bool ориентация,
        Vector3? базоваяПозиция = null, Quaternion? базовыйПоворот = null)
    {
        // Вызывается в той же операции, что и ЗаписатьПозу.
        string[] names = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
        if (ориентация)
        {
            var q = new Quaternion();
            bool complete = true;
            for (int i = 0; i < 4; i++)
            {
                var c = AnimationUtility.GetEditorCurve(Клип, EditorCurveBinding.FloatCurve("", typeof(Animator), names[i + 3]));
                if (c == null) { complete = false; break; }
                q[i] = c.Evaluate(Время(кадр));
            }
            if (complete && Quaternion.Dot(q, поворот) < 0)
                поворот = new Quaternion(-поворот.x, -поворот.y, -поворот.z, -поворот.w);
        }
        var bs = new List<EditorCurveBinding>(); var cs = new List<AnimationCurve>();
        for (int i = 0; i < names.Length; i++)
        {
            if (i < 3 ? !позиция : !ориентация) continue;
            var b = EditorCurveBinding.FloatCurve("", typeof(Animator), names[i]);
            var c = AnimationUtility.GetEditorCurve(Клип, b);
            if (c == null)
            {
                c = new AnimationCurve();
                if (i < 3 && базоваяПозиция.HasValue || i >= 3 && базовыйПоворот.HasValue)
                {
                    float v = i < 3 ? базоваяПозиция.Value[i] : базовыйПоворот.Value[i - 3];
                    c.AddKey(0, v);
                    if (ПоследнийКадр > 0) c.AddKey(Время(ПоследнийКадр), v);
                }
            }
            Вставить(c, кадр, i < 3 ? смещение[i] : поворот[i - 3]);
            bs.Add(b); cs.Add(c);
        }
        if (bs.Count > 0) AnimationUtility.SetEditorCurves(Клип, bs.ToArray(), cs.ToArray());
    }

    void ЗаписатьЦель(int кадр, НастройкиИКАнимации.Цель цель)
    {
        var k = ИК.ключи.Find(x => x.кадр == кадр);
        if (k == null) { k = new НастройкиИКАнимации.Ключ { кадр = кадр }; ИК.ключи.Add(k); }
        int index = k.цели.FindIndex(x => x.конец == цель.конец);
        if (index < 0) k.цели.Add(цель); else k.цели[index] = цель;
        ИК.ключи.Sort((a, b) => a.кадр.CompareTo(b.кадр));
    }

    public static float[] Зеркало(float[] source)
    {
        var names = HumanTrait.MuscleName;
        var result = new float[source.Length];
        var indices = new Dictionary<string, int>();
        for (int i = 0; i < names.Length; i++) indices[names[i]] = i;
        for (int i = 0; i < names.Length; i++)
        {
            string n = names[i], other = n;
            bool paired = true;
            if (n.StartsWith("Left ", StringComparison.Ordinal)) other = "Right " + n.Substring(5);
            else if (n.StartsWith("Right ", StringComparison.Ordinal)) other = "Left " + n.Substring(6);
            else paired = false;
            if (indices.TryGetValue(other, out int j)) result[j] = source[i] * (!paired && n.Contains("Left-Right") ? -1 : 1);
        }
        return result;
    }

    public static НастройкиИКАнимации.Цель Зеркало(НастройкиИКАнимации.Цель goal)
    {
        string n = goal.конец.ToString();
        string other = n.StartsWith("Left", StringComparison.Ordinal) ? "Right" + n.Substring(4)
            : n.StartsWith("Right", StringComparison.Ordinal) ? "Left" + n.Substring(5) : n;
        if (Enum.TryParse(other, out HumanBodyBones bone)) goal.конец = bone;
        goal.положение.x *= -1; goal.подсказка.x *= -1;
        var q = goal.поворот; goal.поворот = new Quaternion(q.x, -q.y, -q.z, q.w);
        return goal;
    }

    public bool МожноЗаписатьВИсходный
    {
        get
        {
            string path = Исходный != null ? AssetDatabase.GetAssetPath(Исходный) : "";
            return path.StartsWith("Assets/", StringComparison.Ordinal) &&
                path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase) &&
                AssetDatabase.IsMainAsset(Исходный) && AssetDatabase.IsOpenForEdit(Исходный);
        }
    }

    // Эти методы вызываются только по явной команде сохранения из окна.
    public AnimationClip СохранитьКак(string path) => СохранитьКак(path, null);

    internal AnimationClip СохранитьКак(string path, Action послеИК)
    {
        if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) ||
            !path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase) || path.Contains("\\") ||
            path.Split('/').Any(s => s == "" || s == "." || s == "..") ||
            AssetDatabase.LoadMainAssetAtPath(path) != null || File.Exists(RunityAssetVersion.Absolute(path)) ||
            File.Exists(RunityAssetVersion.Absolute(path) + ".meta") || Directory.Exists(RunityAssetVersion.Absolute(path)))
            throw new ArgumentException("Выберите новый файл .anim в Assets.");
        var saved = Object.Instantiate(Клип);
        saved.hideFlags = HideFlags.None;
        saved.name = System.IO.Path.GetFileNameWithoutExtension(path);
        string guid = null, ownedVersion = null;
        try
        {
            AssetDatabase.CreateAsset(saved, path);
            if (AssetDatabase.GetAssetPath(saved) != path || AssetDatabase.LoadMainAssetAtPath(path) != saved)
                throw new IOException("Unity не создала клип.");
            guid = AssetDatabase.AssetPathToGUID(path);
            ownedVersion = RunityAssetVersion.FileVersion(path);
            if (string.IsNullOrEmpty(guid) || ownedVersion == null)
                throw new IOException("Не удалось подтвердить версию нового клипа.");
            СохранитьИК(saved);
            послеИК?.Invoke();
            // AddObjectToAsset не должен менять файл до явного сохранения.
            if (RunityAssetVersion.FileVersion(path) != ownedVersion)
                throw new IOException("Новый файл изменился во время сохранения.");
            AssetDatabase.SaveAssetIfDirty(saved);
            ownedVersion = RunityAssetVersion.FileVersion(path);
        }
        catch
        {
            if (!string.IsNullOrEmpty(guid) && AssetDatabase.AssetPathToGUID(path) == guid)
            {
                if (ownedVersion == null || RunityAssetVersion.FileVersion(path) != ownedVersion)
                {
                    foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                        if (obj != null) EditorUtility.ClearDirty(obj);
                    if (File.Exists(RunityAssetVersion.Absolute(path)) && File.Exists(RunityAssetVersion.Absolute(path) + ".meta"))
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                    throw new IOException("Новый файл изменён извне и сохранён. Проверьте его содержимое.");
                }
                if (!AssetDatabase.DeleteAsset(path)) throw new IOException("Не удалось удалить незавершённый клип: " + path);
            }
            else if (saved != null && !EditorUtility.IsPersistent(saved)) Object.DestroyImmediate(saved);
            throw;
        }
        ОтметитьСохранённым(saved);
        return saved;
    }

    public void СохранитьВИсходный() => СохранитьВИсходный(null);

    internal void СохранитьВИсходный(Action послеИК)
    {
        if (!МожноЗаписатьВИсходный) throw new InvalidOperationException("Исходный клип доступен только для чтения.");
        if (string.IsNullOrEmpty(ВерсияИсходника) || ВерсияАссета(Исходный) != ВерсияИсходника)
            throw new IOException("Исходный клип или его цели IK изменены. Сохраните рабочую копию в новый файл.");
        string path = AssetDatabase.GetAssetPath(Исходный);
        string absolute = RunityAssetVersion.Absolute(path);
        string originalVersion = RunityAssetVersion.FileVersion(path);
        string ownedVersion = originalVersion;
        byte[] file = File.ReadAllBytes(absolute);
        var existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<НастройкиИКАнимации>().FirstOrDefault();
        if (EditorUtility.IsDirty(Исходный) || existing != null && EditorUtility.IsDirty(existing) ||
            ВерсияАссета(Исходный) != ВерсияИсходника || RunityAssetVersion.FileVersion(path) != originalVersion)
            throw new IOException("Исходный клип имеет несохранённые или внешние изменения. Сохраните рабочую копию отдельно.");
        НастройкиИКАнимации added = null;
        var clipBackup = Копия(Исходный);
        var ikBackup = existing != null ? Копия(existing) : null;
        string ikName = existing != null ? existing.name : null;
        HideFlags ikFlags = existing != null ? existing.hideFlags : HideFlags.None;
        string name = Исходный.name;
        HideFlags flags = Исходный.hideFlags;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        try
        {
            Undo.RegisterCompleteObjectUndo(Исходный, "Сохранить анимацию");
            EditorUtility.CopySerialized(Клип, Исходный);
            Исходный.name = name; Исходный.hideFlags = flags;
            EditorUtility.SetDirty(Исходный);
            if (RunityAssetVersion.FileVersion(path) != ownedVersion)
                throw new IOException("Исходный файл изменился во время сохранения.");
            СохранитьИК(Исходный, obj => added = obj);
            послеИК?.Invoke();
            // До SaveAssetIfDirty любое изменение файла неизвестно, включая изменение при AddObjectToAsset.
            if (RunityAssetVersion.FileVersion(path) != ownedVersion)
                throw new IOException("Исходный файл изменился во время сохранения.");
            AssetDatabase.SaveAssetIfDirty(Исходный);
            ownedVersion = RunityAssetVersion.FileVersion(path);
        }
        catch (Exception failure)
        {
            try
            {
                // При неизвестной версии не трогаем файл и вложенные ассеты.
                if (RunityAssetVersion.FileVersion(path) != ownedVersion)
                {
                    Undo.RevertAllDownToGroup(group);
                    if (Исходный != null) EditorUtility.ClearDirty(Исходный);
                    if (existing != null) EditorUtility.ClearDirty(existing);
                    if (added != null) EditorUtility.ClearDirty(added);
                    if (File.Exists(absolute) && File.Exists(absolute + ".meta"))
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                    throw new IOException("Внешняя версия файла сохранена. Проверьте клип и IK перед повторной записью.");
                }
                RunityAssetVersion.RestoreFile(path, ownedVersion, originalVersion, file);
                Undo.RevertAllDownToGroup(group);
                if (added != null)
                {
                    if (EditorUtility.IsPersistent(added) && AssetDatabase.GetAssetPath(added) == path)
                    {
                        AssetDatabase.RemoveObjectFromAsset(added);
                        Object.DestroyImmediate(added, true);
                    }
                    else if (!EditorUtility.IsPersistent(added)) Object.DestroyImmediate(added);
                }
                if (RunityAssetVersion.FileVersion(path) != originalVersion)
                    throw new IOException("Файл изменился при откате IK. Проверьте его содержимое.");
                if (Исходный != null) EditorUtility.ClearDirty(Исходный);
                if (existing != null) EditorUtility.ClearDirty(existing);
                // Перечитываем исходный файл целиком, включая подассеты.
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                Исходный = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (Исходный == null) throw new IOException("Не удалось перечитать исходный клип.");
                EditorUtility.CopySerialized(clipBackup, Исходный);
                Исходный.name = name; Исходный.hideFlags = flags;
                EditorUtility.ClearDirty(Исходный);
                if (ikBackup != null)
                {
                    var restored = AssetDatabase.LoadAllAssetsAtPath(path).OfType<НастройкиИКАнимации>().FirstOrDefault();
                    if (restored == null) throw new IOException("Не удалось восстановить исходные цели IK.");
                    EditorUtility.CopySerialized(ikBackup, restored);
                    restored.name = ikName; restored.hideFlags = ikFlags;
                    EditorUtility.ClearDirty(restored);
                }
            }
            catch (Exception rollback) { throw new AggregateException("Не удалось полностью откатить сохранение анимации. " + rollback.Message, failure, rollback); }
            throw;
        }
        finally
        {
            if (clipBackup != null) Object.DestroyImmediate(clipBackup);
            if (ikBackup != null) Object.DestroyImmediate(ikBackup);
        }
        Undo.CollapseUndoOperations(group);
        ОтметитьСохранённым(Исходный);
    }

    void СохранитьИК(AnimationClip clip, Action<НастройкиИКАнимации> создана = null)
    {
        string path = AssetDatabase.GetAssetPath(clip);
        var existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<НастройкиИКАнимации>().FirstOrDefault();
        if (existing != null)
        {
            Undo.RegisterCompleteObjectUndo(existing, "Сохранить цели IK");
            EditorUtility.CopySerialized(ИК, existing);
            existing.name = "Runity IK"; existing.hideFlags = HideFlags.HideInHierarchy;
            EditorUtility.SetDirty(existing);
        }
        else if (ИК.ключи.Count > 0)
        {
            var data = Object.Instantiate(ИК);
            создана?.Invoke(data);
            data.name = "Runity IK"; data.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(data, clip);
            EditorUtility.SetDirty(data);
        }
        EditorUtility.SetDirty(clip);
    }

    public void Dispose()
    {
        Очистить(назад); Очистить(вперёд);
        if (Клип != null) Object.DestroyImmediate(Клип);
        if (ИК != null) Object.DestroyImmediate(ИК);
    }
}
#endif
