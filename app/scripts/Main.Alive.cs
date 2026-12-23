using System;
using Godot;

namespace Tobi;

/// <summary>
/// Signs of life of the full rig, laid over whatever he does: ears that turn by themselves, pupils that open and close, eyes that jump
/// from point to point, a tail that says how he feels, a body that is never quite still, paws that step, sniffing, sighing, shaking
/// himself, and the paw that slaps at the cursor. Numbers: settings.json "alive".
/// </summary>
public partial class Main
{
    const float Deg = Mathf.Pi / 180f;

    double aliveAt = -1;
    float aliveDt;                 // seconds since the last frame
    float anger, fright, excited, happy, calm, puffed;     // eased, 0..1
    readonly float[] earGoal = new float[2];               // near, far: where the ear rests now, degrees
    readonly long[] earAt = new long[2], earListen = new long[2];
    Vector2 eyeJump;
    long eyeJumpAt;
    long tapAt, tapStart = -1, tapMs;
    int tapsLeft;
    float tapDeg;
    long pawAt, pawStart = -1, pawMs;
    int pawLeg;
    bool pawBoth;
    long sighAt, sighStart = -1, sniffAt, sniffStart = -1, sniffMs;
    long shakeAt = -1, shakePlan, shakeVoiceAt, shakeMs = 1;
    long dreamRunAt, dreamRunStart = -1, dreamRunMs = 1;
    long strollAt, strollUntil;
    int strollZone;
    Vector2 watchedAt;             // what he looks at, seen from his head (sizes: x forward, y down)

    // Asleep: which way his face is, until he wakes up.
    bool sleepFace;
    int sleepZone;
    float sleepTilt;

    // The slapping paw.
    long strikeAt = -1000000, strikeMs = 1;
    int strikeHits = 1;
    bool strikeFly;
    Vector2 strikeTo;

    long faceFreeUntil;            // until then he may turn around where he sits
    long behindSince = -1, behindNeedMs;
    bool behindWill;

    bool Alive => settings.Alive is { Enabled: true };

    bool Shaking(long t) => shakeAt >= 0 && t < shakeAt + shakeMs;
    bool Striking(long t) => t >= strikeAt && t < strikeAt + strikeMs;

    /// <summary>Quick movements that need every picture (the rest of AliveBusy is slow and small).</summary>
    bool AliveLively(long t) => actor.Hang.Grip != RigGrip.None || Alive && (IsAngry(t) || anger > 0.05f || fright > 0.3f || happy > 0.3f || Shaking(t) || Striking(t)
        || spinPhase != 0 || peekStart >= 0 || activity is "knead" or "fly" or "nuzzle");

    /// <summary>Something of this file is moving right now: every refresh of the screen counts.</summary>
    bool AliveBusy(long t) => actor.Hang.Grip != RigGrip.None || Alive && (IsAngry(t) || anger > 0.02f || fright > 0.02f || happy > 0.02f || puffed > 0.02f || Shaking(t) || Striking(t)
        || tapStart >= 0 || pawStart >= 0 || sighStart >= 0 || sniffStart >= 0 || dreamRunStart >= 0 || LieBusy || spinPhase != 0 || activity is "knead" or "fly" or "nuzzle");

    // ---------------------------------------------------------------- moods and clocks

