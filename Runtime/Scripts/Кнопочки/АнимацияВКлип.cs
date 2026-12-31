#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Превращает Кадровую анимацию в обычный анимационный клип Unity, чтобы использовать её в Animator Controller и Timeline
/// </summary>
public static class АнимацияВКлип
{
    [MenuItem("Assets/Runity/Анимация/Экспорт в клип Unity…", false, -1436)]
    static void Экспорт()
    {
        int назначение = EditorUtility.DisplayDialogComplex("Экспорт в клип Unity",
            "Обычный AnimationClip нужен для Unity Animator и Timeline. Кадровая анимация Runity работает самостоятельно. Выберите компонент, спрайт которого будет менять клип.",
            "Объект сцены", "Отмена", "Интерфейс");
        if (назначение == 0) ПревратитьВыбранные(typeof(SpriteRenderer));
        else if (назначение == 2) ПревратитьВыбранные(typeof(Image));
    }

    [MenuItem("Assets/Runity/Анимация/Экспорт в клип Unity…", true)]
    static bool ВыбранаАнимация() => Selection.activeObject is КадроваяАнимация;

    static void ПревратитьВыбранные(System.Type дляЧего)
    {
        AnimationClip последний = null;
        foreach (Object объект in Selection.objects)
        {
            if (объект is КадроваяАнимация анимация) последний = Превратить(анимация, дляЧего);
        }
        if (последний != null)
        {
            Selection.activeObject = последний;
            EditorGUIUtility.PingObject(последний);
        }
    }

    /// <summary>
    /// Создаёт рядом с Кадровой анимацией файл .anim с теми же кадрами и скоростью
    /// </summary>
    public static AnimationClip Превратить(КадроваяАнимация анимация, System.Type дляЧего)
    {
        List<Sprite> кадры = Кадры(анимация);
        if (кадры.Count == 0)
        {
            EditorUtility.DisplayDialog("Runity", "В этой анимации нет кадров", "Понятно");
            return null;
        }

        AnimationClip клип = new AnimationClip { frameRate = анимация.кадровВСекунду };
        EditorCurveBinding привязка = EditorCurveBinding.PPtrCurve("", дляЧего, "m_Sprite");

        ObjectReferenceKeyframe[] ключи = new ObjectReferenceKeyframe[кадры.Count + 1];
        float время = 0;
        for (int i = 0; i < кадры.Count; i++)
        {
            ключи[i] = new ObjectReferenceKeyframe { time = время, value = кадры[i] };
            время += анимация.ДлительностьКадра(i);
        }
        // Последний кадр должен показываться столько же, сколько остальные
        ключи[кадры.Count] = new ObjectReferenceKeyframe { time = время, value = кадры[кадры.Count - 1] };

        AnimationUtility.SetObjectReferenceCurve(клип, привязка, ключи);

        AnimationClipSettings настройки = AnimationUtility.GetAnimationClipSettings(клип);
        настройки.loopTime = анимация.повторять;
        AnimationUtility.SetAnimationClipSettings(клип, настройки);

        string путь = AssetDatabase.GetAssetPath(анимация);
        string суффикс = дляЧего == typeof(Image) ? " (интерфейс)" : "";
        string путьКлипа = AssetDatabase.GenerateUniqueAssetPath($"{Path.GetDirectoryName(путь)}/{анимация.name}{суффикс}.anim".Replace("\\", "/"));
        AssetDatabase.CreateAsset(клип, путьКлипа);
        AssetDatabase.SaveAssets();
        return клип;
    }

    // Кадры-картинки становятся спрайтами, потому что анимационный клип умеет менять только спрайты
    static List<Sprite> Кадры(КадроваяАнимация анимация)
    {
        List<Sprite> кадры = new List<Sprite>();
        Dictionary<Texture2D, Sprite> созданные = new Dictionary<Texture2D, Sprite>();
        foreach (КадрАнимации кадр in анимация.кадры)
        {
            if (кадр?.спрайт != null) { кадры.Add(кадр.спрайт); continue; }
            Texture2D картинка = кадр?.картинка;
            if (картинка == null) { кадры.Add(null); continue; }
            if (созданные.TryGetValue(картинка, out Sprite готовый)) { кадры.Add(готовый); continue; }

            string путь = AssetDatabase.GetAssetPath(картинка);
            if (string.IsNullOrEmpty(путь)) { кадры.Add(null); continue; }
            Sprite спрайт = AssetDatabase.LoadAssetAtPath<Sprite>(путь);
            // Отдельный ассет сохраняет исходные настройки импорта и ссылки на картинку.
            if (спрайт == null || спрайт.texture != картинка ||
                спрайт.rect != new Rect(0, 0, картинка.width, картинка.height) ||
                спрайт.pivot != new Vector2(картинка.width * 0.5f, картинка.height * 0.5f) ||
                !Mathf.Approximately(спрайт.pixelsPerUnit, анимация.пикселейНаЕдиницу))
            {
                спрайт = Sprite.Create(картинка, new Rect(0, 0, картинка.width, картинка.height),
                    new Vector2(0.5f, 0.5f), анимация.пикселейНаЕдиницу);
                string файл = AssetDatabase.GenerateUniqueAssetPath(Path.ChangeExtension(путь, null) + " (спрайт).asset");
                AssetDatabase.CreateAsset(спрайт, файл);
            }
            созданные[картинка] = спрайт;
            кадры.Add(спрайт);
        }
        return кадры;
    }
}
#endif
