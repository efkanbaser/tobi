using System;
using Godot;
using static Tobi.PanelParts;

namespace Tobi;

/// <summary>The pages of the control panel. The texts of an option are opt.id and opt.id.help, its choices opt.id.0, opt.id.1, ...</summary>
public partial class ControlPanel
{
    Control BuildPage(string name)
    {
        VBoxContainer column = Column(name == "tobi" ? 20 : 18);
        if (name != "tobi")
        {
            var head = Column(0);
            head.AddChild(Text(Strings.T("page." + name), 26, "Bold", Green));
            head.AddChild(Text(Strings.T("page." + name + ".help"), 15, "Regular", Soft, true));
            column.AddChild(head);
        }
        switch (name)
        {
            case "tobi": TobiPage(column); break;
            case "play": PlayPage(column); break;
            case "mind": MindPage(column); break;
            case "habits":
                column.AddChild(Text(Strings.T("habits.moving"), 16, "Bold"));
                var habits = Card(column);
                Choice(habits, "lively", 3);
                Switch(habits, "roam");
                Choice(habits, "walks", 3, i => i["roam"] == 1);
                Choice(habits, "windows", 3, i => i["roam"] == 1);
                Switch(habits, "climbs", i => i["roam"] == 1);
                Switch(habits, "prints");
                column.AddChild(Text(Strings.T("habits.you"), 16, "Bold"));
                var you = Card(column);
                Switch(you, "typing");
                Switch(you, "sameKeys", i => i["typing"] == 1);
                Switch(you, "soloTyping");
                Switch(you, "cursor");
                break;
            case "touch":
                var touch = Card(column);
                Choice(touch, "petting", 2);
                Switch(touch, "carry", i => i["stay"] == 0);
                Switch(touch, "stay");
                break;
            case "sounds": SoundsPage(column); break;
            case "quiet":
                var quiet = Card(column);
                Choice(quiet, "dnd", 4);
                Switch(quiet, "quietHours");
                Times(quiet);
                break;
            case "desktop": DesktopPage(column); break;
            case "general": GeneralPage(column); break;
        }
        return column;
    }

    // ---------------------------------------------------------------- Tobi

    static readonly string[] NeedIds = { "energy", "curiosity", "play", "attention" };

    void TobiPage(VBoxContainer column)
    {
        var hero = new PanelContainer { CustomMinimumSize = new Vector2(0, 244) };
        hero.AddThemeStyleboxOverride("panel", Flat(Mint, Mint, 0, 18, 26, 10));
        column.AddChild(hero);
        var row = Row(8);
        hero.AddChild(row);
        var words = Column(6);
        words.Alignment = BoxContainer.AlignmentMode.Center;
        words.AddChild(Text(Strings.T("panel.now"), 14, "SemiBold", Soft));
        Label status = Text("", 26, "Bold", Green, true), mood = Text("", 15, "Regular", Ink, true);
        words.AddChild(status);
        words.AddChild(mood);
        row.AddChild(words);
        row.AddChild(new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://content/rig/portrait.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(246, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
        });
        updates.Add((i, _) =>
        {
            Put(mood, i.Mood);
            if (status.Text == i.Status) return;
            status.Text = i.Status;
            status.AddThemeFontSizeOverride("font_size", i.Status.Length > 60 ? 19 : i.Status.Length > 34 ? 22 : 26);
        });

