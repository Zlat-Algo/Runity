#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Скопировать в Assets/Editor отдельного проекта в RunityTemp. Запустить Run.
public static class Stage031Editor
{
    const string Folder = "Assets/Stage031Test";
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static object Call(object obj, string name, params object[] args) =>
        obj.GetType().GetMethod(name, Flags).Invoke(obj, args);
    static object Field(object obj, string name) => obj.GetType().GetField(name, Flags).GetValue(obj);
    static void Set(object obj, string name, object value) => obj.GetType().GetField(name, Flags).SetValue(obj, value);
    static void Mark(РедактированиеКлипа doc, int frame) => Call(doc, "ОтметитьЗапечённым", frame);
    static string DirectoryPath => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Library/Runity/AnimationRecovery");

    static void Recovery()
    {
        string id = ВосстановлениеАнимаций.НовыйId(), old = ВосстановлениеАнимаций.НовыйId();
        using var doc = new РедактированиеКлипа(null);
        try
        {
            doc.НачатьИзменение();
            for (int i = 0; i < 160; i++)
            {
                doc.Клип.name = "Поколение " + i;
                ВосстановлениеАнимаций.Записать(id, doc, i);
                Check(Directory.GetFiles(DirectoryPath, id + ".*.bin").Length <= 3, "Ограничение поколений.");
                Check(Directory.GetFiles(DirectoryPath, id + ".*.info").Length <= 3, "Ограничение паспортов.");
            }
            var last = ВосстановлениеАнимаций.Прочитать(id);
            Check(last.кадр == 159, "Последний кадр.");
            var backup = JsonUtility.FromJson<ВосстановлениеАнимаций.Запись>(
                File.ReadAllText(Path.Combine(DirectoryPath, id + ".json.bak")));
            string free = Directory.GetFiles(DirectoryPath, id + ".*.bin")
                .First(p => !p.Contains(last.поколение) && !p.Contains(backup.поколение));
            File.WriteAllBytes(free, new byte[] { 1, 2, 3 });
            Check(ВосстановлениеАнимаций.Прочитать(id).поколение == last.поколение, "Прерванная запись свободного слота.");
            ВосстановлениеАнимаций.Записать(id, doc, 160);
            last = ВосстановлениеАнимаций.Прочитать(id);
            string manifest = Path.Combine(DirectoryPath, id + ".json");
            File.Delete(manifest);
            var fallback = ВосстановлениеАнимаций.Прочитать(id);
            Check(fallback != null && fallback.поколение == last.поколение && File.Exists(manifest), "Восстановление последнего описания.");
            string passport = Path.Combine(DirectoryPath, id + "." + fallback.поколение + ".info");
            File.WriteAllText(passport, "{");
            ВосстановлениеАнимаций.Прочитать(id);
            Check(File.ReadAllText(passport) != "{", "Восстановление паспорта.");
            File.WriteAllText(manifest, "{");
            ВосстановлениеАнимаций.ОбновитьКадр(id, 987);
            Check(ВосстановлениеАнимаций.Прочитать(id).кадр == 987, "Обновление повреждённого описания.");
            File.Delete(manifest); File.Delete(manifest + ".bak");
            var recovered = ВосстановлениеАнимаций.Прочитать(id);
            Check(recovered != null && File.Exists(manifest), "Восстановление из паспортов.");
            using (var loaded = ВосстановлениеАнимаций.Восстановить(recovered))
                Check(loaded.Клип != null && loaded.ИК != null, "Чтение восстановленных данных.");

            // Описание старой версии без SHA и паспорта.
            string generation = ВосстановлениеАнимаций.НовыйId();
            File.Copy(Path.Combine(DirectoryPath, id + "." + recovered.поколение + ".bin"),
                Path.Combine(DirectoryPath, old + "." + generation + ".bin"));
            var legacy = new ВосстановлениеАнимаций.Запись { id = old, поколение = generation, кадр = 42, имя = "Старая", время = DateTime.UtcNow.ToString("o") };
            File.WriteAllText(Path.Combine(DirectoryPath, old + ".json"), JsonUtility.ToJson(legacy));
            Check(ВосстановлениеАнимаций.Прочитать(old).кадр == 42, "Чтение старого формата.");
            File.Delete(Path.Combine(DirectoryPath, old + ".json"));
            File.Delete(Path.Combine(DirectoryPath, old + "." + generation + ".info"));
            var bare = ВосстановлениеАнимаций.Прочитать(old);
            Check(bare != null && bare.кадр == 0 && string.IsNullOrEmpty(bare.источник), "Восстановление данных без описаний.");
            ВосстановлениеАнимаций.Записать(old, doc, 43);
            Check(ВосстановлениеАнимаций.Прочитать(old).кадр == 43, "Миграция старого формата.");
            ВосстановлениеАнимаций.Удалить(id);
            Check(ВосстановлениеАнимаций.Прочитать(id) == null, "Маркер удаления.");
        }
        finally { ВосстановлениеАнимаций.Удалить(id); ВосстановлениеАнимаций.Удалить(old); }
    }

