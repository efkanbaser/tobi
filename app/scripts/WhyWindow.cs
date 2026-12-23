using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Godot;

namespace Tobi;

/// <summary>
/// "Why did he do that?": a small developer window with the current needs, personality, mood, alertness
/// and the log of Tobi's last decisions. Built in code; closing or minimizing only hides it.
/// </summary>
public partial class WhyWindow : Window
{
    const int DesignWidth = 620, DesignHeight = 700;

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly Color Ivory = new(249 / 255f, 247 / 255f, 240 / 255f);
    static readonly Color Muted = new(79 / 255f, 94 / 255f, 83 / 255f);
    static readonly Color Green = new(35 / 255f, 83 / 255f, 62 / 255f);
    static readonly Color Line = new(214 / 255f, 220 / 255f, 207 / 255f);

    /// <summary>Where the numbers and the log come from.</summary>
    public Brain Source;
    public int RefreshMs = 500;
    /// <summary>Developer test buttons: raised with "zoomies", "startle", "jumpOff", "slowBlink", "standUp", "turn", "bigStretch", "sleepStyle", "hunt", "tidy", "walk", "gallop", "fallAsleep", "wakeUp" or "sleepyPet".</summary>
    public event Action<string> TestRequested;

    static readonly string[] TestMoments =
    {
        "zoomies", "startle", "jumpOff", "slowBlink", "standUp", "turn", "bigStretch", "sleepStyle", "hunt", "tidy",
        "angry", "shake", "knead", "fly", "type", "nuzzle", "tailChase",
        "walk", "gallop", "fallAsleep", "wakeUp", "sleepyPet",
    };

    bool built, placed;
    float scale = 1f;
    long nextRefresh;
    int shownVersion = -1;
    Label moodLabel, alertnessLabel, personalityLabel, logLabel;
    readonly Dictionary<string, ProgressBar> bars = new();
    readonly Dictionary<string, Label> values = new();

    public WhyWindow()
    {
        Title = Strings.T("why.windowTitle");
        Visible = false;
        Unresizable = false;
        Borderless = false;
        Transparent = false;
        TransparentBg = false;
        CloseRequested += () => Hide();
    }

    /// <summary>Shows the window (on the screen under the mouse the first time) and brings it to the front.</summary>
    public void Open(Vector2I mouse)
    {
        if (!Visible)
        {
            int screen = ControlPanel.ScreenAt(mouse);
            scale = ControlPanel.ScaleFor(screen);
            if (!built) Build();
            ContentScaleFactor = scale;
            Rect2I usable = DisplayServer.ScreenGetUsableRect(screen);
            int w = Math.Min((int)Math.Round(DesignWidth * scale), usable.Size.X);
            int h = Math.Min((int)Math.Round(DesignHeight * scale), usable.Size.Y);
            Size = new Vector2I(w, h);
            if (!placed)
            {
                Position = usable.Position + (usable.Size - Size) / 2;
                placed = true;
            }
            nextRefresh = 0;
            shownVersion = -1;
            Show();
        }
        if (Mode == ModeEnum.Minimized) Mode = ModeEnum.Windowed;
        GrabFocus();
    }

    public override void _Process(double delta)
    {
        if (!built || !Visible) return;
        if (Mode == ModeEnum.Minimized)
        {
            Mode = ModeEnum.Windowed;
            Hide();
            return;
        }
        long t = (long)Time.GetTicksMsec();
        if (t < nextRefresh) return;
        nextRefresh = t + Math.Max(100, RefreshMs);
        Refresh();
    }

    static void Put(Label label, string text)
    {
        if (label.Text != text) label.Text = text;
    }

    void Refresh()
    {
        if (Source == null) return;
        foreach (string name in Brain.NeedNames)
        {
            double v = Source.Need(name);
            bars[name].Value = v;
            Put(values[name], v.ToString("0.00", Inv));
        }
        Put(moodLabel, Strings.T("why.mood", Strings.T("mood." + Source.Mood)));
        Put(alertnessLabel, Strings.T("why.alertness", Source.Alertness.ToString("0.00", Inv)));
        Put(personalityLabel, Strings.T("why.personality",
            Source.Energetic.ToString("0.00", Inv), Source.Brave.ToString("0.00", Inv), Source.Clingy.ToString("0.00", Inv)));
        if (Source.Version != shownVersion)
        {
            shownVersion = Source.Version;
            logLabel.Text = BuildLog();
        }
    }

    // ---------------------------------------------------------------- log text

    string BuildLog()
    {
        List<LogEntry> entries = Source.Snapshot();
        if (entries.Count == 0) return Strings.T("why.empty");
        var text = new StringBuilder();
        foreach (LogEntry entry in entries)
        {
            AppendEntry(text, entry);
            text.Append('\n');
        }
        return text.ToString();
    }