        var needs = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        needs.AddThemeConstantOverride("h_separation", 32);
        needs.AddThemeConstantOverride("v_separation", 14);
        for (int n = 0; n < NeedIds.Length; n++)
        {
            int index = n;
            string id = NeedIds[n];
            var box = Column(5);
            var line = Row(8);
            var caption = Text(Strings.T("need." + id), 15, "SemiBold");
            caption.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            Label word = Text("", 15, "Regular", Soft);
            line.AddChild(caption);
            line.AddChild(word);
            box.AddChild(line);
            var bar = new ProgressBar { MinValue = 0, MaxValue = 1, Step = 0.001, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 8) };
            bar.AddThemeStyleboxOverride("background", Flat(Bar, Bar, 0, 4, 0, 0));
            bar.AddThemeStyleboxOverride("fill", Flat(Green, Green, 0, 4, 0, 0));
            box.AddChild(bar);
            needs.AddChild(box);
            updates.Add((i, _) =>
            {
                double v = i.Needs[index];
                bar.Value = v;
                Put(word, Strings.T($"need.{id}.{(v < 0.34 ? 0 : v < 0.67 ? 1 : 2)}"));
            });
        }
        column.AddChild(needs);

        var quick = Tiles(4);
        Tile(quick, "pet", "mind", 96);
        Tile(quick, "walk", "walk", 96);
        Tile(quick, "recall", "here", 96);
        SleepTile(quick, 96);
        column.AddChild(quick);

        var why = new Button { CustomMinimumSize = new Vector2(0, 50), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        Dress(why, Paper, Line, Mint, Green, 14);
        why.Pressed += () => Acted?.Invoke("why");
        var inside = Inset(18, 0, 14, 0);
        inside.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        inside.MouseFilter = Control.MouseFilterEnum.Ignore;
        var parts = Row(10);
        parts.MouseFilter = Control.MouseFilterEnum.Ignore;
        parts.AddChild(Text(Strings.T("panel.why"), 15, "Bold", Green));
        var more = Text(Strings.T("panel.why.help"), 15, "Regular", Ink);
        more.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        parts.AddChild(more);
        parts.AddChild(new TextureRect
        {
            Texture = Icon("next"),
            Modulate = Green,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(18, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
        });
        inside.AddChild(parts);
        why.AddChild(inside);
        updates.Add((i, _) => why.Visible = i["showWhy"] == 1);
        column.AddChild(why);
    }

    // ---------------------------------------------------------------- Play

    void PlayPage(VBoxContainer column)
    {
        Group("together", ("pet", "mind"), ("recall", "here"), ("pounce", "pounce"), ("type", "type"));
        Group("cat", ("groom", "groom"), ("scratch", "scratch"), ("knead", "knead"), ("shake", "shake"),
            ("stretch", "stretch"), ("roll", "roll"), ("tailChase", "tailChase"), ("rest", "rest"));
        GridContainer own = Group("around", ("walk", "walk"), ("climb", "climb"), ("suit", "suit"));
        SleepTile(own, 82);

        GridContainer Group(string title, params (string Id, string Icon)[] items)
        {
            var box = Column(8);
            box.AddChild(Text(Strings.T("play." + title), 16, "Bold"));
            var tiles = Tiles(4);
            foreach (var (id, icon) in items) Tile(tiles, id, icon, 82);
            box.AddChild(tiles);
            column.AddChild(box);
            return tiles;
        }
    }

    static GridContainer Tiles(int columns)
    {
        var grid = new GridContainer { Columns = columns, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        return grid;
    }

    /// <summary>A large button with an icon over its name.</summary>
    Button Tile(Control into, string id, string icon, int height)
    {
        var tile = new Button
        {
            Text = Strings.T("do." + id),
            Icon = Icon(icon),
            IconAlignment = HorizontalAlignment.Center,
            VerticalIconAlignment = VerticalAlignment.Top,
            CustomMinimumSize = new Vector2(0, height),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClipText = true,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
        };
        tile.AddThemeConstantOverride("icon_max_width", 26);
        tile.AddThemeConstantOverride("h_separation", 4);
        Dress(tile, Paper, Line, Mint, Green, 14, 6, 6);
        // Icon and name together in the middle.
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            tile.GetThemeStylebox(state).ContentMarginTop = (height - 50) / 2;
        tile.Pressed += () => Acted?.Invoke(id);
        updates.Add((i, _) => tile.Disabled = i.Quiet || i.Airborne);
        into.AddChild(tile);
        return tile;
    }

    void SleepTile(Control into, int height)
    {
        Button tile = Tile(into, "sleep", "quiet", height);
        bool asleep = false;
        updates.Add((i, _) =>
        {
            if (i.Snooze == asleep) return;
            asleep = i.Snooze;
            tile.Text = Strings.T(asleep ? "do.wake" : "do.sleep");
            tile.Icon = Icon(asleep ? "sun" : "quiet");
        });
    }

    // ---------------------------------------------------------------- Personality

    void MindPage(VBoxContainer column)
    {
        Trait("energetic", i => i.Energetic);
        Trait("brave", i => i.Brave);
        Trait("clingy", i => i.Clingy);
        var again = Plain("mind.again");
        again.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        AskFirst(again, "resetMind");
        column.AddChild(again);
        column.AddChild(Text(Strings.T("mind.again.help"), 14, "Regular", Soft, true));

        void Trait(string id, Func<PanelInfo, double> value)
        {
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", Flat(Paper, Line, 1, 14, 20, 13));
            var box = Column(3);
            card.AddChild(box);
            var ends = Row(8);
            var low = Text(Strings.T($"mind.{id}.low"), 15, "Bold");
            low.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            ends.AddChild(low);
            ends.AddChild(Text(Strings.T($"mind.{id}.high"), 15, "Bold"));
            box.AddChild(ends);
            HSlider slider = Slider(0, 1, 0.05);
            box.AddChild(slider);
            Label says = Text("", 15, "Regular", Ink, true);
            box.AddChild(says);
            bool holds = false;
            slider.DragStarted += () => holds = true;
            slider.DragEnded += _ => holds = false;
            slider.ValueChanged += v => PersonalityChanged?.Invoke(id, v);
            updates.Add((i, _) =>
            {
                if (!holds && Math.Abs(slider.Value - value(i)) > 0.0005) slider.SetValueNoSignal(value(i));
                Put(says, Strings.T($"mind.{id}.{(slider.Value < 0.35 ? 0 : slider.Value > 0.65 ? 2 : 1)}"));
            });
            column.AddChild(card);
        }
    }

    // ---------------------------------------------------------------- Sounds

    void SoundsPage(VBoxContainer column)
    {
        var card = Card(column);
        Switch(card, "sounds");
        Volume(card, "meowVolume", "tryMeow");
        Volume(card, "purrVolume", "tryPurr");
        var pick = Plain("opt.purrFile.button");
        pick.Pressed += ChoosePurr;
        Label help = Offer(card, "purrFile", pick);
        var own = Plain("opt.ownVoice.button");
        own.Pressed += () => Acted?.Invoke("ownVoice");
        Offer(card, "ownVoice", own, i => i.VoiceName.Length > 0);
        updates.Add((i, _) => Put(help, i.VoiceName.Length > 0 ? Strings.T("opt.purrFile.now", i.VoiceName) : Strings.T("opt.purrFile.help")));
    }

    void Volume(VBoxContainer card, string id, string tryIt)
    {
        HSlider slider = Slider(0, 100, 5);
        slider.CustomMinimumSize = new Vector2(180, 28);
        slider.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        bool holds = false;
        slider.DragStarted += () => holds = true;
        slider.ValueChanged += v => OptionChanged?.Invoke(id, (int)Math.Round(v));
        slider.DragEnded += _ =>
        {
            holds = false;
            Acted?.Invoke(tryIt);
        };
        Offer(card, id, slider);
        updates.Add((i, _) =>
        {
            slider.Editable = i["sounds"] == 1;
            slider.Modulate = new Color(1, 1, 1, slider.Editable ? 1f : 0.5f);
            if (!holds && (int)Math.Round(slider.Value) != i[id]) slider.SetValueNoSignal(i[id]);
        });
    }

    // ---------------------------------------------------------------- Quiet time

    void Times(VBoxContainer card)
    {
        var box = Row(8);
        box.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        Clock("quietFrom");
        var to = Text(Strings.T("opt.quietTimes.to"), 15, "Regular", Soft);
        to.HorizontalAlignment = HorizontalAlignment.Center;
        to.CustomMinimumSize = new Vector2(34, 0);
        box.AddChild(to);
        Clock("quietTo");
        Offer(card, "quietTimes", box, i => i["quietHours"] == 1);

        void Clock(string id)
        {
            int now = 0;
            var time = Text("", 16, "SemiBold");
            time.HorizontalAlignment = HorizontalAlignment.Center;
            time.CustomMinimumSize = new Vector2(52, 0);
            box.AddChild(Step("−", -30));
            box.AddChild(time);
            box.AddChild(Step("+", 30));
            updates.Add((i, _) =>
            {
                now = i[id];
                Put(time, Main.Clock(now));
            });

            Button Step(string sign, int minutes)
            {
                var button = new Button { Text = sign, CustomMinimumSize = new Vector2(36, 36), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
                Dress(button, Paper, Line, Mint, Green, 10, 4, 2);
                button.Pressed += () =>
                {
                    now = ((now + minutes) % 1440 + 1440) % 1440;
                    Put(time, Main.Clock(now));
                    OptionChanged?.Invoke(id, now);
                };
                return button;
            }
        }
    }

    // ---------------------------------------------------------------- Desktop

    void DesktopPage(VBoxContainer column)
    {
        var card = Card(column);
        Button tidy = Action("tidy", "tidy", (i, b) =>
        {
            Put(b, Strings.T(i.TidyRunning ? "opt.tidy.stop" : "opt.tidy.button"));
            b.Disabled = i.Quiet && !i.TidyRunning;
        });
        Action("tidySkip", "tidySkip", null, i => i.TidyRunning);
        Action("designLayout", "designLayout", (i, b) => b.Disabled = i.TidyRunning);
        Action("tidyRemember", "tidyRemember", (i, b) => b.Disabled = i.TidyRunning);
        Action("tidyRestore", "tidyRestore", (i, b) => b.Disabled = i.TidyRunning || !i.HasRemembered);
        Action("tidyUndo", "tidyUndo", (i, b) => b.Disabled = i.TidyRunning || !i.HasLast);
        Action("tidyFirst", "tidyFirst", (i, b) => b.Disabled = i.TidyRunning || !i.HasFirst);

        Button Action(string id, string act, Action<PanelInfo, Button> look, Func<PanelInfo, bool> shown = null)
        {
            var button = Plain($"opt.{id}.button");
            button.Pressed += () => Acted?.Invoke(act);
            Offer(card, id, button, shown);
            if (look != null) updates.Add((i, _) => look(i, button));
            return button;
        }
    }

    // ---------------------------------------------------------------- General

    void GeneralPage(VBoxContainer column)
    {
        var card = Card(column);
        Choice(card, "size", 5);
        Screens(card);
        Switch(card, "autostart", i => i.CanStartWithSystem);
        Switch(card, "openAtStart");
        Switch(card, "showWhy");
        var home = Plain("opt.home.button");
        home.Pressed += () => Acted?.Invoke("home");
        updates.Add((i, _) => home.Disabled = i.Quiet);
        Offer(card, "home", home);
        var reset = Plain("opt.reset.button");
        AskFirst(reset, "resetOptions");
        Offer(card, "reset", reset);
        column.AddChild(Text(Strings.T("panel.version", (string)ProjectSettings.GetSetting("application/config/version", "")), 13, "Regular", Soft));
    }

    // One button for every screen there is; plugging one in or out makes them anew.
    void Screens(VBoxContainer card)
    {
        var place = Row(0);
        place.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        Offer(card, "screen", place, i => i.Screens > 1);
        int shown = 0;
        Action<int> mark = null;
        updates.Add((i, _) =>
        {
            if (i.Screens != shown)
            {
                shown = i.Screens;
                foreach (Node old in place.GetChildren()) old.QueueFree();
                var names = new string[shown];
                for (int n = 0; n < shown; n++) names[n] = (n + 1).ToString();
                (Control buttons, Action<int> markIt) = Segments(names, n => OptionChanged?.Invoke("screen", n));
                place.AddChild(buttons);
                mark = markIt;
            }
            mark?.Invoke(i["screen"]);
        });
    }

    // ---------------------------------------------------------------- parts of a page

    static VBoxContainer Card(VBoxContainer column)
    {
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", Flat(Paper, Line, 1, 14, 0, 3));
        var rows = Column(0);
        frame.AddChild(rows);
        column.AddChild(frame);
        return rows;
    }

    /// <summary>One option: its name, what it does, and something to change it with. Returns the label of the explanation.</summary>
    Label Offer(VBoxContainer card, string id, Control control, Func<PanelInfo, bool> shown = null)
    {
        var row = new PanelContainer();
        var style = Flat(new Color(0, 0, 0, 0), Hair, 0, 0, 18, 10);
        if (card.GetChildCount() > 0) style.BorderWidthTop = 1;
        row.AddThemeStyleboxOverride("panel", style);
        var parts = Row(20);
        row.AddChild(parts);
        var words = Column(0);
        words.Alignment = BoxContainer.AlignmentMode.Center;
        words.AddChild(Text(Strings.T("opt." + id), 15, "SemiBold"));
        Label help = Text(Strings.T("opt." + id + ".help"), 14, "Regular", Soft, true);
        words.AddChild(help);
        parts.AddChild(words);
        control.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        parts.AddChild(control);
        card.AddChild(row);
        if (shown != null) updates.Add((i, _) => row.Visible = shown(i));
        return help;
    }

    void Switch(VBoxContainer card, string id, Func<PanelInfo, bool> shown = null)
    {
        var button = new PanelSwitch { TooltipText = "" };
        button.Toggled += on => OptionChanged?.Invoke(id, on ? 1 : 0);
        Offer(card, id, button, shown);
        updates.Add((i, first) =>
        {
            if (first || button.ButtonPressed != (i[id] == 1)) button.Show(i[id] == 1, first);
        });
    }

    void Choice(VBoxContainer card, string id, int count, Func<PanelInfo, bool> shown = null)
    {
        var names = new string[count];
        for (int n = 0; n < count; n++) names[n] = Strings.T($"opt.{id}.{n}");
        (Control buttons, Action<int> mark) = Segments(names, n => OptionChanged?.Invoke(id, n));
        Offer(card, id, buttons, shown);
        updates.Add((i, _) => mark(i[id]));
    }

    /// <summary>Buttons side by side, one of them chosen.</summary>
    static (Control Buttons, Action<int> Mark) Segments(string[] names, Action<int> pick)
    {
        var row = Row(0);
        row.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        var buttons = new Button[names.Length];
        int chosen = -2;
        void Mark(int index)
        {
            if (index == chosen) return;
            chosen = index;
            for (int n = 0; n < buttons.Length; n++)
            {
                bool here = n == index;
                Dress(buttons[n], here ? Green : Paper, here ? Green : Line, here ? Green : Mint, here ? Paper : Green, 0, 13, 6);
                foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                {
                    var style = (StyleBoxFlat)buttons[n].GetThemeStylebox(state);
                    if (n == 0) style.CornerRadiusTopLeft = style.CornerRadiusBottomLeft = 10;
                    if (n == buttons.Length - 1) style.CornerRadiusTopRight = style.CornerRadiusBottomRight = 10;
                    if (n > 0) style.BorderWidthLeft = 0;
                }
            }
        }
        for (int n = 0; n < names.Length; n++)
        {
            int index = n;
            buttons[n] = new Button { Text = names[n], CustomMinimumSize = new Vector2(40, 38), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
            buttons[n].Pressed += () =>
            {
                Mark(index);
                pick(index);
            };
            row.AddChild(buttons[n]);
        }
        return (row, Mark);
    }

    static HSlider Slider(double min, double max, double step) => new()
    {
        MinValue = min,
        MaxValue = max,
        Step = step,
        Value = (min + max) * 0.5,
        Scrollable = false,
        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        CustomMinimumSize = new Vector2(0, 28),
        MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
    };

    static Button Plain(string textKey)
    {
        var button = new Button { Text = Strings.T(textKey), CustomMinimumSize = new Vector2(0, 40), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        Dress(button, Paper, Line, Mint, Green, 10, 16, 6);
        return button;
    }

    /// <summary>The first press only asks; the second one, soon after, does it.</summary>
    void AskFirst(Button button, string act)
    {
        button.Pressed += () =>
        {
            int waiting = asking.FindIndex(a => a.Button == button);
            if (waiting < 0)
            {
                asking.Add((button, button.Text, Ticks + SureMs));
                button.Text = Strings.T("panel.sure");
                return;
            }
            button.Text = asking[waiting].Text;
            asking.RemoveAt(waiting);
            Acted?.Invoke(act);
        };
    }
}
