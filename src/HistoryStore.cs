using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using Godot;
using MegaCrit.Sts2.Core.Logging;

namespace RewardAndMapUndo;

/// <summary>
/// Persists the undo/redo history of the current run to
/// %AppData%/SlayTheSpire2/RewardAndMapUndo/history.json so it survives quitting the game
/// and pressing "Continue". Only one run's history is kept; it is identified by the run's
/// start time and ignored if it belongs to a different run.
/// </summary>
internal static class HistoryStore
{
    private static string FilePath => Path.Combine(OS.GetUserDataDir(), ModEntry.Id, "history.json");

    public static void Save(long runKey, IReadOnlyList<Checkpoint> undo, IReadOnlyList<Checkpoint> redo)
    {
        try
        {
            var o = new JsonObject
            {
                ["version"] = 1,
                ["run_start_time"] = runKey,
                ["undo"] = ToJson(undo),
                ["redo"] = ToJson(redo),
            };
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, o.ToJsonString());
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch (Exception e)
        {
            Log.Warn($"[{ModEntry.Id}] could not save undo history: {e.Message}");
        }
    }

    /// <returns>false if there is no stored history for this run.</returns>
    public static bool TryLoad(long runKey, List<Checkpoint> undo, List<Checkpoint> redo)
    {
        try
        {
            if (!File.Exists(FilePath)
                || JsonNode.Parse(File.ReadAllText(FilePath)) is not JsonObject o
                || o["run_start_time"]?.GetValue<long>() != runKey)
            {
                return false;
            }
            undo.AddRange(FromJson(o["undo"] as JsonArray));
            redo.AddRange(FromJson(o["redo"] as JsonArray));
            return true;
        }
        catch (Exception e)
        {
            Log.Warn($"[{ModEntry.Id}] could not read undo history: {e.Message}");
            undo.Clear();
            redo.Clear();
            return false;
        }
    }

    private static JsonArray ToJson(IReadOnlyList<Checkpoint> list)
    {
        var a = new JsonArray();
        foreach (Checkpoint c in list)
        {
            a.Add(new JsonObject
            {
                ["kind"] = c.Kind.ToString(),
                ["act"] = c.Act,
                ["floor"] = c.Floor,
                ["save"] = c.SaveJson,
            });
        }
        return a;
    }

    private static IEnumerable<Checkpoint> FromJson(JsonArray? a)
    {
        if (a == null)
        {
            yield break;
        }
        foreach (JsonNode? n in a)
        {
            if (n is JsonObject o
                && Enum.TryParse(o["kind"]?.GetValue<string>(), out CheckpointKind kind)
                && o["save"]?.GetValue<string>() is { Length: > 0 } save)
            {
                yield return new Checkpoint(kind, o["act"]?.GetValue<int>() ?? 0, o["floor"]?.GetValue<int>() ?? 0, save);
            }
        }
    }
}
