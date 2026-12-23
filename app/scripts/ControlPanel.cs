using System;
using System.Collections.Generic;
using Godot;
using static Tobi.PanelParts;

namespace Tobi;

/// <summary>What the control panel shows. Main fills it in every refresh.</summary>
public sealed class PanelInfo
{
    /// <summary>What he is doing, and the mood of the day (both translated).</summary>
    public string Status = "", Mood = "", VoiceName = "";
    /// <summary>Something to tell for a few seconds, on whatever page; empty most of the time.</summary>
    public string Message = "";
    public bool Airborne, Quiet, Snooze, Hidden, CanStartWithSystem;
    public int Screens = 1;
    /// <summary>In the order of Brain.NeedNames, 0-1.</summary>
    public readonly double[] Needs = new double[4];
    public double Energetic = 0.5, Brave = 0.5, Clingy = 0.5;
    public bool TidySupported, TidyRunning, HasLast, HasFirst, HasRemembered;
    /// <summary>The options by id (Main.Options.cs).</summary>
    public readonly Dictionary<string, int> Values = new();

    public int this[string id] => Values.TryGetValue(id, out int value) ? value : 0;
}

/// <summary>
/// The control panel: a normal decorated native window titled "tobi" with a menu on the left and one page at a time. Closing or minimizing
/// it only hides it. The UI is built in code the first time it opens; the pages are in ControlPanel.Pages.cs, the look in PanelParts.cs.
/// </summary>
public partial class ControlPanel : Window
{
    // Logical size; the real window size is this times the screen scale.
    const int DesignWidth = 880, DesignHeight = 660;
    const int MenuWidth = 212;
    /// <summary>A button that asks "Sure?" waits this long for the second press.</summary>
    const long SureMs = 4000;

    public static readonly string[] PageNames = { "tobi", "play", "mind", "habits", "touch", "sounds", "quiet", "desktop", "general" };

    public Func<PanelInfo> Provider;
    public int RefreshMs = 120;

    /// <summary>A button was pressed: its id ("pet", "why", "quit", ...).</summary>
    public event Action<string> Acted;
    /// <summary>An option was changed: its id and the new value (Main.Options.cs).</summary>
    public event Action<string, int> OptionChanged;
    /// <summary>The user picked a purr recording file.</summary>
    public event Action<string> PurrPicked;
    /// <summary>A personality slider moved: its id (energetic, brave, clingy) and the new value (0-1).</summary>
    public event Action<string, double> PersonalityChanged;

    /// <summary>Developer capture: this scale instead of the one of the screen (0: off).</summary>
    public float TestScale;

    bool built, placed;
    float scale = 1f;
    long nextRefresh;
    string page = "tobi";
    FileDialog dialog;
    Button hideButton;
    readonly Dictionary<string, Button> menu = new();
    readonly Dictionary<string, Control> pages = new();
    /// <summary>What has to be brought up to date in every refresh; first = the panel was just built.</summary>
    readonly List<Action<PanelInfo, bool>> updates = new();
    bool first = true;
    readonly List<(Button Button, string Text, long Until)> asking = new();

    static long Ticks => (long)Time.GetTicksMsec();

    public ControlPanel()
    {
        Title = Strings.T("panel.windowTitle");
        Visible = false;
        Unresizable = true;
        Borderless = false;
        Transparent = false;
        TransparentBg = false;
        CloseRequested += () => Hide();
    }

    // ---------------------------------------------------------------- opening

    /// <summary>Shows the panel (centered on the screen under the mouse the first time) and brings it to the front.</summary>
    public void Open(Vector2I mouse)
    {
        if (!Visible)
        {
            int screen = ScreenAt(mouse);
            scale = TestScale > 0f ? TestScale : ScaleFor(screen);
            if (!built) Build();
            ApplyScale(screen);
            if (!placed)
            {
                Rect2I usable = DisplayServer.ScreenGetUsableRect(screen);
                Position = usable.Position + (usable.Size - Size) / 2;
                placed = true;
            }
            nextRefresh = 0;
            Show();
        }
        if (Mode == ModeEnum.Minimized) Mode = ModeEnum.Windowed;
        GrabFocus();
    }

    /// <summary>The screen the panel is on (used for "Come here").</summary>
    public int ScreenIndex()
    {
        var center = new Vector2I(Position.X + Size.X / 2, Position.Y + Size.Y / 2);
        return ScreenAt(center);
    }

    internal static int ScreenAt(Vector2I point)
    {
        int screen = DisplayServer.GetScreenFromRect(new Rect2(point.X, point.Y, 1, 1));
        return screen >= 0 && screen < DisplayServer.GetScreenCount() ? screen : DisplayServer.GetPrimaryScreen();
    }

