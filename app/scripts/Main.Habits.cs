using System;
using Godot;

namespace Tobi;

/// <summary>
/// Habits that only the rig can do: making biscuits, a fly around his head, rubbing his cheek on the cursor, chasing his own tail.
/// The first three are activities (tobi.json); the tail is a rare moment. Numbers: settings.json "alive".
/// </summary>
public partial class Main
{
    int spinPhase, spinLeft;       // 1 he notices his tail, 2 he spins, 3 he is dizzy
    long spinUntil;
    Fly fly;
    Vector2 flyAt, flyAnchor;      // where the fly is, and the middle of its dance (pixels around his ground point)
    double flySeed;
    long flyFrom, flyGoneAt = -1;
    long habitPurrAt, nuzzleNext, nuzzleSince, nuzzleNeedMs;
    Vector2I nuzzleMouse;
    bool nuzzleArmed;

    bool FlyHere => activity == "fly" && Alive;

    /// <summary>These need the rig; without it he grooms instead.</summary>
    static bool RigHabit(string id) => id is "knead" or "fly" or "nuzzle";

    void BeginHabit(string id, long t)
    {
        habitPurrAt = 0;
        if (id != "fly") return;
        flySeed = Dice.Range(0, 100);
        flyFrom = t;
        flyGoneAt = -1;
        flyAnchor = actor.HeadTop + new Vector2(0, 0.1f * catSize);
        flyAt = flyAnchor + new Vector2(sideMirrored ? -2f : 2f, -1.2f) * catSize;
    }

    // ---------------------------------------------------------------- every frame

    void StepHabits(long t, bool sleeping, Vector2I mouse)
    {
        StepTurnAround(t);
        StepTailChase(t);
        StepNuzzle(t, sleeping, mouse);
        StepFly(t);
        if (activity is "knead" or "nuzzle" && t - activityStart > 500 && t >= habitPurrAt)
        {
            // Purring: the looping purr is kept going; a voice of your own is played once.
            habitPurrAt = sounds.CustomPurrPath != null ? long.MaxValue : t + 1500;
            sounds.Purr(force: true, quietDb: settings.Alive.Knead.QuietDb);
        }
    }

    void HabitBody(ref RigPose pose, Vector2[] paws, double sec, long t)
    {
        float inside = (float)RigMath.Smooth01((NowExact - postureAt) / postureMs);
        if (posture == "knead") RigLife.Knead(ref pose, paws, settings.Alive.Knead, sec, inside);
        else if (posture == "nuzzle") RigLife.Nuzzle(ref pose, settings.Alive.Nuzzle, sec, inside);
        if (spinPhase == 3)
        {
            // Dizzy: he sways.
            pose.ChestX += 9f * (float)Math.Sin(sec * Math.Tau * 0.9);
            pose.RumpX += 6f * (float)Math.Sin(sec * Math.Tau * 0.9 + 1.2);
        }
    }

    /// <summary>Where a habit makes him look; -1: it does not care.</summary>
    int HabitHead(RigTurnedHead head, long t)
    {
        double sec = NowExact / 1000.0;
        if (Shaking(t))
        {
            head.LidsGoal = 1f;
            return Viewer;
        }
        if (posture is "sleep" or "sleepLoaf")
        {
            // Asleep he shows his face, a little tilted.
            float peek = Peek(t);
            head.LidsGoal = postureEyesShut && peek < 0.55f ? 1f : 0.5f;
            head.TiltGoal = (sleepTilt + lie[LieTilt] * Deg) * (1f - 0.7f * peek);
            return sleepZone;
        }
        if (spinPhase == 1) return Behind;
        if (spinPhase == 3)
        {
            double a = sec * Math.Tau * 0.9;
            head.LidsGoal = 0.5f;
            head.GazeGoal = new Vector2((float)Math.Cos(a * 1.6), (float)Math.Sin(a * 1.6)) * 0.8f;
            head.TiltGoal = 11f * Deg * (float)Math.Sin(a);
            return Viewer;
        }
        if (posture == "knead")
        {
            head.LidsGoal = Math.Sin(sec * 0.7) > 0.55 ? 1f : 0.5f;
            return Math.Sin(sec * 0.31) > 0 ? Viewer : Quarter;
        }
        if (posture == "givePaw") return Viewer;
        if (posture == "nuzzle")
        {
            head.LidsGoal = 1f;
            head.TiltGoal = RigLife.NuzzleTilt(settings.Alive.Nuzzle, sec);
            return Quarter;
        }
        return -1;
    }

    // ---------------------------------------------------------------- a fly

