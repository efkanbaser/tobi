using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>The look of the control panel: colours, letters, line icons and the switch (Phase 8).</summary>
internal static class PanelParts
{
    public static readonly Color Cream = new("faf7f0"), Paper = new("fffefa"), Ink = new("26332c"), Soft = new("56635a"), Green = new("245843"),
        GreenDark = new("1c4534"), Mint = new("e9f0dd"), MintDark = new("dde8cd"), Line = new("d3d8c7"), Hair = new("e6e8db"), Bar = new("dfe2d4"), Off = new("7f8a80"),
        Faint = new("8d968d");

    static readonly Dictionary<string, Font> fonts = new();
    static readonly Dictionary<string, Texture2D> icons = new();

    /// <summary>Regular, SemiBold or Bold (content/fonts); without the file the letters of the engine.</summary>
    public static Font Letters(string weight)
    {
        if (fonts.TryGetValue(weight, out Font font)) return font;
        string path = $"res://content/fonts/OpenSans-{weight}.ttf";
        font = ResourceLoader.Exists(path) ? GD.Load<Font>(path) : ThemeDB.FallbackFont;
        return fonts[weight] = font;
    }

    // Lines in a field of 24 x 24.
    static readonly Dictionary<string, string> Lines = new()
    {
        ["tobi"] = "M4 11l8-7 8 7v8a1 1 0 0 1-1 1h-4v-6H9v6H5a1 1 0 0 1-1-1z",
        ["play"] = "M5 12a7 7 0 1 0 14 0a7 7 0 1 0-14 0M7 7c3 2 4 7 2 11M17 7c-3 1-7 2-11 5M18 14c-3-1-7 0-9 4",
        ["mind"] = "M12 20s-7-4.4-7-10a4 4 0 0 1 7-2.6A4 4 0 0 1 19 10c0 5.6-7 10-7 10z",
        ["habits"] = "M4 7h10M18 7h2M4 17h2M10 17h10M14 7a2 2 0 1 0 4 0a2 2 0 1 0-4 0M6 17a2 2 0 1 0 4 0a2 2 0 1 0-4 0",
        ["touch"] = "M8 12V6a1.5 1.5 0 0 1 3 0v5M11 10V4.500a1.500 1.500 0 0 1 3 0V11M14 11V6.500a1.500 1.500 0 0 1 3 0V14c0 4-2 6.500-5.500 6.500S7 18.500 5 15l-1.200-2.200a1.500 1.500 0 0 1 2.600-1.500L8 13.500",
        ["sounds"] = "M4 10v4h4l5 4V6l-5 4zM16.500 9a4 4 0 0 1 0 6M19 6.500a8 8 0 0 1 0 11",
        ["quiet"] = "M19 14.500A7.500 7.500 0 1 1 10 5a6 6 0 0 0 9 9.500z",
        ["desktop"] = "M4 5h16v11H4zM9 20h6M12 16v4M7 8h3v3H7zM13 8h4",
        ["general"] = "M9 12a3 3 0 1 0 6 0a3 3 0 1 0-6 0M12 3v3M12 18v3M3 12h3M18 12h3M5.600 5.600l2.100 2.100M16.300 16.300l2.100 2.100M18.400 5.600l-2.100 2.100M7.700 16.300l-2.100 2.100",
        ["walk"] = "M8.500 18.500c-1.800 0-2.300-1.700-1-3L10 13a2.800 2.800 0 0 1 4 0l2.500 2.500c1.300 1.300.8 3-1 3-1.300 0-2-.6-3.500-.6s-2.200.6-3.500.6zM5 10.500a1.300 1.700 0 1 0 2.600 0a1.300 1.700 0 1 0-2.600 0M8.700 6.500a1.300 1.800 0 1 0 2.600 0a1.300 1.800 0 1 0-2.600 0M12.700 6.500a1.300 1.800 0 1 0 2.600 0a1.300 1.800 0 1 0-2.600 0M16.400 10.500a1.300 1.700 0 1 0 2.600 0a1.300 1.700 0 1 0-2.600 0",
        ["here"] = "M12 21s6-5.500 6-11a6 6 0 0 0-12 0c0 5.500 6 11 6 11zM10 10a2 2 0 1 0 4 0a2 2 0 1 0-4 0",
        ["paw"] = "M4 13l4-4 4 2h5.500a1.500 1.500 0 0 1 0 3H13M4 13v5l3 2h7l5-4",
        ["pounce"] = "M4 18c2-9 9-12 14-6M18 7v5h-5",
        ["fly"] = "M12 11v7M12 11c-5-6-9-2-5 1 2 1 5-1 5-1zM12 11c5-6 9-2 5 1-2 1-5-1-5-1zM10 5l1 2M14 5l-1 2",
        ["type"] = "M3 7h18v10H3zM6 10h.1M9 10h.1M12 10h.1M15 10h.1M18 10h.1M7 14h10",
        ["groom"] = "M12 4s6 6.500 6 10.500a6 6 0 0 1-12 0C6 10.500 12 4 12 4z",
        ["scratch"] = "M5 19L7 6l5 5 5-5 2 13M9.500 15h.1M14.500 15h.1",
        ["knead"] = "M5 13a3 3 0 0 1 6 0v3H5zM13 13a3 3 0 0 1 6 0v3h-6zM3 20h18M8 6v2M16 6v2",
        ["shake"] = "M8 5c-3 4 3 6 0 14M12 5c-3 4 3 6 0 14M16 5c-3 4 3 6 0 14",
        ["stretch"] = "M3 12h18M7 8l-4 4 4 4M17 8l4 4-4 4",
        ["roll"] = "M19 12a7 7 0 1 1-2-5M17 3v4h-4",
        ["tailChase"] = "M5 9a7.500 7.500 0 0 1 14 1M19 15a7.500 7.500 0 0 1-14-1M19 5v5h-5M5 19v-5h5",
        ["rest"] = "M6 20c0-6 2-9 6-9s6 3 6 9zM8 11L7 5l4 3h2l4-3-1 6",
        ["sun"] = "M8 12a4 4 0 1 0 8 0a4 4 0 1 0-8 0M12 3v2M12 19v2M3 12h2M19 12h2M5.600 5.600l1.400 1.400M17 17l1.400 1.400M18.400 5.600L17 7M7 17l-1.400 1.400",
        ["next"] = "M9 5l7 7-7 7",
        ["more"] = "M6 9l6 6 6-6",
        ["less"] = "M6 15l6-6 6 6",
        ["window"] = "M4 5h16v14H4zM4 9.500h16M7 7.200h.1",
        ["eye"] = "M3 12s3.500-6 9-6 9 6 9 6-3.500 6-9 6-9-6-9-6zM9.500 12a2.500 2.500 0 1 0 5 0a2.500 2.500 0 1 0-5 0",
        ["run"] = "M13 3L5 13h6l-1 8 8-10h-6z",
        ["alarm"] = "M12 5v9M12 18.500h.1",
        ["angry"] = "M9.500 4v5.500H4M14.500 4v5.500H20M9.500 20v-5.500H4M14.500 20v-5.500H20",
    };

