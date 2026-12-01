using System;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;

namespace RewardAndMapUndo;

/// <summary>
/// Reads / writes the singleplayer run save file (current_run.save) exactly as stored on disk.
///
/// We deliberately work with the *file contents* rather than re-serializing the game objects:
/// some mods (e.g. RitsuLib-based ones) inject their own per-run data into the save file when it
/// is written and read it back in <see cref="RunSaveManager.LoadRunSave"/>. Copying the file and
/// restoring through LoadRunSave keeps that data in sync with the rest of the run.
/// </summary>
internal static class SaveFiles
{
    private static readonly AccessTools.FieldRef<SaveManager, RunSaveManager> RunSaveManagerRef =
        AccessTools.FieldRefAccess<SaveManager, RunSaveManager>("_runSaveManager");

    private static readonly AccessTools.FieldRef<RunSaveManager, ISaveStore> SaveStoreRef =
        AccessTools.FieldRefAccess<RunSaveManager, ISaveStore>("_saveStore");

    private static readonly Func<RunSaveManager, string> CurrentRunSavePath =
        AccessTools.MethodDelegate<Func<RunSaveManager, string>>(
            AccessTools.PropertyGetter(typeof(RunSaveManager), "CurrentRunSavePath"));

    /// <summary>Wraps the game's save task: once it has finished writing, copy the file.</summary>
    public static async Task CaptureAfter(Task original, RunSaveManager manager, long runStartTime)
    {
        await original;
        try
        {
            string? text = SaveStoreRef(manager).ReadFile(CurrentRunSavePath(manager));
            if (!string.IsNullOrEmpty(text))
            {
                UndoHistory.OnGameSaved(runStartTime, text);
            }
        }
        catch (Exception e)
        {
            Log.Error($"[{ModEntry.Id}] failed to copy run save: {e}");
        }
    }

    /// <summary>Writes a previously copied save back to current_run.save and loads it like "Continue".</summary>
    public static ReadSaveResult<SerializableRun> WriteAndLoad(string fileText)
    {
        RunSaveManager manager = RunSaveManagerRef(SaveManager.Instance);
        SaveStoreRef(manager).WriteFile(CurrentRunSavePath(manager), fileText);
        return SaveManager.Instance.LoadRunSave();
    }
}
