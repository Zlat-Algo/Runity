using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Runity.GameData.Editor
{
    // Unity Undo не восстанавливает операции AssetDatabase с файлами. Состояние
    // участвует в Undo, а файлы перемещаются по GUID после Undo/Redo.
    internal sealed class GameDataFileUndoState : ScriptableObject
    {
        public string guid, before, after, beforeName, stagedVersion;
        public bool creation, applied;
    }

    [InitializeOnLoad]
    internal static class GameDataFileUndo
    {
        static readonly Dictionary<GameDataFileUndoState, bool> States = new();
        static readonly Dictionary<GameDataFileUndoState, string> StagedVersions = new();

        static GameDataFileUndo()
        {
            Undo.undoRedoPerformed += Reconcile;
            // После перезагрузки домена Unity может сохранить скрытые объекты Undo.
            foreach (var state in Resources.FindObjectsOfTypeAll<GameDataFileUndoState>())
                if (state != null)
                {
                    States[state] = state.applied;
                    if (!string.IsNullOrEmpty(state.stagedVersion)) StagedVersions[state] = state.stagedVersion;
                }
        }

        static void Register(string guid, string before, string after, string beforeName, bool creation, string label)
        {
            var state = ScriptableObject.CreateInstance<GameDataFileUndoState>();
            state.hideFlags = HideFlags.HideAndDontSave;
            state.guid = guid; state.before = before; state.after = after;
            state.beforeName = beforeName; state.creation = creation; state.applied = false;
            Undo.IncrementCurrentGroup();
            Undo.RegisterCompleteObjectUndo(state, label);
            state.applied = true;
            States[state] = true;
            Undo.FlushUndoRecordObjects();
            ReleaseAbandoned();
        }

        // Новая запись Undo уничтожает ветвь Redo. До этой точки скрытые
        // объекты и staged-файлы нужны Unity для возможного повтора.
        internal static void ReleaseAbandoned()
        {
            foreach (var state in States.Keys.Where(s => s != null && !States[s]).ToArray())
            {
                if (state.creation)
                {
                    string path = StagePath(state.guid);
                    try
                    {
                        if (!File.Exists(path) || !File.Exists(path + ".meta")) continue;
                        string meta = File.ReadAllText(path + ".meta");
                        if (!meta.Split('\n').Any(line => line.Trim() == "guid: " + state.guid)) continue;
                        if (!StagedVersions.TryGetValue(state, out string version) || RunityAssetVersion.FileVersion(path) != version)
                            continue;
                        File.Delete(path); File.Delete(path + ".meta");
                    }
                    catch (IOException e) { Debug.LogWarning("Runity: очистка Undo отложена. " + e.Message); continue; }
                    catch (UnauthorizedAccessException e) { Debug.LogWarning("Runity: " + e.Message); continue; }
                }
                Undo.ClearUndo(state);
                States.Remove(state);
                StagedVersions.Remove(state);
                Object.DestroyImmediate(state);
            }
        }

        internal static void Created(string path)
        {
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(guid)) throw new IOException("У созданного ассета отсутствует GUID.");
            Register(guid, "", path, "", true, "Создать игровой ассет");
        }

        internal static void Renamed(string guid, string before, string after, string beforeName)
        {
            SetName(after, Path.GetFileNameWithoutExtension(after));
            Register(guid, before, after, beforeName, false, "Переименовать игровой ассет");
        }

        internal static void SetName(string path, string name)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(path) as ScriptableObject;
            if (asset == null || asset.name == name) return;
            asset.name = name;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            GameDataStore.Saved(path);
        }

        static string StagePath(string guid) => Path.Combine(GameDataStore.Absolute("Library/RunityGameDataUndo"), guid + ".asset");

        // Перемещаем файл вместе с .meta. При ошибке второго перемещения возвращаем первый.
        static void MovePair(string from, string to)
        {
            if (!File.Exists(from) || !File.Exists(from + ".meta") || File.Exists(to) || File.Exists(to + ".meta"))
                throw new IOException("Исходный файл отсутствует или место назначения занято.");
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            AssetDatabase.DisallowAutoRefresh();
            try
            {
                File.Move(from, to);
                try { File.Move(from + ".meta", to + ".meta"); }
                catch { File.Move(to, from); throw; }
            }
            finally { AssetDatabase.AllowAutoRefresh(); }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        static void Apply(GameDataFileUndoState state, bool applied)
        {
            string current = AssetDatabase.GUIDToAssetPath(state.guid);
            if (state.creation)
            {
                if (applied)
                {
                    // AssetDatabase может ещё возвращать GUID недавно удалённого файла.
                    string destination = GameDataStore.Absolute(state.after);
                    if ((!string.IsNullOrEmpty(current) && File.Exists(GameDataStore.Absolute(current))) ||
                        File.Exists(destination) || File.Exists(destination + ".meta") || Directory.Exists(destination))
                        throw new IOException("Путь созданного ассета уже занят.");
                    if (!StagedVersions.TryGetValue(state, out string version) ||
                        RunityAssetVersion.FileVersion(StagePath(state.guid)) != version)
                        throw new IOException("Подготовленный файл Undo изменён. Redo остановлен.");
                    MovePair(StagePath(state.guid), destination);
                }
                else
                {
                    if (current != state.after) throw new IOException("Ассет перемещён после создания.");
                    // Сохраняем результат предыдущих Undo полей перед переносом файла.
                    if (AssetDatabase.LoadAllAssetsAtPath(current).Any(a => a != null && EditorUtility.IsDirty(a)))
                        GameDataStore.SaveFile(current);
                    MovePair(GameDataStore.Absolute(current), StagePath(state.guid));
                    state.stagedVersion = RunityAssetVersion.FileVersion(StagePath(state.guid));
                    StagedVersions[state] = state.stagedVersion;
                }
                return;
            }
            string from = applied ? state.before : state.after;
            string to = applied ? state.after : state.before;
            if (current != from) throw new IOException("Ассет перемещён после переименования.");
            string destinationGuid = AssetDatabase.AssetPathToGUID(to);
            bool sameName = string.Equals(from, to, StringComparison.OrdinalIgnoreCase);
            if ((!string.IsNullOrEmpty(destinationGuid) || File.Exists(GameDataStore.Absolute(to)) ||
                File.Exists(GameDataStore.Absolute(to) + ".meta")) && !(sameName &&
                (destinationGuid == state.guid || string.IsNullOrEmpty(destinationGuid) && Application.platform == RuntimePlatform.WindowsEditor)))
                throw new IOException("Путь переименованного ассета уже занят.");
            string error = GameDataStore.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(error)) throw new IOException(error);
            SetName(to, applied ? Path.GetFileNameWithoutExtension(to) : state.beforeName);
        }

        static void Reconcile()
        {
            // Сначала отменяем операции в обратном порядке, затем повторяем в прямом.
            var changed = States.Keys.Where(s => s != null && States[s] != s.applied).ToList();
            foreach (var state in changed.Where(s => !s.applied).Reverse().Concat(changed.Where(s => s.applied)))
            {
                try { Apply(state, state.applied); States[state] = state.applied; }
                catch (Exception e)
                {
                    state.applied = States[state];
                    Debug.LogWarning("Runity: Undo файловой операции остановлен. " + e.Message);
                }
            }
        }
    }
}
