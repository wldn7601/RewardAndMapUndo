using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;

namespace RewardAndMapUndo;

// Compatibility notes:
// - Every patch here is a Prefix that returns void (never skips the original method) or a Postfix,
//   so other mods patching the same methods keep working.
// - A patch method itself touches no game API: it only calls an [NoInlining] *Impl method inside
//   try/catch. If a game update changes a member the Impl uses, the runtime fails when it compiles
//   the Impl, at the call site, i.e. inside our try — so only this feature stops working and the
//   game flow carries on. (A member used directly in the patch method would fail while the patch
//   method itself is compiled, outside any try, and break the game; see v0.115.0's
//   EventSynchronizer.Events change.)

/// <summary>Every run save goes through this overload; copy the file once it has been written.</summary>
[HarmonyPatch(typeof(RunSaveManager), nameof(RunSaveManager.SaveRun), typeof(SerializableRun), typeof(bool))]
internal static class Patch_RunSaveManager_SaveRun
{
    private static void Postfix(RunSaveManager __instance, SerializableRun save, bool isMultiplayer, ref Task __result)
    {
        if (isMultiplayer || __result == null)
        {
            return;
        }
        try
        {
            __result = Impl(__result, __instance, save);
        }
        catch (Exception e)
        {
            Log.Error($"[{ModEntry.Id}] SaveRun patch (undo snapshots disabled): {e}");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Task Impl(Task original, RunSaveManager manager, SerializableRun save) =>
        SaveFiles.CaptureAfter(original, manager, save.StartTime);
}

/// <summary>The player picked a node on the map.</summary>
[HarmonyPatch(typeof(RunManager), nameof(RunManager.EnterMapCoord))]
internal static class Patch_RunManager_EnterMapCoord
{
    private static void Prefix(MapCoord coord)
    {
        try
        {
            Impl(coord);
        }
        catch (Exception e)
        {
            Log.Error($"[{ModEntry.Id}] EnterMapCoord patch: {e}");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Impl(MapCoord coord)
    {
        RunState? state = RunManager.Instance.DebugOnlyGetState();
        // Skip the first node of an act (the Ancient start node): there is nothing to go back to.
        if (state == null || state.VisitedMapCoords.Count == 0 || state.VisitedMapCoords.Contains(coord))
        {
            return;
        }
        UndoHistory.OnBeforeMapTravel(state.CurrentActIndex + 1, coord.row + 1);
    }
}

/// <summary>
/// Fires when an event's state changes. When an Ancient event becomes finished (reward taken),
/// the game marks the room pre-finished and saves; our latest snapshot at this moment is the
/// room-entry save, i.e. the state before the reward was chosen.
/// </summary>
[HarmonyPatch(typeof(EventRoom), "OnEventStateChanged")]
internal static class Patch_EventRoom_OnEventStateChanged
{
    private static void Prefix(EventRoom __instance, EventModel eventModel)
    {
        try
        {
            Impl(__instance, eventModel);
        }
        catch (Exception e)
        {
            Log.Error($"[{ModEntry.Id}] OnEventStateChanged patch: {e}");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Impl(EventRoom room, EventModel eventModel)
    {
        if (eventModel is not AncientEventModel || room.IsPreFinished || !AllEventsFinished())
        {
            return;
        }
        RunState? state = RunManager.Instance.DebugOnlyGetState();
        if (state == null)
        {
            return;
        }
        UndoHistory.OnBeforeAncientFinished(state.CurrentActIndex + 1, state.ActFloor);
    }

    // EventSynchronizer.Events changed type between game versions (IReadOnlyList<EventModel> up to
    // v0.114, IEnumerable<EventModel> from v0.115), so it is read by reflection as a plain sequence.
    private static readonly PropertyInfo? EventsProperty = AccessTools.Property(typeof(EventSynchronizer), "Events");

    private static bool AllEventsFinished()
    {
        if (EventsProperty?.GetValue(RunManager.Instance.EventSynchronizer) is not IEnumerable events)
        {
            return true;
        }
        return events.OfType<EventModel>().All(e => e.IsFinished);
    }
}
