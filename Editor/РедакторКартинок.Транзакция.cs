#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public partial class РедакторКартинок
{
    // Точки отказа используются воспроизводимыми проверками в отдельном проекте Unity.
    internal static Action<string> ТочкаОтказаСохранения;
    internal static void ОтметитьСохранение(string этап) => ТочкаОтказаСохранения?.Invoke(этап);

    readonly Dictionary<Texture2D, string> версииТекстур = new();
    КадроваяАнимация проверяемаяАнимация;
    string версияАнимации;

    static string ПутьФайла(string path)
    {
        if (string.IsNullOrEmpty(path) || !path.Replace('\\', '/').StartsWith("Assets/", StringComparison.Ordinal))
            throw new IOException("Выберите путь внутри Assets.");
        string normalized = path.Replace('\\', '/');
        string root = Directory.GetParent(Application.dataPath).FullName;
        string full = Path.GetFullPath(Path.Combine(root, normalized));
        string assets = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(assets, StringComparison.OrdinalIgnoreCase) || normalized.Split('/').Any(p => p == ".." || p == ".") ||
            normalized.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Недопустимый путь ассета.");
        return "Assets/" + full.Substring(assets.Length).Replace('\\', '/');
    }

    static string ВерсияФайла(string path)
    {
        string physical = path;
        if (path != null && path.StartsWith("Packages/", StringComparison.Ordinal))
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path);
            if (package != null && path.StartsWith(package.assetPath + "/", StringComparison.Ordinal))
                physical = Path.Combine(package.resolvedPath, path.Substring(package.assetPath.Length + 1));
        }
        if (string.IsNullOrEmpty(physical) || !File.Exists(physical))
            throw new IOException("Ассет перемещён или удалён. Откройте его заново. " + path);
        return RunityImageFileTransaction.HashFile(physical) + "|" +
            (File.Exists(physical + ".meta") ? RunityImageFileTransaction.HashFile(physical + ".meta") : "");
    }

    static void ЗаписатьСсылку(BinaryWriter writer, Object obj)
    {
        if (obj == null) { writer.Write(""); return; }
        if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string guid, out long id))
            writer.Write(guid + ":" + id);
        else throw new IOException("Ссылка указывает на несохранённый объект.");
    }

    static (string path, long id) СсылкаНаАссет(Object obj)
    {
        if (obj == null) return (null, 0);
        if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string guid, out long id))
            throw new IOException("Ссылка указывает на несохранённый объект.");
        string path = AssetDatabase.GUIDToAssetPath(guid);
        if (string.IsNullOrEmpty(path)) throw new IOException("Источник ссылки удалён.");
        return (path, id);
    }

    static T НайтиПоСсылке<T>((string path, long id) link) where T : Object
    {
        if (string.IsNullOrEmpty(link.path)) return null;
        foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(link.path).OfType<T>())
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string _, out long id) && id == link.id) return obj;
        throw new IOException("Источник ссылки не найден. " + link.path);
    }

    static string ВерсияАнимации(КадроваяАнимация animation)
    {
        if (animation == null) throw new IOException("Анимация удалена. Откройте её заново.");
        string path = AssetDatabase.GetAssetPath(animation);
        using var buffer = new MemoryStream();
        using (var w = new BinaryWriter(buffer, Encoding.UTF8, true))
        {
            w.Write(path ?? ""); w.Write(ВерсияФайла(path)); ЗаписатьСсылку(w, animation);
            w.Write(animation.кадровВСекунду); w.Write(animation.повторять);
            var serialized = new SerializedObject(animation);
            w.Write(serialized.FindProperty("_пикселейНаЕдиницу").floatValue);
            var legacy = animation.данныеРедактирования;
            w.Write(legacy?.Length ?? 0);
            if (legacy != null) w.Write(legacy);
            var frames = animation.кадры;
            w.Write(frames.Count);
            foreach (var f in frames)
            {
                w.Write(f != null);
                if (f == null) continue;
                w.Write(f.идентификатор ?? ""); w.Write(f.длительность); w.Write(f.индивидуальнаяДлительность);
                ЗаписатьСсылку(w, f.спрайт); ЗаписатьСсылку(w, f.картинка);
            }
        }
        return Отпечаток(buffer.ToArray());
    }

    static string ВерсияТекстуры(Texture2D texture)
    {
        if (texture == null) throw new IOException("Источник удалён. Откройте ассет заново.");
        string path = AssetDatabase.GetAssetPath(texture);
        if (string.IsNullOrEmpty(path)) throw new IOException("Источник не сохранён в Assets.");
        using var buffer = new MemoryStream();
        using (var w = new BinaryWriter(buffer, Encoding.UTF8, true))
        {
            w.Write(path); w.Write(ВерсияФайла(path)); ЗаписатьСсылку(w, texture);
            var importer = AssetImporter.GetAtPath(path);
            if (importer != null) w.Write(Отпечаток(Encoding.UTF8.GetBytes(EditorJsonUtility.ToJson(importer))));
            else w.Write("");
            if (AssetDatabase.IsNativeAsset(texture))
            {
                w.Write(texture.width); w.Write(texture.height);
                w.Write(Отпечаток(БайтыПикселей(ПрочитатьНативную(texture))));
                var data = ДанныеНативной(texture, path)?.данные;
                w.Write(data?.Length ?? 0);
                if (data != null) w.Write(data);
            }
        }
        return Отпечаток(buffer.ToArray());
    }

    void ЗапомнитьВерсиюТекстуры(Texture2D texture)
    {
        if (texture != null && !версииТекстур.ContainsKey(texture))
            версииТекстур.Add(texture, ВерсияТекстуры(texture));
    }

    void СброситьВерсииСохранения()
    {
        версииТекстур.Clear(); проверяемаяАнимация = null; версияАнимации = null;
    }

    void ЗапомнитьВерсииСохранения()
    {
        СброситьВерсииСохранения(); проверяемаяАнимация = целевойАссет as КадроваяАнимация;
        версияАнимации = проверяемаяАнимация == null ? null : ВерсияАнимации(проверяемаяАнимация);
        ЗапомнитьВерсиюТекстуры(исходная);
        ЗапомнитьВерсиюТекстуры(целевойЧерновойАтлас);
        foreach (var texture in отпечаткиИсточников.Keys) ЗапомнитьВерсиюТекстуры(texture);
        foreach (var frame in кадрыПроекта) ЗапомнитьВерсиюТекстуры(ИсточникКадра(frame).texture);
    }

    void ПроверитьВерсииСохранения(КадроваяАнимация animation = null)
    {
        if (версияАнимации != null && (проверяемаяАнимация == null ||
            animation != null && animation != проверяемаяАнимация || ВерсияАнимации(проверяемаяАнимация) != версияАнимации))
            throw new IOException("Кадровая анимация изменилась вне редактора. Откройте её заново.");
        var active = new HashSet<Texture2D>();
        foreach (var frame in кадрыПроекта)
        {
            if (frame == null) continue;
            if (!ReferenceEquals(frame.спрайт, null) && frame.спрайт == null ||
                !ReferenceEquals(frame.картинка, null) && frame.картинка == null)
                throw new IOException("Источник кадра удалён. Откройте анимацию заново.");
            var source = ИсточникКадра(frame).texture;
            if (source != null) active.Add(source);
        }
        if (!ReferenceEquals(исходная, null) && исходная == null ||
            !ReferenceEquals(целевойЧерновойАтлас, null) && целевойЧерновойАтлас == null)
            throw new IOException("Исходное изображение удалено. Откройте его заново.");
        if (исходная != null) active.Add(исходная);
        if (целевойЧерновойАтлас != null) active.Add(целевойЧерновойАтлас);
        foreach (var pair in версииТекстур)
            if (active.Contains(pair.Key) && (pair.Key == null || ВерсияТекстуры(pair.Key) != pair.Value))
                throw new IOException("Изображение, его нарезка или слои изменились вне редактора. Откройте источник заново.");
    }

    internal static void ТранзакцияАссетов(IEnumerable<string> paths, Action action) =>
        ТранзакцияАссетов(paths, Array.Empty<string>(), action);

    internal static void ТранзакцияАссетов(IEnumerable<string> paths, IEnumerable<string> createdPaths, Action action) =>
        RunityImageFileTransaction.Run((paths ?? Array.Empty<string>()).Select(ПутьФайла),
            (createdPaths ?? Array.Empty<string>()).Select(ПутьФайла), action);

    internal static void ЗаписатьФайлТранзакции(string path, byte[] bytes) =>
        RunityImageFileTransaction.Write(ПутьФайла(path), bytes);

    internal static void ВыполнитьЗаписьТранзакции(string path, Action action, bool asset = false, bool meta = true) =>
        RunityImageFileTransaction.UnityWrite(ПутьФайла(path), action, asset, meta);

    internal static string ВосстановитьТранзакцииИзображений() => RunityImageFileTransaction.RecoverAll();

    static void ПроверитьПересечения(IReadOnlyList<Запись> updates)
    {
        for (int i = 0; i < updates.Count; i++)
            for (int j = 0; j < i; j++)
                if (updates[i].область.Overlaps(updates[j].область))
                    throw new IOException("Изменения затрагивают пересекающиеся области атласа. Сохраните их раздельно или создайте независимую копию.");
    }
}
#endif
