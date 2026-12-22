using System;
using Godot;

namespace Tobi;

/// <summary>
/// The rig prototype window: the drawn frame-by-frame Tobi (top lane) and the rigged Tobi (bottom lane) walk side by side
/// at the same speed, so that they can be compared.
/// </summary>
public partial class RigProtoScene : PanelContainer
{
    static readonly Color Ivory = new(249 / 255f, 247 / 255f, 240 / 255f);
    static readonly Color Ink = new(37 / 255f, 51 / 255f, 44 / 255f);
    static readonly string[] CycleIds = { "walk", "trot", "gallop" };

    readonly RigProtoSettings cfg;
    readonly Content content;
    readonly TobiView drawn = new();
    RigCatView rig;
    RigProtoLanes lanes;
    HSlider speedSlider, sizeSlider;
    CheckBox slowBox, pauseBox, overlayBox;
    Label infoLabel, speedValue, sizeValue;

    int size;
    bool sizeDragging;
    bool turning;
    int direction = 1;
    double x = -1, speed, distance, pauseLeft, infoTimer;
    string drawnGait = "walk";
    int warmCycle, warmFrame;

    public RigProtoScene(RigProtoSettings settings)
    {
        cfg = settings;
        content = new Content { Style = Settings.Load().Walk.RigStyle };
        size = Math.Clamp(cfg.DefaultSize, cfg.MinSize, cfg.MaxSize);
    }

