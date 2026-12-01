using System;
using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Logging;

namespace RewardAndMapUndo;

/// <summary>
/// A hexagonal arrow button: the game's own end-turn button slab (loaded at runtime from the
/// game's data, nothing is redistributed) with a straight arrow drawn in code on top.
/// Falls back to a plain "◀"/"▶" text button if the texture is not found (e.g. after a game
/// update renames it).
/// </summary>
internal static class ArrowButton
{
    private const string SlabPath = "res://images/packed/combat_ui/end_turn_button.png";

    // Part of end_turn_button.png that holds the slab, and the width of its pointed ends.
    private static readonly Rect2 SlabRegion = new(46, 43, 420, 170);
    private const int SlabPointMargin = 72;

    public static readonly Vector2 Size = new(88, 54);

    private sealed class State
    {
        public Control? Visuals;
        public bool Hovered;
        public bool Down;
    }

    private static readonly ConditionalWeakTable<Button, State> States = new();

    /// <param name="pointsRight">false = ◀ (undo), true = ▶ (redo)</param>
    public static Button Create(bool pointsRight, Action onPressed)
    {
        var button = new Button
        {
            Visible = false,
            FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = Size,
        };
        var state = new State();
        States.Add(button, state);

        if (!TryApplySkin(button, state, pointsRight))
        {
            button.Text = pointsRight ? "▶" : "◀";
            button.AddThemeFontSizeOverride("font_size", 30);
            try { button.ApplyLocaleFontSubstitution(FontType.Bold, "font"); } catch { /* default font */ }
        }

        button.MouseEntered += () => { state.Hovered = true; UpdateVisual(button); };
        button.MouseExited += () => { state.Hovered = false; state.Down = false; UpdateVisual(button); };
        button.ButtonDown += () => { state.Down = true; UpdateVisual(button); };
        button.ButtonUp += () => { state.Down = false; UpdateVisual(button); };
        button.Pressed += onPressed;
        return button;
    }

    /// <summary>Call after changing <see cref="BaseButton.Disabled"/>.</summary>
    public static void UpdateVisual(Button button)
    {
        if (!States.TryGetValue(button, out State? s) || s.Visuals == null || !GodotObject.IsInstanceValid(s.Visuals))
        {
            return;
        }
        s.Visuals.Modulate = button.Disabled
            ? new Color(0.5f, 0.5f, 0.5f, 0.85f)
            : s.Hovered ? new Color(1.3f, 1.3f, 1.3f) : Colors.White;
        s.Visuals.Scale = !button.Disabled && s.Down ? new Vector2(0.94f, 0.94f) : Vector2.One;
    }

    /// <summary>A straight arrow (← or →) drawn with polygons: light fill + dark outline.</summary>
    private static Node2D MakeArrow(bool pointsRight)
    {
        // Left-pointing arrow centred on (0,0): head + shaft as one polygon.
        Vector2[] points =
        {
            new(-15, 0), new(-3, -12), new(-3, -5), new(15, -5),
            new(15, 5), new(-3, 5), new(-3, 12),
        };
        if (pointsRight)
        {
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new Vector2(-points[i].X, points[i].Y);
            }
        }

        var arrow = new Node2D { Name = "Arrow", Position = Size / 2 };
        arrow.AddChild(new Polygon2D
        {
            Polygon = points,
            Color = new Color(0.86f, 0.87f, 0.82f),
            Antialiased = true,
        });
        arrow.AddChild(new Line2D
        {
            Points = points,
            Closed = true,
            Width = 2.5f,
            DefaultColor = new Color(0.08f, 0.09f, 0.1f, 0.95f),
            JointMode = Line2D.LineJointMode.Round,
            Antialiased = true,
        });
        return arrow;
    }

    private static bool TryApplySkin(Button button, State state, bool pointsRight)
    {
        try
        {
            Texture2D? slabTex = ResourceLoader.Exists(SlabPath) ? ResourceLoader.Load<Texture2D>(SlabPath) : null;
            if (slabTex == null)
            {
                Log.Warn($"[{ModEntry.Id}] arrow textures not found, using plain buttons");
                return false;
            }

            // The button itself draws nothing; the visuals are children.
            var empty = new StyleBoxEmpty();
            foreach (string style in new[] { "normal", "hover", "pressed", "disabled", "focus" })
            {
                button.AddThemeStyleboxOverride(style, empty);
            }

            var visuals = new Control
            {
                Name = "Visuals",
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Size = Size,
                PivotOffset = Size / 2,
            };

            // Nine-patch keeps the pointed ends intact; draw at texture scale, then scale down.
            float scale = Size.Y / SlabRegion.Size.Y;
            var slab = new NinePatchRect
            {
                Name = "Slab",
                Texture = slabTex,
                RegionRect = SlabRegion,
                PatchMarginLeft = SlabPointMargin,
                PatchMarginRight = SlabPointMargin,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Size = new Vector2(Size.X / scale, SlabRegion.Size.Y),
                Scale = new Vector2(scale, scale),
            };

            visuals.AddChild(slab);
            visuals.AddChild(MakeArrow(pointsRight));
            button.AddChild(visuals);
            state.Visuals = visuals;
            return true;
        }
        catch (Exception e)
        {
            Log.Warn($"[{ModEntry.Id}] could not build arrow skin: {e.Message}");
            return false;
        }
    }
}
