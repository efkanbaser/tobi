using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// Climbing up walls: the outer edges of the screens, and the sides of the window in front. He walks to the wall, jumps at it, goes up
/// in bounds, hangs there and looks at you; then he pulls himself up onto the window, slides down, loses his hold, or kicks himself off
/// and runs. Often he is reckless: he comes running from the other side of the screen, straight up without a crouch, and what happens
/// then is decided before he starts: he may lose his hold halfway, kick himself off at once and run at the next wall. The movement is Rig/RigClimb.cs ("rig.climb"); where, how high and how it ends is settings.json "climb".
/// </summary>
public partial class Main
{
    RigClimb climb;
    bool climbs = true;             // an option in the panel
    int climbPhase;                 // 1 walking to the wall, 2 turning to it; on the wall climb.On
    int climbDir;                   // 1: the wall is on his right
    long climbWindow;               // the window whose side he climbs, 0 for the edge of the screen
    int climbX, climbFloor, climbTopY;
    string climbEnd = "slide";
    long climbHangMs, climbLetGoAt, climbLastMs;
    bool climbLost;                 // his claws slip: a moment later he falls
    bool fromWall;                  // he is falling from the wall
    bool runAfterLanding;           // he kicked himself off the wall: he goes on running
    float wallLeave;                // 1 -> 0 while he comes upright again in the air
    RigPose climbPose;
    readonly Vector2[] climbPaws = new Vector2[4];
    double climbAt;

    bool climbWild;                 // reckless: at full speed, without thinking
    float climbBreak;               // this high (sizes) it ends, before he is at the top; 0: he gets there
    int climbAgain;                 // how many walls in a row he may still run at

    /// <summary>He gallops toward a wall.</summary>
    bool RunsAtWall => climbWild && climbPhase == 1 && walking && walkKind == WalkKind.Wall;

    bool OnWall => climb is { On: true };

    readonly record struct Wall(int X, int Dir, long Window, Rect2I Edge);

    // ---------------------------------------------------------------- walls

    /// <summary>The walls he can reach from the ground here.</summary>
    List<Wall> Walls(bool screens, bool windows)
    {
        var walls = new List<Wall>();
        if (perchId != 0) return walls;
        var c = settings.Climb;
        Rect2I area = WorkArea;
        int floor = Floor(Feet);
        // From mid-air or from above he does not start.
        if (Math.Abs(groundY - floor) > catSize * 0.3 || floor - area.Position.Y < catSize * (c.HeightSizes.Min + c.TopRoomSizes)) return walls;
        if (screens)
        {
            if (!ScreenBeyond(area.Position.X - 8, floor)) walls.Add(new Wall(area.Position.X, -1, 0, new Rect2I()));
            if (!ScreenBeyond(area.End.X + 8, floor)) walls.Add(new Wall(area.End.X, 1, 0, new Rect2I()));
        }
        if (windows && jumpOften > 0)
        {
            OsWindow? front = platform.ForegroundWindow();
            if (front == null || front.Value.IsOwn) return walls;
            Rect2I edge = UsableEdge(front.Value.Id);
            Rect2I? frame = platform.PerchFrame(front.Value.Id);
            if (IsEmpty(edge) || frame == null) return walls;
            // The side has to come down far enough for his jump, and be high enough to be worth climbing.
            if (frame.Value.End.Y < floor - catSize * c.WindowLowSizes || floor - edge.Position.Y < catSize * c.WindowLeastSizes) return walls;
            int room = (int)(catSize * c.RoomSizes);
            if (frame.Value.Position.X - area.Position.X >= room) walls.Add(new Wall(frame.Value.Position.X, 1, front.Value.Id, edge));
            if (area.End.X - frame.Value.End.X >= room) walls.Add(new Wall(frame.Value.End.X, -1, front.Value.Id, edge));
        }
        return walls;
    }

