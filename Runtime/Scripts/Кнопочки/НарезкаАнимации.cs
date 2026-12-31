#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;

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

    // Превью: модель в отдельной маленькой сцене, на которой проигрывается клип
    GameObject модель;
    PreviewRenderUtility превью;
    GameObject экземпляр;
    UnityEngine.Playables.PlayableGraph граф;
    float кадрСейчас;
    int выбранный = -1;
    bool играет;
    double прошлоеВремя;
    Vector2 поворотКамеры = new Vector2(150, 15);
    float приближение = 1;

    [MenuItem("Runity/Редакторы/Нарезка анимации", false, 206)]
    static void Открыть() => GetWindow<НарезкаАнимации>("Нарезка анимации");

    [MenuItem("Assets/Runity/Анимация/Нарезать анимацию", false, -1437)]
    static void ОткрытьДляВыбранного() => ДействияRunity.ВыбратьЦель(
        о => Клипы(о).Any(), ОткрытьВыбранныеКлипы, Открыть);

    static void ОткрытьВыбранныеКлипы(Object объект)
    {
        AnimationClip[] клипы = Клипы(объект).OrderBy(к => к.name).ToArray();
        void ОткрытьКлип(AnimationClip клип) => GetWindow<НарезкаАнимации>("Нарезка анимации").Загрузить(клип);
        if (клипы.Length == 1) { ОткрытьКлип(клипы[0]); return; }
        if (клипы.Length == 0) return;
        var меню = new GenericMenu();
        foreach (AnimationClip клип in клипы)
        {
            AnimationClip цель = клип;
            меню.AddItem(new GUIContent(цель.name.Replace("/", " ∕ ")), false, () => ОткрытьКлип(цель));
        }
        меню.ShowAsContext();
    }

    [MenuItem("Assets/Runity/Анимация/Нарезать анимацию", true)]
    static bool МожноНарезать() => Selection.objects.Length == 0 || Selection.objects.Any(
        о => AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(о)) || Клипы(о).Any());

    static IEnumerable<AnimationClip> Клипы(Object выбранное)
    {
        if (выбранное is AnimationClip один) return new[] { один };
        string путь = выбранное != null ? AssetDatabase.GetAssetPath(выбранное) : null;
        if (string.IsNullOrEmpty(путь) || AssetDatabase.IsValidFolder(путь))
            return Enumerable.Empty<AnimationClip>();
        return AssetDatabase.LoadAllAssetsAtPath(путь).OfType<AnimationClip>().Where(к => !к.name.StartsWith("__preview__"));
    }

    /// <summary>
    /// Открывает клип для нарезки, сразу ищет в нём стыки и модель для превью
    /// </summary>
    public void Загрузить(AnimationClip новый)
    {
        клип = новый;
        куски.Clear();
        движение = null;
        кадрСейчас = 0;
        выбранный = -1;
        играет = false;
        if (клип == null) { СменитьМодель(null); return; }
        движение = ПосчитатьДвижение(клип, out кадров);
        foreach (Кусок кусок in НайтиСтыки(клип)) куски.Add(кусок);
        СменитьМодель(НайтиМодель(клип));
    }

    /// <summary>
    /// Ищет модель, которую двигает клип: в той же папке и папкой выше - ту, где нашлись кости с нужными именами
    /// </summary>
    public static GameObject НайтиМодель(AnimationClip клип)
    {
        string путь = AssetDatabase.GetAssetPath(клип);
        if (string.IsNullOrEmpty(путь)) return null;
        string[] пути = AnimationUtility.GetCurveBindings(клип).Select(с => с.path).Where(п => п.Length > 0).Distinct().Take(40).ToArray();
        if (AssetDatabase.LoadMainAssetAtPath(путь) is GameObject своя) return своя;
        string папка = Path.GetDirectoryName(путь).Replace('\\', '/');
        string[] где = { папка, Path.GetDirectoryName(папка)?.Replace('\\', '/') };
        GameObject лучшая = null;
        int лучшеНашлось = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:GameObject", где.Where(п => !string.IsNullOrEmpty(п) && AssetDatabase.IsValidFolder(п)).ToArray()))
        {
            GameObject кандидат = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (кандидат == null) continue;
            int нашлось = пути.Count(п => кандидат.transform.Find(п) != null);
            // Кости могут лежать не в корне, а внутри обёртки: пробуем и детей корня
            foreach (Transform ребёнок in кандидат.transform) нашлось = Mathf.Max(нашлось, пути.Count(п => ребёнок.Find(п) != null));
            if (нашлось > лучшеНашлось) { лучшеНашлось = нашлось; лучшая = кандидат; }
        }
        return лучшеНашлось >= Mathf.Max(1, пути.Length / 3) ? лучшая : null;
    }

    void СменитьМодель(GameObject новая)
    {
        модель = новая;
        УбратьПревью();
        if (модель == null || клип == null) return;
        превью = new PreviewRenderUtility();
        превью.camera.fieldOfView = 30;
        превью.camera.nearClipPlane = 0.01f;
        превью.camera.farClipPlane = 1000;
        превью.lights[0].intensity = 1.2f;
        превью.lights[0].transform.rotation = Quaternion.Euler(40, 40, 0);
        превью.lights[1].intensity = 0.8f;
        экземпляр = Instantiate(модель);
        экземпляр.hideFlags = HideFlags.HideAndDontSave;
        превью.AddSingleGO(экземпляр);
        // Клип проигрывается через граф анимаций: так работают и обычные, и человеческие (Humanoid) анимации
        if (!клип.legacy)
        {
            Animator аниматор = экземпляр.GetComponentInChildren<Animator>();
            if (аниматор == null) аниматор = экземпляр.AddComponent<Animator>();
            граф = UnityEngine.Playables.PlayableGraph.Create("Нарезка анимации");
            граф.SetTimeUpdateMode(UnityEngine.Playables.DirectorUpdateMode.Manual);
            var выход = UnityEngine.Animations.AnimationPlayableOutput.Create(граф, "Превью", аниматор);
            выход.SetSourcePlayable(UnityEngine.Animations.AnimationClipPlayable.Create(граф, клип));
        }
        ПоказатьКадр();
    }

    void УбратьПревью()
    {
        if (граф.IsValid()) граф.Destroy();
        if (превью != null) превью.Cleanup();
        превью = null;
        if (экземпляр != null) DestroyImmediate(экземпляр);
        экземпляр = null;
    }

    void OnDisable()
    {
        EditorApplication.update -= Проиграть;
        УбратьПревью();
    }

    void OnEnable()
    {
        EditorApplication.update -= Проиграть;
        EditorApplication.update += Проиграть;
        if (клип != null && превью == null) СменитьМодель(модель != null ? модель : НайтиМодель(клип));
    }

    /// <summary>
    /// Ставит модель в превью в позу кадра, на котором стоит бегунок
    /// </summary>
    public void ПоказатьКадр()
    {
        if (экземпляр == null || клип == null) return;
        float время = Mathf.Clamp(кадрСейчас / клип.frameRate, 0, клип.length);
        if (граф.IsValid())
        {
            var играемый = граф.GetOutput(0).GetSourcePlayable();
            играемый.SetTime(время);
            граф.Evaluate();
        }
        else клип.SampleAnimation(экземпляр, время);
    }

    void Проиграть()
    {
        double сейчас = EditorApplication.timeSinceStartup;
        float прошло = (float)(сейчас - прошлоеВремя);
        прошлоеВремя = сейчас;
        if (!играет || клип == null) return;
        // Играет выбранный кусок по кругу, а без выбора - весь клип
        int с = выбранный >= 0 && выбранный < куски.Count ? куски[выбранный].начало : 0;
        int по = выбранный >= 0 && выбранный < куски.Count ? куски[выбранный].конец : кадров - 1;
        кадрСейчас += Mathf.Min(прошло, 0.1f) * клип.frameRate;
        if (кадрСейчас > по || кадрСейчас < с) кадрСейчас = с;
        ПоказатьКадр();
        Repaint();
    }

    int Кадр => Mathf.Clamp(Mathf.RoundToInt(кадрСейчас), 0, Mathf.Max(0, кадров - 1));

    // Разрезает кусок, внутри которого стоит бегунок
    void РазрезатьЗдесь()
    {
        int кадр = Кадр;
        Кусок где = куски.FirstOrDefault(к => к.начало < кадр && к.конец >= кадр);
        if (где == null) return;
        куски.Insert(куски.IndexOf(где) + 1, new Кусок { имя = где.имя + " 2", начало = кадр, конец = где.конец, повторять = где.повторять });
        где.конец = кадр - 1;
    }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Бывает, что все анимации модели записаны подряд в один клип. Здесь его можно разрезать: стыки находятся сами по резким скачкам позы. " +
            "Щёлкните или ведите по графику, чтобы посмотреть кадр на модели; S или «Разрезать здесь» режут в этом кадре", MessageType.None);
        AnimationClip новыйКлип = (AnimationClip)EditorGUILayout.ObjectField("Клип", клип, typeof(AnimationClip), false);
        if (новыйКлип != клип) Загрузить(новыйКлип);
        if (клип == null) return;

        GameObject новаяМодель = (GameObject)EditorGUILayout.ObjectField(new GUIContent("Модель", "На ней показывается клип. Находится сама, но можно перетащить свою"), модель, typeof(GameObject), false);
        if (новаяМодель != модель) СменитьМодель(новаяМодель);

        EditorGUILayout.LabelField($"Длина {клип.length:0.##} с, {кадров} кадров, {клип.frameRate:0} кадров в секунду. Сейчас кадр {Кадр} ({Кадр / клип.frameRate:0.00} с)");

        НарисоватьПревью();
        НарисоватьГрафик();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(new GUIContent(играет ? "❚❚ Пауза" : "▶ Играть", "Проиграть выбранный кусок по кругу (или весь клип, если кусок не выбран)"), GUILayout.Width(90))) играет = !играет;
        if (GUILayout.Button(new GUIContent("Разрезать здесь (S)", "Разрезать кусок в кадре бегунка"))) РазрезатьЗдесь();
        if (GUILayout.Button(new GUIContent("Найти стыки", "Разрезать там, где поза резко меняется: обычно это начало новой анимации"))) { куски.Clear(); куски.AddRange(НайтиСтыки(клип)); выбранный = -1; }
        частей = Mathf.Max(1, EditorGUILayout.IntField(частей, GUILayout.Width(40)));
        if (GUILayout.Button(new GUIContent("Поровну", "Разрезать на равные части"))) { куски.Clear(); куски.AddRange(Поровну(частей)); выбранный = -1; }
        EditorGUILayout.EndHorizontal();

        if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.S && GUIUtility.keyboardControl == 0)
        {
            РазрезатьЗдесь();
            Event.current.Use();
        }

        прокрутка = EditorGUILayout.BeginScrollView(прокрутка);
        for (int i = 0; i < куски.Count; i++)
        {
            Кусок кусок = куски[i];
            EditorGUILayout.BeginHorizontal(i == выбранный ? EditorStyles.helpBox : GUIStyle.none);
            // Щелчок по номеру выбирает кусок: он проигрывается по кругу, а бегунок встаёт на его начало
            if (GUILayout.Button(new GUIContent((i + 1).ToString(), "Выбрать кусок и смотреть его"), EditorStyles.miniButton, GUILayout.Width(26)))
            {
                выбранный = i;
                кадрСейчас = кусок.начало;
                играет = true;
                ПоказатьКадр();
            }
            кусок.имя = EditorGUILayout.TextField(кусок.имя);
            if (GUILayout.Button(new GUIContent("[", "Начало куска - в кадре бегунка"), EditorStyles.miniButtonLeft, GUILayout.Width(20))) кусок.начало = Mathf.Min(Кадр, кусок.конец);
            кусок.начало = Mathf.Clamp(EditorGUILayout.IntField(кусок.начало, GUILayout.Width(50)), 0, кадров - 1);
            кусок.конец = Mathf.Clamp(EditorGUILayout.IntField(кусок.конец, GUILayout.Width(50)), кусок.начало, кадров - 1);
            if (GUILayout.Button(new GUIContent("]", "Конец куска - в кадре бегунка"), EditorStyles.miniButtonRight, GUILayout.Width(20))) кусок.конец = Mathf.Max(Кадр, кусок.начало);
            кусок.повторять = GUILayout.Toggle(кусок.повторять, new GUIContent("По кругу", "Повторять анимацию снова и снова: для ходьбы, бега, стойки"), GUILayout.Width(75));
            if (GUILayout.Button("×", GUILayout.Width(22))) { куски.RemoveAt(i); if (выбранный >= куски.Count) выбранный = -1; i--; }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();

        GUI.enabled = куски.Count > 0;
        if (GUILayout.Button(new GUIContent("Нарезать", "Модель (fbx и подобные) получит отдельные анимации в своих настройках, остальные клипы - отдельные файлы .anim рядом")))
        {
            bool модели = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(клип)) is ModelImporter;
            string итог = Нарезать(клип, куски);
            ShowNotification(new GUIContent(итог));
            // Модель переимпортировалась: прежний клип мог исчезнуть, поэтому окно не держит его, и второй раз нарезать то же нельзя
            if (модели) Загрузить(null);
        }
        GUI.enabled = true;
    }

    void НарисоватьПревью()
    {
        Rect место = GUILayoutUtility.GetRect(100, 260, GUILayout.ExpandWidth(true));
        if (превью == null || экземпляр == null)
        {
            EditorGUI.DrawRect(место, new Color(0.13f, 0.13f, 0.13f));
            GUI.Label(место, "Модель для превью не найдена. Перетащите её в поле «Модель»", EditorStyles.centeredGreyMiniLabel);
            return;
        }
        // Мышью модель крутят, колесом приближают
        Event e = Event.current;
        if (место.Contains(e.mousePosition))
        {
            if (e.type == EventType.MouseDrag) { поворотКамеры += new Vector2(e.delta.x, -e.delta.y) * 0.5f; поворотКамеры.y = Mathf.Clamp(поворотКамеры.y, -89, 89); e.Use(); }
            if (e.type == EventType.ScrollWheel) { приближение = Mathf.Clamp(приближение * (1 + e.delta.y * 0.05f), 0.05f, 20); e.Use(); }
        }
        if (e.type != EventType.Repaint) return;

        Bounds границы = new Bounds(экземпляр.transform.position, Vector3.one * 0.1f);
        foreach (Renderer отрисовщик in экземпляр.GetComponentsInChildren<Renderer>()) границы.Encapsulate(отрисовщик.bounds);
        float расстояние = Mathf.Max(0.2f, границы.extents.magnitude * 3.2f) * приближение;
        Quaternion поворот = Quaternion.Euler(поворотКамеры.y, поворотКамеры.x, 0);
        превью.BeginPreview(место, GUIStyle.none);
        превью.camera.transform.position = границы.center - поворот * Vector3.forward * расстояние;
        превью.camera.transform.rotation = поворот;
        превью.camera.clearFlags = CameraClearFlags.SolidColor;
        превью.camera.backgroundColor = new Color(0.2f, 0.2f, 0.22f);
        превью.camera.Render();
        GUI.DrawTexture(место, превью.EndPreview(), ScaleMode.StretchToFill, false);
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
            EditorGUI.DrawRect(кусок, i == выбранный ? new Color(1, 1, 1, 0.3f) : цвета[i % 2]);
            GUI.Label(new Rect(кусок.x + 2, место.y + 2, кусок.width, 16), куски[i].имя, EditorStyles.miniLabel);
        }
        // Бегунок - текущий кадр
        EditorGUI.DrawRect(new Rect(место.x + Кадр * шаг, место.y, 2, место.height), Color.red);

        // Щелчок и протяжка по графику двигают бегунок, и модель показывает этот кадр
        Event e = Event.current;
        if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && место.Contains(e.mousePosition))
        {
            кадрСейчас = Mathf.Clamp((e.mousePosition.x - место.x) / шаг, 0, кадров - 1);
            играет = false;
            ПоказатьКадр();
            GUIUtility.keyboardControl = 0;
            e.Use();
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
            // Исходный длинный клип могут использовать схемы анимаций, поэтому без спроса он не удаляется
            bool оставить = !Application.isBatchMode && EditorUtility.DisplayDialog("Нарезка анимации",
                $"Оставить в модели и исходный длинный клип «{клип.name}»? Если его уже используют схемы анимаций, лучше оставить", "Оставить", "Убрать");
            List<ModelImporterClipAnimation> новые = (импорт.clipAnimations.Length > 0 ? импорт.clipAnimations : импорт.defaultClipAnimations).Where(к => оставить || к.name != клип.name).ToList();
            foreach (Кусок кусок in куски)
            {
                ModelImporterClipAnimation новый = new ModelImporterClipAnimation
                {
                    name = кусок.имя, takeName = образец.takeName, firstFrame = начало + кусок.начало, lastFrame = начало + кусок.конец,
                    loopTime = кусок.повторять, keepOriginalOrientation = образец.keepOriginalOrientation, keepOriginalPositionY = образец.keepOriginalPositionY,
                    keepOriginalPositionXZ = образец.keepOriginalPositionXZ, lockRootRotation = образец.lockRootRotation, lockRootHeightY = образец.lockRootHeightY,
                    lockRootPositionXZ = образец.lockRootPositionXZ, heightFromFeet = образец.heightFromFeet, maskType = образец.maskType, maskSource = образец.maskSource,
                    loopPose = образец.loopPose, mirror = образец.mirror, cycleOffset = образец.cycleOffset,
                    rotationOffset = образец.rotationOffset, additiveReferencePoseFrame = образец.additiveReferencePoseFrame,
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
