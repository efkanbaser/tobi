using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using static Tobi.PanelParts;

namespace Tobi;

/// <summary>
/// "Why did he do that?": Tobi's diary. What he did, newest first, each with its reason in plain words; a click opens an entry and shows
/// all his reasons and what else he had in mind. The exact numbers are in a second view for developers (WhyWindow.Numbers.cs).
/// Built in code; closing or minimizing only hides it.
/// </summary>
public partial class WhyWindow : Window
{
    const int DesignWidth = 700, DesignHeight = 680;

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly Color Ivory = Cream;
    static readonly Color Muted = Soft;

    /// <summary>Where the diary, the numbers and the log come from.</summary>
    public Brain Source;
    /// <summary>What he is doing right now, as in the panel.</summary>
    public Func<PanelInfo> Provider;
    public int RefreshMs = 500;
    /// <summary>Developer capture: this scale instead of the one of the screen (0: off).</summary>
    public float TestScale;
    /// <summary>Developer test buttons: raised with "zoomies", "startle", "jumpOff", "slowBlink", "standUp", "turn", "bigStretch", "sleepStyle", "hunt", "tidy", "walk", "gallop", "fallAsleep", "wakeUp" or "sleepyPet".</summary>
    public event Action<string> TestRequested;

    static readonly string[] TestMoments =
    {
        "zoomies", "startle", "jumpOff", "slowBlink", "standUp", "turn", "bigStretch", "sleepStyle", "hunt", "tidy",
        "angry", "shake", "knead", "type", "nuzzle", "tailChase", "climb", "suit",
        "walk", "gallop", "fallAsleep", "wakeUp", "sleepyPet",
    };

    bool built, placed;
    float scale = 1f;
    long nextRefresh;
    int shownVersion = -1, shownDiary = -1;
    Label moodLabel, alertnessLabel, personalityLabel, logLabel;
    readonly Dictionary<string, ProgressBar> bars = new();
    readonly Dictionary<string, Label> values = new();

