using System;
using System.Collections.Generic;
using System.Text;
using Godot;
using static Tobi.PanelParts;

namespace Tobi;

/// <summary>The developer view of the Why window: exact needs, every decision with its weights, and buttons that start a moment.</summary>
public partial class WhyWindow
{
    void RefreshNumbers()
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

    // ---------------------------------------------------------------- building it

    static StyleBoxFlat Flat(Color fill, int radius)
    {
        var style = new StyleBoxFlat { BgColor = fill };
        style.SetCornerRadiusAll(radius);
        return style;
    }

    Control BuildNumbers()
    {
        var column = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 4);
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
        return column;
    }
}
