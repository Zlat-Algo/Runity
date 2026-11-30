#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Нарезка одного длинного анимационного клипа на несколько: так бывает у моделей из интернета, где все анимации
/// записаны подряд в один клип. Стыки между анимациями находятся сами по резким скачкам позы, их можно поправить вручную
/// </summary>
public class НарезкаАнимации : EditorWindow
{
    /// <summary>
    /// Кусок будущей анимации: имя, первый и последний кадр, повторять ли по кругу
    /// </summary>
    [System.Serializable]
    public class Кусок
    {
        /// <summary>Как будет называться анимация</summary>
        public string имя;
        /// <summary>Первый кадр куска</summary>
        public int начало;
        /// <summary>Последний кадр куска</summary>
        public int конец;
        /// <summary>Повторять по кругу (ходьба, бег, стойка)</summary>
        public bool повторять;
    }

    AnimationClip клип;
    readonly List<Кусок> куски = new List<Кусок>();
    float[] движение;
    int кадров;
    Vector2 прокрутка;
    int частей = 4;

    [MenuItem("Runity/Редакторы/Нарезка анимации", false, 32)]
    static void Открыть() => GetWindow<НарезкаАнимации>("Нарезка анимации");

    [MenuItem("Assets/Runity/Редакторы/Нарезать анимацию", false, 202)]
    static void ОткрытьДляВыбранного()
    {
        НарезкаАнимации окно = GetWindow<НарезкаАнимации>("Нарезка анимации");
        окно.Загрузить(Клипы(Selection.activeObject).OrderByDescending(к => к.length).FirstOrDefault());
    }

    [MenuItem("Assets/Runity/Редакторы/Нарезать анимацию", true)]
    static bool МожноНарезать() => Клипы(Selection.activeObject).Any();

    static IEnumerable<AnimationClip> Клипы(Object выбранное)
    {
        if (выбранное is AnimationClip один) return new[] { один };
        string путь = выбранное != null ? AssetDatabase.GetAssetPath(выбранное) : null;
        if (string.IsNullOrEmpty(путь)) return Enumerable.Empty<AnimationClip>();
        return AssetDatabase.LoadAllAssetsAtPath(путь).OfType<AnimationClip>().Where(к => !к.name.StartsWith("__preview__"));
    }

    /// <summary>
    /// Открывает клип для нарезки и сразу ищет в нём стыки
    /// </summary>
    public void Загрузить(AnimationClip новый)
    {
        клип = новый;
        куски.Clear();
        движение = null;
        if (клип == null) return;
        движение = ПосчитатьДвижение(клип, out кадров);
        foreach (Кусок кусок in НайтиСтыки(клип)) куски.Add(кусок);
    }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Бывает, что все анимации модели записаны подряд в один клип. Здесь его можно разрезать: стыки между анимациями находятся сами по резким скачкам позы. Нажмите на график, чтобы добавить разрез", MessageType.None);
        AnimationClip выбранный = (AnimationClip)EditorGUILayout.ObjectField("Клип", клип, typeof(AnimationClip), false);
        if (выбранный != клип) Загрузить(выбранный);
        if (клип == null) return;

