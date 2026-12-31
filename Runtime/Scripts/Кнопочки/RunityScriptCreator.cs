#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.ProjectWindowCallback;
using UnityEngine;

public static class RunityScriptCreator
{
    [MenuItem("Assets/Runity/Скрипт", false, -1288)]
    private static void СкриптИзКонтекста() => ДействияRunity.ВыбратьПапкуИлиАссет(
        CreateScriptInFolder, о => о is MonoScript, о => AssetDatabase.OpenAsset(о));

    [MenuItem("Assets/Runity/Скрипт", true)]
    private static bool МожноОткрытьСкрипт() => ДействияRunity.МожноСоздатьИлиОткрыть(о => о is MonoScript);

    private const string ScriptTemplate = @"using UnityEngine;

public class #SCRIPTNAME# : Компонент
{
    // Этот метод выполняется один раз на старте
    void Start()
    {
        
    }

    // Этот метод выполняется каждый кадр
    void Update()
    {
        
    }
}";

    [MenuItem("Assets/Create/Runity/Скрипт", false, 10)]
    private static void CreateMyClass() => CreateScriptInFolder(GetSelectedFolder());

    private static void CreateScriptInFolder(string folder)
    {

        string path = AssetDatabase.GenerateUniqueAssetPath(
            Path.Combine(folder, "НовыйСкрипт.cs")
        );

        Texture2D icon =
            EditorGUIUtility.IconContent("cs Script Icon").image
            as Texture2D;

        var action =
            ScriptableObject.CreateInstance<CreateScriptAction>();

        ProjectWindowUtil.StartNameEditingIfProjectWindowExists(
            EntityId.None,
            action,
            path,
            icon,
            null
        );
    }

    [MenuItem("Assets/Create/Runity/Скрипт", true)]
    private static bool ValidateCreateMyClass()
    {
        return true;
    }

    private static string GetSelectedFolder()
    {
        string path = "Assets";

        Object selected = Selection.activeObject;

        if (selected == null)
            return path;

        path = AssetDatabase.GetAssetPath(selected);

        if (string.IsNullOrEmpty(path))
            return "Assets";

        if (AssetDatabase.IsValidFolder(path))
            return path;

        string directory = Path.GetDirectoryName(path);

        return string.IsNullOrEmpty(directory)
            ? "Assets"
            : directory.Replace("\\", "/");
    }

    static readonly string[] словаCSharp = { "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue",
        "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto",
        "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
        "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch",
        "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void", "volatile", "while" };

    // «мой скрипт-2» превращается в «МойСкрипт2»: слова склеиваются с большой буквы, лишние знаки убираются
    internal static string ИмяКласса(string имя)
    {
        System.Text.StringBuilder результат = new System.Text.StringBuilder();
        bool новоеСлово = true;
        foreach (char буква in имя ?? "")
        {
            if (char.IsLetterOrDigit(буква) || буква == '_')
            {
                результат.Append(новоеСлово ? char.ToUpperInvariant(буква) : буква);
                новоеСлово = false;
            }
            else новоеСлово = true;
        }
        string готовое = результат.ToString();
        if (готовое.Length == 0) готовое = "НовыйСкрипт";
        if (char.IsDigit(готовое[0])) готовое = "Скрипт" + готовое;
        if (System.Array.IndexOf(словаCSharp, готовое) >= 0) готовое += "Скрипт";

        // Класс с таким именем уже есть (например, «Здоровье» из Runity) - иначе игра не скомпилируется
        string основа = готовое;
        for (int номер = 2; ИмяЗанято(готовое); номер++) готовое = основа + номер;
        return готовое;
    }

    static bool ИмяЗанято(string имя)
    {
        foreach (System.Reflection.Assembly сборка in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            if (сборка.IsDynamic) continue;
            try { if (сборка.GetType(имя, false) != null) return true; }
            catch { }
        }
        return false;
    }

    private sealed class CreateScriptAction : AssetCreationEndAction
    {
        public override void Action(
            EntityId entityId,
            string pathName,
            string resourceFile)
        {
            string fileName =
                Path.GetFileNameWithoutExtension(pathName);

            // Unity вешает скрипт на объект, только если имя файла совпадает с именем класса.
            // Поэтому из имени делается правильное имя класса, и файл называется так же
            string scriptName = ИмяКласса(fileName);
            if (scriptName != fileName)
            {
                string папка = Path.GetDirectoryName(pathName).Replace("\\", "/");
                pathName = AssetDatabase.GenerateUniqueAssetPath($"{папка}/{scriptName}.cs");
                scriptName = Path.GetFileNameWithoutExtension(pathName);
            }

            string content = ScriptTemplate.Replace(
                "#SCRIPTNAME#",
                scriptName
            );

            if (File.Exists(pathName) || AssetDatabase.LoadMainAssetAtPath(pathName) != null)
            {
                EditorUtility.DisplayDialog("Скрипт", "Файл с таким именем уже существует. Выберите другое имя.", "Закрыть");
                return;
            }
            File.WriteAllText(pathName, content);

            AssetDatabase.ImportAsset(
                pathName,
                ImportAssetOptions.ForceSynchronousImport
            );

            MonoScript script =
                AssetDatabase.LoadAssetAtPath<MonoScript>(
                    pathName
                );

            ProjectWindowUtil.ShowCreatedAsset(script);
        }

        public override void Cancelled(
            EntityId entityId,
            string pathName,
            string resourceFile)
        {
            // Пользователь отменил создание файла.
        }
    }
}
#endif
