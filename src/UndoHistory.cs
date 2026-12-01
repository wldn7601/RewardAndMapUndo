using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace RewardAndMapUndo;

internal enum CheckpointKind
{
    MapPath,
    AncientReward,
}

/// <summary>
/// A point in the run we can jump back to. <see cref="SaveJson"/> is a full copy of a
/// game auto-save (the same data the game's own "Continue" button loads).
/// </summary>
internal sealed record Checkpoint(CheckpointKind Kind, int Act, int Floor, string SaveJson)
{
    public string Label => Kind == CheckpointKind.MapPath ? Text.MapLabel(Act, Floor) : Text.AncientLabel(Act);

    public bool IsEnabled => Kind == CheckpointKind.MapPath ? UndoSettings.MapUndoEnabled : UndoSettings.AncientUndoEnabled;
}

/// <summary>
/// Keeps an undo/redo history of the player's map-path choices and Ancient reward choices.
///
/// How it works: the game auto-saves when entering a room, when a combat ends and when an
/// Ancient event is finished. We keep an in-memory copy of the latest auto-save. Right before
/// the player commits a choice (travelling to a map node / finishing an Ancient), that copy
/// is the state *before* the choice, so we push it onto the undo stack. Undo reloads it
/// exactly like "Save &amp; Quit -> Continue" would, so the whole run state (deck, gold, HP,
/// relics, potions and every RNG stream) goes back to that moment.
/// </summary>
internal static class UndoHistory
{
    private static readonly List<Checkpoint> _undo = new();
    private static readonly List<Checkpoint> _redo = new();

    /// <summary>JSON of the most recent singleplayer run save written by the game.</summary>
    private static string? _lastSaveJson;

    /// <summary>Identifies which run the history belongs to (run start time).</summary>
    private static long _runKey = -1;

    /// <summary>Raised whenever the history or availability changes (UI refresh).</summary>
    public static event Action? Changed;

    public static bool IsRestoring { get; private set; }

    public static Checkpoint? NextUndo => _undo.Count > 0 && _undo[^1].IsEnabled ? _undo[^1] : null;
    public static Checkpoint? NextRedo => _redo.Count > 0 && _redo[^1].IsEnabled ? _redo[^1] : null;

    public static bool IsSingleplayerRunActive
    {
        get
        {
            RunManager rm = RunManager.Instance;
            return rm.IsInProgress
                   && !rm.IsGameOver
                   && rm.NetService?.Type == NetGameType.Singleplayer;
        }
    }

    public static bool CanAct =>
        !IsRestoring
        && IsSingleplayerRunActive
        && !IsChangingRooms()
        && !IsMapTraveling();

    // RunManager.IsChangingRooms only exists in newer game versions (0.113+), so it is looked up
    // by reflection; on older versions this check is skipped (IsTraveling still guards travel).
    private static readonly Func<RunManager, bool>? IsChangingRoomsGetter =
        AccessTools.PropertyGetter(typeof(RunManager), "IsChangingRooms") is { } getter
            ? AccessTools.MethodDelegate<Func<RunManager, bool>>(getter)
            : null;