    void StepFly(long t)
    {
        // Interrupted: it flies away.
        if (!FlyHere && flyGoneAt < 0 && fly is { Visible: true }) flyGoneAt = t;
        bool leaving = flyGoneAt >= 0 && t - flyGoneAt < 1400;
        if (!FlyHere && !leaving)
        {
            if (fly is { Visible: true }) fly.Visible = false;
            flyGoneAt = -1;
            return;
        }
        var c = settings.Alive.Fly;
        double sec = (NowExact - flyFrom) / 1000.0 + flySeed;
        float forward = sideMirrored ? -1f : 1f;
        Vector2 jitter = new Vector2(RigLife.Drift(sec * 23.0, 1.0), RigLife.Drift(sec * 27.0, 5.0)) * 0.012f;
        Vector2 goal;
        if (flyGoneAt >= 0)
        {
            float u = (t - flyGoneAt) / 1400f;
            goal = new Vector2(forward * (0.4f + 2.4f * u), -0.5f - 2.2f * u * u);
        }
        else
        {
            goal = new Vector2(forward * (float)(c.AheadSizes + c.RoomX * RigLife.Drift(sec * 2.1, 2.0)), (float)(-c.UpSizes + c.RoomY * RigLife.Drift(sec * 2.9, 8.0)));
        }
        // It flies after a point that dances around: quick, but never jumping.
        flyAt = flyAt.Lerp(flyAnchor + (goal + jitter) * catSize, 1f - (float)Math.Exp(-aliveDt / 0.11));
        if (!c.Shown || rigView == null) return;
        if (fly == null)
        {
            fly = new Fly();
            rigView.AddChild(fly);
        }
        fly.Set(flyAt, Math.Max(1.6f, (float)(c.DotSizes * catSize)));
    }

    /// <summary>The fly seen from his eyes, in sizes (x forward, y down).</summary>
    Vector2 FlyFromHead()
    {
        Vector2 to = flyAt - actor.HeadTop - new Vector2(0, 0.1f * catSize);
        return new Vector2(to.X * (sideMirrored ? -1f : 1f), to.Y) / catSize;
    }

    /// <summary>The step of the fly activity: 0 it arrives, 1 he follows it, 2 he slaps at it, 3 it is gone.</summary>
    void NoteFlyStep(int step, long t)
    {
        if (step == 2 && !Striking(t) && t - strikeAt > strikeMs) BeginStrike(t, RollHits(), true);
        if (step == 3 && flyGoneAt < 0) flyGoneAt = t;
    }

    // ---------------------------------------------------------------- rubbing his cheek on the cursor

    void StepNuzzle(long t, bool sleeping, Vector2I mouse)
    {
        if (!Alive || !sideShown) return;
        var c = settings.Alive.Nuzzle;
        if (nuzzleArmed && Gap(mouse, nuzzleMouse) > settings.Liveliness.SlowBlink.StillTolerancePx) nuzzleArmed = false;
        bool may = RareIdle(t, sleeping) && !IsAngry(t) && posture is "sit" or "curious" && !PostureMoving && sideFlipAt < 0 && t >= nuzzleNext;
        Vector2 to = CursorFromHead();
        bool there = Math.Abs(to.X - c.AheadSizes) < c.RoomX && Math.Abs(to.Y) < c.RoomY;
        if (!may || !there)
        {
            nuzzleArmed = false;
            return;
        }
        if (!nuzzleArmed)
        {
            nuzzleArmed = true;
            nuzzleMouse = mouse;
            nuzzleSince = t;
            nuzzleNeedMs = Dice.RollMs(c.RestMs);
        }
        if (t - nuzzleSince < nuzzleNeedMs) return;
        nuzzleArmed = false;
        nuzzleNext = t + Dice.RollMs(c.AgainMs);
        if (!Dice.Chance(c.Chance)) return;
        lastInteraction = t;
        brain.Diary.Tell("nuzzle");
        brain.LogEvent("Nuzzles the cursor", $"it rested at his cheek for {(t - nuzzleSince) / 1000.0:0.0} s");
        StartActivity("nuzzle", t);
    }

    // ---------------------------------------------------------------- chasing his tail

    bool StartTailChase(long t, string reason)
    {
        if (!Alive) return false;
        var c = settings.Alive.TailChase;
        spinPhase = 1;
        spinUntil = t + Dice.RollMs(c.NoticeMs);
        spinLeft = Math.Max(2, (int)Math.Round(Dice.Uniform(c.Turns)));
        facing = sideMirrored ? -1 : 1;
        stoodUp = true;
        lastInteraction = t;
        brain.Event("tailChase");
        brain.Diary.Tell("rare.tailChase");
        brain.LogEvent("Chases his tail", $"{reason}; {spinLeft} half turns");
        lastKey = "";
        return true;
    }

    void StepTailChase(long t)
    {
        if (spinPhase == 0) return;
        if (pressed || snooze || hidden || Airborne || walking || activity != null || decPhase != DecNone)
        {
            spinPhase = 0;
            return;
        }
        var c = settings.Alive.TailChase;
        stoodUp = true;
        if (spinPhase == 1)
        {
            if (t < spinUntil || PostureMoving) return;
            spinPhase = 2;
            facing = -facing;
            if (Dice.Chance(0.5)) sounds.Say("curiosity");
        }
        else if (spinPhase == 2)
        {
            if (sideFlipAt >= 0 || (facing < 0) != sideMirrored) return;
            spinLeft--;
            if (spinLeft > 0)
            {
                facing = -facing;
                return;
            }
            spinPhase = 3;
            spinUntil = t + Dice.RollMs(c.DizzyMs);
        }
        else if (t >= spinUntil)
        {
            spinPhase = 0;
            firstRest = false;
            BeginSitDown(() => SetRest(Now, 0));
        }
    }
}