    /// <summary>Once per frame, before head and body are posed.</summary>
    void StepAlive(Appearance g, long t)
    {
        double now = NowExact;
        aliveDt = aliveAt < 0 ? 0f : (float)Math.Clamp((now - aliveAt) / 1000.0, 0.0, 0.1);
        aliveAt = now;
        if (!Alive) return;
        var c = settings.Alive;
        bool asleep = IsSleeping(t), idle = !walking && !Airborne && !crouching && tidy == null;
        float To(float from, float goal, double sec) => from + (goal - from) * (1f - (float)Math.Exp(-aliveDt / Math.Max(0.001, sec)));

        StepTemper(t);
        anger = To(anger, IsAngry(t) ? 1f : 0f, 0.1);
        bool scared = startlePhase is 1 or 2 || falling;
        fright = To(fright, scared ? 1f : 0f, scared ? 0.05 : c.Tail.PuffSec);
        bool thrilled = posture == "hunt" || huntPhase != 0 || zoomPhase == 1 || decPhase == DecWiggle || activity == "fly" || spinPhase is 1 or 2 || Striking(t);
        excited = To(excited, thrilled ? 1f : 0f, thrilled ? 0.2 : 0.9);
        happy = To(happy, !IsAngry(t) && (t - pettedAt < settings.Petting.HeartMs || t < greetUntil || activity == "nuzzle") && !asleep ? 1f : 0f, 0.25);
        calm = To(calm, idle && !(pressed && dragged) ? 1f : 0f, 0.3);
        bool gallop = walking && tidy == null && SideGait() == 3, trot = walking && tidy == null && SideGait() == 2;
        puffed = Mathf.Clamp(puffed + aliveDt * (float)(gallop ? 1.0 / Math.Max(0.1, c.Body.PuffedAfterSec) : trot && puffed < 0.35f ? 0.25 / Math.Max(0.1, c.Body.PuffedAfterSec) : -1.0 / Math.Max(0.1, c.Body.RecoverSec)), 0f, 1f);
        actor.Cat.Puffed = (float)RigMath.Smooth01(puffed);
        actor.Cat.TailPuff = fright;
        actor.NeckShown = posture == "sleep" ? 1f - (float)RigMath.Smooth01(((now - postureAt) / postureMs - 0.45) / 0.4) : Mathf.MoveToward(actor.NeckShown, 1f, aliveDt * 5f);
        if (posture == "sleep") actor.NeckShown = Math.Max(actor.NeckShown, (float)RigMath.Smooth01(Peek(t) * 1.4f));
        if (posture is "sleep" or "sleepLoaf" != sleepFace)
        {
            sleepFace = !sleepFace;
            if (sleepFace) BeginLying(t);
            else EndLying();
            sleepZone = Dice.Chance(c.Sleep.ViewerChance) ? Viewer : Quarter;
            sleepTilt = (float)Dice.Roll(c.Sleep.TiltDeg) * Deg * (sleepZone == Quarter || Dice.Chance(0.5) ? 1f : -1f);
        }

        StepLying(t);
        bool resting = idle && !asleep && !pressed && activity == null && seqKind == SeqKind.None && !Shaking(t) && !Striking(t) && spinPhase == 0;
        Clock(ref tapAt, ref tapStart, tapMs, resting && !walking, c.Tail.TapEveryMs, t, () =>
        {
            if (tapsLeft <= 0) tapsLeft = 1 + (int)(Dice.Range(0, 1) * Math.Max(1, c.Tail.TapMost));
            tapsLeft--;
            tapMs = Dice.RollMs(c.Tail.TapMs);
            tapDeg = (float)Dice.Roll(c.Tail.TapDeg);
        }, () => tapsLeft > 0);
        Clock(ref pawAt, ref pawStart, pawMs, resting && posture is Standing or "sit" or "curious", c.Body.PawEveryMs, t, () =>
        {
            pawMs = Dice.RollMs(c.Body.PawMs);
            if (pawBoth)
            {
                pawBoth = false;
                pawLeg = pawLeg == RigSkeleton.NearFront ? RigSkeleton.FarFront : RigSkeleton.NearFront;
                return;
            }
            pawBoth = Dice.Chance(c.Body.PawBothChance);
            pawLeg = Dice.Chance(0.5) ? RigSkeleton.NearFront : RigSkeleton.FarFront;
        }, () => pawBoth);
        Clock(ref sighAt, ref sighStart, c.Body.SighMs, idle && !pressed && posture is "loaf" or "lie" or "sleep" or "sleepLoaf", c.Body.SighEveryMs, t, null, null);
        Clock(ref sniffAt, ref sniffStart, sniffMs, resting && !headWatching && !IsAngry(t) && posture is Standing or "sit" or "curious" or "lie", c.Body.SniffEveryMs, t,
            () => sniffMs = Dice.RollMs(c.Body.SniffMs), null);
        Clock(ref dreamRunAt, ref dreamRunStart, dreamRunMs, asleep && posture is "sleep" or "sleepLoaf", c.Dream.EveryMs, t, () => dreamRunMs = Dice.RollMs(c.Dream.Ms), null);

        if (shakeVoiceAt > 0 && t >= shakeVoiceAt)
        {
            shakeVoiceAt = 0;
            if (Shaking(t)) sounds.Grumble();
        }
        if (shakePlan > 0 && t >= shakePlan)
        {
            // As soon as he has his paws free, or not at all.
            if (resting && !PostureMoving) BeginShake(t);
            else if (t > shakePlan + 5000) shakePlan = 0;
        }
    }

