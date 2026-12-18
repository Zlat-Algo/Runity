using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class АтласКартинок : EditorWindow
{
    enum Назначение { КадрыАнимации, Текстуры, Состояния }

    [Serializable]
    sealed class Запись
    {
        public Object источник;
        public string имя;
    }

    [SerializeField] List<Запись> записи = new();
    [SerializeField] Назначение назначение;
    [SerializeField] int столбцов;
    [SerializeField] int отступ = 2;
    Vector2 прокрутка;

    [MenuItem("Runity/Редакторы/Атлас картинок", false, 50)]
    static void Открыть() => GetWindow<АтласКартинок>("Атлас картинок");

    [MenuItem("Assets/Runity/Действия/Изображения/Создать атлас", false, 111)]
    static void ИзВыделенного()
    {
        var окно = GetWindow<АтласКартинок>("Атлас картинок");
        окно.ДобавитьВыделенное();
    }

    [MenuItem("Assets/Runity/Действия/Изображения/Создать атлас", true)]
    static bool МожноСоздать() => Selection.objects.Any(Подходит);

    static bool Подходит(Object объект) => объект is Texture2D || объект is Sprite;

    void ДобавитьВыделенное()
    {
        foreach (Object объект in Selection.objects.Where(Подходит))
            if (!записи.Any(з => з.источник == объект))
                записи.Add(new Запись { источник = объект, имя = объект.name });
    }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Добавьте картинки из Project. Порядок задаёт порядок кадров. Имена станут именами спрайтов.", MessageType.Info);
        назначение = (Назначение)EditorGUILayout.EnumPopup("Назначение", назначение);
        столбцов = Mathf.Clamp(EditorGUILayout.IntField("Столбцы (0 — автоматически)", столбцов), 0, 256);
        отступ = Mathf.Clamp(EditorGUILayout.IntField("Запас по краям, пикселей", отступ), 0, 16);
        if (GUILayout.Button("Добавить выделенное в Project")) ДобавитьВыделенное();
        прокрутка = EditorGUILayout.BeginScrollView(прокрутка);
        for (int i = 0; i < записи.Count; i++)
        {
            Запись запись = записи[i];
            int переместить = 0;
            bool удалить = false;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label((i + 1).ToString(), GUILayout.Width(25));
            Object выбранный = EditorGUILayout.ObjectField(запись.источник, typeof(Object), false);
            if (выбранный != запись.источник && (выбранный == null || Подходит(выбранный)))
            {
                запись.источник = выбранный;
                запись.имя = выбранный != null ? выбранный.name : "";
            }
            using (new EditorGUI.DisabledScope(i == 0))
                if (GUILayout.Button("↑", GUILayout.Width(25))) переместить = -1;
            using (new EditorGUI.DisabledScope(i == записи.Count - 1))
                if (GUILayout.Button("↓", GUILayout.Width(25))) переместить = 1;
            if (GUILayout.Button("×", GUILayout.Width(25))) удалить = true;
            EditorGUILayout.EndHorizontal();
            запись.имя = EditorGUILayout.TextField("Имя спрайта", запись.имя);
            EditorGUILayout.EndVertical();
            if (удалить) { записи.RemoveAt(i); break; }
            if (переместить != 0)
            {
                (записи[i + переместить], записи[i]) = (записи[i], записи[i + переместить]);
                break;
            }
        }
        EditorGUILayout.EndScrollView();
        if (GUILayout.Button("Добавить строку") && записи.Count < 256) записи.Add(new Запись());
        using (new EditorGUI.DisabledScope(записи.Count == 0 || записи.Any(з => !Подходит(з.источник))))
            if (GUILayout.Button("Сохранить новый атлас")) Сохранить();
    }

    static Rect Область(Object источник, out Texture2D текстура)
    {
        if (источник is Sprite спрайт)
        {
            if (спрайт.packed) throw new InvalidOperationException("Распакуйте спрайт из атласа перед добавлением: " + спрайт.name);
            текстура = спрайт.texture;
            return спрайт.rect;
        }
        текстура = источник as Texture2D;
        if (текстура == null) throw new InvalidOperationException("Не выбрана картинка.");
        return new Rect(0, 0, текстура.width, текстура.height);
    }

    static Color32[] Прочитать(Texture2D текстура, Rect область)
    {
        RenderTexture временная = RenderTexture.GetTemporary(текстура.width, текстура.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture прежняя = RenderTexture.active;
        Texture2D копия = null;
        try
        {
            Graphics.Blit(текстура, временная);
            RenderTexture.active = временная;
            копия = new Texture2D((int)область.width, (int)область.height, TextureFormat.RGBA32, false);
            копия.ReadPixels(область, 0, 0);
            копия.Apply();
            return копия.GetPixels32();
        }
        finally
        {
            RenderTexture.active = прежняя;
            RenderTexture.ReleaseTemporary(временная);
            if (копия != null) DestroyImmediate(копия);
        }
    }

    void Сохранить()
    {
        if (записи.Count > 256) { ShowNotification(new GUIContent("Не более 256 картинок")); return; }
        string путь = EditorUtility.SaveFilePanelInProject("Сохранить атлас", "Новый атлас", "png", "Выберите новое имя PNG.");
        if (string.IsNullOrEmpty(путь)) return;
        if (File.Exists(путь) || File.Exists(путь + ".meta"))
        {
            EditorUtility.DisplayDialog("Атлас", "Файл уже существует. Выберите новое имя.", "Понятно");
            return;
        }
        try { Записать(путь); }
        catch (Exception ошибка)
        {
            Debug.LogException(ошибка);
            EditorUtility.DisplayDialog("Атлас", "Не удалось завершить создание. " + ошибка.Message + "\nПроверьте выбранный путь, если файл уже появился.", "Понятно");
        }
    }

    void Записать(string путь)
    {
        if (записи.Count == 0 || записи.Count > 256 || File.Exists(путь) || File.Exists(путь + ".meta"))
            throw new InvalidOperationException("Выберите от 1 до 256 картинок и новое имя файла.");
        Texture2D атлас = null;
        try
        {
            Rect[] области = записи.Select(з => Область(з.источник, out _)).ToArray();
            int ширинаЯчейки = (int)области.Max(р => р.width) + 2 * отступ;
            int высотаЯчейки = (int)области.Max(р => р.height) + 2 * отступ;
            int колонок = столбцов == 0 ? Mathf.CeilToInt(Mathf.Sqrt(записи.Count)) : Mathf.Min(столбцов, записи.Count);
            int строк = Mathf.CeilToInt((float)записи.Count / колонок);
            long ширина = (long)ширинаЯчейки * колонок, высота = (long)высотаЯчейки * строк;
            if (ширина > 8192 || высота > 8192 || ширина * высота > 16777216)
                throw new InvalidOperationException("Атлас слишком большой. Уменьшите картинки или разделите их на несколько атласов.");
            var пиксели = new Color32[(int)(ширина * высота)];
            var спрайты = new List<SpriteRect>();
            var имена = new HashSet<string>();
            for (int i = 0; i < записи.Count; i++)
            {
                Rect область = Область(записи[i].источник, out Texture2D источник);
                int w = (int)область.width, h = (int)область.height;
                Color32[] данные = Прочитать(источник, область);
                int x = (i % колонок) * ширинаЯчейки + отступ;
                int y = (int)высота - (i / колонок) * высотаЯчейки - отступ - h;
                for (int dy = -отступ; dy < h + отступ; dy++)
                for (int dx = -отступ; dx < w + отступ; dx++)
                    пиксели[(y + dy) * (int)ширина + x + dx] = данные[Mathf.Clamp(dy, 0, h - 1) * w + Mathf.Clamp(dx, 0, w - 1)];
                string имя = string.IsNullOrWhiteSpace(записи[i].имя) ? "Спрайт" : записи[i].имя.Trim();
                if (назначение == Назначение.КадрыАнимации) имя = $"{i:D3}_{имя}";
                string уникальное = имя;
                for (int n = 2; !имена.Add(уникальное); n++) уникальное = $"{имя}_{n}";
                спрайты.Add(new SpriteRect { name = уникальное, spriteID = GUID.Generate(),
                    rect = new Rect(x, y, w, h), alignment = SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f) });
            }
            атлас = new Texture2D((int)ширина, (int)высота, TextureFormat.RGBA32, false);
            атлас.SetPixels32(пиксели);
            атлас.Apply();
            File.WriteAllBytes(путь, атлас.EncodeToPNG());
            AssetDatabase.ImportAsset(путь, ImportAssetOptions.ForceSynchronousImport);
            var импортёр = AssetImporter.GetAtPath(путь) as TextureImporter;
            if (импортёр == null) throw new InvalidOperationException("Unity не создала импортёр картинки.");
            импортёр.textureType = TextureImporterType.Sprite;
            импортёр.spriteImportMode = SpriteImportMode.Multiple;
            импортёр.maxTextureSize = Mathf.NextPowerOfTwo((int)Math.Max(ширина, высота));
            импортёр.SaveAndReimport();
            импортёр = (TextureImporter)AssetImporter.GetAtPath(путь);
            var фабрика = new SpriteDataProviderFactories();
            фабрика.Init();
            var данныеСпрайтов = фабрика.GetSpriteEditorDataProviderFromObject(импортёр);
            данныеСпрайтов.InitSpriteEditorDataProvider();
            данныеСпрайтов.SetSpriteRects(спрайты.ToArray());
            var пары = данныеСпрайтов.GetDataProvider<ISpriteNameFileIdDataProvider>();
            пары.SetNameFileIdPairs(спрайты.Select(с => new SpriteNameFileIdPair(с.name, с.spriteID)).ToList());
            данныеСпрайтов.Apply();
            импортёр.SaveAndReimport();
            Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(путь);
            EditorGUIUtility.PingObject(Selection.activeObject);
        }
        finally { if (атлас != null) DestroyImmediate(атлас); }
    }
}
