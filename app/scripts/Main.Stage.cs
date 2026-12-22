using System;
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

    /// <summary>Full speed (one step per screen refresh) while he moves; otherwise the loop sleeps most of the time.</summary>
    void SetPace(bool busy)
    {
        int sleep = busy ? 500 : settings.Rig?.IdleSleepUsec ?? 15000;
        if (OS.LowProcessorUsageModeSleepUsec != sleep) OS.LowProcessorUsageModeSleepUsec = sleep;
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
        if (FullRig && actor.Hang.Grip != RigGrip.None)
        {
            // Hanging he needs more room: all the height there is.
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