    public override void _Ready()
    {
        Theme = MakeTheme();
        var panel = new StyleBoxFlat { BgColor = Ivory };
        AddThemeStyleboxOverride("panel", panel);

        var margin = new MarginContainer();
        foreach (string side in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" })
            margin.AddThemeConstantOverride(side, 14);
        AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        margin.AddChild(column);

        var controls = new HBoxContainer();
        controls.AddThemeConstantOverride("separation", 14);
        column.AddChild(controls);

        controls.AddChild(new Label { Text = "Speed" });
        speedSlider = MakeSlider(0, cfg.MaxSpeed, 0.05, cfg.DefaultSpeed);
        controls.AddChild(speedSlider);
        speedValue = new Label { CustomMinimumSize = new Vector2(100, 0) };
        controls.AddChild(speedValue);
        speedSlider.ValueChanged += value => speedValue.Text = $"{value:0.00} sizes/s";
        speedValue.Text = $"{cfg.DefaultSpeed:0.00} sizes/s";

        controls.AddChild(new Label { Text = "Cat size" });
        sizeSlider = MakeSlider(cfg.MinSize, cfg.MaxSize, 5, size);
        controls.AddChild(sizeSlider);
        sizeValue = new Label { CustomMinimumSize = new Vector2(60, 0), Text = $"{size} px" };
        controls.AddChild(sizeValue);
        sizeSlider.DragStarted += () => sizeDragging = true;
        sizeSlider.DragEnded += _ =>
        {
            sizeDragging = false;
            ApplySize();
        };
        sizeSlider.ValueChanged += value =>
        {
            sizeValue.Text = $"{(int)value} px";
            if (!sizeDragging) ApplySize();
        };

        slowBox = new CheckBox { Text = "Slow motion x0.25" };
        pauseBox = new CheckBox { Text = "Pause" };
        overlayBox = new CheckBox { Text = "Show bones / mesh" };
        var toggles = new HBoxContainer();
        toggles.AddThemeConstantOverride("separation", 18);
        column.AddChild(toggles);
        toggles.AddChild(slowBox);
        toggles.AddChild(pauseBox);
        toggles.AddChild(overlayBox);
        overlayBox.Toggled += on => rig.ShowDebug = on;

        infoLabel = new Label();
        toggles.AddChild(infoLabel);

        lanes = new RigProtoLanes
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        column.AddChild(lanes);

        rig = new RigCatView(RigData.Load(), cfg);
        lanes.AddChild(drawn);
        lanes.AddChild(rig);
        lanes.TopTitle = "Now: drawn frames";
        lanes.BottomTitle = rig.Placeholder ? "Rig (placeholder art)" : "Rig";
        ApplySize();
    }

    static Theme MakeTheme()
    {
        var theme = new Theme();
        theme.SetColor("font_color", "Label", Ink);
        foreach (string name in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" })
            theme.SetColor(name, "CheckBox", Ink);
        return theme;
    }

    static HSlider MakeSlider(double min, double max, double step, double value) => new()
    {
        MinValue = min,
        MaxValue = max,
        Step = step,
        Value = value,
        CustomMinimumSize = new Vector2(200, 24),
        SizeFlagsVertical = SizeFlags.ShrinkCenter,
    };

    void ApplySize()
    {
        size = (int)sizeSlider.Value;
        warmCycle = 0;
        warmFrame = 0;
    }

    /// <summary>Capture mode (--capture): stand 0-4 s, walk 4-10 s, trot 10-16 s, gallop 16-24 s; bone overlay from 20 s.</summary>
    public void CaptureScript(double seconds)
    {
        double wanted = seconds < 4 ? 0.0 : seconds < 10 ? 1.0 : seconds < 16 ? 2.0 : 3.5;
        if (Math.Abs(speedSlider.Value - wanted) > 0.001) speedSlider.Value = wanted;
        bool overlay = seconds >= 20;
        if (overlayBox.ButtonPressed != overlay) overlayBox.ButtonPressed = overlay;
    }

    public override void _Process(double delta)
    {
        if (lanes == null || lanes.Size.X < 100f) return;
        double dt = pauseBox.ButtonPressed ? 0.0 : delta * (slowBox.ButtonPressed ? cfg.SlowMotion : 1.0);
        Advance(dt);
        WarmStep();

        double speedNow = speed;
        rig.Cat.Update(dt, speedNow);
        rig.SetLook(size, direction < 0);
        rig.Position = new Vector2((float)x, lanes.FloorY(1));
        rig.QueueRedraw();

        ShowDrawn(speedNow);
        drawn.Position = new Vector2((float)x, lanes.FloorY(0));

        lanes.QueueRedraw();
        infoTimer -= delta;
        if (infoTimer <= 0.0)
        {
            infoTimer = 0.25;
            infoLabel.Text = $"{Engine.GetFramesPerSecond():0} fps    rig gait: {rig.Cat.GaitName}    drawn gait: {(speedNow < cfg.StopBelowSizes ? "stand" : drawnGait)}"
                + $"    speed: {speedNow:0.00} sizes/s" + (rig.Placeholder ? "    placeholder art" : "");
        }
    }

    // Both cats walk at this speed along the lane and turn at its ends (they brake before, pause, and set off the other way).
    void Advance(double dt)
    {
        double cat = size;
        double margin = cat * 0.8 + 12.0;
        double xMin = margin, xMax = Math.Max(margin, lanes.Size.X - margin);
        if (x < 0) x = xMin;
        x = Math.Clamp(x, xMin, xMax);
        if (dt <= 0.0) return;

        double wanted = speedSlider.Value;
        double remaining = direction > 0 ? xMax - x : x - xMin;
        double cap = Math.Sqrt(2.0 * cfg.AccelSizes * Math.Max(0.0, remaining) / cat);
        double goal = turning ? 0.0 : Math.Min(wanted, cap);
        double step = cfg.AccelSizes * dt;
        speed = speed < goal ? Math.Min(goal, speed + step) : Math.Max(goal, speed - step);

        double moved = direction * speed * cat * dt;
        x += moved;
        distance += Math.Abs(moved);
        remaining = direction > 0 ? xMax - x : x - xMin;
        if (remaining <= 1.5)
        {
            x = direction > 0 ? xMax : xMin;
            speed = 0.0;
            if (!turning && wanted > 0.0)
            {
                turning = true;
                pauseLeft = cfg.EndPauseSec;
            }
        }
        if (turning)
        {
            pauseLeft -= dt;
            if (pauseLeft <= 0.0)
            {
                direction = -direction;
                turning = false;
            }
        }
    }

    // The drawn Tobi: the cycle frame that belongs to the distance walked (the paws stay on the ground), like the app does it.
    void ShowDrawn(double speedNow)
    {
        drawnGait = speedNow < cfg.WalkBelow ? "walk" : speedNow < cfg.TrotBelow ? "trot" : "gallop";
        bool standing = speedNow < cfg.StopBelowSizes;
        DrawnCycle cycle = content.Cycle(standing ? "walk" : drawnGait) ?? content.Cycle("walk");
        if (cycle == null) return;
        int step = standing ? 0 : cycle.FrameAt(distance, size);
        drawn.ShowFrame(content.GetFrame(cycle.Pose, step, size), direction < 0, size, -1);
    }

    // After a new size: prepares the frames of the cycles a little at a time, so that there is no hitch when a gait starts.
    void WarmStep()
    {
        for (int n = 0; n < 2 && warmCycle < CycleIds.Length; n++)
        {
            DrawnCycle cycle = content.Cycle(CycleIds[warmCycle]);
            if (cycle == null || warmFrame >= cycle.Frames)
            {
                warmCycle++;
                warmFrame = 0;
                continue;
            }
            content.GetFrame(cycle.Pose, warmFrame++, size);
        }
    }
}