    Label statusLabel, todayLabel;
    readonly ProgressBar[] meters = new ProgressBar[4];
    readonly Label[] words = new Label[4];
    VBoxContainer pages;
    ScrollContainer diaryScroll;
    Control numbers;
    /// <summary>The entries that are open (they stay open when something new comes in).</summary>
    readonly HashSet<DiaryEntry> open = new();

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
            scale = TestScale > 0f ? TestScale : ControlPanel.ScaleFor(screen);
            Rect2I usable = DisplayServer.ScreenGetUsableRect(screen);
            scale = Math.Max(0.5f, Math.Min(scale, Math.Min(usable.Size.X / (float)DesignWidth, usable.Size.Y / (float)DesignHeight)));
            if (!built) Build();
            ContentScaleFactor = scale;
            MinSize = new Vector2I((int)(560 * scale), (int)(420 * scale));
            Size = new Vector2I((int)Math.Round(DesignWidth * scale), (int)Math.Round(DesignHeight * scale));
            if (!placed)
            {
                Position = usable.Position + (usable.Size - Size) / 2;
                placed = true;
            }
            nextRefresh = 0;
            shownVersion = shownDiary = -1;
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
        PanelInfo now = Provider?.Invoke();
        if (now != null)
        {
            Put(statusLabel, now.Status);
            Put(todayLabel, now.Mood);
        }
        for (int n = 0; n < meters.Length; n++)
        {
            string id = Brain.NeedNames[n];
            double v = Source.Need(id);
            meters[n].Value = v;
            Put(words[n], Strings.T($"need.{id}.{(v < 0.34 ? 0 : v < 0.67 ? 1 : 2)}"));
        }
        if (numbers.Visible) RefreshNumbers();
        else if (Source.Diary.Version != shownDiary) FillDiary();
    }

    // ---------------------------------------------------------------- the window

    void Build()
    {
        built = true;
        var root = new PanelContainer { Theme = ControlPanel.MakeTheme() };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddThemeStyleboxOverride("panel", PanelParts.Flat(Cream, Cream, 0, 0, 0, 0));
        AddChild(root);
        var halves = Column(0);
        root.AddChild(halves);

        // How he is: what he does, the mood of the day, his four needs.
        var head = new PanelContainer();
        head.AddThemeStyleboxOverride("panel", PanelParts.Flat(Mint, Mint, 0, 0, 28, 18));
        var top = Column(12);
        head.AddChild(top);
        var lines = Column(0);
        lines.AddChild(Text(Strings.T("why.title"), 24, "Bold", Green));
        var row = Row(8);
        statusLabel = Text("", 15, "SemiBold", Ink);
        todayLabel = Text("", 15, "Regular", Soft);
        todayLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        todayLabel.ClipText = true;
        row.AddChild(statusLabel);
        row.AddChild(todayLabel);
        lines.AddChild(row);
        top.AddChild(lines);
        var needs = Row(20);
        for (int n = 0; n < meters.Length; n++)
        {
            var box = Column(3);
            box.AddChild(Text(Strings.T("need." + Brain.NeedNames[n]), 13, "SemiBold"));
            var bar = new ProgressBar { MinValue = 0, MaxValue = 1, Step = 0.001, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 6) };
            bar.AddThemeStyleboxOverride("background", PanelParts.Flat(Line, Line, 0, 3, 0, 0));
            bar.AddThemeStyleboxOverride("fill", PanelParts.Flat(Green, Green, 0, 3, 0, 0));
            box.AddChild(bar);
            words[n] = Text("", 13, "Regular", Soft);
            words[n].ClipText = true;
            box.AddChild(words[n]);
            meters[n] = bar;
            needs.AddChild(box);
        }
        top.AddChild(needs);
        halves.AddChild(head);

        diaryScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        var inset = Inset(24, 16, 24, 20);
        pages = Column(2);
        inset.AddChild(pages);
        diaryScroll.AddChild(inset);
        halves.AddChild(diaryScroll);

        var second = Inset(24, 14, 24, 8);
        second.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        second.AddChild(BuildNumbers());
        second.Visible = false;
        numbers = second;
        halves.AddChild(second);

        var foot = new PanelContainer();
        var edge = PanelParts.Flat(Cream, Line, 0, 0, 28, 8);
        edge.BorderWidthTop = 1;
        foot.AddThemeStyleboxOverride("panel", edge);
        var choice = Row(14);
        var says = Row(8);
        says.AddChild(Text(Strings.T("why.numbers"), 14, "SemiBold"));
        says.AddChild(Text(Strings.T("why.numbers.help"), 13, "Regular", Soft));
        choice.AddChild(says);
        var change = new PanelSwitch();
        change.Toggled += on =>
        {
            numbers.Visible = on;
            diaryScroll.Visible = !on;
            needs.Visible = !on;     // there they are with their numbers
            shownVersion = shownDiary = -1;
            nextRefresh = 0;
        };
        choice.AddChild(change);
        foot.AddChild(choice);
        halves.AddChild(foot);
    }

    // ---------------------------------------------------------------- the diary

    void FillDiary()
    {
        shownDiary = Source.Diary.Version;
        foreach (Node old in pages.GetChildren())
        {
            pages.RemoveChild(old);
            old.QueueFree();
        }
        IReadOnlyList<DiaryEntry> entries = Source.Diary.Entries;
        if (entries.Count == 0)
        {
            pages.AddChild(Text(Strings.T("why.empty"), 15, "Regular", Soft, true));
            return;
        }
        string part = "";
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            string here = PartOfDay(entries[i].Time);
            if (here != part)
            {
                part = here;
                var title = Inset(4, i == entries.Count - 1 ? 0 : 14, 0, 4);
                title.AddChild(Text(Strings.T("why.part." + part), 16, "Bold"));
                pages.AddChild(title);
            }
            pages.AddChild(Entry(entries[i]));
        }
    }

    static string PartOfDay(DateTime time)
    {
        if (time.Date != DateTime.Now.Date) return "before";
        return time.Hour < 5 ? "night" : time.Hour < 12 ? "morning" : time.Hour < 17 ? "day" : time.Hour < 22 ? "evening" : "night";
    }

    Control Entry(DiaryEntry entry)
    {
        var frame = new PanelContainer { MouseDefaultCursorShape = Control.CursorShape.PointingHand, FocusMode = Control.FocusModeEnum.All };
        StyleBoxFlat plain = PanelParts.Flat(new Color(Mint, 0f), Line, 0, 12, 10, 8), over = PanelParts.Flat(new Color(Mint, 0.7f), Line, 0, 12, 10, 8);
        frame.AddThemeStyleboxOverride("panel", plain);
        frame.MouseEntered += () => frame.AddThemeStyleboxOverride("panel", over);
        frame.MouseExited += () => frame.AddThemeStyleboxOverride("panel", plain);
        frame.FocusEntered += () => frame.AddThemeStyleboxOverride("panel", over);
        frame.FocusExited += () => frame.AddThemeStyleboxOverride("panel", plain);

        var row = Row(14);
        frame.AddChild(row);
        var time = Text(entry.Time.ToString("HH:mm", Inv), 14, "Regular", Soft);
        time.CustomMinimumSize = new Vector2(42, 34);
        time.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
        row.AddChild(time);
        row.AddChild(Badge(entry.Id));

        var words = Column(0);
        row.AddChild(words);
        words.AddChild(Text(Sentence(entry), 15, "SemiBold", Ink, true));
        words.AddChild(Text(Because(entry), 14, "Regular", Soft, true));
        if (entry.Count > 1) words.AddChild(Text(Strings.T("why.times", entry.Count, entry.First.ToString("HH:mm", Inv)), 13, "Regular", Green));

        // Only what has more to tell can be opened.
        if (entry.Options.Count < 2 && entry.Reasons.Count < 3)
        {
            frame.MouseDefaultCursorShape = Control.CursorShape.Arrow;
            frame.FocusMode = Control.FocusModeEnum.None;
            row.AddChild(new Control { CustomMinimumSize = new Vector2(16, 0) });
            return frame;
        }
        Control more = More(entry);
        more.Visible = open.Contains(entry);
        words.AddChild(more);
        var arrow = new TextureRect
        {
            Texture = Icon(more.Visible ? "less" : "more"),
            Modulate = Green,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(16, 34),
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        row.AddChild(arrow);
        void Turn()
        {
            more.Visible = !more.Visible;
            if (more.Visible) open.Add(entry);
            else open.Remove(entry);
            arrow.Texture = Icon(more.Visible ? "less" : "more");
        }
        // A click, not the start of a drag; or Enter and Space.
        frame.GuiInput += input =>
        {
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } || input.IsActionPressed("ui_accept")) Turn();
        };
        return frame;
    }

    static Control Badge(string id)
    {
        var badge = new PanelContainer { CustomMinimumSize = new Vector2(34, 34), SizeFlagsVertical = Control.SizeFlags.ShrinkBegin, MouseFilter = Control.MouseFilterEnum.Ignore };
        bool strong = id is "angry" or "rare.zoomies" or "window.jump" or "mouse.hunt" or "typing.accompany";
        badge.AddThemeStyleboxOverride("panel", PanelParts.Flat(strong ? Green : Mint, Mint, 0, 17, 7, 7));
        badge.AddChild(new TextureRect
        {
            Texture = Icon(IconFor(id)),
            Modulate = strong ? Paper : Green,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        return badge;
    }

    static string IconFor(string id)
    {
        string kind = id.Contains('.') ? id[..id.IndexOf('.')] : id, what = id[(id.IndexOf('.') + 1)..];
        return kind switch
        {
            "climb" => "climb",
            "window" when what == "climb" => "climb",
            "window" or "windowGone" or "windowLeft" => "window",
            "typing" => what == "watch" ? "eye" : "type",
            "mouse" => what == "watch" ? "eye" : "pounce",
            "huntOver" => "pounce",
            "idle" => what,
            "rare" => what switch { "zoomies" => "run", "startle" => "alarm", "jumpOff" => "window", _ => what },
            "gait" or "aside" or "walkedOff" => what == "trot" ? "run" : "walk",
            "sleepStyle" or "sleepyPet" => "quiet",
            "wake" => "sun",
            "pickedUp" => "touch",
            "chance" => what == "backOut" ? "window" : "eye",
            "nuzzle" or "pet" or "greeted" or "mood" or "fresh" => "mind",
            "turned" => "roll",
            "angry" or "enough" => "angry",
            "tidy" => "desktop",
            "asked" => "touch",
            "quiet" or "hidden" => "quiet",
            _ => "tobi",
        };
    }

    // ---------------------------------------------------------------- the words

    static string Sentence(DiaryEntry entry)
    {
        string word = entry.Word;
        if (word.Length > 0) word = Strings.T((entry.Id == "mood" ? "mood." : "do.") + word);
        return Strings.T("diary." + entry.Id, word);
    }

    static string Because(DiaryEntry entry)
    {
        if (entry.Reasons.Count == 0) return Strings.T("diary." + entry.Id + ".why");
        string first = Strings.T("because." + entry.Reasons[0]);
        return entry.Reasons.Count == 1 ? Strings.T("because.1", first) : Strings.T("because.2", first, Strings.T("because." + entry.Reasons[1]));
    }

    // Turkish has two of them: i becomes İ, ı becomes I.
    static char Capital(char c) => c == 'i' && Strings.Language == "tr" ? 'İ' : c == 'ı' ? 'I' : char.ToUpperInvariant(c);

    /// <summary>The open part of an entry: all reasons, and how much he felt like each of the other things.</summary>
    static Control More(DiaryEntry entry)
    {
        var inset = Inset(0, 8, 0, 6);
        inset.MouseFilter = Control.MouseFilterEnum.Ignore;
        var box = Column(6);
        inset.AddChild(box);
        if (entry.Reasons.Count > 2)
        {
            box.AddChild(Text(Strings.T("why.reasons"), 13, "Bold"));
            foreach (string reason in entry.Reasons)
            {
                string clause = Strings.T("because." + reason);
                box.AddChild(Text("•  " + Capital(clause[0]) + clause[1..], 14, "Regular", Ink, true));
            }
        }
        if (entry.Options.Count < 2) return inset;
        var title = Column(0);
        title.AddChild(Text(Strings.T("why.also"), 13, "Bold"));
        title.AddChild(Text(Strings.T("why.also.help"), 13, "Regular", Soft, true));
        box.AddChild(title);
        double most = 0;
        foreach (var (_, share) in entry.Options) most = Math.Max(most, share);
        foreach (var (name, share) in entry.Options)
        {
            bool chosen = name == entry.Picked;
            var line = Row(12);
            var label = Text(Strings.T($"option.{entry.Decision}.{name}"), 14, chosen ? "Bold" : "Regular", chosen ? Green : Ink);
            label.CustomMinimumSize = new Vector2(190, 0);
            line.AddChild(label);
            var bar = new ProgressBar
            {
                MinValue = 0, MaxValue = 1, Step = 0.001, Value = share / Math.Max(1e-9, most), ShowPercentage = false,
                CustomMinimumSize = new Vector2(0, 8),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            bar.AddThemeStyleboxOverride("background", PanelParts.Flat(Hair, Hair, 0, 4, 0, 0));
            bar.AddThemeStyleboxOverride("fill", PanelParts.Flat(chosen ? Green : Off, Green, 0, 4, 0, 0));
            line.AddChild(bar);
            box.AddChild(line);
        }
        return inset;
    }
}