    static void Partial()
    {
        using var doc = new РедактированиеКлипа(null);
        var before = new float[HumanTrait.MuscleCount];
        var after = (float[])before.Clone(); after[0] = .4f;
        var left = new НастройкиИКАнимации.Цель { конец = HumanBodyBones.LeftHand, вес = .5f, поворот = Quaternion.identity };
        var right = new НастройкиИКАнимации.Цель { конец = HumanBodyBones.RightHand, вес = 1, поворот = Quaternion.identity };
        doc.ЗаписатьПозу(12, after, before, left);
        doc.ЗаписатьПозу(12, before, before, right);
        Check(doc.КлючиБезЗапекания().Contains(12), "Неизвестный старый ключ.");
        Mark(doc, 12);
        Check(!doc.КлючиБезЗапекания().Contains(12), "Частичная поза с отметкой.");
        Check(AnimationUtility.GetCurveBindings(doc.Клип).Length == 1, "Независимые мышцы не записаны.");
        var buffer = doc.КопироватьКадр(12);
        after[0] = .7f; doc.ЗаписатьПозу(12, after, before);
        Check(doc.КлючиБезЗапекания().Contains(12), "Правка частичной позы.");
        doc.Отменить();
        Check(!doc.КлючиБезЗапекания().Contains(12), "Отмена восстанавливает отметку.");
        var key = doc.ИК.ключи.Single(k => k.кадр == 12);
        var goal = key.цели[0]; goal.положение = Vector3.one; key.цели[0] = goal;
        Check(doc.КлючиБезЗапекания().Contains(12), "Изменение одной цели.");
        Check(doc.ВставитьКадр(buffer, 24) && doc.ИК.ключи.Single(k => k.кадр == 24).цели.Count == 2, "Буфер с двумя целями.");
        Check(doc.КлючиБезЗапекания().Contains(24), "Вставка требует проверки позы.");
        Check(doc.ПеренестиКадр(24, 36, false) && doc.КлючиБезЗапекания().Contains(36), "Перенос цели.");
        doc.Отменить(); Check(doc.КлючевыеКадры().Contains(24), "Отмена переноса.");
        Mark(doc, 12);
        var saved = doc.СохранитьКак(Folder + "/Partial.anim");
        using var reopened = new РедактированиеКлипа(saved);
        Check(reopened.ИК.ключи.Count == 2 && reopened.КлючиБезЗапекания().Contains(24) &&
            !reopened.КлючиБезЗапекания().Contains(12), "Сохранение нескольких целей и отметки.");
    }

