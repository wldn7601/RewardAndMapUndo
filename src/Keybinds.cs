using System;
using System.Collections.Generic;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;

namespace RewardAndMapUndo;

/// <summary>
/// Adds "Undo" / "Redo" rows to the game's own Settings -> Input screen so the player can
/// bind any key. Both start unbound (no default key), so nothing collides with vanilla keys
/// or other mods until the player chooses a key; the game itself swaps bindings if the
/// chosen key was already used by another remappable input.
/// </summary>
internal static class Keybinds
{
    // Unique, mod-prefixed action names.
    public static readonly StringName UndoAction = "reward_and_map_undo_undo";
    public static readonly StringName RedoAction = "reward_and_map_undo_redo";

    private static readonly StringName[] Actions = { UndoAction, RedoAction };

    private static readonly AccessTools.FieldRef<NInputManager, Dictionary<StringName, Key>> MKbMap =
        AccessTools.FieldRefAccess<NInputManager, Dictionary<StringName, Key>>("_mKbInputMap");

    private static readonly AccessTools.FieldRef<NInputManager, Dictionary<StringName, Key>> KbOnlyMap =
        AccessTools.FieldRefAccess<NInputManager, Dictionary<StringName, Key>>("_fKbInputMap");

    private static readonly AccessTools.FieldRef<NInputSettingsEntry, MegaLabel> EntryLabel =
        AccessTools.FieldRefAccess<NInputSettingsEntry, MegaLabel>("_inputLabel");

    /// <summary>Called once from the mod initializer (before any settings screen exists).</summary>
    public static void Register()
    {
        foreach (StringName action in Actions)
        {
            if (!InputMap.HasAction(action))
            {
                InputMap.AddAction(action);
            }
            AddTo(NInputManager.remappableMKbInputs, action);
            AddTo(NInputManager.remappableKbOnlyInputs, action);
        }
        // The entry looks up a vanilla loc key from this table; we replace the label text afterwards.
        NInputSettingsEntry.commandToLocTitle.TryAdd(UndoAction, "left");
        NInputSettingsEntry.commandToLocTitle.TryAdd(RedoAction, "right");
    }

    private static void AddTo(IReadOnlyList<StringName> list, StringName action)
    {
        if (list is ICollection<StringName> c && !c.Contains(action))
        {
            c.Add(action);
        }
        else if (list is not ICollection<StringName>)
        {
            Log.Warn($"[{ModEntry.Id}] cannot add {action} to remappable inputs");
        }
    }

    /// <summary>
    /// The game's rebind code reads <c>map[input]</c> directly, so our actions must exist in the
    /// key maps (as <see cref="Key.None"/> = unbound) before the player rebinds them.
    /// </summary>
    public static void EnsureInMaps(NInputManager manager)
    {
        foreach (StringName action in Actions)
        {
            MKbMap(manager)?.TryAdd(action, Key.None);
            KbOnlyMap(manager)?.TryAdd(action, Key.None);
        }
    }

    public static string? LabelFor(StringName action)
    {
        if (action == UndoAction) return Text.KeybindUndo;
        if (action == RedoAction) return Text.KeybindRedo;
        return null;
    }

    public static void ApplyLabel(NInputSettingsEntry entry)
    {
        string? text = LabelFor(entry.InputName);
        if (text == null)
        {
            return;
        }
        try
        {
            EntryLabel(entry)?.SetTextAutoSize(text);
        }
        catch (Exception e)
        {
            Log.Warn($"[{ModEntry.Id}] could not set keybind label: {e.Message}");
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void HandleInput(NGame game, InputEvent inputEvent)
    {
        if (TryHandle(inputEvent))
        {
            game.GetViewport()?.SetInputAsHandled();
        }
    }

    /// <summary>Returns true if the event was one of our actions (and handles it).</summary>
    public static bool TryHandle(InputEvent inputEvent)
    {
        if (inputEvent is not InputEventAction { Pressed: true } a)
        {
            return false;
        }
        if (a.Action == UndoAction)
        {
            return UndoHistory.Undo();
        }
        if (a.Action == RedoAction)
        {
            return UndoHistory.Redo();
        }
        return false;
    }
}

[HarmonyPatch(typeof(NInputManager), nameof(NInputManager.ModifyMKbKey))]
internal static class Patch_NInputManager_ModifyMKbKey
{
    private static void Prefix(NInputManager __instance)
    {
        try { Keybinds.EnsureInMaps(__instance); }
        catch (Exception e) { Log.Error($"[{ModEntry.Id}] keybind map: {e}"); }
    }
}

[HarmonyPatch(typeof(NInputManager), nameof(NInputManager.ModifyKbOnlyKey))]
internal static class Patch_NInputManager_ModifyKbOnlyKey
{
    private static void Prefix(NInputManager __instance)
    {
        try { Keybinds.EnsureInMaps(__instance); }
        catch (Exception e) { Log.Error($"[{ModEntry.Id}] keybind map: {e}"); }
    }
}

[HarmonyPatch(typeof(NInputSettingsEntry), nameof(NInputSettingsEntry._Ready))]
internal static class Patch_NInputSettingsEntry_Ready
{
    private static void Postfix(NInputSettingsEntry __instance)
    {
        try { Keybinds.ApplyLabel(__instance); }
        catch (Exception e) { Log.Error($"[{ModEntry.Id}] keybind label: {e}"); }
    }
}

[HarmonyPatch(typeof(NGame), nameof(NGame._Input))]
internal static class Patch_NGame_Input
{
    private static void Postfix(NGame __instance, InputEvent inputEvent)
    {
        try
        {
            Keybinds.HandleInput(__instance, inputEvent);
        }
        catch (Exception e)
        {
            Log.Error($"[{ModEntry.Id}] input: {e}");
        }
    }
}
