#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public partial class РедакторКартинок
{
    // Кадры могут повторно ссылаться на один черновик до появления спрайта в Project.
    readonly Dictionary<string, string> черновикиКадров = new();
    Texture2D целевойЧерновойАтлас;
    string отпечатокЧерновогоАтласа;
    float пикселейНаЕдиницуЧерновика = 100f;
    bool черноваяАнимация;

    void СброситьЧерновики()
    {
        СброситьВерсииСохранения();
        черновикиКадров.Clear();
        геометрияЧерновиков.Clear();
        целевойЧерновойАтлас = null;
        отпечатокЧерновогоАтласа = null;
        пикселейНаЕдиницуЧерновика = 100f;
        черноваяАнимация = false;
    }

    string ИдЧерновика(КадрАнимации frame) =>
        frame != null && черновикиКадров.TryGetValue(frame.идентификатор, out string id) ? id : null;
    bool ЭтоЧерновик(КадрАнимации frame) => ИдЧерновика(frame) != null;

    bool МожноРедактироватьКадры => черноваяАнимация || целевойАссет is КадроваяАнимация ||
        (целевойАссет == null && исходная == null && string.IsNullOrEmpty(путьПроекта) && пиксели != null);

    static Texture2D ПодходящийАтлас(Texture2D texture)
    {
        if (texture == null) return null;
        string path = AssetDatabase.GetAssetPath(texture);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        return path.StartsWith("Assets/", StringComparison.Ordinal) && path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) &&
            importer != null && importer.spriteImportMode == SpriteImportMode.Multiple && AssetDatabase.IsOpenForEdit(texture)
            ? texture : null;
    }

    void НазначитьЧерновойАтлас(Texture2D atlas, float ppu)
    {
        целевойЧерновойАтлас = ПодходящийАтлас(atlas);
        пикселейНаЕдиницуЧерновика = КадрАнимации.ВернаяДлительность(ppu) ? ppu : 100f;
        if (целевойЧерновойАтлас != null)
        {
            string path = AssetDatabase.GetAssetPath(целевойЧерновойАтлас);
            отпечатокЧерновогоАтласа = ОтпечатокФайловогоАтласа(path);
            пикселейНаЕдиницуЧерновика = ((TextureImporter)AssetImporter.GetAtPath(path)).spritePixelsPerUnit;
        }
    }

    // Выбор источника происходит до создания кадра. Файлы появятся только при сохранении.
    void НачатьЧерновуюАнимацию(int width, int height, Texture2D atlas = null, float ppu = 100f)
    {
        if (!РазмерПроектаДопустим(width, height, 1, 1))
            throw new IOException("Недопустимый размер кадра.");
        if (atlas != null && ПодходящийАтлас(atlas) == null)
            throw new IOException("Для расширения выберите доступный для записи PNG с нарезкой на несколько спрайтов.");
        Новая(width, height);
        ПревратитьИзображениеВАнимацию(atlas, ppu);
    }

    // Сохраняет рисунок и слои текущего несохранённого изображения первым кадром.
    void ПревратитьИзображениеВАнимацию(Texture2D atlas = null, float ppu = 100f)
    {
        if (целевойАссет != null || исходная != null || !string.IsNullOrEmpty(путьПроекта))
            throw new InvalidOperationException("Для нового кадра откройте новое изображение.");
        if (atlas != null && ПодходящийАтлас(atlas) == null)
            throw new IOException("Для расширения выберите доступный для записи PNG с нарезкой на несколько спрайтов.");
        черноваяАнимация = true;
        НазначитьЧерновойАтлас(atlas, ppu);
        if (!ЭтоЧерновик(кадрыПроекта[кадр])) СоздатьЧерновик(кадрыПроекта[кадр]);
        панельОткрыта = true;
        изменено = true;
        ЗапомнитьВерсииСохранения();
    }

    void ПодготовитьЦельЧерновика()
    {
        if (целевойЧерновойАтлас != null) return;
        if (целевойАссет is КадроваяАнимация animation)
        {
            var frame = кадрыПроекта[кадр];
            НазначитьЧерновойАтлас(ИсточникКадра(frame).texture,
                frame?.спрайт != null ? frame.спрайт.pixelsPerUnit : animation.пикселейНаЕдиницу);
            if (целевойЧерновойАтлас != null) ЗапомнитьВерсиюТекстуры(целевойЧерновойАтлас);
        }
        else if (!черноваяАнимация)
        {
            черноваяАнимация = true;
            черновикиКадров[кадрыПроекта[кадр].идентификатор] = НовыйId();
            панельОткрыта = true;
            ЗапомнитьВерсииСохранения();
        }
    }

    string СоздатьЧерновик(КадрАнимации frame, КадрАнимации source = null)
    {
        string id = НовыйId();
        ЗапомнитьГеометриюЧерновика(id, source ?? frame);
        черновикиКадров[frame.идентификатор] = id;
        frame.спрайт = null; frame.картинка = null;
        return id;
    }

    void ДобавитьПустойЧерновик()
    {
        if (!МожноРедактироватьКадры || !МожноДобавить(слои.Count, кадрыПроекта.Count + 1)) return;
        ИзменитьСтруктуру(() =>
        {
            ПодготовитьЦельЧерновика();
            var frame = new КадрАнимации();
            СоздатьЧерновик(frame);
            кадр++;
            кадрыПроекта.Insert(кадр, frame);
            foreach (var layer in слои) layer.кадры.Insert(кадр, new Color32[ш * в]);
            панельОткрыта = true;
        });
    }

    // Отделяет текущий кадр от общего спрайта, включая пиксели за границей исходного среза.
    void СоздатьНезависимыйЧерновикКадра()
    {
        if (!МожноРедактироватьКадры) return;
        ИзменитьСтруктуру(() =>
        {
            ПодготовитьЦельЧерновика();
            var source = ИсточникКадра(кадрыПроекта[кадр]);
            foreach (var layer in слои) layer.кадры[кадр] = (Color32[])layer.кадры[кадр].Clone();
            СоздатьЧерновик(кадрыПроекта[кадр]);
            СохранитьГраницыИсходныхКадров(source, кадр);
        });
    }

    void ДобавитьНезависимуюКопиюКадра()
    {
        if (!МожноРедактироватьКадры || !МожноДобавить(слои.Count, кадрыПроекта.Count + 1)) return;
        ИзменитьСтруктуру(() =>
        {
            ПодготовитьЦельЧерновика();
            int previous = кадр++;
            var source = кадрыПроекта[previous];
            var key = ИсточникКадра(source);
            var frame = new КадрАнимации(НовыйId(), source.длительность);
            СоздатьЧерновик(frame, source);
            кадрыПроекта.Insert(кадр, frame);
            foreach (var layer in слои) layer.кадры.Insert(кадр, (Color32[])layer.кадры[previous].Clone());
            СохранитьГраницыИсходныхКадров(key, кадр);
            панельОткрыта = true;
        });
    }

    // Рисунок целиком остаётся в независимом черновике. У исходного спрайта допустимы
    // только пиксели его прямоугольника. Различающиеся внешние штрихи сохраняем отдельными черновиками.
    void СохранитьГраницыИсходныхКадров((Texture2D texture, RectInt area) source, int draft)
    {
        if (source.texture == null) return;
        bool fits = source.area.width <= ш && source.area.height <= в;
        if (!fits) return;
        var bounds = new RectInt((ш - source.area.width) / 2, (в - source.area.height) / 2,
            source.area.width, source.area.height);
        bool Outside(int x, int y) => x < bounds.xMin || x >= bounds.xMax || y < bounds.yMin || y >= bounds.yMax;
        bool HasOutside(int index)
        {
            foreach (var layer in слои)
                for (int y = 0; y < в; y++) for (int x = 0; x < ш; x++)
                {
                    if (!Outside(x, y)) continue;
                    var c = layer.кадры[index][y * ш + x];
                    if (c.r != 0 || c.g != 0 || c.b != 0 || c.a != 0) return true;
                }
            return false;
        }
        bool SameOutside(int a, int b)
        {
            foreach (var layer in слои)
                for (int y = 0; y < в; y++) for (int x = 0; x < ш; x++)
                    if (Outside(x, y) && !layer.кадры[a][y * ш + x].Equals(layer.кадры[b][y * ш + x])) return false;
            return true;
        }
        var separated = new List<int>();
        for (int i = 0; i < кадрыПроекта.Count; i++)
        {
            if (i == draft || ЭтоЧерновик(кадрыПроекта[i]) || ИсточникКадра(кадрыПроекта[i]) != source) continue;
            if (fits && !HasOutside(i)) continue;
            if (!SameOutside(i, draft))
            {
                // Старые кадры могут содержать разные штрихи за границами одного спрайта.
                // Сохраняем такие данные вместе с кадром вместо их удаления.
                int other = separated.FindIndex(j => слои.All(l => l.кадры[j].SequenceEqual(l.кадры[i])));
                var frame = кадрыПроекта[i];
                if (other < 0)
                {
                    foreach (var layer in слои) layer.кадры[i] = (Color32[])layer.кадры[i].Clone();
                    СоздатьЧерновик(frame); separated.Add(i);
                }
                else
                {
                    int same = separated[other];
                    frame.спрайт = null; frame.картинка = null;
                    СвязатьПовторЧерновика(кадрыПроекта[same], frame);
                    foreach (var layer in слои) layer.кадры[i] = layer.кадры[same];
                }
                continue;
            }
            foreach (var layer in слои)
            {
                var pixels = (Color32[])layer.кадры[i].Clone();
                for (int y = 0; y < в; y++) for (int x = 0; x < ш; x++)
                    if (Outside(x, y)) pixels[y * ш + x] = default;
                layer.кадры[i] = pixels;
            }
        }
    }

    bool ОдинаковоеИзображение(КадрАнимации a, КадрАнимации b)
    {
        string first = ИдЧерновика(a), second = ИдЧерновика(b);
        return first != null || second != null ? first != null && first == second : ОдинаковыйИсточник(a, b);
    }

    void СвязатьПовторЧерновика(КадрАнимации source, КадрАнимации copy)
    {
        string id = ИдЧерновика(source);
        if (id != null) черновикиКадров[copy.идентификатор] = id;
    }
}
#endif
