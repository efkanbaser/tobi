using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>What the control panel shows. Main fills it in every refresh.</summary>
public sealed class PanelInfo
{
    public string Status = "";
    public bool Airborne, Quiet, Snooze, Roam, Prints, Typing, Hidden, SoundsOn, CustomVoice, DoNotDisturb, CanSmaller, CanBigger;
    public int Size;
    public string VoiceName = "";
    /// <summary>"Today: playful" (already translated) and the three personality sliders (0-1).</summary>
    public string MoodText = "";
    public double Energetic = 0.5, Brave = 0.5, Clingy = 0.5;
    public bool TidySupported, TidyRunning, HasLast, HasFirst, HasRemembered;
}

/// <summary>
/// The control panel: a normal decorated native window titled "tobi". Closing or minimizing it only hides it.
/// The UI is built in code (legacy palette from StudioPanel.cs) the first time it opens.
/// </summary>
public partial class ControlPanel : Window
{
    // Logical size; the real window size is this times the screen scale.
    const int DesignWidth = 660, DesignHeight = 834;

    static readonly Color Ivory = new(249 / 255f, 247 / 255f, 240 / 255f);
    static readonly Color Paper = new(255 / 255f, 253 / 255f, 248 / 255f);
    static readonly Color Ink = new(37 / 255f, 51 / 255f, 44 / 255f);
    static readonly Color Muted = new(79 / 255f, 94 / 255f, 83 / 255f);
    static readonly Color Sage = new(223 / 255f, 232 / 255f, 216 / 255f);
    static readonly Color Green = new(35 / 255f, 83 / 255f, 62 / 255f);
    static readonly Color Line = new(214 / 255f, 220 / 255f, 207 / 255f);
    static readonly Color DisabledInk = new(118 / 255f, 126 / 255f, 117 / 255f);
    static readonly Color HeroTint = new(233 / 255f, 240 / 255f, 222 / 255f);

    public Func<PanelInfo> Provider;
    /// <summary>Gives the portrait frame at the requested pixel size.</summary>
    public Func<int, Frame> Portrait;
    public int RefreshMs = 120;
    public int PortraitSize = 120;

    /// <summary>A button was pressed: its id ("pet", "roam", "quit", ...).</summary>
    public event Action<string> Acted;
    /// <summary>The user picked a purr recording file.</summary>
    public event Action<string> PurrPicked;
    /// <summary>A personality slider moved: its id (energetic, brave, clingy) and the new value (0-1).</summary>
    public event Action<string, double> PersonalityChanged;

    /// <summary>Developer capture: this scale instead of the one of the screen (0: off).</summary>
    public float TestScale;

    bool built, placed;
    float scale = 1f;
    long nextRefresh;
    FileDialog dialog;

    readonly List<Button> reactionButtons = new();
    Label statusLabel, sizeLabel;
    Button sleepButton, roamButton, printsButton, typingButton, hideButton, recallButton;
    Button smallerButton, biggerButton, soundsButton, meowButton, dndButton, restButton;
    Label moodLabel;
    HSlider energeticSlider, braveSlider, clingySlider;
    bool draggingSlider;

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

