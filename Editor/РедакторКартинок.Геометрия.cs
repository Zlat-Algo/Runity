#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public partial class РедакторКартинок
{
    // Метаданные независимого кадра. Области исходного спрайта центрируются на холсте.
    sealed class ГеометрияЧерновика
    {
        public int ширина, высота;
        public Vector2 pivot;
        public Vector4 border;
        public float ppu, детализация;
        public List<Vector2[]> контур, физика;
        public string ошибка;
    }

    readonly Dictionary<string, ГеометрияЧерновика> геометрияЧерновиков = new();

    static ГеометрияЧерновика ПрочитатьГеометрию(КадрАнимации frame)
    {
        Sprite sprite = frame?.спрайт;
        if (sprite == null) return null;
        var result = new ГеометрияЧерновика { ширина = Mathf.RoundToInt(sprite.rect.width),
            высота = Mathf.RoundToInt(sprite.rect.height), ppu = sprite.pixelsPerUnit, border = sprite.border };
        if (result.ширина <= 0 || result.высота <= 0) { result.ошибка = "Некорректный размер спрайта."; return result; }
        result.pivot = new Vector2(sprite.pivot.x / result.ширина, sprite.pivot.y / result.высота);
        try
        {
            string path = AssetDatabase.GetAssetPath(sprite);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                throw new IOException("Исходный спрайт не поддерживает чтение геометрии.");
            var provider = ДанныеСрезов(importer);
            var rect = provider.GetSpriteRects().FirstOrDefault(r => r.rect == sprite.rect && r.name == sprite.name);
            if (rect == null) throw new IOException("Не найдены настройки исходного спрайта.");
            var bones = provider.GetDataProvider<ISpriteBoneDataProvider>()?.GetBones(rect.spriteID);
            var mesh = provider.GetDataProvider<ISpriteMeshDataProvider>()?.GetVertices(rect.spriteID);
            if (bones != null && bones.Count > 0 || mesh != null && mesh.Length > 0 || !string.IsNullOrEmpty(rect.customData))
                throw new IOException("Спрайт содержит пользовательскую сетку, кости или данные, которые нельзя безопасно перенести.");
            var outline = provider.GetDataProvider<ISpriteOutlineDataProvider>();
            var physics = provider.GetDataProvider<ISpritePhysicsOutlineDataProvider>();
            result.контур = outline?.GetOutlines(rect.spriteID);
            result.физика = physics?.GetOutlines(rect.spriteID);
            result.детализация = outline?.GetTessellationDetail(rect.spriteID) ?? -1f;
        }
        catch (Exception e) { result.ошибка = e.Message; }
        return result;
    }

    void ЗапомнитьГеометриюЧерновика(string id, КадрАнимации source)
    {
        string previous = ИдЧерновика(source);
        if (previous != null)
        {
            if (геометрияЧерновиков.TryGetValue(previous, out var saved)) геометрияЧерновиков[id] = saved;
            return;
        }
        var geometry = ПрочитатьГеометрию(source);
        if (geometry != null) геометрияЧерновиков[id] = geometry;
    }

    static SpriteRect СрезЧерновика(string name, RectInt area, ГеометрияЧерновика geometry)
    {
        var result = new SpriteRect { name = name, spriteID = GUID.Generate(),
            rect = new Rect(area.x, area.y, area.width, area.height),
            alignment = SpriteAlignment.Center, pivot = new Vector2(.5f, .5f) };
        if (geometry == null) return result;
        if (!string.IsNullOrEmpty(geometry.ошибка)) throw new IOException(geometry.ошибка);
        int dx = (area.width - geometry.ширина) / 2, dy = (area.height - geometry.высота) / 2;
        if (dx < 0 || dy < 0) throw new IOException("Холст меньше исходного спрайта.");
        result.alignment = SpriteAlignment.Custom;
        result.pivot = new Vector2((dx + geometry.pivot.x * geometry.ширина) / area.width,
            (dy + geometry.pivot.y * geometry.высота) / area.height);
        if (geometry.border != Vector4.zero)
            result.border = geometry.border + new Vector4(dx, dy, area.width - geometry.ширина - dx, area.height - geometry.высота - dy);
        return result;
    }

    static List<Vector2[]> СдвинутьКонтуры(List<Vector2[]> contours, ГеометрияЧерновика geometry, Rect rect)
    {
        int dx = ((int)rect.width - geometry.ширина) / 2, dy = ((int)rect.height - geometry.высота) / 2;
        var offset = new Vector2(dx + (geometry.ширина - rect.width) * .5f,
            dy + (geometry.высота - rect.height) * .5f);
        return contours.Select(c => c.Select(v => v + offset).ToArray()).ToList();
    }

    static void ПеренестиКонтуры(ISpriteEditorDataProvider provider, SpriteRect rect, ГеометрияЧерновика geometry)
    {
        if (geometry == null) return;
        if (geometry.контур != null && geometry.контур.Count > 0)
        {
            var outline = provider.GetDataProvider<ISpriteOutlineDataProvider>() ?? throw new IOException("Недоступен контур спрайта.");
            outline.SetOutlines(rect.spriteID, СдвинутьКонтуры(geometry.контур, geometry, rect.rect));
            if (geometry.детализация >= 0) outline.SetTessellationDetail(rect.spriteID, geometry.детализация);
        }
        if (geometry.физика != null && geometry.физика.Count > 0)
        {
            var physics = provider.GetDataProvider<ISpritePhysicsOutlineDataProvider>() ?? throw new IOException("Недоступен физический контур.");
            physics.SetOutlines(rect.spriteID, СдвинутьКонтуры(geometry.физика, geometry, rect.rect));
        }
    }
}
#endif