    private static bool IsChangingRooms()
    {
        try
        {
            return IsChangingRoomsGetter?.Invoke(RunManager.Instance) == true;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsMapTraveling()
    {
        try
        {
            // NMapScreen.Instance dereferences NRun's GlobalUi, which is null while a run is being (re)built.
            return NMapScreen.Instance?.IsTraveling == true;
        }
        catch (NullReferenceException)
        {
            return false;
        }
    }

    static UndoHistory()
    {
        UndoSettings.Changed += ApplySettings;
    }

    // ---------------------------------------------------------------- capture

    /// <summary>Called after every singleplayer run save the game writes, with the file's contents.</summary>
    public static void OnGameSaved(long runStartTime, string saveFileText)
    {
        if (runStartTime != _runKey)
        {
            // Another run than the one in memory: either "Continue" after restarting the game
            // (restore that run's stored history) or a different run (start empty).
            _undo.Clear();
            _redo.Clear();
            _runKey = runStartTime;
            if (HistoryStore.TryLoad(runStartTime, _undo, _redo))
            {
                ApplySettingsCore();
                Log.Info($"[{ModEntry.Id}] restored history (undo={_undo.Count}, redo={_redo.Count})");
            }
            Changed?.Invoke();
        }
        _lastSaveJson = saveFileText;
    }

    private static void Persist() => HistoryStore.Save(_runKey, _undo, _redo);

    /// <summary>The player is about to travel to <paramref name="act"/>/<paramref name="floor"/>.</summary>
    public static void OnBeforeMapTravel(int act, int floor)
    {
        if (UndoSettings.MapUndoEnabled)
        {
            Push(CheckpointKind.MapPath, act, floor);
        }
    }

    /// <summary>The player just finished choosing an Ancient's reward.</summary>
    public static void OnBeforeAncientFinished(int act, int floor)
    {
        if (UndoSettings.AncientUndoEnabled)
        {
            Push(CheckpointKind.AncientReward, act, floor);
        }
    }

    private static void Push(CheckpointKind kind, int act, int floor)
    {
        if (IsRestoring || _lastSaveJson == null || !IsSingleplayerRunActive)
        {
            return;
        }
        _undo.Add(new Checkpoint(kind, act, floor, _lastSaveJson));
        Trim();
        // A new choice invalidates the redo branch.
        _redo.Clear();
        Log.Info($"[{ModEntry.Id}] checkpoint: {kind} act {act} floor {floor} (undo={_undo.Count})");
        Persist();
        Changed?.Invoke();
    }

    private static void Trim()
    {
        int limit = UndoSettings.StepLimit;
        while (_undo.Count > limit)
        {
            _undo.RemoveAt(0);
        }
        while (_redo.Count > limit)
        {
            _redo.RemoveAt(0);
        }
    }

    private static void ApplySettings()
    {
        ApplySettingsCore();
        if (_runKey != -1)
        {
            Persist();
        }
        Changed?.Invoke();
    }

    private static void ApplySettingsCore()
    {
        // Drop history of features that were switched off, then apply the step limit.
        _undo.RemoveAll(c => !c.IsEnabled);
        _redo.RemoveAll(c => !c.IsEnabled);
        Trim();
    }

    // ---------------------------------------------------------------- undo / redo

    /// <returns>true if an undo was started.</returns>
    public static bool Undo()
    {
        Checkpoint? target = NextUndo;
        if (!CanAct || target == null || _lastSaveJson == null)
        {
            return false;
        }
        _undo.RemoveAt(_undo.Count - 1);
        // Remember where we are now so Redo can bring us back.
        _redo.Add(target with { SaveJson = _lastSaveJson });
        Trim();
        Persist();
        Log.Info($"[{ModEntry.Id}] undo: {target.Kind} act {target.Act} floor {target.Floor}");
        _ = RestoreAsync(target.SaveJson);
        return true;
    }

    /// <returns>true if a redo was started.</returns>
    public static bool Redo()
    {
        Checkpoint? target = NextRedo;
        if (!CanAct || target == null || _lastSaveJson == null)
        {
            return false;
        }
        _redo.RemoveAt(_redo.Count - 1);
        _undo.Add(target with { SaveJson = _lastSaveJson });
        Trim();
        Persist();
        Log.Info($"[{ModEntry.Id}] redo: {target.Kind} act {target.Act} floor {target.Floor}");
        _ = RestoreAsync(target.SaveJson);
        return true;
    }

    /// <summary>
    /// Reloads the run from a save JSON, mirroring the game's own "Continue" flow.
    /// </summary>
    private static async Task RestoreAsync(string json)
    {
        IsRestoring = true;
        Changed?.Invoke();
        try
        {
            Task? pending = SaveManager.Instance.CurrentRunSaveTask;
            if (pending != null)
            {
                await pending;
            }

            NGame game = NGame.Instance!;
            await game.Transition.FadeOut();

            // Same order as quitting to the menu and pressing "Continue":
            // clean up the current run, then read the save file and set the run up from it.
            RunManager.Instance.CleanUp();
            ReadSaveResult<SerializableRun> result = SaveFiles.WriteAndLoad(json);
            if (!result.Success || result.SaveData == null)
            {
                Log.Error($"[{ModEntry.Id}] could not load checkpoint: {result.Status} {result.ErrorMessage}");
                await game.Transition.FadeIn();
                return;
            }
            SerializableRun save = result.SaveData;
            RunState state = RunState.FromSerializable(save);
            // Also writes the restored state to current_run.save (so Save & Quit keeps it).
            await RunManager.Instance.SetUpSavedSingleplayer(state, save);
            game.ReactionContainer.InitializeNetworking(new NetSingleplayerGameService());
            await game.LoadRun(state, save.PreFinishedRoom);

            await game.Transition.FadeIn();
        }
        catch (Exception e)
        {
            Log.Error($"[{ModEntry.Id}] restore failed: {e}");
        }
        finally
        {
            IsRestoring = false;
            Changed?.Invoke();
        }
    }
}
