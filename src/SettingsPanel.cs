using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes.Screens.ModdingScreen;

namespace RewardAndMapUndo;

/// <summary>
/// Settings panel shown in the game's Mods screen when this mod is selected.
/// Changes are applied and saved immediately.
/// </summary>
internal static class SettingsPanel
{
    private const string PanelName = "RewardAndMapUndoSettingsPanel";

    public static void OnModInfoFilled(NModInfoContainer container, Mod mod)
    {
        Node? old = container.GetNodeOrNull(PanelName);
        if (old != null)
        {
            container.RemoveChild(old);
            old.QueueFree();
        }
        if (mod.manifest?.id == ModEntry.Id)
        {
            container.AddChild(Build());
        }
    }

    private static Control Build()
    {
        var panel = new PanelContainer
        {
            Name = PanelName,
            Position = new Vector2(0, 318),
            CustomMinimumSize = new Vector2(560, 0),
        };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.045f, 0.052f, 0.062f, 0.92f),
            BorderColor = new Color(0.32f, 0.34f, 0.38f, 0.9f),
            BorderWidthLeft = 1, BorderWidthTop = 1, BorderWidthRight = 1, BorderWidthBottom = 1,
            ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 10, ContentMarginBottom = 12,
        });

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        panel.AddChild(box);

        box.AddChild(MakeLabel(Text.SettingsTitle, 18, new Color(0.95f, 0.85f, 0.55f), FontType.Bold));

        box.AddChild(MakeToggle(Text.AncientUndoEnabled, UndoSettings.AncientUndoEnabled,
            v => UndoSettings.AncientUndoEnabled = v));
        box.AddChild(MakeToggle(Text.MapUndoEnabled, UndoSettings.MapUndoEnabled,
            v => UndoSettings.MapUndoEnabled = v));
        box.AddChild(MakeToggle(Text.ShowMapArrows, UndoSettings.ShowMapArrows,
            v => UndoSettings.ShowMapArrows = v));
        box.AddChild(MakeToggle(Text.ShowAncientArrows, UndoSettings.ShowAncientArrows,
            v => UndoSettings.ShowAncientArrows = v));

        Label hint = MakeLabel(Text.KeybindHint, 12, new Color(0.74f, 0.76f, 0.8f), FontType.Regular);
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        hint.CustomMinimumSize = new Vector2(530, 0);
        box.AddChild(hint);

        return panel;
    }

    private static CheckBox MakeToggle(string text, bool value, Action<bool> set)
    {
        var check = new CheckBox
        {
            Text = text,
            ButtonPressed = value,
            FocusMode = Control.FocusModeEnum.None,
        };
        check.AddThemeFontSizeOverride("font_size", 15);
        ApplyFont(check, FontType.Regular);
        check.Toggled += on =>
        {
            set(on);
            UndoSettings.Save();
        };
        return check;
    }

    private static Label MakeLabel(string text, int size, Color color, FontType font)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        ApplyFont(label, font);
        return label;
    }

    private static void ApplyFont(Control control, FontType type)
    {
        try
        {
            control.ApplyLocaleFontSubstitution(type, "font");
        }
        catch
        {
            // default theme font
        }
    }
}

[HarmonyPatch(typeof(NModInfoContainer), nameof(NModInfoContainer.Fill))]
internal static class Patch_NModInfoContainer_Fill
{
    private static void Postfix(NModInfoContainer __instance, Mod mod)
    {
        try
        {
            SettingsPanel.OnModInfoFilled(__instance, mod);
        }
        catch (Exception e)
        {
            Log.Error($"[{ModEntry.Id}] settings panel: {e}");
        }
    }
}
