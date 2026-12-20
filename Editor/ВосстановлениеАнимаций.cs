#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Локальные рабочие копии редактора. Файлы не импортируются в проект.</summary>
public static class ВосстановлениеАнимаций
{
    [Serializable]
    public sealed class Запись
    {
        public string id, поколение, источник, имя;
        public int кадр;
        public string время;
    }

    static string Папка => Path.Combine(Directory.GetParent(Application.dataPath).FullName,
        "Library", "Runity", "AnimationRecovery");
    static bool Идентификатор(string value) => Guid.TryParseExact(value, "N", out _);
    static string Описание(string id) => Path.Combine(Папка, id + ".json");
    static string Данные(Запись r) => Path.Combine(Папка, r.id + "." + r.поколение + ".bin");
    static bool Верна(Запись r) => r != null && Идентификатор(r.id) && Идентификатор(r.поколение);

    public static string НовыйId() => Guid.NewGuid().ToString("N");

    public static Запись Прочитать(string id)
    {
        if (!Идентификатор(id) || !File.Exists(Описание(id))) return null;
        var r = JsonUtility.FromJson<Запись>(File.ReadAllText(Описание(id)));
        if (!Верна(r) || r.id != id) throw new IOException("Повреждено описание рабочей копии.");
        return r;
    }

    public static IEnumerable<Запись> Список()
    {
        if (!Directory.Exists(Папка)) yield break;
        foreach (string path in Directory.GetFiles(Папка, "*.json"))
        {
            Запись r = null;
            try { r = Прочитать(Path.GetFileNameWithoutExtension(path)); }
            catch (Exception e) { Debug.LogWarning("Runity: " + e.Message); }
            if (r != null) yield return r;
        }
    }

    public static void Записать(string id, РедактированиеКлипа doc, int frame)
    {
        if (!Идентификатор(id) || doc == null || !doc.Изменён) throw new ArgumentException();
        Directory.CreateDirectory(Папка);
        var old = Прочитать(id);
        var r = new Запись { id = id, поколение = НовыйId(), кадр = frame, имя = doc.Клип.name,
            время = DateTime.UtcNow.ToString("o"), источник = doc.Исходный != null
                ? GlobalObjectId.GetGlobalObjectIdSlow(doc.Исходный).ToString() : "" };
        string data = Данные(r), temp = Описание(id) + "." + r.поколение + ".tmp";
        var clip = Object.Instantiate(doc.Клип);
        var ik = Object.Instantiate(doc.ИК);
        try
        {
            clip.hideFlags = HideFlags.None; ik.hideFlags = HideFlags.None;
            InternalEditorUtility.SaveToSerializedFileAndForget(new Object[] { clip, ik }, data, false);
            if (!File.Exists(data) || new FileInfo(data).Length == 0) throw new IOException("Не удалось записать клип.");
            File.WriteAllText(temp, JsonUtility.ToJson(r));
            if (File.Exists(Описание(id))) File.Replace(temp, Описание(id), null);
            else File.Move(temp, Описание(id));
        }
        catch
        {
            if (File.Exists(temp)) File.Delete(temp);
            if (File.Exists(data)) File.Delete(data);
            throw;
        }
        finally { Object.DestroyImmediate(clip); Object.DestroyImmediate(ik); }
        if (old != null) УдалитьДанные(old);
    }

    static void УдалитьДанные(Запись r)
    {
        if (Верна(r) && File.Exists(Данные(r))) File.Delete(Данные(r));
    }

    public static void Удалить(string id)
    {
        var r = Прочитать(id);
        if (r == null) return;
        File.Delete(Описание(id));
        УдалитьДанные(r);
    }

    public static РедактированиеКлипа Восстановить(Запись r)
    {
        if (!Верна(r)) throw new ArgumentException();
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
