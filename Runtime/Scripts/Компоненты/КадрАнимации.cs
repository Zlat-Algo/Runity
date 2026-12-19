using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Один кадр. Один спрайт может использоваться в нескольких кадрах.</summary>
[Serializable]
public sealed class КадрАнимации
{
    [SerializeField] string _идентификатор;
    [SerializeField, Min(0.000001f)] float _длительность = .1f;
    [SerializeField] Sprite _спрайт;
    [SerializeField] Texture2D _картинка;

    public string идентификатор => _идентификатор;
    public float длительность { get => _длительность; set => _длительность = value; }
    public Sprite спрайт { get => _спрайт; set => _спрайт = value; }
    public Texture2D картинка { get => _картинка; set => _картинка = value; }

    public КадрАнимации() : this(Guid.NewGuid().ToString("N"), .1f) { }
    public КадрАнимации(string id, float seconds, Sprite sprite = null, Texture2D texture = null)
    {
        _идентификатор = id; _длительность = seconds; _спрайт = sprite; _картинка = texture;
    }
    public КадрАнимации Копия() => new КадрАнимации(идентификатор, длительность, спрайт, картинка);
    public static bool ВернаяДлительность(float value) => value > 0 && !float.IsNaN(value) && !float.IsInfinity(value);
    public static bool ВерныйId(string id) => Guid.TryParseExact(id, "N", out _);
}

// Совместимые списки обращаются к кадрам напрямую.
public sealed class СписокСвойствКадров<T> : IList<T>
{
    readonly Func<List<КадрАнимации>> frames;
    readonly Func<КадрАнимации, T> read;
    readonly Action<КадрАнимации, T> write;
    readonly Func<T, КадрАнимации> create;
    readonly Func<КадрАнимации, bool> include;
    readonly bool timing;
    int next;
    public СписокСвойствКадров(Func<List<КадрАнимации>> frames, Func<КадрАнимации, T> read,
        Action<КадрАнимации, T> write, Func<T, КадрАнимации> create, bool timing = false,
        Func<КадрАнимации, bool> include = null)
    { this.frames = frames; this.read = read; this.write = write; this.create = create; this.timing = timing; this.include = include; }
    List<КадрАнимации> Items => include == null ? frames() : frames().Where(include).ToList();
    public int Count => Items.Count;
    public bool IsReadOnly => false;
    public T this[int index] { get => read(Items[index]); set => write(Items[index], value); }
    public void Add(T item)
    {
        if (timing && next < Count) { write(frames()[next++], item); return; }
        frames().Add(create(item)); if (timing) next++;
    }
    public void AddRange(IEnumerable<T> items) { foreach (T item in items) Add(item); }
    public void Clear()
    {
        next = 0;
        if (timing) foreach (var frame in frames()) write(frame, default);
        else if (include == null) frames().Clear();
        else frames().RemoveAll(f => include(f));
    }
    public int IndexOf(T item)
    {
        var items = Items;
        for (int i = 0; i < items.Count; i++) if (EqualityComparer<T>.Default.Equals(read(items[i]), item)) return i;
        return -1;
    }
    public bool Contains(T item) => IndexOf(item) >= 0;
    public void CopyTo(T[] array, int index) { foreach (T item in this) array[index++] = item; }
    public void Insert(int index, T item)
    { if (timing) throw new NotSupportedException("Добавьте кадр в список кадров."); int pos = index == Count ? frames().Count : frames().IndexOf(Items[index]); frames().Insert(pos, create(item)); }
    public void RemoveAt(int index)
    { if (timing) throw new NotSupportedException("Удалите кадр из списка кадров."); frames().Remove(Items[index]); }
    public bool Remove(T item) { int i = IndexOf(item); if (i < 0) return false; RemoveAt(i); return true; }
    public IEnumerator<T> GetEnumerator() { foreach (var frame in Items) yield return read(frame); }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
