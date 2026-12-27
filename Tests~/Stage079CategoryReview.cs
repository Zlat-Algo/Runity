#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Video;
using Object = UnityEngine.Object;

public static class Stage079CategoryReview
{
    static readonly List<GameObject> objects = new();
    static GameObject Make(string name)
    {
        var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
        objects.Add(go);
        return go;
    }
    static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }
    static MethodInfo Method(Type type, string name)
    {
        for (; type != null; type = type.BaseType)
        {
            var result = type.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
            if (result != null) return result;
        }
        throw new Exception("Missing " + name);
    }
    public static void Run()
    {
        Check(Application.dataPath.Contains("/RunityTemp/"), "Use an isolated validation project");
        int exit = 0;
        try
        {
            var light = Make("Light").AddComponent<Свет>();
            light.тип = ТипСвета.Конус;
            light.уголКонуса = 45;
            Check(light.оригинал.type == LightType.Spot && Mathf.Approximately(light.оригинал.spotAngle, 45), "Light mode");
            var sprite = Make("Sprite").AddComponent<Спрайтер>();
            sprite.режим = РежимСпрайтера.Плитка;
            Check(sprite.режим == РежимСпрайтера.Плитка, "Sprite mode");
            var video = Make("Video").AddComponent<Видео>();
            video.ссылка = "file:///example.mp4";
            Check(video.оригинал.source == VideoSource.Url, "Video URL source");
            video.ролик = null;
            Check(video.оригинал.source == VideoSource.VideoClip, "Video clip source");
            Debug.Log("RUNITY_079_GRAPHICS_PASS");

            var circle = Make("Circle").AddComponent<КоллайдерКруг2D>();
            circle.радиус = 2;
            circle.смещение = new Vector2(1, 2);
            Check(Mathf.Approximately(((CircleCollider2D)circle.оригинал).radius, 2) &&
                ((CircleCollider2D)circle.оригинал).offset == new Vector2(1, 2), "2D shape");
            Debug.Log("RUNITY_079_PHYSICS_PASS");

            var first = Make("Projectile A").AddComponent<Снаряд>();
            var second = Make("Projectile B").AddComponent<Снаряд>();
            first.действиеПриПрепятствии = ДействиеСнарядаПриПрепятствии.Отскочить;
            second.действиеПриПрепятствии = ДействиеСнарядаПриПрепятствии.Уничтожиться;
            int old = second.отскоковДоУничтожения;
            var editor = UnityEditor.Editor.CreateEditor(new Object[] { first, second });
            try
            {
                Action change = () => Method(editor.GetType(), "ИзменитьИзИнспектора").Invoke(editor,
                    new object[] { "Scoped change", new Action<Снаряд>(x => x.отскоковДоУничтожения = 7) });
                Method(editor.GetType(), "ДляВыбранных").Invoke(editor, new object[] {
                    new Func<Снаряд, bool>(x => x.действиеПриПрепятствии == ДействиеСнарядаПриПрепятствии.Отскочить), change });
                Check((int)first.отскоковДоУничтожения == 7 && (int)second.отскоковДоУничтожения == old, "Scoped projectile");
            }
            finally { Object.DestroyImmediate(editor); }
            Debug.Log("RUNITY_079_COMBAT_PASS");

            var destroy = Make("Removal").AddComponent<Разрушитель>();
            Check(Mathf.Approximately(destroy.таймер, 1), "New removal delay");
            destroy.таймер = 0;
            string saved = EditorJsonUtility.ToJson(destroy);
            EditorJsonUtility.FromJsonOverwrite(saved, destroy);
            Check(Mathf.Approximately(destroy.таймер, 0), "Existing zero delay was changed");
            Debug.Log("RUNITY_079_OBJECTS_PASS");
        }
        catch (Exception e) { Debug.LogException(e); exit = 1; }
        finally
        {
            foreach (var go in objects) if (go != null) Object.DestroyImmediate(go);
            objects.Clear();
        }
        EditorApplication.Exit(exit);
    }
}
#endif