    /// <summary>A white line icon (the theme colours it).</summary>
    public static Texture2D Icon(string id)
    {
        if (icons.TryGetValue(id, out Texture2D icon)) return icon;
        if (!Lines.TryGetValue(id, out string lines)) return null;
        return icons[id] = Draw($"<svg xmlns='http://www.w3.org/2000/svg' width='24' height='24' viewBox='0 0 24 24'><path d='{lines}' fill='none' stroke='#ffffff' stroke-width='1.8' stroke-linecap='round' stroke-linejoin='round'/></svg>", 3f);
    }

    static Texture2D Draw(string svg, float scale)
    {
        var picture = new Image();
        if (picture.LoadSvgFromString(svg, scale) != Error.Ok) return null;
        picture.GenerateMipmaps();
        return ImageTexture.CreateFromImage(picture);
    }

    /// <summary>The round handle of a slider.</summary>
    public static Texture2D Knob(Color fill)
    {
        string key = "knob" + fill.ToHtml(false);
        if (icons.TryGetValue(key, out Texture2D knob)) return knob;
        var picture = new Image();
        picture.LoadSvgFromString($"<svg xmlns='http://www.w3.org/2000/svg' width='20' height='20'><circle cx='10' cy='10' r='9' fill='#{fill.ToHtml(false)}'/><circle cx='10' cy='10' r='3.500' fill='#fffefa'/></svg>", 4f);
        picture.GenerateMipmaps();
        var texture = ImageTexture.CreateFromImage(picture);
        texture.SetSizeOverride(new Vector2I(20, 20));
        return icons[key] = texture;
    }

