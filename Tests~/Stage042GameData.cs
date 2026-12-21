#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Runity.GameData.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Проверки редактора игровых данных. Запускать в отдельном проверочном проекте.</summary>
public static class Stage042GameData
{
    static bool fixtureRuleRegistered;

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static void SetReference(Stage042Fixture asset, Stage042Fixture reference)
    {
        using var data = new SerializedObject(asset);
        data.FindProperty("link").objectReferenceValue = reference;
        data.ApplyModifiedProperties();
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    // Проверяем результат, не привязываясь к способу сообщения об ошибке.
    static void Reject(Action operation)
    {
        try { operation(); }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
    }

    static bool FileExists(string assetPath) => File.Exists(Path.Combine(Application.dataPath, "..", assetPath));

    static void CheckFileUndo(string folder)
    {
        string path = folder + "/UndoSource.asset";
        Undo.IncrementCurrentGroup();
        var source = GameDataStore.Create(typeof(Stage042Fixture), path);
        string guid = AssetDatabase.AssetPathToGUID(path);
        Check(FileExists(path) && !string.IsNullOrEmpty(guid), "Создание не записало файл.");
        Undo.FlushUndoRecordObjects();
        Undo.PerformUndo();
        Check(!FileExists(path), "Undo создания оставил файл на месте.");
        Undo.PerformRedo();
        Check(FileExists(path) && AssetDatabase.AssetPathToGUID(path) == guid, "Redo создания потерял GUID.");
        source = AssetDatabase.LoadAssetAtPath<Stage042Fixture>(path);
        Check(source != null, "Redo создания не восстановил ассет.");

        Undo.IncrementCurrentGroup();
        var copy = GameDataStore.Duplicate(source);
        string copyPath = AssetDatabase.GetAssetPath(copy);
        string copyGuid = AssetDatabase.AssetPathToGUID(copyPath);
        Check(copyPath != path && FileExists(copyPath) && copyGuid != guid, "Дублирование не создало отдельный файл.");
        Undo.FlushUndoRecordObjects();
        Undo.PerformUndo();
        Check(!FileExists(copyPath) && FileExists(path), "Undo дублирования затронул исходный файл.");
        Undo.PerformRedo();
        Check(FileExists(copyPath) && AssetDatabase.AssetPathToGUID(copyPath) == copyGuid,
            "Redo дублирования потерял GUID копии.");

        source = AssetDatabase.LoadAssetAtPath<Stage042Fixture>(path);
        Undo.IncrementCurrentGroup();
        GameDataStore.Rename(source, "UndoRenamed");
        string renamed = AssetDatabase.GetAssetPath(source);
        Check(renamed != path && FileExists(renamed) && !FileExists(path), "Переименование не переместило файл.");
        Undo.FlushUndoRecordObjects();
        Undo.PerformUndo();
        Check(FileExists(path) && !FileExists(renamed) && AssetDatabase.AssetPathToGUID(path) == guid,
            "Undo переименования не вернул исходный путь и GUID.");
        Undo.PerformRedo();
        Check(FileExists(renamed) && !FileExists(path) && AssetDatabase.AssetPathToGUID(renamed) == guid,
            "Redo переименования не сохранил GUID.");
    }

    static void CheckCreationAndFieldUndo(string folder)
    {
        string witnessPath = folder + "/Witness.asset";
        var witness = (Stage042Fixture)GameDataStore.Create(typeof(Stage042Fixture), witnessPath);
        string path = folder + "/FieldUndo.asset";
        Undo.IncrementCurrentGroup();
        var source = (Stage042Fixture)GameDataStore.Create(typeof(Stage042Fixture), path);
        string guid = AssetDatabase.AssetPathToGUID(path);
        using (var data = new SerializedObject(witness))
        {
            data.FindProperty("link").objectReferenceValue = source;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        AssetDatabase.SaveAssetIfDirty(witness);
        Check(GameDataStore.SetValues(new List<ScriptableObject> { source }, "price", 81) == 1,
            "Не удалось изменить созданный ассет.");
        AssetDatabase.SaveAssetIfDirty(source);
        Undo.FlushUndoRecordObjects();
        Undo.PerformUndo();
        source = AssetDatabase.LoadAssetAtPath<Stage042Fixture>(path);
        Check(source != null && source.price == 10, "Undo поля после сохранения не вернул исходное значение.");
        Undo.PerformUndo();
        Check(!FileExists(path), "Undo создания после Undo поля оставил файл.");
        Undo.PerformRedo();
        source = AssetDatabase.LoadAssetAtPath<Stage042Fixture>(path);
        Check(source != null && source.price == 10 && AssetDatabase.AssetPathToGUID(path) == guid,
            "Redo создания после Undo поля не восстановил исходный ассет.");
        Undo.PerformRedo();
        source = AssetDatabase.LoadAssetAtPath<Stage042Fixture>(path);
        Check(source != null && source.price == 81 && AssetDatabase.AssetPathToGUID(path) == guid,
            "Redo поля после Redo создания не восстановил значение.");
        AssetDatabase.ImportAsset(witnessPath, ImportAssetOptions.ForceUpdate);
        witness = AssetDatabase.LoadAssetAtPath<Stage042Fixture>(witnessPath);
        Check(witness != null && witness.link == source, "Цепочка Undo/Redo потеряла внешнюю ссылку.");
    }

    static void CheckDirtyAndRestrictedFields(string folder)
    {
        var source = (Stage042Fixture)GameDataStore.Create(typeof(Stage042Fixture), folder + "/Dirty.asset");
        using (var data = new SerializedObject(source))
        {
            data.FindProperty("price").intValue = 73;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorUtility.SetDirty(source);
        Check(EditorUtility.IsDirty(source), "Не удалось подготовить несохранённый ассет.");
        var copy = (Stage042Fixture)GameDataStore.Duplicate(source);
        Check(copy != null && copy.price == 73, "Дублирование несохранённого ассета потеряло правки.");
        using (var data = new SerializedObject(source))
        {
            Check(!GameDataStore.IsCell(data.FindProperty("options")), "Flags нельзя показывать как обычное перечисление.");
            Check(!GameDataStore.IsCell(data.FindProperty("largeNumber")), "ulong нельзя показывать как знаковое число.");
        }
        var selected = new List<ScriptableObject> { source };
        Reject(() => GameDataStore.SetValues(selected, "options", 1));
        Reject(() => GameDataStore.SetValues(selected, "largeNumber", 1));
        Reject(() => GameDataStore.SetValues(selected, "bounded", 99));
        Check(source.options == (Stage042Fixture.Options.First | Stage042Fixture.Options.Second)
            && source.largeNumber == ulong.MaxValue && source.bounded == 2, "Недоступное значение было изменено.");
    }

    static void CheckDiagnostics()
    {
        // Только временные объекты в памяти. Правило относится исключительно к тестовому типу.
        var item = ScriptableObject.CreateInstance<Вещь>();
        var dialogue = ScriptableObject.CreateInstance<Диалог>();
        var custom = ScriptableObject.CreateInstance<Stage042Fixture>();
        try
        {
            Check(!EditorUtility.IsPersistent(item) && !EditorUtility.IsPersistent(dialogue) && !EditorUtility.IsPersistent(custom),
                "Проверка диагностики должна использовать временные объекты.");
            using (var data = new SerializedObject(item))
            {
                data.FindProperty("_максимумВЯчейке").intValue = 0;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            var problems = ДиагностикаRunity.ПроверитьДанные(item);
            Check(problems.Any(p => p.поле == "_максимумВЯчейке" && p.важность == MessageType.Error),
                "Не найдена неверная вместимость вещи.");
            using (var data = new SerializedObject(item))
                Check(data.FindProperty("_максимумВЯчейке").intValue == 0, "Диагностика изменила вещь.");

            dialogue.реплики[0].переход = ПереходДиалога.КРеплике;
            dialogue.реплики[0].номерРеплики = 19;
            problems = ДиагностикаRunity.ПроверитьДанные(dialogue);
            Check(problems.Any(p => p.поле.EndsWith("номерРеплики", StringComparison.Ordinal)),
                "Не найден неверный переход реплики.");
            dialogue.реплики[0].ответы.Add(new ОтветДиалога { переход = ПереходДиалога.КРеплике, номерРеплики = -1 });
            problems = ДиагностикаRunity.ПроверитьДанные(dialogue);
            Check(problems.Any(p => p.поле.Contains("ответы") && p.поле.EndsWith("номерРеплики", StringComparison.Ordinal)),
                "Не найден неверный переход ответа.");
            Check(dialogue.реплики[0].номерРеплики == 19 && dialogue.реплики[0].ответы[0].номерРеплики == -1,
                "Диагностика изменила диалог.");

            if (!fixtureRuleRegistered)
            {
                ДиагностикаRunity.РегистрироватьДанные<Stage042Fixture>((asset, context) =>
                {
                    if (context.данные.FindProperty("price").intValue < 0)
                        context.Сообщить("price", "Проверка Stage042", "Цена недоступна.", "Укажите положительную цену.");
                });
                fixtureRuleRegistered = true;
            }
            Check(!ДиагностикаRunity.ПроверитьДанные(custom).Any(p => p.причина == "Проверка Stage042"),
                "Правило сработало для корректной цены.");
            custom.price = -1;
            custom.bounded = 99;
            problems = ДиагностикаRunity.ПроверитьДанные(custom);
            Check(problems.Any(p => p.поле == "price" && p.причина == "Проверка Stage042"), "Пользовательское правило не вызвано.");
            Check(problems.Any(p => p.поле == "required" && p.важность == MessageType.Error), "Обязательная ссылка не проверена.");
            Check(problems.Any(p => p.поле == "bounded" && p.важность == MessageType.Warning), "Диапазон не проверен.");
            Check(custom.price == -1 && custom.bounded == 99 && custom.required == null, "Диагностика изменила пользовательский объект.");
            custom.required = item;
            custom.bounded = 2;
            problems = ДиагностикаRunity.ПроверитьДанные(custom);
            Check(!problems.Any(p => p.поле == "required" || p.поле == "bounded"), "Исправленные поля всё ещё отмечены.");
        }
        finally
        {
            Object.DestroyImmediate(custom);
            Object.DestroyImmediate(dialogue);
            Object.DestroyImmediate(item);
        }
    }

    public static void Run()
    {
        Check(Application.isBatchMode && Application.dataPath.Contains("/RunityTemp/"),
            "Запускайте только в проверочном проекте RunityTemp.");
        string folder = "Assets/Stage042GameData-" + Guid.NewGuid().ToString("N");
        string folderGuid = AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
        Check(!string.IsNullOrEmpty(folderGuid), "Не удалось создать папку проверки.");
        Stage042Fixture transient = null;
        try
        {
            var first = (Stage042Fixture)GameDataStore.Create(typeof(Stage042Fixture), folder + "/First.asset");
            var second = (Stage042Fixture)GameDataStore.Create(typeof(Stage042Fixture), folder + "/Second.asset");
            Check(first != null && second != null, "Создание пользовательского ScriptableObject.");
            Check(GameDataStore.IsEditable(first) && GameDataStore.IsStandalone(first), "Основной ассет должен редактироваться.");
            SetReference(second, first);
            string originalPath = AssetDatabase.GetAssetPath(first);
            string originalGuid = AssetDatabase.AssetPathToGUID(originalPath);
            Check(!string.IsNullOrEmpty(originalGuid), "У ассета отсутствует GUID.");

            var copy = (Stage042Fixture)GameDataStore.Duplicate(second);
            Check(copy != null && copy != second && copy.link == first, "Копия потеряла ссылку на исходный ассет.");
            Check(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(copy)) !=
                AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(second)), "У копии должен быть новый GUID.");
            Check(copy.lines.Count == 1 && copy.lines[0].text == "Реплика", "Копия потеряла вложенные данные.");

            GameDataStore.Rename(first, "Renamed");
            string renamedPath = AssetDatabase.GetAssetPath(first);
            Check(renamedPath != originalPath && AssetDatabase.AssetPathToGUID(renamedPath) == originalGuid,
                "Переименование изменило GUID или не переместило файл.");
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(renamedPath, ImportAssetOptions.ForceUpdate);
            var reloaded = AssetDatabase.LoadAssetAtPath<Stage042Fixture>(renamedPath);
            Check(reloaded != null && second.link == reloaded && copy.link == reloaded,
                "После импорта потеряны ссылки на переименованный ассет.");

            // Поиск ограничен выбранной папкой, включая вложенные ассеты.
            var nested = ScriptableObject.CreateInstance<Stage042Fixture>();
            nested.name = "Embedded";
            AssetDatabase.AddObjectToAsset(nested, second);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(second));
            var found = GameDataStore.FindAssets(typeof(Stage042Fixture), new[] { folder });
            Check(found.Contains(first) && found.Contains(second) && found.Contains(copy) && found.Contains(nested),
                "Поиск пропустил основной или вложенный ассет.");
            Check(!GameDataStore.IsStandalone(nested), "Вложенный объект нельзя переименовать как отдельный файл.");
            Check(GameDataStore.IsEditable(nested), "Вложенный объект в Assets должен редактироваться.");
            Check(GameDataStore.SetValues(new List<ScriptableObject> { nested }, "price", 23) == 1 && nested.price == 23,
                "Не удалось изменить поле вложенного ассета.");

            var selected = new List<ScriptableObject> { first, second };
            Undo.IncrementCurrentGroup();
            int count = GameDataStore.SetValues(selected, "price", 42);
            Check(count == 2 && first.price == 42 && second.price == 42, "Массовое редактирование не применилось.");
            Check(first.InternalNumber == 17 && second.InternalNumber == 17 && second.link == first,
                "Массовая правка изменила посторонние данные.");
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Check(first.price == 10 && second.price == 10, "Undo не восстановил оба значения.");
            Undo.PerformRedo();
            Check(first.price == 42 && second.price == 42, "Redo не восстановил оба значения.");

            transient = ScriptableObject.CreateInstance<Stage042Fixture>();
            Check(!GameDataStore.IsEditable(transient), "Объект вне AssetDatabase не должен редактироваться.");
            Reject(() => GameDataStore.SetValues(new List<ScriptableObject> { first, transient }, "price", 99));
            Check(first.price == 42 && transient.price == 10, "Недопустимый объект вызвал частичную правку.");
            Reject(() => GameDataStore.SetValues(selected, "missingField", 99));
            Reject(() => GameDataStore.SetValues(selected, "price", "не число"));
            Check(first.price == 42 && second.price == 42, "Недопустимое поле или тип изменили ассеты.");

            Undo.IncrementCurrentGroup();
            Check(GameDataStore.SetValues(selected, "link", copy) == 2, "Не удалось записать ссылки.");
            Check(first.link == copy && second.link == copy, "Массовая запись ссылки неверна.");
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Check(first.link == null && second.link == first, "Undo ссылок не восстановил исходное состояние.");
            CheckFileUndo(folder);
            CheckCreationAndFieldUndo(folder);
            CheckDirtyAndRestrictedFields(folder);
            CheckDiagnostics();
            Debug.Log("STAGE042 PASS");
        }
        finally
        {
            if (transient != null) Object.DestroyImmediate(transient);
            // Удаляем только папку, созданную этим запуском.
            if (AssetDatabase.GUIDToAssetPath(folderGuid) == folder) AssetDatabase.DeleteAsset(folder);
        }
    }
}
#endif
