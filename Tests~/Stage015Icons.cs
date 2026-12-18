#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Запуск в проверочном проекте с графическим устройством через -executeMethod Stage015Icons.Run.
public static class Stage015Icons
{
    public static void Run()
    {
        if (!Application.isBatchMode || !Application.dataPath.Contains("Runity-1131-Verification-"))
            throw new InvalidOperationException("Нужен проверочный проект Runity.");
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            Debug.LogError("Для проверки иконок требуется графическое устройство.");
            EditorApplication.Exit(1);
            return;
        }

        var scripts = AssetDatabase.FindAssets("t:MonoScript", new[]
        {
            "Packages/com.zlatalgo.runity/Runtime/Scripts/Компоненты",
            "Packages/com.zlatalgo.runity/Runtime/Scripts/Сеть"
        }).Select(AssetDatabase.GUIDToAssetPath)
          .Select(AssetDatabase.LoadAssetAtPath<MonoScript>)
          .Where(s => s != null && s.GetClass() != null &&
              typeof(RunityComponent).IsAssignableFrom(s.GetClass()) && !s.GetClass().IsAbstract)
          .OrderBy(s => s.GetClass().Name).ToArray();

        const int размер = 32, столбцов = 16;
        int строк = (scripts.Length + столбцов - 1) / столбцов;
        if (строк == 0) throw new InvalidOperationException("Скрипты компонентов не найдены.");
        var лист = new Texture2D(размер * столбцов, размер * строк, TextureFormat.RGBA32, false);
        var часть = new Texture2D(размер, размер, TextureFormat.RGBA32, false);
        var буфер = RenderTexture.GetTemporary(размер, размер, 0, RenderTextureFormat.ARGB32);
        var прежний = RenderTexture.active;
        var отчёт = new StringBuilder();
        int пустых = 0;
        try
        {
            лист.SetPixels32(Enumerable.Repeat(new Color32(52, 52, 52, 255), лист.width * лист.height).ToArray());
            for (int i = 0; i < scripts.Length; i++)
            {
                Texture icon = EditorGUIUtility.GetIconForObject(scripts[i]);
                if (icon == null) { пустых++; continue; }
                Graphics.Blit(icon, буфер);
                RenderTexture.active = буфер;
                часть.ReadPixels(new Rect(0, 0, размер, размер), 0, 0);
                Color32[] pixels = часть.GetPixels32();
                int видимых = 0;
                int x = i % столбцов * размер, y = (строк - 1 - i / столбцов) * размер;
                for (int n = 0; n < pixels.Length; n++)
                {
                    Color32 c = pixels[n];
                    if (c.a > 32) видимых++;
                    float a = c.a / 255f;
                    pixels[n] = new Color32((byte)(c.r * a + 52 * (1 - a)),
                        (byte)(c.g * a + 52 * (1 - a)), (byte)(c.b * a + 52 * (1 - a)), 255);
                }
                if (видимых == 0) пустых++;
                лист.SetPixels32(x, y, размер, размер, pixels);
                отчёт.AppendLine($"{i / столбцов + 1},{i % столбцов + 1} {scripts[i].GetClass().Name}: {icon.name}, {видимых}");
            }
            лист.Apply();
            string папка = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            File.WriteAllBytes(Path.Combine(папка, "stage015-icons.png"), лист.EncodeToPNG());
            File.WriteAllText(Path.Combine(папка, "stage015-icons.txt"), отчёт.ToString());
            Debug.Log($"Иконки Unity: {scripts.Length}, пустых: {пустых}");
            EditorApplication.Exit(пустых == 0 ? 0 : 1);
        }
        finally
        {
            RenderTexture.active = прежний;
            RenderTexture.ReleaseTemporary(буфер);
            UnityEngine.Object.DestroyImmediate(лист);
            UnityEngine.Object.DestroyImmediate(часть);
        }
    }
}
#endif
