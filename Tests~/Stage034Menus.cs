#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Запускать в проверочном проекте внутри RunityTemp.
public static class Stage034Menus
{
    const string Folder = "Assets/__RunityStage034Menus";
    const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;

    static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception("Stage034: " + message);
    }

    static object Call(Type type, string name, params object[] args) =>
        type.GetMethod(name, Static).Invoke(null, args);

    static string[] Menus(Type type) => type.GetMethods(Static)
        .SelectMany(m => m.GetCustomAttributesData())
        .Where(a => a.AttributeType == typeof(MenuItem) && a.ConstructorArguments.Count > 0)
        .Select(a => (string)a.ConstructorArguments[0].Value).Distinct().ToArray();

    public static void Run()
    {
        checks = 0;
        Check(Application.isBatchMode && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"), "нужен проверочный проект");
        Check(!Directory.Exists(Folder) && AssetDatabase.LoadMainAssetAtPath(Folder) == null, "папка занята");

        Type policy = typeof(КадроваяАнимация).Assembly.GetType("ПолитикаИнспектора", true);
        var caption = (GUIContent)Call(policy, "Подпись", typeof(Персонаж), "гравитация", "Гравитация", null);
        Check(caption.text == "Гравитация" && caption.tooltip.Contains("метрах в секунду"), "единица в подсказке");
        Check((string)Call(policy, "ПунктМеню", "A/B\nC") == "A∕B C", "пользовательский слеш не создаёт категорию");
        var settings = typeof(КадроваяАнимация).Assembly.GetType("ОписаниеНастроек", true);
        var unityCaption = (ITuple)Call(settings, "Найти", "ParticleSystem", "Length In Sec");
        Check((string)unityCaption[0] == "Длительность" && ((string)unityCaption[1]).Contains("секунд"), "настройки Unity");
        var clips = Menus(typeof(АнимацияВКлип));
        Check(clips.Contains("Assets/Runity/Анимация/Экспорт в клип Unity…") &&
            !clips.Contains("Assets/Runity/Анимация/Создать клип") &&
            !clips.Contains("Assets/Runity/Анимация/Создать клип интерфейса"), "единый экспорт");
        var audio = Menus(typeof(ОбрезкаЗвука));
        Check(audio.Contains("Assets/Runity/Звук/Редактировать звук") && audio.Contains("Runity/Редакторы/Редактор звука") &&
            !audio.Contains("Assets/Runity/Звук/Обрезать") && !audio.Contains("Assets/Runity/Звук/Открыть редактор звука"), "единый редактор звука");

        bool created = false;
        try
        {
            AssetDatabase.CreateFolder("Assets", "__RunityStage034Menus");
            created = true;
            var image = new Texture2D(4, 4);
            image.SetPixels(Enumerable.Repeat(Color.red, 16).ToArray());
            image.Apply();
            string path = Folder + "/Sprite.png";
            File.WriteAllBytes(path, image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            Check(sprite != null, "импорт спрайта");
            var animation = ScriptableObject.CreateInstance<КадроваяАнимация>();
            animation.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), .25f, sprite));
            animation.кадры.Add(new КадрАнимации(Guid.NewGuid().ToString("N"), .5f, sprite));
            animation.повторять = false;
            AssetDatabase.CreateAsset(animation, Folder + "/Frames.asset");
            foreach (Type target in new[] { typeof(SpriteRenderer), typeof(Image) })
            {
                var clip = АнимацияВКлип.Превратить(animation, target);
                Check(clip != null && AssetDatabase.Contains(clip), "создание клипа");
                var binding = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single();
                var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                Check(binding.type == target && keys.Length == 3 && keys.All(k => k.value == sprite), "привязка спрайта");
                Check(Mathf.Approximately(keys[1].time, .25f) && Mathf.Approximately(keys[2].time, .75f), "длительности");
                Check(!AnimationUtility.GetAnimationClipSettings(clip).loopTime, "повторение");
            }
        }
        finally
        {
            if (created) AssetDatabase.DeleteAsset(Folder);
        }
        Debug.Log("PASS Stage034 menus: " + checks);
    }
}
#endif