    /// <summary>A small movement that comes back now and then: waits, runs for lengthMs, waits again (or goes on at once while more() says so).</summary>
    static void Clock(ref long next, ref long start, long lengthMs, bool may, RangeValue everyMs, long t, Action begin, Func<bool> more)
    {
        if (start >= 0)
        {
            if (t - start < lengthMs) return;
            start = -1;
            next = may && more != null && more() ? t : t + Dice.RollMs(everyMs);
        }
        if (next == 0) next = t + Dice.RollMs(everyMs);
        if (t < next) return;
        if (!may)
        {
            next = t + 700;
            return;
        }
        begin?.Invoke();
        start = t;
    }

    static float Bump(long t, long start, long length) => start < 0 ? 0f : Mathf.Sin(Mathf.Pi * Mathf.Clamp((t - start) / (float)Math.Max(1, length), 0f, 1f));

    // ---------------------------------------------------------------- shaking himself

    void PlanShake(long at)
    {
        if (Alive) shakePlan = at;
    }

    void BeginShake(long t)
    {
        if (!Alive) return;
        shakeAt = t;
        shakeMs = Math.Max(1, Dice.RollMs(settings.Alive.Shake.Ms));
        shakePlan = 0;
        shakeVoiceAt = Dice.Chance(settings.Alive.Shake.SoundChance) ? t + settings.Alive.Shake.SoundAfterMs : 0;
        brain.LogEvent("Shakes himself", "");
        brain.Diary.Tell("idle.shake");
    }

    // How strongly he shakes right now, and for how long already.
    float ShakeNow(long t, out double sec)
    {
        sec = (NowExact - shakeAt) / 1000.0;
        return Shaking(t) ? RigLife.ShakeStrength(sec * 1000.0 / shakeMs) : 0f;
    }

    // ---------------------------------------------------------------- the head

    /// <summary>What ears, eyes and pupils do on top of where he looks (after AimHead).</summary>
    void AliveHead(RigTurnedHead head, long t)
    {
        head.Shake = head.ShakeX = head.EarDrag = 0f;
        if (!Alive)
        {
            head.EarNearGoal = head.EarFarGoal = 0f;
            return;
        }
        var c = settings.Alive;
        bool asleep = IsSleeping(t);
        head.Drowsy = asleep;

        // Eyes: they never rest on one point for long.
        if (t >= eyeJumpAt)
        {
            eyeJumpAt = t + Dice.RollMs(c.Body.EyeJumpMs);
            eyeJump = Dice.Chance(0.35) ? Vector2.Zero : new Vector2((float)Dice.Range(-1, 1), (float)Dice.Range(-0.7, 0.7)) * (float)c.Body.EyeJump;
        }
        if (!Limp) head.GazeGoal += eyeJump * (1f - anger);

        // Pupils: small by day, larger in the evening, huge when something moves, slits when he is angry.
        int hour = DateTime.Now.Hour;
        bool dark = c.Pupils.DarkFrom > c.Pupils.DarkUntil ? hour >= c.Pupils.DarkFrom || hour < c.Pupils.DarkUntil : hour >= c.Pupils.DarkFrom && hour < c.Pupils.DarkUntil;
        float pupil = (float)(dark ? c.Pupils.Night : c.Pupils.Day) + (float)c.Pupils.Breathe * RigLife.Drift(NowExact / 1000.0 * 0.7, 3.0);
        pupil = Mathf.Lerp(pupil, (float)c.Pupils.Petted, happy);
        pupil = Mathf.Lerp(pupil, (float)c.Pupils.Excited, Math.Max(excited, fright));
        head.PupilGoal = Mathf.Clamp(pupil * (1f - anger), 0f, 1f);

        // Ears.
        for (int i = 0; i < 2; i++)
        {
            if (t < earAt[i]) continue;
            earAt[i] = t + Dice.RollMs(c.Ears.SwivelMs);
            earGoal[i] = Dice.Chance(c.Ears.RestChance) ? 0f : (float)Dice.Roll(c.Ears.SwivelDeg) * (Dice.Chance(0.75) ? 1f : -0.5f);
        }
        float all = asleep || head.LidsGoal is > 0.2f and < 1f ? (float)c.Ears.SleepyDeg : 0f;
        if (IsHeld) all += (float)c.Ears.HeldDeg;
        all += (float)c.Ears.HuntDeg * excited * (1f - fright);
        float Ear(int i)
        {
            float angle = all + earGoal[i] * (asleep ? 0.3f : 1f) * (1f - excited);
            if (t < earListen[i]) angle += (float)c.Ears.ListenDeg;
            angle = Mathf.Lerp(angle, (float)c.Ears.FrightDeg, fright);
            return Mathf.Lerp(angle, (float)c.Temper.EarsDeg, anger) * Deg;
        }
        head.EarNearGoal = Ear(0);
        head.EarFarGoal = Ear(1);

        if (happy > 0.01f && !walking)
        {
            // He pushes his head up into the hand.
            float a = (float)(NowExact / 1000.0 * Math.Tau * 0.75);
            head.TiltGoal += happy * 9f * Deg * Mathf.Sin(a);
        }
        if (IsAngry(t) && !asleep)
        {
            if (head.LidsGoal < 0.5f) head.LidsGoal = 0.5f;
            if (t < hissUntil) head.Mouth = RigMouth.Open;
        }

        HangHead(head, t);
        float shake = ShakeNow(t, out double shaken);
        if (shake > 0f) RigLife.ShakeHead(head, c.Shake, shaken, shake);
    }