    static bool ScreenBeyond(int x, int floor)
    {
        for (int i = 0; i < DisplayServer.GetScreenCount(); i++)
        {
            if (new Rect2I(DisplayServer.ScreenGetPosition(i), DisplayServer.ScreenGetSize(i)).HasPoint(new Vector2I(x, floor - 40))) return true;
        }
        return false;
    }

    /// <summary>He could climb up the side of this window now.</summary>
    bool CanClimbWindow(long id)
    {
        if (!climbs) return false;
        foreach (Wall wall in Walls(false, true))
        {
            if (wall.Window == id) return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- the way there

    /// <summary>He goes to a wall and climbs it. window: only this window; 0: any wall. wild: he runs at it (null: the dice decide).</summary>
    bool StartClimb(long t, string reason, long window = 0, string end = null, bool? wild = null, int again = -1)
    {
        var c = settings.Climb;
        climbWild = wild ?? Dice.Chance(Math.Clamp(c.WildChance * (0.5 + 0.5 * brain.Need("energy") + 0.5 * brain.Need("play")), 0.0, 0.95));
        Wall? pick = PickWall(window);
        if (pick == null && climbWild && wild == null)
        {
            // No room to run: then the quiet way.
            climbWild = false;
            pick = PickWall(window);
        }
        if (pick == null) return false;
        Wall w = pick.Value;
        climbX = w.X;
        climbDir = w.Dir;
        climbWindow = w.Window;
        climbEnd = end ?? PickWeighted(climbWild ? w.Window != 0 ? c.WildWindowEndings : c.WildEndings : w.Window != 0 ? c.WindowEndings : c.Endings);
        climbAgain = again >= 0 ? again : climbWild ? Dice.Int(c.WildAgain + 1) : 0;
        lastInteraction = t;
        climbPhase = 1;
        double dx = ClimbStart(w) - groundX;
        if (Math.Abs(dx) < catSize * 0.12) ArrivedAtWall();
        else
        {
            StartWalk(dx > 0 ? 1 : -1, Math.Abs(dx), WalkKind.Wall);
            if (!walking)
            {
                climbPhase = 0;
                return false;
            }
        }
        brain.LogEvent("Climbs", $"{reason}; {(climbWild ? "reckless, " : "")}{(w.Window != 0 ? "a window" : "the edge of the screen")}, then {climbEnd}");
        return true;
    }

    // Quietly he takes about the nearest wall; reckless he needs a run-up, the longer the better.
    Wall? PickWall(long window)
    {
        Wall? best = null;
        double least = double.MaxValue;
        foreach (Wall wall in Walls(window == 0, true))
        {
            if (window != 0 && wall.Window != window) continue;
            double way = (ClimbStart(wall) - groundX) * wall.Dir;
            if (climbWild && way < catSize * settings.Climb.RunUpSizes) continue;
            double cost = (climbWild ? 1.0 / Math.Abs(way) : Math.Abs(way)) * Dice.Range(0.6, 1.4);
            if (cost >= least) continue;
            least = cost;
            best = wall;
        }
        return best;
    }

    /// <summary>He has landed and goes on running: at the next wall, or wherever.</summary>
    bool RunOn(long t)
    {
        if (climbAgain > 0 && climbs && StartClimb(t, "and at the next wall", wild: true, again: climbAgain - 1)) return true;
        climbAgain = 0;
        return StartZoomies(t, "came off the wall running");
    }

    double ClimbStart(Wall wall) => wall.X - wall.Dir * settings.Climb.StartSizes * catSize;

    void ArrivedAtWall()
    {
        if (climbPhase != 1) return;
        if (climbWild && OnFeet && sideFlipAt < 0 && sideMirrored == climbDir < 0)
        {
            // Straight up, at full speed.
            climbPhase = 0;
            TryClimb(Now);
            return;
        }
        climbWild = false;
        climbPhase = 2;
        facing = climbDir;
        stoodUp = true;
        lastKey = "";
    }

    /// <summary>On the way to the wall; every frame.</summary>
    void StepToWall(long t)
    {
        if (climbPhase == 0) return;
        if (climbPhase == 1)
        {
            if (!(walking && walkKind == WalkKind.Wall)) climbPhase = 0;
            return;
        }
        if (pressed || snooze || hidden || Airborne || walking || activity != null || decPhase != DecNone)
        {
            climbPhase = 0;
            return;
        }
        stoodUp = true;
        facing = climbDir;
        if (sideFlipAt >= 0 || sideMirrored != climbDir < 0 || PostureMoving || !OnFeet) return;
        climbPhase = 0;
        TryClimb(t);
    }

    void TryClimb(long t)
    {
        // The window may have moved while he walked.
        foreach (Wall wall in Walls(climbWindow == 0, climbWindow != 0))
        {
            if (wall.Window != climbWindow || wall.Dir != climbDir || Math.Abs(wall.X - climbX) > catSize * 0.25) continue;
            BeginClimb(wall, t);
            return;
        }
        brain.LogEvent("Climb cancelled", "the wall is gone");
        BeginSitDown(() => SetRest(Now, 0));
    }

    void BeginClimb(Wall wall, long t)
    {
        var c = settings.Climb;
        CancelMoments();
        StopWalk();
        watchUntil = 0;
        activity = null;
        prints.Clear();
        climbX = wall.X;
        climbFloor = Floor(Feet);
        climbTopY = wall.Edge.Position.Y;
        double most = (climbFloor - WorkArea.Position.Y) / (double)catSize - c.TopRoomSizes;
        double high = climbWindow != 0 ? (climbFloor - climbTopY) / (double)catSize - c.ReachSizes : Math.Min(most, Dice.Uniform(c.HeightSizes));
        climbHangMs = Dice.RollMs(c.HangMs);
        if (climbEnd == "mount" && climbWindow != 0) climbHangMs = Dice.RollMs(c.MountPauseMs);
        climbBreak = 0f;
        if (climbWild)
        {
            // The dice have fallen already: mostly there is no stopping at the top, and often he does not even get there.
            climbHangMs = climbEnd == "hang" ? Dice.RollMs(c.HangMs) : Dice.RollMs(c.WildHangMs);
            if (climbEnd == "hang") climbEnd = PickWeighted(c.Endings);
            else if (climbEnd != "mount" && Dice.Chance(c.WildBreakChance)) climbBreak = (float)(high * Dice.Uniform(c.BreakShare));
        }
        else if (climbEnd != "mount" && Dice.Chance(c.BreakChance)) climbBreak = (float)(high * Dice.Uniform(c.BreakShare));
        climbLost = false;
        climbLetGoAt = 0;
        climbAt = NowExact;
        wallLeave = 0f;
        climb.Begin((float)(Math.Abs(climbX - groundX) / catSize), (float)high, climbWild ? (float)Dice.Uniform(c.WildPace) : (float)Dice.Uniform(c.Pace), climbWild);
        brain.Event("climb");
        brain.Diary.Tell(climbWild ? "climb.wild" : climbWindow != 0 ? "window.climb" : "rare.climb");
        lastInteraction = t;
        PlaceClimber();
    }

    // ---------------------------------------------------------------- on the wall

    void StepClimb(long t)
    {
        var c = settings.Climb;
        double now = NowExact, dt = Math.Clamp(now - climbAt, 0.0, 60.0) / 1000.0;
        climbAt = now;
        lastInteraction = t;
        if (!KeepWall())
        {
            FallOff(t, 0f);
            return;
        }
        RigClimbStage before = climb.Stage;
        climbPose = default;
        Array.Clear(climbPaws);
        for (int i = 0, n = Math.Max(1, (int)Math.Ceiling(dt / 0.012)); i < n; i++)
        {
            climbPose = default;
            Array.Clear(climbPaws);
            climb.Step(dt / n, ref climbPose, climbPaws);
        }
        if (climb.Stage == RigClimbStage.Climb && climbBreak > 0f && climb.Height >= climbBreak) EndHang(t);
        else if (climb.Stage == RigClimbStage.Hang)
        {
            if (before != RigClimbStage.Hang && climbEnd != "mount" && Dice.Chance(c.HangMeowChance)) sounds.Say("curiosity");
            if (climb.HangSec * 1000.0 > climbHangMs) EndHang(t);
        }
        if (climbLost && t >= climbLetGoAt && climb.Stage == RigClimbStage.Slide)
        {
            FallOff(t, -climbDir * (float)c.FallPush);
            return;
        }
        if (!climb.On)
        {
            if (Airborne) return;     // he kicked himself off
            ClimbOver(before, t);
            return;
        }
        PlaceClimber();
        Render(new Appearance { Pose = "rig", Side = SidePose.Stand, Mirrored = climbDir < 0, HeartFrame = t - pettedAt < settings.Petting.HeartMs ? (int)((t - pettedAt) / 16.667) : -1 });
        MoveWindow();
    }

    void EndHang(long t)
    {
        var c = settings.Climb;
        switch (climbEnd)
        {
            case "mount" when climbWindow != 0:
                climb.PullUp((climbFloor - climbTopY) / (float)catSize, (float)settings.Walk.EdgeMargin);
                break;
            case "fall":
                climb.LetSlide();
                climbLost = true;
                climbLetGoAt = t + (climbWild ? Dice.RollMs(c.WildSlipMs) : c.SlipMs);
                break;
            case "bounce":
                KickOff(t);
                break;
            default:
                climb.LetSlide();
                break;
        }
    }

    /// <summary>The wall is still there; he goes along with a window that is moved a little.</summary>
    bool KeepWall()
    {
        if (climbWindow == 0) return true;
        Rect2I edge = UsableEdge(climbWindow);
        Rect2I? frame = platform.PerchFrame(climbWindow);
        if (IsEmpty(edge) || frame == null) return false;
        int x = climbDir > 0 ? frame.Value.Position.X : frame.Value.End.X;
        double limit = catSize * settings.Climb.FollowSizes;
        if (Math.Abs(x - climbX) > limit || Math.Abs(edge.Position.Y - climbTopY) > limit) return false;
        climbX = x;
        climbTopY = edge.Position.Y;
        // Another window came to the front: up here there is nothing to hold on to any more.
        OsWindow? front = platform.ForegroundWindow();
        if (front != null && !front.Value.IsOwn && front.Value.Id != climbWindow && climb.Stage is RigClimbStage.Climb or RigClimbStage.Hang) climb.LetSlide();
        return true;
    }

    // Where he is. His window hangs a little lower than he does, so that his tail has room below him.
    void PlaceClimber()
    {
        int at = climbFloor - (int)Math.Round(climb.Height * catSize);
        groundX = climbX - climbDir * climb.Away * catSize;
        groundY = Math.Min(climbFloor, at + (int)(catSize * 0.5));
        actor.WallTurn = climb.Turn;
        actor.WallAt = new Vector2(0, at - groundY);
    }

    /// <summary>His ground point is where he really is again, not below him.</summary>
    void OffTheWall(bool turning)
    {
        groundY += (int)Math.Round(actor.WallAt.Y);
        actor.WallAt = Vector2.Zero;
        wallLeave = turning ? actor.WallTurn : 0f;
        actor.WallTurn = wallLeave;
        climb.Stop();
        climbLost = false;
        Array.Clear(actor.Cat.LegMove);
    }

    /// <summary>In the air he comes upright again.</summary>
    void StepWallLeave(double dt)
    {
        if (OnWall || wallLeave <= 0f) return;
        wallLeave = Mathf.MoveToward(wallLeave, 0f, (float)(dt / Math.Max(0.01, settings.Climb.UprightSec)));
        actor.WallTurn = (float)RigMath.Smooth01(wallLeave);
    }

    void FallOff(long t, float push)
    {
        var c = settings.Climb;
        OffTheWall(true);
        facing = climbDir;
        gripSpeed = push;
        brain.Diary.Tell("climb.fall");
        if (BeginFall(t))
        {
            fromWall = true;
            runAfterLanding = climbWild && Dice.Chance(c.RunAfterFallChance);
            if (landingWindow == 0) landing.X = climbX - climbDir * Math.Max(catSize / 2, Math.Abs(landing.X - climbX));
        }
        else
        {
            wallLeave = actor.WallTurn = 0f;
            Settle();
            BeginSideLanding();
        }
        MoveWindow();
    }

    // While he comes upright he moves away from the wall, so that his head does not end up in it (or outside the screen).
    int BesideWall(int x)
    {
        int away = climbX - (int)(climbDir * catSize * 0.5f * (1f - actor.WallTurn));
        return climbDir > 0 ? Math.Min(x, away) : Math.Max(x, away);
    }

    void KickOff(long t)
    {
        var c = settings.Climb;
        OffTheWall(true);
        float turned = wallLeave;
        Rect2I area = WorkArea;
        int half = catSize / 2, x = ClampInt((int)(climbX - climbDir * catSize * Dice.Uniform(c.KickSizes)), area.Position.X + half, area.End.X - half);
        brain.Diary.Tell("climb.bounce");
        LaunchNow(new Vector2I(x, climbFloor), 0, new Rect2I(), t);
        wallLeave = actor.WallTurn = turned;
        runAfterLanding = Airborne;
    }

    // He came down the slow way, or he is up on the window.
    void ClimbOver(RigClimbStage how, long t)
    {
        if (how == RigClimbStage.PullUp)
        {
            Rect2I edge = UsableEdge(climbWindow);
            groundX = climbX + climbDir * settings.Walk.EdgeMargin * catSize;
            groundY = climbTopY;
            perchId = climbWindow;
            rail = edge;
            ForgetFocus();
        }
        else
        {
            groundX = climbX - climbDir * climb.Away * catSize;
            groundY = climbFloor;
        }
        actor.WallTurn = wallLeave = 0f;
        actor.WallAt = Vector2.Zero;
        Array.Clear(actor.Cat.LegMove);
        facing = climbDir;
        Settle();
        PlanWalk();
        lastInteraction = t;
        BeginSideLanding();
    }

    /// <summary>Everything else that ends it: he is grabbed, hidden, called or gets another size.</summary>
    void StopClimb(bool toFloor)
    {
        climbPhase = 0;
        if (!OnWall)
        {
            if (wallLeave > 0f) wallLeave = actor.WallTurn = 0f;
            return;
        }
        OffTheWall(false);
        if (toFloor) groundY = climbFloor;
    }

    /// <summary>You take him from the wall: the part you grabbed stays in your hand, and the rest of him swings down.</summary>
    void GrabFromWall()
    {
        if (!OnWall) return;
        float angle = actor.WallTurn * -Mathf.Pi * 0.5f * climbDir;
        OffTheWall(false);
        pressX = groundX;
        pressY = groundY;
        grabbedAt = angle;
    }

    float grabbedAt;

    void ClimbHead(RigTurnedHead head, long t)
    {
        head.GazeGoal = Vector2.Zero;
        head.LidsGoal = 0f;
        head.Mouth = RigMouth.Closed;
        head.TurnGoal = 0f;
        RigClimbStage stage = climb.Stage;
        double ms = climb.HangSec * 1000.0;
        if (stage == RigClimbStage.Hang && ms > settings.Climb.LookAfterMs && climbHangMs - ms > 350) head.TurnGoal = 1f;
        else if (stage == RigClimbStage.Slide) head.TurnGoal = 0.5f;
        if (sounds.Speaking && head.TurnGoal > 0f && Math.Sin(NowExact / 1000.0 * Math.Tau * settings.Rig.Head.MeowHz) > -0.5) head.Mouth = RigMouth.Open;
        // He keeps his face upright.
        head.TiltGoal = climb.Turn * Mathf.Pi * 0.5f * Mathf.Clamp(head.Turn * 2f - 0.2f, 0f, 1f) * (float)settings.Climb.HeadUpright;
        if (actor.EyesShut || actor.Cat.Blinking) head.LidsGoal = 1f;
        headZone = Ahead;
    }
}
