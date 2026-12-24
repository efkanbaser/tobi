using System;
using Godot;

namespace Tobi;

/// <summary>
/// Sitting on top of windows and jumping between them (ported from the old Ledges.cs).
/// The platform layer says which window is in front and what its frame is; the rules here are the same on every system.
/// </summary>
public partial class Main
{
    long perchId;                      // the window Tobi sits on (0 = the ground)
    Rect2I rail;                       // that window's top edge (clipped to the work area)
    long candidate, landingWindow;     // a window waiting for its focus delay; the window being flown to
    Rect2I candidateRect, landingRail;
    long sinceFocus, resumeFocus, flightLast;
    int flightElapsed, flightTotal;
    Vector2I takeoff, landing;
    double flightArc;                  // arc height of the current flight (rolled per flight)

    long windowLookAt;
    bool falling;                      // let go in mid-air: he drops instead of jumping

    bool Airborne => flightTotal > 0 || OnWall || Flying;
    Vector2I Feet => new((int)Math.Round(groundX), groundY);

    static bool IsEmpty(Rect2I r) => r.Size.X <= 0 || r.Size.Y <= 0;

    static Rect2I Intersect(Rect2I a, Rect2I b)
    {
        int left = Math.Max(a.Position.X, b.Position.X), top = Math.Max(a.Position.Y, b.Position.Y);
        int right = Math.Min(a.End.X, b.End.X), bottom = Math.Min(a.End.Y, b.End.Y);
        return right > left && bottom > top ? new Rect2I(left, top, right - left, bottom - top) : new Rect2I();
    }