        EditorGUILayout.LabelField($"Длина {клип.length:0.##} с, {кадров} кадров, {клип.frameRate:0} кадров в секунду");
        НарисоватьГрафик();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(new GUIContent("Найти стыки", "Разрезать там, где поза резко меняется: обычно это начало новой анимации"))) { куски.Clear(); куски.AddRange(НайтиСтыки(клип)); }
        частей = Mathf.Max(1, EditorGUILayout.IntField(частей, GUILayout.Width(40)));
        if (GUILayout.Button(new GUIContent("Поровну", "Разрезать на равные части"))) { куски.Clear(); куски.AddRange(Поровну(частей)); }
        EditorGUILayout.EndHorizontal();

        прокрутка = EditorGUILayout.BeginScrollView(прокрутка);
        for (int i = 0; i < куски.Count; i++)
        {
            Кусок кусок = куски[i];
            EditorGUILayout.BeginHorizontal();
            кусок.имя = EditorGUILayout.TextField(кусок.имя);
            кусок.начало = Mathf.Clamp(EditorGUILayout.IntField(кусок.начало, GUILayout.Width(50)), 0, кадров - 1);
            кусок.конец = Mathf.Clamp(EditorGUILayout.IntField(кусок.конец, GUILayout.Width(50)), кусок.начало, кадров - 1);
            кусок.повторять = GUILayout.Toggle(кусок.повторять, new GUIContent("По кругу", "Повторять анимацию снова и снова: для ходьбы, бега, стойки"), GUILayout.Width(75));
            if (GUILayout.Button("×", GUILayout.Width(22))) { куски.RemoveAt(i); i--; }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();

        GUI.enabled = куски.Count > 0;
        if (GUILayout.Button(new GUIContent("Нарезать", "Модель (fbx и подобные) получит отдельные анимации в своих настройках, остальные клипы - отдельные файлы .anim рядом")))
        {
            string итог = Нарезать(клип, куски);
            ShowNotification(new GUIContent(итог));
        }
        GUI.enabled = true;
    }

    void НарисоватьГрафик()
    {
        Rect место = GUILayoutUtility.GetRect(100, 80, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(место, new Color(0.16f, 0.16f, 0.16f));
        if (движение == null || движение.Length == 0) return;
        float наибольшее = Mathf.Max(0.0001f, движение.Max());
        float шаг = место.width / движение.Length;
        for (int i = 0; i < движение.Length; i++)
        {
            float высота = движение[i] / наибольшее * (место.height - 4);
            EditorGUI.DrawRect(new Rect(место.x + i * шаг, место.yMax - высота - 2, Mathf.Max(1, шаг), высота), new Color(0.35f, 0.7f, 1f));
        }
        Color[] цвета = { new Color(1, 0.6f, 0.2f, 0.25f), new Color(0.4f, 1, 0.4f, 0.25f) };
        for (int i = 0; i < куски.Count; i++)
        {
            Rect кусок = new Rect(место.x + куски[i].начало * шаг, место.y, Mathf.Max(1, (куски[i].конец - куски[i].начало + 1) * шаг), место.height);
            EditorGUI.DrawRect(кусок, цвета[i % 2]);
            GUI.Label(new Rect(кусок.x + 2, место.y + 2, кусок.width, 16), куски[i].имя, EditorStyles.miniLabel);
        }
        // Щелчок по графику разрезает кусок в этом кадре
        if (Event.current.type == EventType.MouseDown && место.Contains(Event.current.mousePosition))
        {
            int кадр = Mathf.Clamp(Mathf.RoundToInt((Event.current.mousePosition.x - место.x) / шаг), 1, кадров - 1);
            Кусок где = куски.FirstOrDefault(к => к.начало < кадр && к.конец >= кадр);
            if (где != null)
            {
                куски.Insert(куски.IndexOf(где) + 1, new Кусок { имя = где.имя + " 2", начало = кадр, конец = где.конец, повторять = где.повторять });
                где.конец = кадр - 1;
            }
            Event.current.Use();
            Repaint();
        }
    }

    /// <summary>
    /// Сколько всё движется между соседними кадрами: сумма изменений всех кривых
    /// </summary>
    public static float[] ПосчитатьДвижение(AnimationClip клип, out int кадров)
    {
        кадров = Mathf.Max(1, Mathf.RoundToInt(клип.length * клип.frameRate) + 1);
        float[] движение = new float[кадров];
        foreach (EditorCurveBinding связь in AnimationUtility.GetCurveBindings(клип))
        {
            AnimationCurve кривая = AnimationUtility.GetEditorCurve(клип, связь);
            if (кривая == null) continue;
            // Положение в метрах и мышцы человека меняются по-разному: делим на размах кривой, чтобы все весили одинаково
            float размах = 0.0001f;
            if (кривая.length > 0) размах = Mathf.Max(размах, кривая.keys.Max(к => к.value) - кривая.keys.Min(к => к.value));
            float прошлое = кривая.Evaluate(0);
            for (int i = 1; i < кадров; i++)
            {
                float сейчас = кривая.Evaluate(i / клип.frameRate);
                движение[i] += Mathf.Abs(сейчас - прошлое) / размах;
                прошлое = сейчас;
            }
        }
        return движение;
    }

    /// <summary>
    /// Делит клип по стыкам - кадрам, где поза скачет гораздо сильнее обычного: так склеены разные анимации
    /// </summary>
    public static List<Кусок> НайтиСтыки(AnimationClip клип)
    {
        float[] движение = ПосчитатьДвижение(клип, out int кадров);
        List<int> разрезы = new List<int>();
        if (кадров > 3)
        {
            float[] отсортированное = движение.Skip(1).OrderBy(з => з).ToArray();
            float обычное = отсортированное[отсортированное.Length / 2];
            float порог = Mathf.Max(обычное * 8, отсортированное[(int)(отсортированное.Length * 0.9f)] * 3);
            int наименьшийКусок = Mathf.Max(5, Mathf.RoundToInt(клип.frameRate * 0.3f));
            for (int i = 1; i < кадров; i++)
            {
                if (движение[i] <= порог || движение[i] <= 0) continue;
                if (i - (разрезы.Count > 0 ? разрезы[разрезы.Count - 1] : 0) < наименьшийКусок || кадров - i < наименьшийКусок) continue;
                разрезы.Add(i);
            }
        }
        List<Кусок> куски = new List<Кусок>();
        int начало = 0;
        foreach (int разрез in разрезы.Append(кадров))
        {
            куски.Add(new Кусок { имя = $"{клип.name} {куски.Count + 1}", начало = начало, конец = разрез - 1, повторять = клип.isLooping });
            начало = разрез;
        }
        return куски;
    }

    List<Кусок> Поровну(int сколько)
    {
        List<Кусок> куски = new List<Кусок>();
        for (int i = 0; i < сколько; i++)
            куски.Add(new Кусок { имя = $"{клип.name} {i + 1}", начало = кадров * i / сколько, конец = кадров * (i + 1) / сколько - 1, повторять = клип.isLooping });
        return куски;
    }

    /// <summary>
    /// Режет клип на куски. Анимации модели (fbx и подобных) делятся в её настройках импорта, остальные клипы сохраняются в новые файлы .anim. Даёт, что получилось
    /// </summary>
    public static string Нарезать(AnimationClip клип, IList<Кусок> куски)
    {
        string путь = AssetDatabase.GetAssetPath(клип);
        if (AssetImporter.GetAtPath(путь) is ModelImporter импорт)
        {
            ModelImporterClipAnimation образец = (импорт.clipAnimations.Length > 0 ? импорт.clipAnimations : импорт.defaultClipAnimations).FirstOrDefault(к => к.name == клип.name)
                ?? импорт.defaultClipAnimations.FirstOrDefault();
            if (образец == null) return "В модели нет анимаций";
            float начало = образец.firstFrame;
            List<ModelImporterClipAnimation> новые = (импорт.clipAnimations.Length > 0 ? импорт.clipAnimations : импорт.defaultClipAnimations).Where(к => к.name != клип.name).ToList();
            foreach (Кусок кусок in куски)
            {
                ModelImporterClipAnimation новый = new ModelImporterClipAnimation
                {
                    name = кусок.имя, takeName = образец.takeName, firstFrame = начало + кусок.начало, lastFrame = начало + кусок.конец,
                    loopTime = кусок.повторять, keepOriginalOrientation = образец.keepOriginalOrientation, keepOriginalPositionY = образец.keepOriginalPositionY,
                    keepOriginalPositionXZ = образец.keepOriginalPositionXZ, lockRootRotation = образец.lockRootRotation, lockRootHeightY = образец.lockRootHeightY,
                    lockRootPositionXZ = образец.lockRootPositionXZ, heightFromFeet = образец.heightFromFeet, maskType = образец.maskType, maskSource = образец.maskSource,
                };
                новые.Add(новый);
            }
            импорт.clipAnimations = новые.ToArray();
            импорт.SaveAndReimport();
            return $"В модели теперь {куски.Count} новых анимаций";
        }

        string папка = Path.GetDirectoryName(путь).Replace('\\', '/');
        var связи = AnimationUtility.GetCurveBindings(клип);
        var ссылки = AnimationUtility.GetObjectReferenceCurveBindings(клип);
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (Кусок кусок in куски)
            {
                float с = кусок.начало / клип.frameRate, по = кусок.конец / клип.frameRate;
                AnimationClip новый = new AnimationClip { frameRate = клип.frameRate, name = кусок.имя };
                foreach (EditorCurveBinding связь in связи)
                {
                    AnimationCurve кривая = AnimationUtility.GetEditorCurve(клип, связь);
                    List<Keyframe> ключи = new List<Keyframe> { new Keyframe(0, кривая.Evaluate(с)) };
                    foreach (Keyframe ключ in кривая.keys)
                        if (ключ.time > с + 0.0001f && ключ.time < по - 0.0001f) { Keyframe копия = ключ; копия.time -= с; ключи.Add(копия); }
                    ключи.Add(new Keyframe(по - с, кривая.Evaluate(по)));
                    AnimationUtility.SetEditorCurve(новый, связь, new AnimationCurve(ключи.ToArray()));
                }
                foreach (EditorCurveBinding связь in ссылки)
                {
                    ObjectReferenceKeyframe[] кадры = AnimationUtility.GetObjectReferenceCurve(клип, связь)
                        .Where(к => к.time >= с - 0.0001f && к.time <= по + 0.0001f).Select(к => new ObjectReferenceKeyframe { time = к.time - с, value = к.value }).ToArray();
                    if (кадры.Length > 0) AnimationUtility.SetObjectReferenceCurve(новый, связь, кадры);
                }
                AnimationClipSettings настройки = AnimationUtility.GetAnimationClipSettings(клип);
                настройки.loopTime = кусок.повторять;
                настройки.startTime = 0;
                настройки.stopTime = по - с;
                AnimationUtility.SetAnimationClipSettings(новый, настройки);
                string имя = string.Join("_", кусок.имя.Split(Path.GetInvalidFileNameChars()));
                AssetDatabase.CreateAsset(новый, AssetDatabase.GenerateUniqueAssetPath($"{папка}/{имя}.anim"));
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.SaveAssets();
        return $"Рядом с клипом появилось {куски.Count} анимаций";
    }
}
#endif