    internal static float ScaleFor(int screen)
    {
        float value = OS.GetName() == "macOS" ? DisplayServer.ScreenGetScale(screen) : DisplayServer.ScreenGetDpi(screen) / 96f;
        if (value < 1f || value > 8f) value = 1f;
        return Mathf.Clamp(value, 1f, 3f);
    }

    void ApplyScale(int screen)
    {
        Rect2I usable = DisplayServer.ScreenGetUsableRect(screen);
        // If the design does not fit the screen at this scale, shrink it until it fits instead of clipping.
        scale = Math.Min(scale, Math.Min(usable.Size.X / (float)DesignWidth, usable.Size.Y / (float)DesignHeight));
        scale = Math.Max(scale, 0.5f);
        ContentScaleFactor = scale;
        int w = Math.Min((int)Math.Round(DesignWidth * scale), usable.Size.X);
        int h = Math.Min((int)Math.Round(DesignHeight * scale), usable.Size.Y);
        Size = new Vector2I(w, h);
    }

    // ---------------------------------------------------------------- refresh

    public override void _Process(double delta)
    {
        if (!built || !Visible) return;
        if (Mode == ModeEnum.Minimized)
        {
            // Minimizing hides the panel to the tray instead.
            Mode = ModeEnum.Windowed;
            Hide();
            return;
        }
        long t = Ticks;
        for (int i = asking.Count - 1; i >= 0; i--)
        {
            if (t < asking[i].Until) continue;
            asking[i].Button.Text = asking[i].Text;
            asking.RemoveAt(i);
        }
        if (t < nextRefresh) return;
        nextRefresh = t + RefreshMs;
        PanelInfo info = Provider?.Invoke();
        if (info == null) return;
        foreach (var update in updates) update(info, first);
        first = false;
    }

    // ---------------------------------------------------------------- the frame: menu and pages