    static string Number(double v) => v.ToString("0.##", Inv);

    static void AppendEntry(StringBuilder text, LogEntry entry)
    {
        string time = entry.Time.ToString("HH:mm:ss", Inv);
        if (entry.IsEvent)
        {
            text.Append(time).Append("  * ").Append(entry.Title).Append('\n');
            if (entry.Note.Length > 0) text.Append("      ").Append(entry.Note).Append('\n');
            return;
        }
        text.Append(time).Append("  ").Append(entry.Title).Append(" -> ").Append(entry.Picked.Length > 0 ? entry.Picked : "(nothing)").Append('\n');
        if (entry.Note.Length > 0) text.Append("      ").Append(entry.Note).Append('\n');
        double total = 0;
        foreach (DecisionOption option in entry.Options) total += option.Final;
        foreach (DecisionOption option in entry.Options)
        {
            text.Append(option.Name == entry.Picked ? "    > " : "      ");
            text.Append(option.Name).Append(": ").Append(Number(option.Base)).Append(" -> ").Append(Number(option.Final));
            if (total > 0) text.Append(" (").Append(Math.Round(option.Final / total * 100).ToString("0", Inv)).Append("%)");
            string why = option.Why;
            if (option.BoredomFactor < 0.98) why += (why.Length > 0 ? ", " : "") + "bored x" + option.BoredomFactor.ToString("0.00", Inv);
            if (why.Length > 0) text.Append("   ").Append(why);
            text.Append('\n');
        }
    }

    // ---------------------------------------------------------------- building the UI

    static StyleBoxFlat Flat(Color fill, int radius)
    {
        var style = new StyleBoxFlat { BgColor = fill };
        style.SetCornerRadiusAll(radius);
        return style;
    }

    void Build()
    {
        built = true;

        var root = new PanelContainer { Theme = ControlPanel.MakeTheme() };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddThemeStyleboxOverride("panel", Flat(Ivory, 0));
        AddChild(root);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 18);
        margin.AddThemeConstantOverride("margin_right", 18);
        margin.AddThemeConstantOverride("margin_top", 14);
        margin.AddThemeConstantOverride("margin_bottom", 14);
        root.AddChild(margin);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 4);
        margin.AddChild(column);

        moodLabel = new Label();
        moodLabel.AddThemeFontSizeOverride("font_size", 18);
        moodLabel.AddThemeColorOverride("font_color", Green);
        column.AddChild(moodLabel);
        alertnessLabel = new Label();
        column.AddChild(alertnessLabel);
        personalityLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        column.AddChild(personalityLabel);

        var tests = new HFlowContainer();
        tests.AddThemeConstantOverride("h_separation", 6);
        tests.AddThemeConstantOverride("v_separation", 4);
        tests.AddChild(new Label { Text = Strings.T("why.test"), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
        foreach (string id in TestMoments)
        {
            string moment = id;
            var button = new Button { Text = Strings.T("why.test." + moment) };
            button.Pressed += () => TestRequested?.Invoke(moment);
            tests.AddChild(button);
        }
        column.AddChild(tests);

        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        var needsHeading = new Label { Text = Strings.T("why.needs") };
        needsHeading.AddThemeFontSizeOverride("font_size", 16);
        column.AddChild(needsHeading);
        foreach (string name in Brain.NeedNames)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            row.AddChild(new Label { Text = Strings.T("why.need." + name), CustomMinimumSize = new Vector2(110, 0) });
            var bar = new ProgressBar
            {
                MinValue = 0,
                MaxValue = 1,
                Step = 0.001,
                ShowPercentage = false,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                CustomMinimumSize = new Vector2(0, 14),
            };
            bar.AddThemeStyleboxOverride("background", Flat(Line, 4));
            bar.AddThemeStyleboxOverride("fill", Flat(Green, 4));
            row.AddChild(bar);
            var value = new Label { CustomMinimumSize = new Vector2(48, 0), HorizontalAlignment = HorizontalAlignment.Right };
            row.AddChild(value);
            column.AddChild(row);
            bars[name] = bar;
            values[name] = value;
        }

        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        var logHeading = new Label { Text = Strings.T("why.log") };
        logHeading.AddThemeFontSizeOverride("font_size", 16);
        column.AddChild(logHeading);
        var legend = new Label { Text = Strings.T("why.legend"), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        legend.AddThemeFontSizeOverride("font_size", 12);
        legend.AddThemeColorOverride("font_color", Muted);
        column.AddChild(legend);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        logLabel = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        logLabel.AddThemeFontSizeOverride("font_size", 12);
        scroll.AddChild(logLabel);
        column.AddChild(scroll);
    }
}
