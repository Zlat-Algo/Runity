#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class Stage027Regression
{
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    [Serializable] sealed class Entry { public string old, name, guid; }
    [Serializable] sealed class Catalog { public Entry[] entries; }
    static void Check(bool ok, string error) { if (!ok) throw new Exception(error); }
    static object Call(Type t, object obj, string method, params object[] args) => t.GetMethod(method, Flags).Invoke(obj, args);

    static void CatalogTest()
    {
        var catalog = JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("Runity/НазванияАнимаций").text);
        Check(catalog.entries.Length == 481, "Число клипов");
        var names = new HashSet<string>();
        foreach (Entry e in catalog.entries)
        {
            string path = AssetDatabase.GUIDToAssetPath(e.guid);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            Check(clip != null && clip.name == e.name && names.Add(e.name), "Клип " + e.old);
            Check(НазванияАнимаций.РусскоеИмя(e.old) == e.name && НазванияАнимаций.ИсходноеИмя(e.name) == e.old, "Псевдоним " + e.old);
            Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(clip, out string guid, out long id) && guid == e.guid && id == 7400000, "GUID " + e.old);
        }
        Check(НазванияАнимаций.РусскоеИмя("Своя анимация") == "Своя анимация", "Пользовательский клип");
        Check(МанекенRunity.Анимация("Стоит") != null && МанекенRunity.Анимация("HumanM@Idle01") != null, "Старый поиск клипов");
        var hands = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath("76560a28a1683d540afc0d020b827948"));
        var bindings = new HashSet<string>(AnimationUtility.GetCurveBindings(hands).Where(b => b.type == typeof(Animator)).Select(b => b.propertyName));
        for (int i = 55; i < HumanTrait.MuscleCount; i++)
            Check(bindings.Contains(ГуманоидныеКости.ИмяКривойМышцы(i)), "Привязка пальца " + HumanTrait.MuscleName[i]);
    }

    static void IKTest()
    {
        var a = new GameObject("Начало").transform;
        var b = new GameObject("Середина").transform; b.SetParent(a, false); b.localPosition = Vector3.right;
        var c = new GameObject("Конец").transform; c.SetParent(b, false); c.localPosition = Vector3.right;
        var random = new System.Random(27115);
        for (int i = 0; i < 1500; i++)
        {
            a.localRotation = b.localRotation = c.localRotation = Quaternion.identity;
            Vector3 direction = new Vector3((float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1,
                (float)random.NextDouble() * 2 - 1).normalized;
            float distance = .05f + (float)random.NextDouble() * 1.94f;
            Vector3 target = direction * distance;
            Vector3 pole = Vector3.Cross(direction, Vector3.up);
            Check(ГуманоиднаяИК.Решить(a, b, c, target, pole, Quaternion.identity), "Решение IK");
            Check(Vector3.Distance(c.position, target) < .001f, "Положение конца " + i);
            Check(Mathf.Abs(Vector3.Distance(a.position, b.position) - 1) < .0001f &&
                  Mathf.Abs(Vector3.Distance(b.position, c.position) - 1) < .0001f, "Длина цепочки");
        }
        a.localRotation = b.localRotation = c.localRotation = Quaternion.identity;
        Check(ГуманоиднаяИК.Решить(a, b, c, Vector3.right * 5, Vector3.up, Quaternion.identity) &&
              c.position.magnitude <= 2.001f, "Недостижимая цель");
        Check(!ГуманоиднаяИК.Решить(a, c, b, Vector3.zero, Vector3.up, Quaternion.identity), "Некорректная цепочка");
        Object.DestroyImmediate(a.gameObject);
    }

    static void ClothTest(Scene scene)
    {
        var go = new GameObject("Тест ткани");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.SetPositionAndRotation(new Vector3(3, 4, 5), Quaternion.Euler(12, 35, 7));
        go.transform.localScale = new Vector3(2, 1, .7f);
        var cloth = go.AddComponent<Ткань>();
        Type manager = typeof(Ткань).Assembly.GetType("ПредпросмотрТкани");
        manager.GetField("следующаяПроверка", Flags).SetValue(null, 0d);
        Call(manager, null, "Обновить");
        var records = (IDictionary)manager.GetField("записи", Flags).GetValue(null);
        Check(records.Contains(cloth), "Предпросмотр создан");
        object record = records[cloth];
        var mesh = (Mesh)record.GetType().GetField("mesh", Flags).GetValue(record);
        Check(mesh != null && mesh.vertexCount > 20 && mesh.triangles.Length > 30, "Полная сетка");
        Mesh local = (Mesh)Call(typeof(Ткань), cloth, "СоздатьПредпросмотр");
        Vector3[] world = mesh.vertices, points = local.vertices;
        Check(world.Length == points.Length, "Геометрия");
        for (int i = 0; i < world.Length; i++)
            Check(Vector3.Distance(world[i], go.transform.TransformPoint(points[i])) < .0001f, "Преобразование сетки");
        Object.DestroyImmediate(local);
        cloth.вид = ВидТкани.Парус;
        manager.GetField("следующаяПроверка", Flags).SetValue(null, 0d);
        Call(manager, null, "Обновить");
        Check(records.Contains(cloth), "Перестроение паруса");
        cloth.enabled = false;
        manager.GetField("следующаяПроверка", Flags).SetValue(null, 0d);
        Call(manager, null, "Обновить");
        Check(!records.Contains(cloth), "Удаление предпросмотра");
        Object.DestroyImmediate(go);
    }

    static void ModelsTest(Scene scene)
    {
        string[] paths = AssetDatabase.GetAllAssetPaths().Where(p => p.Contains("/Runtime/Персонажи/") &&
            p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).ToArray();
        Check(paths.Length == 7, "Число моделей");
        Type previewType = typeof(РедакторПозГуманоидов).Assembly.GetType("ПредпросмотрПозы");
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(
            AssetDatabase.GUIDToAssetPath("ffb733ec320a8454090c2ac67474b99c"));
        Check(clip != null && clip.humanMotion, "Исходный Humanoid-клип");
        bool testedExport = false;
        foreach (string path in paths)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            try
            {
                var animator = instance.GetComponentInChildren<Animator>(true);
                Check(animator != null && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman, "Аватар " + path);
                Transform hand = ГуманоидныеКости.Найти(animator, HumanBodyBones.RightHand);
                Check(hand != null && ГуманоидныеКости.Псевдоним(animator, hand) != null, "Кисть " + path);
                foreach (HumanBodyBones bone in ГуманоидныеКости.Все)
                    Check(ГуманоидныеКости.Название(bone) != "Неизвестная часть", "Название кости " + bone);
                Vector3 original = hand.position;
                var preview = (IDisposable)Activator.CreateInstance(previewType, animator, 3f);
                try
                {
                    Call(previewType, preview, "УстановитьКлип", clip);
                    Call(previewType, preview, "Сэмплировать", .2f);
                    var copy = (Transform)Call(previewType, preview, "Кость", HumanBodyBones.RightHand);
                    Check(copy != null && copy != hand, "Копия кисти " + path);
                    var muscles = (float[])Call(previewType, preview, "Мышцы");
                    Check(muscles.Length == HumanTrait.MuscleCount && muscles.All(v => !float.IsNaN(v)), "Мышцы " + path);
                    if (!testedExport)
                    {
                        Transform upper = (Transform)Call(previewType, preview, "Кость", HumanBodyBones.RightUpperArm);
                        Transform lower = (Transform)Call(previewType, preview, "Кость", HumanBodyBones.RightLowerArm);
                        Vector3 target = copy.position + (upper.position - copy.position) * .15f + Vector3.up * .05f;
                        Check(ГуманоиднаяИК.Решить(upper, lower, copy, target, lower.position + Vector3.forward, copy.rotation), "IK модели");
                        float[] edited = (float[])Call(previewType, preview, "Мышцы");
                        var exported = ГуманоидныеКлипы.СоздатьИзМышц("Тест", 30, new[] { 0f, .5f }, new[] { muscles, edited });
                        try
                        {
                            Call(previewType, preview, "УстановитьКлип", exported);
                            Call(previewType, preview, "Сэмплировать", .5f);
                            float[] read = (float[])Call(previewType, preview, "Мышцы");
                            float error = 0, change = 0;
                            int important = 0;
                            for (int i = 0; i < read.Length; i++)
                            {
                                error += Mathf.Abs(read[i] - edited[i]);
                                if (Mathf.Abs(edited[i] - muscles[i]) > change)
                                { change = Mathf.Abs(edited[i] - muscles[i]); important = i; }
                            }
                            Debug.Log("Stage027 ошибка экспорта: " + error / read.Length + "; " +
                                string.Join(", ", Enumerable.Range(0, read.Length).OrderByDescending(i => Mathf.Abs(read[i] - edited[i]))
                                    .Take(12).Select(i => HumanTrait.MuscleName[i] + "=" + edited[i] + "/" + read[i])));
                            Check(change > .01f && Mathf.Abs(read[important] - edited[important]) < .15f && error / read.Length < .15f,
                                "Экспорт позы, изменение=" + change + ", ошибка=" + Mathf.Abs(read[important] - edited[important]));
                        }
                        finally { Call(previewType, preview, "УстановитьКлип", new object[] { null }); Object.DestroyImmediate(exported); }
                        testedExport = true;
                    }
                    Check(Vector3.Distance(hand.position, original) < .0001f, "Исходный персонаж изменён");
                }
                finally { preview.Dispose(); }

                var item = new GameObject("Предмет");
                SceneManager.MoveGameObjectToScene(item, scene);
                var attachment = item.AddComponent<КреплениеКГуманоиду>();
                attachment.гуманоид = animator; attachment.часть = HumanBodyBones.RightHand;
                attachment.смещение = new Vector3(.1f, .2f, .3f);
                Check(attachment.Прикрепить() && item.transform.parent == hand &&
                    Vector3.Distance(item.transform.localPosition, attachment.смещение) < .0001f, "Крепление " + path);
                attachment.Отсоединить();
                Check(item.transform.parent == null, "Отсоединение");
                Object.DestroyImmediate(item);
            }
            finally { Object.DestroyImmediate(instance); }
        }
    }

    static void PreviewSceneCleanTest()
    {
        const string path = "Assets/Stage027PreviewTest.unity";
        Check(!System.IO.File.Exists(path) && AssetDatabase.LoadMainAssetAtPath(path) == null, "Путь тестовой сцены занят");
        Scene scene = SceneManager.GetActiveScene();
        bool saved = false;
        Type manager = typeof(Ткань).Assembly.GetType("ПредпросмотрТкани");
        try
        {
            var cloth = new GameObject("Ткань").AddComponent<Ткань>();
            saved = EditorSceneManager.SaveScene(scene, path);
            Check(saved && !scene.isDirty, "Сохранение тестовой сцены");
            manager.GetField("следующаяПроверка", Flags).SetValue(null, 0d);
            Call(manager, null, "Обновить");
            Check(((IDictionary)manager.GetField("записи", Flags).GetValue(null)).Contains(cloth), "Предпросмотр сцены");
            Check(!scene.isDirty, "Предпросмотр пометил сцену изменённой");
        }
        finally
        {
            Call(manager, null, "Очистить");
            if (saved)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                AssetDatabase.DeleteAsset(path);
            }
        }
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Нужен проверочный проект");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SceneManager.SetActiveScene(scene);
        int result = 1;
        try
        {
            CatalogTest(); IKTest(); ClothTest(scene); ModelsTest(scene); PreviewSceneCleanTest();
            Debug.Log("RUNITY_STAGE027_REGRESSION_PASS");
            result = 0;
        }
        catch (Exception e) { Debug.LogException(e); }
        EditorApplication.Exit(result);
    }
}
#endif