    /// <summary>A click or a key somewhere: the ear on that side turns to it.</summary>
    void HearSound(Vector2 where, long t)
    {
        if (!Alive || !sideShown) return;
        Vector2 to = where - new Vector2((float)groundX, groundY) - actor.HeadTop;
        bool ahead = to.X * (sideMirrored ? -1f : 1f) > 0f;
        earListen[ahead ? 1 : 0] = t + settings.Alive.Ears.ListenMs;
        if (Dice.Chance(0.4)) earListen[ahead ? 0 : 1] = t + settings.Alive.Ears.ListenMs * 2 / 3;
    }

    /// <summary>Where he looks while he strolls: mostly ahead, now and then at the cursor, at you or to the side.</summary>
    int StrollZone(long t)
    {
        var c = settings.Alive.Body;
        if (!Alive || tidy != null || pauseUntil > 0 || walkKind == WalkKind.Zoom || gait == Gait.Sniff || seqKind == SeqKind.WalkStart || sideFlipAt >= 0) return Ahead;
        if (t >= strollAt)
        {
            strollAt = t + Dice.RollMs(c.StrollLookEveryMs);
            if (Dice.Chance(c.StrollLookChance))
            {
                strollUntil = t + Dice.RollMs(c.StrollLookMs);
                strollAt = Math.Max(strollAt, strollUntil + 400);
                strollZone = Dice.Chance(c.StrollViewerChance) ? Viewer : Quarter;
            }
        }
        if (IsAngry(t)) return Ahead;
        if (headWatching) return Math.Min(CursorZone(watchedAt.X), Viewer);
        return t < strollUntil ? strollZone : Ahead;
    }

    // ---------------------------------------------------------------- the body

    /// <summary>What body, paws and tail do on top of the posture (at the end of ComposeFull).</summary>
    void AliveBody(ref RigPose pose, long t)
    {
        Vector2[] paws = actor.Cat.LegMove;
        Array.Clear(paws);
        actor.Cat.Sigh = 0f;
        if (!Alive) return;
        var c = settings.Alive;
        double sec = NowExact / 1000.0;
        float awake = 1f - actor.Cat.Asleep;

        // Never quite still.
        RigLife.Still(ref pose, c.Body, sec, calm * (0.25f + 0.75f * awake));
        if (pawStart >= 0) paws[pawLeg].Y -= (float)c.Body.PawPx * Bump(t, pawStart, pawMs);
        if (sighStart >= 0)
        {
            float u = Mathf.Clamp((t - sighStart) / (float)Math.Max(1, c.Body.SighMs), 0f, 1f);
            // In slowly, out quickly, a little deeper than before.
            actor.Cat.Sigh = u < 0.55f ? RigMath.Smooth01(u / 0.55f) : 1f - RigMath.Smooth01((u - 0.55f) / 0.25f);
        }
        // The tail.
        if (tapStart >= 0) pose.TailTip += tapDeg * Deg * Bump(t, tapStart, tapMs) * Bump(t, tapStart, tapMs) * (1f - anger);
        if (happy > 0.01f && posture == Standing) RigLife.Quiver(ref pose, c.Tail, sec, happy);
        if (anger > 0.01f) RigLife.Lash(ref pose, c.Temper, sec, anger);
        float shake = ShakeNow(t, out double shaken);
        if (shake > 0f) RigLife.ShakeBody(ref pose, c.Shake, shaken, shake);
        if (dreamRunStart >= 0) RigLife.Dream(ref pose, paws, c.Dream, sec, Mathf.Min(1f, 1.5f * Bump(t, dreamRunStart, dreamRunMs)));

        LieBody(ref pose, t);
        HabitBody(ref pose, paws, sec, t);
        HangBody(ref pose, paws, sec);
        if (falling)
        {
            // The tail goes round to turn him upright, the paws feel for the ground.
            pose.TailLean += 0.5f * (float)Math.Sin(sec * Math.Tau * 3.2);
            pose.TailTip += 0.8f * (float)Math.Cos(sec * Math.Tau * 3.2);
        }
        Strike(ref pose, t);
    }