    /// <summary>The screen the panel is on (used for "Call to this screen").</summary>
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
        // If the design does not fit the screen at this scale (e.g. 150% on 1080p), shrink it until it fits instead of clipping.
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
        long t = (long)Time.GetTicksMsec();
        if (t < nextRefresh) return;
        nextRefresh = t + RefreshMs;
        PanelInfo info = Provider?.Invoke();
        if (info != null) Apply(info);
    }

    static void Put(Button button, string text)
    {
        if (button.Text != text) button.Text = text;
    }

    void Apply(PanelInfo i)
    {
        if (statusLabel.Text != i.Status) statusLabel.Text = i.Status;
        ApplyDesktop(i);
        foreach (var button in reactionButtons) button.Disabled = i.Airborne || i.Quiet;
        Put(sleepButton, Strings.T(i.Snooze ? "panel.wake" : "panel.sleep"));
        roamButton.SetPressedNoSignal(i.Roam);
        printsButton.SetPressedNoSignal(i.Prints);
        typingButton.SetPressedNoSignal(i.Typing);
        soundsButton.SetPressedNoSignal(i.SoundsOn);
        Put(soundsButton, Strings.T(i.SoundsOn ? "panel.soundsOn" : "panel.soundsOff"));
        Put(hideButton, Strings.T(i.Hidden ? "panel.show" : "panel.hide"));
        hideButton.Disabled = i.Quiet;
        recallButton.Disabled = i.Quiet;
        Put(meowButton, Strings.T(i.CustomVoice ? "panel.ownVoice" : "panel.meow"));
        meowButton.Disabled = !i.SoundsOn && !i.CustomVoice;
        string voiceTip = i.CustomVoice ? Strings.T("tip.voiceFile", i.VoiceName) : "";
        if (meowButton.TooltipText != voiceTip) meowButton.TooltipText = voiceTip;
        string size = Strings.T("panel.sizeValue", i.Size);
        if (sizeLabel.Text != size) sizeLabel.Text = size;
        smallerButton.Disabled = !i.CanSmaller;
        biggerButton.Disabled = !i.CanBigger;
        Put(dndButton, Strings.T(i.DoNotDisturb ? "panel.dndResume" : "panel.dnd"));
        dndButton.SetPressedNoSignal(i.DoNotDisturb);
        dndButton.TooltipText = dndButton.Text;   // the tooltip follows the label (Resume / Do not disturb)
        if (moodLabel.Text != i.MoodText) moodLabel.Text = i.MoodText;
        if (!draggingSlider)
        {
            SetSlider(energeticSlider, i.Energetic);
            SetSlider(braveSlider, i.Brave);
            SetSlider(clingySlider, i.Clingy);
        }
    }

    static void SetSlider(HSlider slider, double value)
    {
        if (Math.Abs(slider.Value - value) > 0.0005) slider.SetValueNoSignal(value);
    }

    // ---------------------------------------------------------------- building the UI

    void Build()
    {
        built = true;

        var root = new PanelContainer { Theme = MakeTheme() };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddThemeStyleboxOverride("panel", Flat(Ivory, Ivory, 0, 0));
        AddChild(root);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 22);
        margin.AddThemeConstantOverride("margin_right", 22);
        margin.AddThemeConstantOverride("margin_top", 16);
        margin.AddThemeConstantOverride("margin_bottom", 16);
        root.AddChild(margin);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 0);
        margin.AddChild(column);

        column.AddChild(BuildHero());
        column.AddChild(Spacer(8));

        statusLabel = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            VerticalAlignment = VerticalAlignment.Center,
            CustomMinimumSize = new Vector2(0, 40),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        statusLabel.AddThemeColorOverride("font_color", Muted);
        column.AddChild(statusLabel);
        column.AddChild(Spacer(6));

        column.AddChild(Heading(Strings.T("panel.section.time")));
        column.AddChild(Spacer(6));
        var reactions = Grid(4);
        reactionButtons.Add(AddTo(reactions, Strings.T("panel.pet"), "pet"));
        // Give paw is out until it has drawings that look right (Phase 7 review); the activity stays in tobi.json.
        reactionButtons.Add(AddTo(reactions, Strings.T("panel.stretch"), "stretch"));
        reactionButtons.Add(AddTo(reactions, Strings.T("panel.groom"), "groom"));
        reactionButtons.Add(AddTo(reactions, Strings.T("panel.scratch"), "scratch"));
        reactionButtons.Add(AddTo(reactions, Strings.T("panel.roll"), "roll"));
        reactionButtons.Add(AddTo(reactions, Strings.T("panel.pounce"), "pounce"));
        reactionButtons.Add(AddTo(reactions, Strings.T("panel.walk"), "walk", false, Strings.T("tip.walk")));
        sleepButton = AddTo(reactions, Strings.T("panel.sleep"), "sleep");
        reactionButtons.Add(sleepButton);
        reactionButtons.Add(AddTo(reactions, Strings.T("panel.knead"), "knead"));
        reactionButtons.Add(AddTo(reactions, Strings.T("panel.fly"), "fly"));
        reactionButtons.Add(AddTo(reactions, Strings.T("panel.tailChase"), "tailChase"));
        reactionButtons.Add(AddTo(reactions, Strings.T("panel.shake"), "shake"));
        column.AddChild(reactions);
        column.AddChild(Spacer(12));

        column.AddChild(Heading(Strings.T("panel.section.prefs")));
        column.AddChild(Spacer(6));
        var prefs = Grid(3);
        roamButton = AddTo(prefs, Strings.T("panel.roam"), "roam", true, Strings.T("tip.roam"));
        printsButton = AddTo(prefs, Strings.T("panel.prints"), "prints", true);
        typingButton = AddTo(prefs, Strings.T("panel.typing"), "typing", true);
        hideButton = AddTo(prefs, Strings.T("panel.hide"), "hide");
        recallButton = AddTo(prefs, Strings.T("panel.recall"), "recall", false, Strings.T("tip.recall"));
        prefs.AddChild(BuildSizeCell());
        soundsButton = AddTo(prefs, Strings.T("panel.soundsOn"), "sounds", true);
        var pick = Make(Strings.T("panel.pickPurr"), false, Strings.T("tip.pickPurr"));
        pick.Pressed += ChoosePurr;
        prefs.AddChild(pick);
        meowButton = AddTo(prefs, Strings.T("panel.meow"), "meow");
        column.AddChild(prefs);
        column.AddChild(Spacer(12));
        column.AddChild(BuildDesktop());
        column.AddChild(Spacer(12));
        column.AddChild(BuildPersonality());

        column.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        column.AddChild(BuildBottomRow());
    }

    Control BuildHero()
    {
        var hero = new PanelContainer { CustomMinimumSize = new Vector2(0, 100) };
        var style = Flat(HeroTint, HeroTint, 0, 18);
        style.ContentMarginLeft = 20;
        style.ContentMarginRight = 10;
        style.ContentMarginTop = 6;
        style.ContentMarginBottom = 6;
        hero.AddThemeStyleboxOverride("panel", style);

        var row = new HBoxContainer();
        hero.AddChild(row);

        var texts = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        texts.AddThemeConstantOverride("separation", 0);
        var title = new Label { Text = Strings.T("panel.title") };
        title.AddThemeFontSizeOverride("font_size", 38);
        title.AddThemeColorOverride("font_color", Green);
        var subtitle = new Label { Text = Strings.T("panel.subtitle") };
        subtitle.AddThemeColorOverride("font_color", Muted);
        texts.AddChild(title);
        texts.AddChild(subtitle);
        row.AddChild(texts);

        // Optional portrait: Tobi holding up a paw. The image has premultiplied alpha.
        try
        {
            Frame frame = Portrait?.Invoke((int)Math.Round(PortraitSize * scale));
            if (frame?.Texture != null)
            {
                row.AddChild(new TextureRect
                {
                    Texture = frame.Texture,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    CustomMinimumSize = new Vector2(190, 100),
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                    Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.PremultAlpha },
                });
            }
        }
        catch (Exception error)
        {
            GD.PushWarning($"Panel portrait could not be made: {error.Message}");
        }
        return hero;
    }

    Control BuildSizeCell()
    {
        var cell = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        cell.AddThemeConstantOverride("separation", 4);
        var caption = new Label { Text = Strings.T("panel.size"), CustomMinimumSize = new Vector2(40, 0), VerticalAlignment = VerticalAlignment.Center };
        caption.AddThemeColorOverride("font_color", Muted);
        cell.AddChild(caption);

        smallerButton = Make("-", false, Strings.T("panel.smaller"));
        smallerButton.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        smallerButton.CustomMinimumSize = new Vector2(35, 36);
        smallerButton.Pressed += () => Acted?.Invoke("smaller");
        cell.AddChild(smallerButton);

        sizeLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        cell.AddChild(sizeLabel);

        biggerButton = Make("+", false, Strings.T("panel.bigger"));
        biggerButton.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        biggerButton.CustomMinimumSize = new Vector2(35, 36);
        biggerButton.Pressed += () => Acted?.Invoke("bigger");
        cell.AddChild(biggerButton);
        return cell;
    }

    Control BuildPersonality()
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);

        var head = new HBoxContainer();
        var heading = Heading(Strings.T("panel.section.personality"));
        heading.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        head.AddChild(heading);
        moodLabel = new Label { VerticalAlignment = VerticalAlignment.Center };
        moodLabel.AddThemeColorOverride("font_color", Muted);
        head.AddChild(moodLabel);
        box.AddChild(head);

        energeticSlider = AddSliderRow(box, "panel.personality.energetic", "energetic");
        braveSlider = AddSliderRow(box, "panel.personality.brave", "brave");
        clingySlider = AddSliderRow(box, "panel.personality.clingy", "clingy");
        return box;
    }

    HSlider AddSliderRow(VBoxContainer box, string textKey, string id)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var caption = new Label
        {
            Text = Strings.T(textKey),
            CustomMinimumSize = new Vector2(190, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        caption.AddThemeColorOverride("font_color", Muted);
        row.AddChild(caption);

        var slider = new HSlider
        {
            MinValue = 0,
            MaxValue = 1,
            Step = 0.05,
            Value = 0.5,
            Scrollable = false,
            TooltipText = Strings.T("tip.personality"),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            CustomMinimumSize = new Vector2(0, 24),
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        slider.ValueChanged += value => PersonalityChanged?.Invoke(id, value);
        slider.DragStarted += () => draggingSlider = true;
        slider.DragEnded += changed => draggingSlider = false;
        row.AddChild(slider);
        box.AddChild(row);
        return slider;
    }

    Control BuildBottomRow()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);

        var hidePanel = Make(Strings.T("panel.hidePanel"), false);
        MakeQuiet(hidePanel);
        hidePanel.Pressed += () => Hide();
        row.AddChild(hidePanel);

        restButton = Make(Strings.T("panel.rest"), false, Strings.T("tip.rest"));
        restButton.Pressed += () => Acted?.Invoke("rest");
        reactionButtons.Add(restButton);
        row.AddChild(restButton);

        dndButton = Make(Strings.T("panel.dnd"), true);
        dndButton.Pressed += () => Acted?.Invoke("dnd");
        row.AddChild(dndButton);

        var whyButton = Make(Strings.T("panel.why"), false, Strings.T("tip.why"));
        MakeQuiet(whyButton);
        whyButton.Pressed += () => Acted?.Invoke("why");
        row.AddChild(whyButton);

        var quit = Make(Strings.T("panel.quit"), false);
        MakeQuiet(quit);
        quit.Pressed += () => Acted?.Invoke("quit");
        row.AddChild(quit);
        foreach (Node child in row.GetChildren())
        {
            if (child is not Button button) continue;
            // The tooltip always starts with the full label, then the explanation if there is one.
            button.TooltipText = string.IsNullOrEmpty(button.TooltipText) ? button.Text : button.Text + "\n" + button.TooltipText;
        }
        // Sizes need the real font, which is known once the row is in the tree.
        row.Ready += () => FitToText(row);
        return row;
    }

    /// <summary>Gives each button at least the rendered width of its label plus its padding, and shares the rest in proportion to it,
    /// so no language clips a label (e.g. Turkish "Neden?" at any scaling).</summary>
    static void FitToText(HBoxContainer row)
    {
        foreach (Node child in row.GetChildren())
        {
            if (child is not Button button) continue;
            Font font = button.GetThemeFont("font");
            int fontSize = button.GetThemeFontSize("font_size");
            float textWidth = font != null ? font.GetStringSize(button.Text, HorizontalAlignment.Left, -1, fontSize).X : button.Text.Length * 8f;
            float padding = 0;
            StyleBox normal = button.GetThemeStylebox("normal");
            if (normal != null) padding = normal.GetMinimumSize().X;
            float width = Mathf.Ceil(textWidth + padding + 6);
            button.CustomMinimumSize = new Vector2(width, button.CustomMinimumSize.Y);
            button.SizeFlagsStretchRatio = Math.Max(1f, width);
        }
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

    static Control Spacer(int height) => new Control { CustomMinimumSize = new Vector2(0, height) };

    static Label Heading(string text)
    {
        var label = new Label { Text = text, CustomMinimumSize = new Vector2(0, 28), VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeFontSizeOverride("font_size", 19);
        label.AddThemeColorOverride("font_color", Ink);
        return label;
    }

    static GridContainer Grid(int columns)
    {
        var grid = new GridContainer { Columns = columns, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 8);
        return grid;
    }

    static Button Make(string text, bool toggle, string tip = null)
    {
        var button = new Button
        {
            Text = text,
            ToggleMode = toggle,
            ClipText = true,
            CustomMinimumSize = new Vector2(0, 36),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        if (!string.IsNullOrEmpty(tip)) button.TooltipText = tip;
        return button;
    }

    Button AddTo(GridContainer grid, string text, string id, bool toggle = false, string tip = null)
    {
        Button button = Make(text, toggle, tip);
        button.Pressed += () => Acted?.Invoke(id);
        grid.AddChild(button);
        return button;
    }

    static void MakeQuiet(Button button)
    {
        button.AddThemeStyleboxOverride("normal", Flat(Ivory, Ivory, 0));
        button.AddThemeStyleboxOverride("disabled", Flat(Ivory, Ivory, 0));
    }

    static StyleBoxFlat Flat(Color fill, Color border, int borderWidth, int radius = 10)
    {
        var style = new StyleBoxFlat { BgColor = fill, BorderColor = border };
        style.SetBorderWidthAll(borderWidth);
        style.SetCornerRadiusAll(radius);
        style.ContentMarginLeft = 10;
        style.ContentMarginRight = 10;
        style.ContentMarginTop = 5;
        style.ContentMarginBottom = 5;
        return style;
    }

    internal static Theme MakeTheme()
    {
        var theme = new Theme { DefaultFontSize = 14 };
        theme.SetColor("font_color", "Label", Ink);

        theme.SetStylebox("normal", "Button", Flat(Paper, Line, 1));
        theme.SetStylebox("hover", "Button", Flat(Sage, Line, 1));
        theme.SetStylebox("pressed", "Button", Flat(Sage, Green, 1));
        theme.SetStylebox("hover_pressed", "Button", Flat(Sage, Green, 1));
        theme.SetStylebox("disabled", "Button", Flat(Ivory, Line, 1));
        var focus = Flat(new Color(0, 0, 0, 0), Green, 2);
        focus.DrawCenter = false;
        theme.SetStylebox("focus", "Button", focus);

        theme.SetColor("font_color", "Button", Green);
        theme.SetColor("font_hover_color", "Button", Green);
        theme.SetColor("font_pressed_color", "Button", Green);
        theme.SetColor("font_hover_pressed_color", "Button", Green);
        theme.SetColor("font_focus_color", "Button", Green);
        theme.SetColor("font_disabled_color", "Button", DisabledInk);
        theme.SetFontSize("font_size", "Button", 13);

        // Sliders: a thin track, filled in green up to the grabber.
        var track = Flat(Line, Line, 0, 3);
        track.ContentMarginTop = 2;
        track.ContentMarginBottom = 2;
        var filled = Flat(Green, Green, 0, 3);
        filled.ContentMarginTop = 2;
        filled.ContentMarginBottom = 2;
        theme.SetStylebox("slider", "HSlider", track);
        theme.SetStylebox("grabber_area", "HSlider", filled);
        theme.SetStylebox("grabber_area_highlight", "HSlider", filled);
        return theme;
    }
}
