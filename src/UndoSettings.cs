using System;
using System.IO;
using System.Text.Json.Nodes;
using Godot;
using MegaCrit.Sts2.Core.Logging;

namespace RewardAndMapUndo;

/// <summary>
/// Mod settings, stored in %AppData%/SlayTheSpire2/mod_configs/RewardAndMapUndo.json
/// (same folder other mods use). Written by hand with JsonNode so no reflection-based
/// serialization is needed.
/// </summary>
internal static class UndoSettings
{
    /// <summary>Only the most recent choice can be undone (and redone).</summary>
    public const int StepLimit = 1;

    public static bool AncientUndoEnabled { get; set; } = true;
    public static bool MapUndoEnabled { get; set; } = true;
    public static bool ShowMapArrows { get; set; } = true;
    public static bool ShowAncientArrows { get; set; } = true;

    public static event Action? Changed;

    private static string ConfigPath =>
        Path.Combine(OS.GetUserDataDir(), "mod_configs", ModEntry.Id + ".json");

    public static void Load()
    {
        try
        {
            if (!File.Exists(ConfigPath))
            {
                return;
            }
            if (JsonNode.Parse(File.ReadAllText(ConfigPath)) is not JsonObject o)
            {
                return;
            }
            AncientUndoEnabled = ReadBool(o, "ancient_undo_enabled", AncientUndoEnabled);
            MapUndoEnabled = ReadBool(o, "map_undo_enabled", MapUndoEnabled);
            ShowMapArrows = ReadBool(o, "show_map_arrows", ShowMapArrows);
            ShowAncientArrows = ReadBool(o, "show_ancient_arrows", ShowAncientArrows);
        }
        catch (Exception e)
        {
            Log.Warn($"[{ModEntry.Id}] could not read settings, using defaults: {e.Message}");
        }
    }

    public static void Save()
    {
        try
        {
            var o = new JsonObject
            {
                ["ancient_undo_enabled"] = AncientUndoEnabled,
                ["map_undo_enabled"] = MapUndoEnabled,
                ["show_map_arrows"] = ShowMapArrows,
                ["show_ancient_arrows"] = ShowAncientArrows,
            };
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
            File.WriteAllText(ConfigPath, o.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception e)
        {
            Log.Error($"[{ModEntry.Id}] could not save settings: {e.Message}");
        }
        Changed?.Invoke();
    }

    private static bool ReadBool(JsonObject o, string key, bool fallback)
    {
        try { return o[key]?.GetValue<bool>() ?? fallback; }
        catch { return fallback; }
    }
}