    static void Poses()
    {
        var paths = AssetDatabase.GetAllAssetPaths().Where(p => p.Contains("/Runtime/Персонажи/") && p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).ToArray();
        Check(paths.Length == 7, "Модели.");
        foreach (string path in paths)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            var window = EditorWindow.CreateWindow<РедакторАнимацийГуманоидов>();
            AnimationClip clip = null;
            try
            {
                var animator = model.GetComponentInChildren<Animator>(true);
                clip = ГуманоидныеКлипы.СоздатьИзМышц("Поза", 30, new[] { 0f, 1f },
                    new[] { new float[HumanTrait.MuscleCount], new float[HumanTrait.MuscleCount] });
                Set(window, "гуманоид", animator);
                Call(window, "ОткрытьКлип", clip); Call(window, "ПодготовитьПросмотр");
                var preview = Field(window, "preview"); var doc = (РедактированиеКлипа)Field(window, "документ");
                var root = (Transform)preview.GetType().GetProperty("Корень").GetValue(preview);
                float scale = (float)preview.GetType().GetProperty("МасштабЧеловека").GetValue(preview);
                Transform Bone(HumanBodyBones b) => (Transform)Call(preview, "Кость", b);
                var bones = new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand };
                var upper = new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm };
                var lower = new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm };
                var targets = new Vector3[2];
                for (int i = 0; i < 2; i++)
                {
                    var hand = Bone(bones[i]); targets[i] = Vector3.Lerp(hand.position, Bone(upper[i]).position, .15f);
                    var goal = new НастройкиИКАнимации.Цель { конец = bones[i], вес = 1,
                        положение = root.InverseTransformPoint(targets[i]) / scale,
                        подсказка = root.InverseTransformPoint(Bone(lower[i]).position + root.forward * .15f) / scale,
                        поворот = Quaternion.Inverse(root.rotation) * hand.rotation };
                    var none = new float[HumanTrait.MuscleCount];
                    doc.ЗаписатьПозу(15, none, none, goal);
                }
                Check((bool)Call(window, "ПодготовитьКСохранению"), "Запекание нескольких целей.");
                Check(!doc.КлючиБезЗапекания().Contains(15), "Отметка запекания.");
                Call(window, "ПодготовитьПросмотр"); Call(preview, "Сэмплировать", doc.Время(15));
                for (int i = 0; i < 2; i++)
                    Check(Vector3.Distance(Bone(bones[i]).position, targets[i]) / scale < .065f, "Поза обеих рук " + path);
                var buffer = doc.КопироватьКадр(15);
                Check(doc.ВставитьКадр(buffer, 22), "Вставка.");
                Call(window, "ПодготовитьПросмотр");
                Call(window, "ЗапечьКадры", new[] { 22 }, Array.Empty<int>());
                Call(window, "ПодготовитьПросмотр"); Call(preview, "Сэмплировать", doc.Время(22));
                for (int i = 0; i < 2; i++)
                    Check(Vector3.Distance(Bone(bones[i]).position, targets[i]) / scale < .065f, "Поза после вставки " + path);

                Call(preview, "Сэмплировать", doc.Время(27));
                var halfHand = Bone(HumanBodyBones.LeftHand);
                Vector3 start = halfHand.position, goalPos = Vector3.Lerp(start, Bone(HumanBodyBones.LeftUpperArm).position, .25f);
                var fractional = new НастройкиИКАнимации.Цель { конец = HumanBodyBones.LeftHand, вес = .5f,
                    положение = root.InverseTransformPoint(goalPos) / scale,
                    подсказка = root.InverseTransformPoint(Bone(HumanBodyBones.LeftLowerArm).position + root.forward * .15f) / scale,
                    поворот = Quaternion.Inverse(root.rotation) * halfHand.rotation };
                var unchanged = new float[HumanTrait.MuscleCount];
                doc.ЗаписатьПозу(27, unchanged, unchanged, fractional);
                Call(window, "ЗапечьКадры", new[] { 27 }, new[] { 27 });
                Call(window, "ПодготовитьПросмотр"); Call(preview, "Сэмплировать", doc.Время(27));
                Vector3 solved = halfHand.position;
                Check(Vector3.Distance(start, solved) / scale > .001f &&
                    Vector3.Distance(solved, goalPos) < Vector3.Distance(start, goalPos), "Дробный вес " + path);
                var half = doc.КопироватьКадр(27);
                Check(doc.ВставитьКадр(half, 28), "Вставка дробной цели.");
                Call(window, "ЗапечьКадры", new[] { 28 }, Array.Empty<int>());
                Call(window, "ПодготовитьПросмотр"); Call(preview, "Сэмплировать", doc.Время(28));
                Check(Vector3.Distance(halfHand.position, solved) / scale < .04f, "Повторное смешивание " + path);

                var feet = new Vector3[2]; var frames = new[] { 5, 10 };
                for (int i = 0; i < frames.Length; i++)
                {
                    Call(preview, "Сэмплировать", doc.Время(frames[i]));
                    var foot = Bone(HumanBodyBones.RightFoot);
                    feet[i] = Vector3.Lerp(foot.position, Bone(HumanBodyBones.RightUpperLeg).position, .1f + .1f * i);
                    var footGoal = new НастройкиИКАнимации.Цель { конец = HumanBodyBones.RightFoot, вес = 1,
                        положение = root.InverseTransformPoint(feet[i]) / scale,
                        подсказка = root.InverseTransformPoint(Bone(HumanBodyBones.RightLowerLeg).position + root.forward * .15f) / scale,
                        поворот = Quaternion.Inverse(root.rotation) * foot.rotation };
                    doc.ЗаписатьПозу(frames[i], unchanged, unchanged, footGoal);
                }
                Call(window, "ЗапечьКадры", frames, Array.Empty<int>());
                Call(window, "ПодготовитьПросмотр");
                for (int i = 0; i < frames.Length; i++)
                {
                    Call(preview, "Сэмплировать", doc.Время(frames[i]));
                    Check(Vector3.Distance(Bone(HumanBodyBones.RightFoot).position, feet[i]) / scale < .065f,
                        "Запекание нескольких кадров " + path);
                }
            }
            finally { window.DiscardChanges(); window.Close(); if (clip != null) Object.DestroyImmediate(clip); Object.DestroyImmediate(model); }
        }
    }
    static void Проверить()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"), "Проверочный проект.");
        Check(!AssetDatabase.IsValidFolder(Folder), "Путь занят.");
        AssetDatabase.CreateFolder("Assets", "Stage031Test");
        try { Recovery(); Partial(); Poses(); Debug.Log("RUNITY_STAGE031_PASS"); }
        finally { AssetDatabase.DeleteAsset(Folder); }
    }
    public static void Run()
    {
        int code = 1;
        try { Проверить(); code = 0; }
        catch (Exception e) { Debug.LogException(e); }
        EditorApplication.Exit(code);
    }

    // Скопировать также Stage028Animation.cs и Stage030Editor.cs.
    public static void All()
    {
        try
        {
            Проверить();
            var old = typeof(Stage031Editor).Assembly.GetType("Stage028Animation");
            var recent = typeof(Stage031Editor).Assembly.GetType("Stage030Editor");
            Check(old != null && recent != null, "Нужны проверки Stage028 и Stage030.");
            const string folder = "Assets/Stage028AnimationTest";
            Check(!AssetDatabase.IsValidFolder(folder), "Путь Stage028 занят.");
            AssetDatabase.CreateFolder("Assets", "Stage028AnimationTest");
            try
            {
                foreach (string method in new[] { "Document", "BundledClips", "Models" })
                    old.GetMethod(method, Flags).Invoke(null, null);
                Debug.Log("RUNITY_STAGE028_PASS");
            }
            finally { AssetDatabase.DeleteAsset(folder); }
            foreach (string method in new[] { "Recovery", "Poses" })
                recent.GetMethod(method, Flags).Invoke(null, null);
            recent.GetMethod("Reload", Flags).Invoke(null, null);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
#endif
