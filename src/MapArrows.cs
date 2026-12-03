using System;
using System.Collections.Generic;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace RewardAndMapUndo;

/// <summary>
/// A ◀ / ▶ pair attached to some screen. Each screen decides which checkpoints its arrows
/// may act on (<see cref="_accepts"/>) and when the pair is shown at all (<see cref="_shouldShow"/>).
/// Built from stock Godot nodes only, so no custom script registration is needed.
/// </summary>
internal sealed class ArrowBar
{
    private static readonly List<ArrowBar> Live = new();

    private readonly Control _root;
    private readonly Button _undo;
    private readonly Button _redo;
    private readonly Func<bool> _shouldShow;
    private readonly Func<Checkpoint, bool> _accepts;

    static ArrowBar()
    {
        UndoHistory.Changed += RefreshAll;
        UndoSettings.Changed += RefreshAll;
    }

    private ArrowBar(Node parent, string name, Action<Control> layout, Func<bool> shouldShow, Func<Checkpoint, bool> accepts)
    {
        _shouldShow = shouldShow;
        _accepts = accepts;

        var root = new HBoxContainer
        {
            Name = name,
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        root.AddThemeConstantOverride("separation", 16);
        layout(root);

        _undo = ArrowButton.Create(pointsRight: false, () => { if (Accepts(UndoHistory.NextUndo)) UndoHistory.Undo(); });
        _redo = ArrowButton.Create(pointsRight: true, () => { if (Accepts(UndoHistory.NextRedo)) UndoHistory.Redo(); });
        root.AddChild(_undo);
        root.AddChild(_redo);

        // Travel/room-change state has no event we can hook cheaply; poll while the screen exists.
        var timer = new Timer { WaitTime = 0.25, Autostart = true };
        timer.Timeout += Refresh;
        root.AddChild(timer);

        parent.AddChild(root);
        _root = root;
        Live.Add(this);
        root.TreeExiting += () => Live.Remove(this);
        Refresh();
    }

    public static void Attach(Node parent, string name, Action<Control> layout, Func<bool> shouldShow, Func<Checkpoint, bool> accepts)
    {
        if (parent.GetNodeOrNull(name) == null)
        {
            _ = new ArrowBar(parent, name, layout, shouldShow, accepts);
        }
    }

    private bool Accepts(Checkpoint? cp) => cp != null && _accepts(cp);

    private static void RefreshAll()
    {
        foreach (ArrowBar bar in Live.ToArray())
        {
            bar.Refresh();
        }
    }

    private void Refresh()
    {
        try
        {
            if (!GodotObject.IsInstanceValid(_root))
            {
                return;
            }
            bool show = UndoHistory.IsSingleplayerRunActive && _shouldShow();
            bool canAct = UndoHistory.CanAct;
            Checkpoint? undo = UndoHistory.NextUndo;
            Checkpoint? redo = UndoHistory.NextRedo;
            Apply(_undo, show, Accepts(undo) ? undo : null, Text.Undo, canAct);
            Apply(_redo, show, Accepts(redo) ? redo : null, Text.Redo, canAct);
        }
        catch (Exception e)
        {
            Log.Warn($"[{ModEntry.Id}] arrow refresh: {e.Message}");
        }
    }

    private static void Apply(Button button, bool show, Checkpoint? cp, string verb, bool canAct)
    {
        // Both arrows are always shown together; an arrow with nothing to do is dimmed.
        button.Visible = show;
        if (!show)
        {
            return;
        }
        button.TooltipText = cp != null ? $"{verb}: {cp.Label}" : $"{verb}: {Text.Nothing}";
        bool enabled = canAct && cp != null;
        if (button.Disabled == enabled)
        {
            button.Disabled = !enabled;
            ArrowButton.UpdateVisual(button);
        }
    }
}

/// <summary>Where the arrow pairs live.</summary>
internal static class ArrowPlacements
{
    /// <summary>Map screen: bottom-centre, acts on every kind of checkpoint.</summary>
    public static void AttachToMap(NMapScreen screen)
    {
        ArrowBar.Attach(screen, "RewardAndMapUndoArrows",
            layout: c =>
            {
                c.AnchorLeft = 0.5f; c.AnchorRight = 0.5f; c.AnchorTop = 1f; c.AnchorBottom = 1f;
                c.OffsetLeft = -200; c.OffsetRight = 200; c.OffsetTop = -96; c.OffsetBottom = -36;
                c.GrowHorizontal = Control.GrowDirection.Both;
                c.GrowVertical = Control.GrowDirection.Begin;
            },
            // Hidden when both undo features are switched off: the arrows would have nothing to do.
            shouldShow: () => UndoSettings.ShowMapArrows
                              && (UndoSettings.MapUndoEnabled || UndoSettings.AncientUndoEnabled),
            accepts: _ => true);
    }

    /// <summary>
    /// Ancient event room: bottom-centre, a little above the option bar. Only acts on the Ancient reward
    /// of this room, and only appears while the reward is chosen. After undoing, the redo is still
    /// available from the map screen arrows or the hotkey.
    /// </summary>
    public static void AttachToEventRoom(NEventRoom room)
    {
        ArrowBar.Attach(room, "RewardAndMapUndoAncientArrows",
            layout: c =>
            {
                // Centred horizontally, a little above the option bar (which starts ~130px from the bottom).
                c.AnchorLeft = 0.5f; c.AnchorRight = 0.5f; c.AnchorTop = 1f; c.AnchorBottom = 1f;
                c.OffsetLeft = -200; c.OffsetRight = 200; c.OffsetTop = -220; c.OffsetBottom = -166;
                c.GrowHorizontal = Control.GrowDirection.Both;
                c.GrowVertical = Control.GrowDirection.Begin;
            },
            shouldShow: () => UndoSettings.ShowAncientArrows
                              && UndoSettings.AncientUndoEnabled
                              && IsInAncientRoom(out int act)
                              // Only once this Ancient's reward has been chosen (hidden again after undoing it,
                              // so the arrows never cover the reward options).
                              && IsThisAncient(UndoHistory.NextUndo, act),
            accepts: cp => cp.Kind == CheckpointKind.AncientReward
                           && IsInAncientRoom(out int act)
                           && cp.Act == act);
    }

    private static bool IsThisAncient(Checkpoint? cp, int act) =>
        cp is { Kind: CheckpointKind.AncientReward } && cp.Act == act;

    private static bool IsInAncientRoom(out int act)
    {
        act = 0;
        RunState? state = RunManager.Instance.DebugOnlyGetState();
        if (state?.CurrentRoom is EventRoom { CanonicalEvent: AncientEventModel })
        {
            act = state.CurrentActIndex + 1;
            return true;
        }
        return false;
    }
}

[HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen._Ready))]
internal static class Patch_NMapScreen_Ready
{
    private static void Postfix(NMapScreen __instance)
    {
        try
        {
            ArrowPlacements.AttachToMap(__instance);
        }
        catch (Exception e)
        {
            Log.Error($"[{ModEntry.Id}] could not add map arrows: {e}");
        }
    }
}

[HarmonyPatch(typeof(NEventRoom), nameof(NEventRoom._Ready))]
internal static class Patch_NEventRoom_Ready
{
    private static void Postfix(NEventRoom __instance)
    {
        try
        {
            ArrowPlacements.AttachToEventRoom(__instance);
        }
        catch (Exception e)
        {
            Log.Error($"[{ModEntry.Id}] could not add ancient arrows: {e}");
        }
    }
}