    static double Gap(Vector2I a, Vector2I b)
    {
        double dx = a.X - b.X, dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    static Vector2I Mix(Vector2I a, Vector2I b, double k) =>
        new((int)Math.Round(a.X + (b.X - a.X) * k), (int)Math.Round(a.Y + (b.Y - a.Y) * k));

    static double Smooth(double u)
    {
        u = Math.Max(0, Math.Min(1, u));
        return u * u * (3 - 2 * u);
    }

    static Rect2I WorkAreaAt(Vector2I point) => DisplayServer.ScreenGetUsableRect(FindScreen(point));

    /// <summary>The top edge of a window if Tobi may sit on it (right kind of window, big enough, not too high); otherwise empty.</summary>
    Rect2I UsableEdge(long id)
    {
        if (id == 0) return new Rect2I();
        Rect2I? frame = platform.PerchFrame(id);
        if (frame == null) return new Rect2I();
        var cfg = settings.Perch;
        Rect2I work = WorkArea;
        Rect2I r = Intersect(work, frame.Value);
        if (r.Size.X < cfg.MinWidth * catSize || r.Size.Y < cfg.MinHeightPx
            || r.Position.Y < work.Position.Y + (int)(catSize * cfg.TopMargin))
            return new Rect2I();
        return r;
    }

    void ForgetFocus()
    {
        sinceFocus = resumeFocus = Now;
        candidate = 0;
        candidateRect = new Rect2I();
    }

    void Detach()
    {
        perchId = 0;
        rail = new Rect2I();
    }

    void InterruptFlight()
    {
        crouching = false;
        if (scenePhase != 0) EndScene();
        runAfterLanding = false;
        StopClimb(!pressed);
        if (!Airborne) return;
        flightTotal = 0;
        falling = false;
        Detach();
        Settle();
        ForgetFocus();
    }

    Vector2I OnRail(Rect2I edge, int intendedX)
    {
        int pad = (int)(catSize * settings.Walk.EdgeMargin);
        return new Vector2I(ClampInt(intendedX, edge.Position.X + pad, edge.End.X - pad), edge.Position.Y);
    }

    /// <summary>Starts a flight to the target. Unless crouch is false, he first crouches for a moment (Main.Liveliness.cs).</summary>
    void Launch(Vector2I target, long window, Rect2I edge, long t, bool crouch = true)
    {
        if (OnWall)
        {
            OffTheWall(true);
            crouch = false;
        }
        if (crouch && !crouching && Gap(Feet, target) >= settings.Perch.MinFlightPx)
        {
            BeginCrouch(target, window, edge, t);
            return;
        }
        LaunchNow(target, window, edge, t);
    }

    void LaunchNow(Vector2I target, long window, Rect2I edge, long t)
    {
        var cfg = settings.Perch;
        CancelMoments();
        StopWalk();
        EndDecision(false);
        watchUntil = 0;
        prints.Clear();
        activity = null;
        runAfterLanding = false;
        takeoff = Feet;
        landing = target;
        landingWindow = window;
        landingRail = edge;
        Detach();
        double length = Gap(takeoff, landing);
        if (length < cfg.MinFlightPx)
        {
            Land();
            return;
        }
        falling = false;
        facing = landing.X < takeoff.X ? -1 : 1;
        flightLast = t;
        flightElapsed = 0;
        flightTotal = ClampInt((int)(Dice.Roll(cfg.FlightBaseMs) + length * Dice.Roll(cfg.FlightMsPerPx)), cfg.FlightMinMs, cfg.FlightMaxMs);
        flightArc = Math.Min(catSize * Dice.Roll(cfg.ArcSize), length * Dice.Roll(cfg.ArcDistance));
    }

    void Land()
    {
        flightTotal = 0;
        falling = false;
        groundX = landing.X;
        groundY = landing.Y;
        Settle();
        perchId = landingWindow;
        rail = landingRail;
        lastKey = "";
        PlanWalk();
        nextIdle = Now + Dice.RollMs(settings.Perch.AfterLandingMs);
        ForgetFocus();
    }

    void FlyToLedge(long t)
    {
        var cfg = settings.Perch;
        flightElapsed += (int)Math.Max(0, Math.Min(cfg.FlightStepCapMs, t - flightLast));
        flightLast = t;
        double u = Math.Min(1, flightElapsed / (double)Math.Max(1, flightTotal));
        Vector2I p = falling
            ? new Vector2I((int)Math.Round(takeoff.X + (landing.X - takeoff.X) * u), (int)Math.Round(takeoff.Y + (landing.Y - takeoff.Y) * u * u))
            : Mix(takeoff, landing, Smooth(u));
        double arc = falling ? 0 : flightArc;
        int room = Math.Max(0, p.Y - WorkAreaAt(p).Position.Y - (int)(catSize * cfg.TopMargin));
        p.Y -= Math.Min(room, (int)Math.Round(4 * u * (1 - u) * arc));
        if (falling && fromWall) p.X = BesideWall(p.X);
        groundX = p.X;
        groundY = p.Y;

        // Falling he reaches for the ground right away.
        float pose = falling ? Mathf.Lerp(0.6f, 0.97f, (float)u) : (float)u;
        Render(new Appearance { Pose = "rig", Side = SidePose.Air, U = pose, Mirrored = facing < 0, HeartFrame = -1 });
        MoveWindow();
        if (u >= 1)
        {
            bool runs = runAfterLanding && Roams;
            Land();
            runAfterLanding = false;
            wallLeave = actor.WallTurn = 0f;
            stoodUp = runs || stoodUp;
            if (!runs || !RunOn(t)) BeginSideLanding();
        }
    }

    // A new surface must stay eligible for a moment (focusDelay, rolled per window). A brief focus change (including Alt-Tab)
    // never sends the cat via the taskbar. Once it has, he first notices the window and then decides (Main.Decisions.cs).
    // The "must leave" rules stay deterministic: if the window he sits on is gone or no longer suitable, he flies down.
    void Consider(long t, long target, Rect2I edge, Rect2I support)
    {
        var cfg = settings.Perch;
        if (t < resumeFocus) return;
        if (target != candidate || edge != candidateRect)
        {
            if (target != candidate) consideredWindow = 0;
            candidate = target;
            candidateRect = edge;
            sinceFocus = t;
            focusDelay = Dice.RollMs(cfg.FocusDelayMs);
        }
        if (decPhase != DecNone && target != decWindow) EndDecision(true);
        if (perchId != 0 && !IsEmpty(support))
        {
            // The window he sits on moved or was resized: he goes with it, or jumps to catch up.
            Vector2I dest = OnRail(support, Feet.X + support.Position.X - rail.Position.X);
            if (rail != support)
            {
                StopWalk();
                prints.Clear();
                rail = support;
                if (Gap(Feet, dest) > Math.Max(cfg.FollowGapMinPx, catSize * cfg.FollowGap))
                {
                    Launch(dest, perchId, support, t);
                    return;
                }
                groundX = dest.X;
                groundY = dest.Y;
                Settle();
            }
        }
        if (t - sinceFocus < focusDelay) return;
        if (target == perchId && perchId != 0 && !IsEmpty(support)) return;
        if (perchId != 0 && IsEmpty(support))
        {
            EndDecision(true);
            brain.Diary.Tell("windowGone");
            FlyDown(t);
            return;
        }
        if (decPhase != DecNone || climbPhase != 0 || scenePhase != 0) return;     // on his way to a wall he does not change his mind
        if (target != 0 && Roams && jumpOften > 0 && !snooze)
        {
            if (target == consideredWindow && t < consideredUntil) return;
            BeginDecision(t, target, edge);
        }
        else if (perchId != 0 && target != perchId)
        {
            brain.Diary.Tell("windowLeft");
            FlyDown(t);
        }
    }

    void FlyDown(long t) =>
        Launch(new Vector2I(Feet.X, WorkArea.End.Y - settings.Perch.GroundGapPx), 0, new Rect2I(), t);

    void CheckWindow(long t)
    {
        if (pressed || hidden || Airborne || t < resumeFocus) return;
        // On the ground it is enough to look now and then; on a window he has to go along with it.
        if (perchId == 0 && t < windowLookAt) return;
        windowLookAt = t + 80;
        long active = 0;
        OsWindow? front = platform.ForegroundWindow();
        if (front != null)
        {
            if (front.Value.IsOwn)
            {
                sinceFocus = t;
                return;
            }
            active = front.Value.Id;
        }
        Rect2I edge = UsableEdge(active);
        Rect2I support = perchId == active ? edge : perchId == 0 ? new Rect2I() : UsableEdge(perchId);
        Consider(t, IsEmpty(edge) ? 0 : active, edge, support);
    }

    /// <summary>After dragging: if he was let go just below the top edge of the active window, he hops up on it. Above it he falls on it.</summary>
    void DropPet()
    {
        ForgetFocus();
        OsWindow? front = platform.ForegroundWindow();
        if (front == null || front.Value.IsOwn) return;
        Rect2I r = UsableEdge(front.Value.Id);
        if (IsEmpty(r)) return;
        var cfg = settings.Perch;
        int snap = Math.Max(cfg.DropSnapMinPx, (int)(catSize * cfg.DropSnap));
        if (groundX >= r.Position.X && groundX < r.End.X && groundY > r.Position.Y && groundY - r.Position.Y <= snap)
            Launch(OnRail(r, Feet.X), front.Value.Id, r, Now);
    }

    /// <summary>Where the ground is below a point: just above the taskbar.</summary>
    int Floor(Vector2I at) => WorkAreaAt(at).End.Y - settings.Perch.GroundGapPx;

    /// <summary>
    /// He was let go in mid-air: he turns upright, falls (with the swing of the hand) and lands on his feet, on the window in front
    /// if its top edge is below him, otherwise on the ground. False if he is on the ground already.
    /// </summary>
    bool BeginFall(long t)
    {
        var c = settings.Perch.Fall;
        double pull = c.GravitySizes * catSize;
        int floor = Floor(Feet);
        double throwX = Mathf.Clamp(gripSpeed * c.ThrowShare, -c.ThrowMost, c.ThrowMost) * catSize;
        gripSpeed = 0f;
        long window = 0;
        var edge = new Rect2I();
        int y = floor;
        int LandX(int height)
        {
            Rect2I area = WorkAreaAt(Feet);
            double seconds = Math.Sqrt(2.0 * Math.Max(0, height - groundY) / pull);
            return ClampInt((int)Math.Round(groundX + throwX * seconds), area.Position.X + catSize / 2, area.End.X - catSize / 2);
        }
        OsWindow? front = platform.ForegroundWindow();
        if (front != null && !front.Value.IsOwn)
        {
            Rect2I r = UsableEdge(front.Value.Id);
            if (!IsEmpty(r) && r.Position.Y >= groundY && r.Position.Y < floor)
            {
                int at = LandX(r.Position.Y);
                if (at >= r.Position.X && at < r.End.X)
                {
                    window = front.Value.Id;
                    edge = r;
                    y = r.Position.Y;
                }
            }
        }
        int drop = y - groundY;
        if (drop < catSize * c.LeastSizes)
        {
            if (window != 0)
            {
                landing = OnRail(edge, Feet.X);
                landingWindow = window;
                landingRail = edge;
                Land();
            }
            else if (drop > 0) groundY = y;
            MoveWindow();
            return false;
        }
        takeoff = Feet;
        landing = window != 0 ? OnRail(edge, LandX(y)) : new Vector2I(LandX(y), y);
        landingWindow = window;
        landingRail = edge;
        falling = true;
        fromWall = false;
        facing = sideMirrored ? -1 : 1;
        flightLast = t;
        flightElapsed = 0;
        flightTotal = Math.Max(120, (int)(Math.Sqrt(2.0 * drop / pull) * 1000));
        flightArc = 0;
        if (drop > catSize * c.HighSizes) Annoy(c.HighAnnoys, "dropped from high up", t);
        return true;
    }

    /// <summary>"Call to this screen": jump to the bottom-left corner of that screen.</summary>
    void Recall(int screen)
    {
        Vector2I dest = HomePosition(screen);
        ForgetFocus();
        Launch(dest, 0, new Rect2I(), Now);
    }
}