    /// <summary>Smelling the air: nose up, with quick little nods.</summary>
    float SniffPitch(long t)
    {
        if (!Alive || sniffStart < 0) return 0f;
        var c = settings.Alive.Body;
        float up = Mathf.Min(1f, 1.6f * Bump(t, sniffStart, sniffMs));
        return up * Deg * (float)(c.SniffBobDeg * Math.Sin(NowExact / 1000.0 * Math.Tau * c.SniffHz) - c.SniffUpDeg);
    }

    // ---------------------------------------------------------------- slapping at the cursor (or the fly)

    /// <summary>He slaps at something with one to three quick strokes. The first one starts at the time t.</summary>
    void BeginStrike(long t, int hits, bool atFly)
    {
        var c = settings.Alive.Swat;
        strikeAt = t;
        strikeHits = Math.Max(1, hits);
        strikeMs = RigLife.StrikeMs(c, strikeHits);
        strikeTo = Vector2.Zero;
        strikeFly = atFly;
    }

    int RollHits()
    {
        var c = settings.Alive.Swat;
        return !Dice.Chance(c.SecondChance) ? 1 : Dice.Chance(c.ThirdChance) ? 3 : 2;
    }

    void Strike(ref RigPose pose, long t)
    {
        if (!Striking(t)) return;
        Vector2 at = strikeFly ? flyAt : (Vector2)DisplayServer.MouseGetPosition() - new Vector2((float)Math.Round(groundX), groundY);
        RigLife.Strike(ref pose, actor.Cat.Skeleton, settings.Alive.Swat, NowExact - strikeAt, strikeHits, actor.ToCanvas(at), ref strikeTo);
    }

    // ---------------------------------------------------------------- turning around where he sits

    /// <summary>He turns to that side (also while he sits). Returns how long that takes: what he wants to do there has to wait.</summary>
    long FaceTo(int direction, long t)
    {
        facing = direction;
        if (!Alive || !sideShown) return 0;
        faceFreeUntil = t + 900;
        return (facing < 0) != sideMirrored && (posture is "sit" or "curious" or Standing) ? settings.Rig.FlipMs * 4 / 5 : 0;
    }

    /// <summary>What is at this place can be reached with a paw: he faces it, or he can turn to it.</summary>
    bool CanReachSide(double x) => !Alive || !sideShown || (x > groundX) != sideMirrored || posture is "sit" or "curious" or Standing;

    /// <summary>Something interesting stays behind him: after a while of looking over his shoulder he turns around.</summary>
    void StepTurnAround(long t)
    {
        bool behind = Alive && headZone == Behind && headWatching && posture is "sit" or "curious" && activity == null && seqKind == SeqKind.None
            && !pressed && !walking && sideFlipAt < 0 && spinPhase == 0;
        if (!behind)
        {
            behindSince = -1;
            return;
        }
        if (behindSince < 0)
        {
            behindSince = t;
            behindNeedMs = Dice.RollMs(settings.Alive.Turn.AfterMs);
            behindWill = Dice.Chance(settings.Alive.Turn.Chance);
        }
        if (!behindWill || t - behindSince < behindNeedMs) return;
        behindSince = -1;
        FaceTo(sideMirrored ? 1 : -1, t);
        brain.LogEvent("Turned around", "the cursor stayed behind him");
        brain.Diary.Tell("turned");
    }

    /// <summary>He is turning around and does not walk yet.</summary>
    bool TurningFirst()
    {
        if (!sideShown) return false;
        if (sideFlipAt < 0) return (facing < 0) != sideMirrored && posture == Standing;
        return Now - sideFlipAt < sideFlipMs * (settings.Alive?.Turn.WalkFrom ?? 0.72);
    }
}
