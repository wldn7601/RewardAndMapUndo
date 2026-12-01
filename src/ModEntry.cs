using System;
using System.Linq;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace RewardAndMapUndo;

[ModInitializer(nameof(Init))]
public static class ModEntry
{
    public const string Id = "RewardAndMapUndo";

    public static void Init()
    {
        UndoSettings.Load();
        try
        {
            Keybinds.Register();
        }
        catch (Exception e)
        {
            Log.Error($"[{Id}] keybind registration failed (hotkeys disabled): {e}");
        }
        ApplyPatches();
        Log.Info($"[{Id}] loaded");
    }

    /// <summary>
    /// Applies each patch class on its own instead of Harmony.PatchAll, so that if a game update
    /// renames or removes one target method, only the feature behind that patch stops working
    /// and the rest of the mod keeps running.
    /// </summary>
    private static void ApplyPatches()
    {
        // Unique Harmony id so other mods can identify / unpatch only our patches.
        var harmony = new Harmony("RewardAndMapUndo.harmony");
        Type[] patchClasses = AccessTools.GetTypesFromAssembly(typeof(ModEntry).Assembly)
            .Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), inherit: false).Length > 0)
            .ToArray();

        int failed = 0;
        foreach (Type type in patchClasses)
        {
            try
            {
                harmony.CreateClassProcessor(type).Patch();
            }
            catch (Exception e)
            {
                failed++;
                Log.Error($"[{Id}] patch {type.Name} could not be applied (this game version may have changed it): {e.GetBaseException().Message}");
            }
        }
        Log.Info($"[{Id}] patches applied: {patchClasses.Length - failed}/{patchClasses.Length}");
    }
}
