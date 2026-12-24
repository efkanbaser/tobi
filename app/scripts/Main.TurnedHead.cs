using System;
using Godot;

namespace Tobi;

/// <summary>
/// Where Tobi turns his head (full rig): while he sits, lies, loafs, stands around or is carried he looks at you, at the cursor or
/// around, yawns and meows. The drawing is done by Rig/RigTurnedHead.cs; the numbers are in settings.json "rig.head".
/// </summary>
public partial class Main
{
    // The directions, each half a unit of the turn: 0 straight ahead (side view), 1 three-quarter, 2 at you, 3 over the shoulder.
    const int Ahead = 0, Quarter = 1, Viewer = 2, Behind = 3;
    static readonly string[] GlanceNames = { "ahead", "quarter", "viewer", "back" };

    int headZone;
    long headChangeAt, headGlanceAt;
    string headGlance = "";
    Vector2 headGlanceGaze;
    float headGlanceTilt;
    Vector2I headMouse;
    long headMouseAt = -100000, headWatchMs;
    bool headWatching;
    long headDemoAt = -1;        // developer capture: every direction and expression, one after the other

    /// <summary>He may turn his head in what he does now.</summary>
    bool HeadFree(Appearance g, long t)
    {
        if (tidy != null || walking || Airborne || crouching || sideFlipAt >= 0 || (IsSleeping(t) && posture != "sit")) return false;
        if (posture is "sit" or "curious" or "loaf" or "lie" || IsHeld) return true;
        return posture == Standing && g.Side is (SidePose.Posture or SidePose.Stand);
    }

    void StepHead(Appearance g, long t)
    {
        AimHead(g, t);
        if (actor.Head != null) AliveHead(actor.Head, t);
    }

    void AimHead(Appearance g, long t)
    {
        RigTurnedHead head = actor.Head;
        headWatching = false;
        actor.Cat.Tongue = 0f;
        if (posture == "lick")
        {
            // The tongue is out while the head goes up along the paw (see ComposeFull).
            double u = Math.Clamp((NowExact - postureAt) / postureMs, 0.0, 1.0);
            actor.Cat.Tongue = u < 0.9 ? 0f : (float)RigMath.Smooth01(0.5f - 0.9f * (float)Math.Cos(NowExact / 1000.0 * Math.Tau * LickHz));
        }
        if (head == null) return;

        var c = settings.Rig.Head;
        head.GazeGoal = Vector2.Zero;
        head.LidsGoal = 0f;
        head.Mouth = RigMouth.Closed;
        head.TiltGoal = 0f;
        if (scenePhase != 0)
        {
            SceneHead(head);
            return;
        }
        if (OnWall)
        {
            ClimbHead(head, t);
            return;
        }
        if (posture == "scratch" && tidy == null)
        {
            // He leans his head into the paw, with closed eyes; in between he just enjoys it.
            headZone = Viewer;
            head.TurnGoal = 1f;
            head.TiltGoal = -(float)(settings.Rig.Scratch.TiltDeg * Math.PI / 180.0);
            head.LidsGoal = scratchOn ? 1f : 0.5f;
            headGlance = "viewer";
            headGlanceAt = t + Dice.RollMs(c.GlanceMs);
            return;
        }
        if ((g.Pose == "type" && (Types(posture) || TypesFront) || actor.FrontOn) && sideFlipAt < 0)
        {
            AimTyping(head, t);
            headChangeAt = t + Dice.RollMs(c.ChangeMs);
            return;
        }
        int habit = Alive ? HabitHead(head, t) : -1;
        if (habit >= 0)
        {
            headZone = habit;
            head.TurnGoal = habit * 0.5f;
            headChangeAt = t + Dice.RollMs(c.ChangeMs);
            return;
        }
        if (!HeadFree(g, t))
        {
            headZone = Ahead;
            if (walking && Alive && g.Side == SidePose.Walk)
            {
                watchedAt = CursorFromHead();
                NoteCursor(t, watchedAt, g);
                headZone = StrollZone(t);
            }
            head.TurnGoal = headZone * 0.5f;
            headGlanceAt = Math.Min(headGlanceAt, t + Dice.RollMs(c.ChangeMs));
            return;
        }

        Vector2 toCursor = CursorFromHead();
        NoteCursor(t, toCursor, g);
        watchedAt = toCursor;
        int want;
        float aside = 0f;
        if (g.Pose == "sleepySit")
        {
            // 0: sleepy eyes, 1: closed, 2 and 3: the yawn.
            want = headZone == Ahead ? Viewer : headZone;
            head.LidsGoal = g.Step == 0 ? 0.5f : 1f;
            if (g.Step >= 2) head.Mouth = RigMouth.Yawn;
        }
        else if (headDemoAt >= 0)
        {
            want = HeadDemo(head, t);
        }
        else if (IsHeld)
        {
            want = Viewer;
            head.GazeGoal = new Vector2(0f, -0.5f);
        }
        else if (t - pettedAt < Math.Max(eyesClosedMs, settings.Petting.HeartMs))
        {
            want = Viewer;
        }
        else if (headWatching)
        {
            want = CursorZone(toCursor.X);
            float centre = want switch { Ahead => (float)c.QuarterSizes + 0.9f, Quarter => (float)(c.QuarterSizes + c.FrontSizes) / 2f, Viewer => 0f, _ => -(float)c.BackSizes - 0.7f };
            aside = Mathf.Clamp((toCursor.X - centre) / 1.2f, -1f, 1f);
            head.GazeGoal = new Vector2(aside, Mathf.Clamp(toCursor.Y / 0.9f, -1f, 1f));
        }
        else
        {
            Glance(t);
            want = Math.Max(0, Array.IndexOf(GlanceNames, headGlance));
            head.GazeGoal = headGlanceGaze;
            head.TiltGoal = headGlanceTilt;
        }

        if (sounds.Speaking && head.Mouth == RigMouth.Closed)
        {
            // He says it to your face, not to the wall.
            if (want == Ahead) want = Quarter;
            if (Math.Sin(NowExact / 1000.0 * Math.Tau * c.MeowHz) > -0.5) head.Mouth = RigMouth.Open;
        }

        if (want != headZone && t >= headChangeAt)
        {
            headZone = want;
            headChangeAt = t + Dice.RollMs(c.ChangeMs);
        }
        if (actor.EyesShut || actor.Cat.Blinking) head.LidsGoal = 1f;
        // A little further or less far, with the cursor: the head never quite rests in the same place.
        head.TurnGoal = headZone * 0.5f - (headZone == Ahead ? 0f : aside * 0.07f);
    }

