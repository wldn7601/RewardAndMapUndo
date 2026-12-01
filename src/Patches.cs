using System;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;

namespace RewardAndMapUndo;

// Compatibility notes:
// - Every patch here is a Prefix that returns void (never skips the original method) or a Postfix,
//   so other mods patching the same methods keep working.
// - Every patch body is wrapped in try/catch so a failure here can never break the game flow.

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
        __result = SaveFiles.CaptureAfter(__result, __instance, save.StartTime);
    }
}

/// <summary>The player picked a node on the map.</summary>
[HarmonyPatch(typeof(RunManager), nameof(RunManager.EnterMapCoord))]
internal static class Patch_RunManager_EnterMapCoord
{
    private static void Prefix(MapCoord coord)
    {
        try
        {
            RunState? state = RunManager.Instance.DebugOnlyGetState();
            // Skip the first node of an act (the Ancient start node): there is nothing to go back to.
            if (state == null || state.VisitedMapCoords.Count == 0 || state.VisitedMapCoords.Contains(coord))
            {
                return;
            }
            UndoHistory.OnBeforeMapTravel(state.CurrentActIndex + 1, coord.row + 1);
        }
        catch (Exception e)
        {
            Log.Error($"[{ModEntry.Id}] EnterMapCoord patch: {e}");
        }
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
            if (eventModel is not AncientEventModel || __instance.IsPreFinished)
            {
                return;
            }
            if (RunManager.Instance.EventSynchronizer.Events.Any(e => !e.IsFinished))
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
        catch (Exception e)
        {
            Log.Error($"[{ModEntry.Id}] OnEventStateChanged patch: {e}");
        }
    }
}
