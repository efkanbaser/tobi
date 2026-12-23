using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Tobi;

/// <summary>
/// The stage: Tobi's window is a transparent strip as wide as all screens together that stays where it is while he walks inside it.
/// Before, a small window moved along with him; its movement and the picture in it reached the screen at slightly different moments,
/// which made his paws tremble, and the changing click region left stray pixels.
/// Clicks go through the strip unless the cursor is over him (checked every frame).
/// Where that is not possible (or rig.stageWindow is false) the window is small and moves, and the region decides about clicks.
/// </summary>
public partial class Main
{
    bool staged;
    int stageLeft;
    Vector2I stageSpan;         // left and right end of all screens
    StageIcon stageIcon;        // the icon he carries, drawn in his window
    long stageCheckAt;
    double refreshMs = 1000.0 / 60.0;

    // ---------------------------------------------------------------- time

    static double clock = -1, clockRaw;

    /// <summary>The time of this frame in milliseconds. It advances in whole screen refreshes, so movement is even; it never drifts from the real time.</summary>
    static double NowExact => clock < 0 ? Time.GetTicksUsec() / 1000.0 : clock;

    void TickClock()
    {
        double raw = Time.GetTicksUsec() / 1000.0;
        if (clock < 0) clock = clockRaw = raw;
        double step = raw - clockRaw;
        clockRaw = raw;
        double frames = Math.Round(step / refreshMs);
        if (frames >= 1 && frames <= 4 && Math.Abs(step - frames * refreshMs) < refreshMs * 0.35) step = frames * refreshMs;
        double next = clock + step, drift = raw - next;
        clock = Math.Abs(drift) > 80 ? Math.Max(raw, clock) : Math.Max(clock, next + drift * 0.04);
    }

    /// <summary>Full speed (one step per screen refresh) while he moves across the screen; what he does on the spot is smooth with fewer; ears, eyes, a tapping tail and small shifts need fewer
    /// pictures; breathing fewer still, and asleep the fewest. The loop sleeps the rest of the time.</summary>
    void SetPace(bool full)
    {
        var r = settings.Rig;
        int sleep = full ? (pressed || Airborne || SideTravels ? 500 : r.OnTheSpotSleepUsec) : !sideStill && !hidden ? r.CalmSleepUsec : IsSleeping(Now) || hidden ? r.AsleepSleepUsec : r.IdleSleepUsec;
        CountPace(full);
        if (OS.LowProcessorUsageModeSleepUsec != sleep) OS.LowProcessorUsageModeSleepUsec = sleep;
    }

    // Developer flag --stats: every 30 s a line in the log about how much he works. The panel stays closed.
    static readonly bool Stats = Array.IndexOf(OS.GetCmdlineArgs(), "--stats") >= 0 || Array.IndexOf(OS.GetCmdlineUserArgs(), "--stats") >= 0;
    long statsAt;
    int statLoops, statFull, statDrawn;
    double statCpu;
    readonly Dictionary<string, int> statWhy = new();

    /// <summary>Why he is drawn at full speed right now (--stats).</summary>
    void CountWhy(string why) => statWhy[why] = statWhy.GetValueOrDefault(why) + 1;

    void CountPace(bool full)
    {
        if (!Stats) return;
        statLoops++;
        if (full) statFull++;
        long t = Now;
        if (statsAt == 0)
        {
            statsAt = t;
            statCpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds;
        }
        if (t - statsAt < 30000) return;
        double cpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds, seconds = (t - statsAt) / 1000.0;
        GD.Print($"Stats: {(IsSleeping(t) ? "asleep" : walking ? "walking" : "awake")}, posture {posture}, {statLoops / seconds:0} loops/s, {statDrawn / seconds:0} pictures/s, "
            + $"full speed {100.0 * statFull / Math.Max(1, statLoops):0}% of loops, CPU {(cpu - statCpu) / seconds / 10.0:0.0}% of one core; full speed for: "
            + string.Join(", ", statWhy.OrderByDescending(w => w.Value).Select(w => $"{w.Key} {w.Value}")));
        statWhy.Clear();
        statsAt = t;
        statCpu = cpu;
        statLoops = statFull = statDrawn = 0;
    }