    public static StyleBoxFlat Flat(Color fill, Color border, int borderWidth, int radius = 10, int side = 10, int above = 5)
    {
        var style = new StyleBoxFlat { BgColor = fill, BorderColor = border, AntiAliasingSize = 0.7f };
        style.SetBorderWidthAll(borderWidth);
        style.SetCornerRadiusAll(radius);
        style.ContentMarginLeft = style.ContentMarginRight = side;
        style.ContentMarginTop = style.ContentMarginBottom = above;
        return style;
    }

    /// <summary>The five looks of a button, and the colours of its letters and icon.</summary>
    public static void Dress(Button b, Color fill, Color border, Color hover, Color ink, int radius, int side = 12, int above = 6)
    {
        int line = border.A > 0f ? 1 : 0;
        b.AddThemeStyleboxOverride("normal", Flat(fill, border, line, radius, side, above));
        b.AddThemeStyleboxOverride("hover", Flat(hover, border.A > 0f ? Green : border, line, radius, side, above));
        b.AddThemeStyleboxOverride("pressed", Flat(hover.Darkened(0.05f), border.A > 0f ? Green : border, line, radius, side, above));
        b.AddThemeStyleboxOverride("hover_pressed", Flat(hover.Darkened(0.05f), border.A > 0f ? Green : border, line, radius, side, above));
        b.AddThemeStyleboxOverride("disabled", Flat(new Color(fill, fill.A * 0.5f), new Color(border, border.A * 0.6f), line, radius, side, above));
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" })
        {
            b.AddThemeColorOverride($"icon_{state}_color", ink);
            b.AddThemeColorOverride(state == "normal" ? "font_color" : $"font_{state}_color", ink);
        }
        b.AddThemeColorOverride("icon_disabled_color", new Color(Faint, 0.8f));
        b.AddThemeColorOverride("font_disabled_color", Faint);
    }

    public static Label Text(string text, int size = 15, string weight = "Regular", Color? ink = null, bool wrap = false)
    {
        var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeFontOverride("font", Letters(weight));
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", ink ?? Ink);
        if (!wrap) return label;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return label;
    }

    public static VBoxContainer Column(int gap)
    {
        var box = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", gap);
        return box;
    }

    public static HBoxContainer Row(int gap)
    {
        var box = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", gap);
        return box;
    }

    public static MarginContainer Inset(int left, int top, int right, int bottom)
    {
        var box = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("margin_left", left);
        box.AddThemeConstantOverride("margin_top", top);
        box.AddThemeConstantOverride("margin_right", right);
        box.AddThemeConstantOverride("margin_bottom", bottom);
        return box;
    }
}

/// <summary>An on/off switch; its knob slides over.</summary>
public partial class PanelSwitch : BaseButton
{
    float at;

    public PanelSwitch()
    {
        ToggleMode = true;
        CustomMinimumSize = new Vector2(52, 30);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseDefaultCursorShape = CursorShape.PointingHand;
    }

    /// <summary>Shows a state without raising a signal. The first time it is just there.</summary>
    public void Show(bool on, bool atOnce)
    {
        if (ButtonPressed != on) SetPressedNoSignal(on);
        if (atOnce) at = on ? 1f : 0f;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        float goal = ButtonPressed ? 1f : 0f;
        if (at == goal) return;
        at = Mathf.MoveToward(at, goal, (float)delta / 0.12f);
        QueueRedraw();
    }

    public override void _Draw()
    {
        float middle = Size.Y * 0.5f, x = Mathf.Lerp(15f, 37f, Mathf.SmoothStep(0f, 1f, at));
        Color track = PanelParts.Off.Lerp(PanelParts.Green, at);
        if (Disabled) track = new Color(track, 0.4f);
        else if (IsHovered()) track = track.Darkened(0.08f);
        DrawStyleBox(PanelParts.Flat(track, track, 0, 15), new Rect2(0, middle - 15, 52, 30));
        DrawCircle(new Vector2(x, middle), 11f, PanelParts.Paper, true, -1f, true);
        if (HasFocus()) DrawStyleBox(FocusRing, new Rect2(-3, middle - 18, 58, 36));
    }

    static StyleBoxFlat FocusRing
    {
        get
        {
            var ring = PanelParts.Flat(new Color(0, 0, 0, 0), PanelParts.Green, 2, 18);
            ring.DrawCenter = false;
            return ring;
        }
    }
}