    void Build()
    {
        built = true;
        var root = new PanelContainer { Theme = MakeTheme() };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddThemeStyleboxOverride("panel", Flat(Cream, Cream, 0, 0, 0, 0));
        AddChild(root);
        var halves = Row(0);
        root.AddChild(halves);
        halves.AddChild(BuildMenu());

        var stack = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        halves.AddChild(stack);
        foreach (string name in PageNames)
        {
            var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, Visible = false };
            var inset = Inset(32, 28, 32, 28);
            inset.AddChild(BuildPage(name));
            scroll.AddChild(inset);
            stack.AddChild(scroll);
            pages[name] = scroll;
        }
        stack.AddChild(BuildNote());
        ShowPage(page);
    }

    /// <summary>A note at the bottom of the page: what just happened.</summary>
    Control BuildNote()
    {
        var place = Column(0);
        place.Alignment = BoxContainer.AlignmentMode.End;
        place.MouseFilter = Control.MouseFilterEnum.Ignore;
        var inset = Inset(32, 0, 32, 22);
        inset.MouseFilter = Control.MouseFilterEnum.Ignore;
        var note = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
        note.AddThemeStyleboxOverride("panel", Flat(Ink, Ink, 0, 12, 18, 10));
        Label words = Text("", 14, "SemiBold", Paper);
        note.AddChild(words);
        inset.AddChild(note);
        place.AddChild(inset);
        updates.Add((i, _) =>
        {
            place.Visible = i.Message.Length > 0;
            if (words.Text == i.Message || i.Message.Length == 0) return;
            // Long ones in two lines.
            bool wide = i.Message.Length > 70;
            words.AutowrapMode = wide ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
            words.CustomMinimumSize = new Vector2(wide ? 520 : 0, 0);
            words.Text = i.Message;
        });
        return place;
    }

    Control BuildMenu()
    {
        var side = new PanelContainer { CustomMinimumSize = new Vector2(MenuWidth, 0) };
        side.AddThemeStyleboxOverride("panel", Flat(Mint, Mint, 0, 0, 14, 18));
        var column = Column(3);
        side.AddChild(column);
        var name = Inset(10, 0, 0, 10);
        name.AddChild(Text(Strings.T("panel.title"), 30, "Bold", Green));
        column.AddChild(name);
        foreach (string id in PageNames)
        {
            var button = MenuButton(Strings.T("page." + id), id);
            button.Pressed += () => ShowPage(id);
            menu[id] = button;
            column.AddChild(button);
            if (id == "desktop") updates.Add((i, _) => button.Visible = i.TidySupported);
        }
        column.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        hideButton = MenuButton(Strings.T("panel.hide"), null);
        hideButton.Pressed += () => Acted?.Invoke("hide");
        updates.Add((i, _) =>
        {
            Put(hideButton, Strings.T(i.Hidden ? "panel.show" : "panel.hide"));
            hideButton.Disabled = i.Quiet;
        });
        column.AddChild(hideButton);
        var quit = MenuButton(Strings.T("panel.quit"), null);
        quit.Pressed += () => Acted?.Invoke("quit");
        column.AddChild(quit);
        return side;
    }

    static Button MenuButton(string text, string icon)
    {
        var button = new Button
        {
            Text = text,
            Icon = icon == null ? null : Icon(icon),
            Alignment = HorizontalAlignment.Left,
            CustomMinimumSize = new Vector2(0, icon == null ? 36 : 43),
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
        };
        button.AddThemeConstantOverride("icon_max_width", 20);
        button.AddThemeConstantOverride("h_separation", 12);
        Dress(button, new Color(Mint, 0f), new Color(0, 0, 0, 0), MintDark, Green, 10);
        return button;
    }

    /// <summary>Turns to a page (one of PageNames).</summary>
    public void ShowPage(string name)
    {
        page = pages.ContainsKey(name) ? name : "tobi";
        foreach (var pair in pages) pair.Value.Visible = pair.Key == page;
        foreach (var pair in menu)
        {
            bool here = pair.Key == page;
            Dress(pair.Value, here ? Green : new Color(Mint, 0f), new Color(0, 0, 0, 0), here ? GreenDark : MintDark, here ? Paper : Green, 10);
        }
        nextRefresh = 0;
    }

    // ---------------------------------------------------------------- purr file

    void ChoosePurr()
    {
        if (dialog == null)
        {
            dialog = new FileDialog
            {
                FileMode = FileDialog.FileModeEnum.OpenFile,
                Access = FileDialog.AccessEnum.Filesystem,
                UseNativeDialog = true,
                Title = Strings.T("dialog.pickPurr"),
                Filters = new[] { "*.wav, *.mp3, *.ogg ; " + Strings.T("dialog.audioFilter") },
            };
            dialog.FileSelected += path => PurrPicked?.Invoke(path);
            AddChild(dialog);
        }
        dialog.PopupCentered(new Vector2I((int)(720 * scale), (int)(460 * scale)));
    }

    // ---------------------------------------------------------------- small helpers

    static void Put(Button button, string text)
    {
        if (button.Text != text) button.Text = text;
    }

    static void Put(Label label, string text)
    {
        if (label.Text != text) label.Text = text;
    }

    /// <summary>The look of all of Tobi's windows (also the Why window and the layout designer).</summary>
    internal static Theme MakeTheme()
    {
        var theme = new Theme { DefaultFont = Letters("SemiBold"), DefaultFontSize = 14 };
        theme.SetColor("font_color", "Label", Ink);

        theme.SetStylebox("normal", "Button", Flat(Paper, Line, 1));
        theme.SetStylebox("hover", "Button", Flat(MintDark, Line, 1));
        theme.SetStylebox("pressed", "Button", Flat(MintDark, Green, 1));
        theme.SetStylebox("hover_pressed", "Button", Flat(MintDark, Green, 1));
        theme.SetStylebox("disabled", "Button", Flat(Cream, Line, 1));
        var focus = Flat(new Color(0, 0, 0, 0), Green, 2);
        focus.DrawCenter = false;
        theme.SetStylebox("focus", "Button", focus);
        foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
            theme.SetColor(state, "Button", Green);
        theme.SetColor("font_disabled_color", "Button", Faint);
        theme.SetFontSize("font_size", "Button", 14);

        // Sliders: a thin track, filled in green up to the round handle.
        theme.SetStylebox("slider", "HSlider", Flat(Bar, Bar, 0, 3, 0, 3));
        theme.SetStylebox("grabber_area", "HSlider", Flat(Green, Green, 0, 3, 0, 3));
        theme.SetStylebox("grabber_area_highlight", "HSlider", Flat(Green, Green, 0, 3, 0, 3));
        theme.SetIcon("grabber", "HSlider", Knob(Green));
        theme.SetIcon("grabber_highlight", "HSlider", Knob(GreenDark));
        theme.SetIcon("grabber_disabled", "HSlider", Knob(Faint));

        // The scroll bar: only a soft handle.
        theme.SetStylebox("scroll", "VScrollBar", Flat(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), 0, 4, 4, 0));
        theme.SetStylebox("grabber", "VScrollBar", Flat(Line, Line, 0, 4, 4, 0));
        theme.SetStylebox("grabber_highlight", "VScrollBar", Flat(Off, Off, 0, 4, 4, 0));
        theme.SetStylebox("grabber_pressed", "VScrollBar", Flat(Off, Off, 0, 4, 4, 0));
        return theme;
    }
}