    // ---------------------------------------------------------------- the strip

    void SetUpStage()
    {
        staged = settings.Rig != null && settings.Rig.StageWindow && platform.SetClickThrough(window, true);
    }

    static Vector2I ScreenSpan()
    {
        int left = int.MaxValue, right = int.MinValue;
        for (int i = 0; i < DisplayServer.GetScreenCount(); i++)
        {
            Vector2I at = DisplayServer.ScreenGetPosition(i), size = DisplayServer.ScreenGetSize(i);
            left = Math.Min(left, at.X);
            right = Math.Max(right, at.X + size.X);
        }
        return left < right ? new Vector2I(left, right) : new Vector2I(0, 1920);
    }

    /// <summary>Now and then: the refresh rate of his screen, and whether screens were added, removed or resized.</summary>
    void CheckStage(long t)
    {
        if (t < stageCheckAt) return;
        stageCheckAt = t + 1000;
        float rate = DisplayServer.ScreenGetRefreshRate(FindScreen(Ground));
        refreshMs = rate > 20f ? 1000.0 / rate : 1000.0 / 60.0;
        // Normally the screen sets the pace; this only holds the loop back where it does not.
        Engine.MaxFps = (int)Math.Ceiling(1000.0 / refreshMs * 1.15);
        if (!staged || ScreenSpan() == stageSpan) return;
        ApplyWindowSize();
        MoveWindow();
    }

    /// <summary>The cursor is over the visible Tobi.</summary>
    bool CursorOnTobi()
    {
        if (hidden || lastRegion == null || lastRegion.Length < 3) return false;
        Vector2 point = DisplayServer.MouseGetPosition() - window.Position;
        return Geometry2D.IsPointInPolygon(point - view.Position, lastRegion);
    }

    /// <summary>Every frame: the strip takes the mouse only while the cursor is on him (or he is being held).</summary>
    void StepStage()
    {
        if (staged) platform.SetClickThrough(window, !(pressed || CursorOnTobi()));
    }

    /// <summary>The part of the screen Tobi can cover.</summary>
    Rect2I CatRect()
    {
        if (actor.Hang.Grip != RigGrip.None || Airborne || climbPhase != 0 || wallLeave > 0f)
        {
            // Hanging, on a wall and in the air he needs more room: all the height there is.
            return new Rect2I((int)Math.Round(groundX) - catSize * 3 / 2, groundY - (windowSize.Y - bottomMargin), catSize * 3, windowSize.Y);
        }
        int width = catSize * 5 / 2, below = Math.Min(bottomMargin, catSize / 5);
        return new Rect2I((int)Math.Round(groundX) - width / 2, groundY - catSize * 3 / 2, width, catSize * 3 / 2 + below);
    }
}

/// <summary>A picture that moves over the desktop while he tidies up.</summary>
public interface ITidyPicture
{
    /// <summary>Top left corner on the screen.</summary>
    void MoveTo(Vector2 position);
    void Close();
}

/// <summary>The icon in Tobi's mouth, drawn behind him in his own window, so that the two can never come apart.</summary>
public sealed class StageIcon : ITidyPicture
{
    readonly TidyPicture picture;
    readonly Window window;
    Vector2 at;

    public StageIcon(Node parent, Window stage, Image image, Vector2I position, int size)
    {
        window = stage;
        picture = new TidyPicture
        {
            Box = new Vector2(size, size),
            Texture = image == null ? null : ImageTexture.CreateFromImage(image),
            ZIndex = -1,
        };
        parent.AddChild(picture);
        MoveTo(position);
    }

    public void MoveTo(Vector2 position)
    {
        at = position;
        Place();
    }

    /// <summary>Call when the window moved.</summary>
    public void Place() => picture.Position = at - window.Position;

    public void Close() => picture.QueueFree();
}