    /// <summary>The cursor seen from his head, in sizes: x forward (the way he faces), y down.</summary>
    Vector2 CursorFromHead()
    {
        Vector2 eyes = new Vector2((float)groundX, groundY) + actor.HeadTop + new Vector2(0, 0.1f * catSize);
        Vector2 to = (Vector2)DisplayServer.MouseGetPosition() - eyes;
        return new Vector2(to.X * (sideMirrored ? -1 : 1), to.Y) / catSize;
    }

    void NoteCursor(long t, Vector2 toCursor, Appearance g)
    {
        var c = settings.Rig.Head;
        Vector2I mouse = DisplayServer.MouseGetPosition();
        if (Gap(mouse, headMouse) > settings.Poses.Look.StillPx)
        {
            headMouse = mouse;
            if (toCursor.Length() <= c.WatchSizes && t - headMouseAt > headWatchMs) headWatchMs = Dice.RollMs(c.WatchMs);
            headMouseAt = t;
        }
        headWatching = toCursor.Length() <= c.WatchSizes && t - headMouseAt <= headWatchMs && !quiet;
    }

    // Which way the cursor is. Near a border he keeps the way he looks.
    int CursorZone(float ahead)
    {
        var c = settings.Rig.Head;
        int Zone(double x) => x > c.QuarterSizes ? Ahead : x > c.FrontSizes ? Quarter : x > -c.BackSizes ? Viewer : Behind;
        int most = Zone(ahead - c.HysteresisSizes), least = Zone(ahead + c.HysteresisSizes);
        return headZone >= least && headZone <= most ? headZone : Zone(ahead);
    }

    // Nothing to watch: he looks around by himself.
    void Glance(long t)
    {
        var c = settings.Rig.Head;
        if (t < headGlanceAt && headGlance != "") return;
        string last = headGlance;
        for (int i = 0; i < 4 && (headGlance == last || headGlance == ""); i++) headGlance = PickWeighted(c.Glances);
        headGlanceAt = t + Dice.RollMs(c.GlanceMs);
        headGlanceGaze = new Vector2((float)Dice.Range(-0.5, 0.5), (float)Dice.Range(-0.4, 0.3));
        headGlanceTilt = 0f;
        if (headGlance != "viewer") return;
        headGlanceGaze *= 0.3f;
        double chance = posture == "curious" ? Math.Min(1.0, c.TiltChance * 3.0) : c.TiltChance;
        if (Dice.Chance(chance)) headGlanceTilt = (float)(Dice.Roll(c.TiltDeg) * Math.PI / 180.0) * (Dice.Chance(0.5) ? 1f : -1f);
    }

    int HeadDemo(RigTurnedHead head, long t)
    {
        int step = (int)((t - headDemoAt) / 1000);
        switch (step)
        {
            case 0: return Quarter;
            case 1: return Viewer;
            case 2: head.TiltGoal = 0.2f; return Viewer;
            case 3: return Behind;
            case 4: head.Mouth = RigMouth.Open; return Quarter;
            case 5: head.LidsGoal = 0.5f; return Viewer;
            case 6: head.Mouth = RigMouth.Yawn; head.LidsGoal = 1f; return Viewer;
            default: headDemoAt = -1; return Ahead;
        }
    }
}
