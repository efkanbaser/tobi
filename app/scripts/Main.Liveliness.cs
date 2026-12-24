using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// Phase 5, liveliness: breathing, crouch before a jump and squash on landing, slow blinks, twitching in sleep,
/// and rare moments (zoomies, a startle at nothing, jumping off a window on purpose).
/// All numbers are in settings.json (liveliness); choices and chances go through the brain, so they appear in the Why log.
/// Scaling of the sprite is drawn around the foot line (TobiView.ShowFrame); the hit region has a matching bucket (FrameRegion).
/// </summary>
public partial class Main
{
    Boredom rareBoredom;

    // Crouch before a jump, squash on landing.
    bool crouching;
    long crouchStart, crouchUntil, crouchWindow;
    Vector2I crouchTarget;
    Rect2I crouchEdge;
    long landAt = -1000000, landMs = 1;

    // Breathing.
    double breathPhase;
    long breathAt = -1, breathPeriodMs;
    bool breathAsleep;
    float breathValue;

    // Slow blink.
    long slowBlinkUntil, nextSlowBlinkAt, stillSince, stillNeedMs, postPetBlinkAt;
    Vector2I stillMouse;
    bool stillArmed;

    // Twitching in sleep.
    bool twitchSleeping, twitchSquash;
    long nextTwitchAt, twitchUntil, nextDreamAt, dreamUntil;
    int twitchLeft, twitchShake;

    // Rare moments. Phase 0 = not active.
    long rareLeftMs = -1, rareAt;
    int zoomPhase, zoomDir, zoomLegsLeft;     // zoomPhase: 1 running, 2 sitting, 3 grooming
    long zoomGroomAt;
    int startlePhase, startleDir;             // startlePhase: 1 freeze, 2 hop, 3 curious look
    long startleAt, startleFreezeMs, startleHopMs;
    int jumpOffPhase, jumpOffDir;             // jumpOffPhase: 1 walking to the edge, 2 looking down
    long jumpOffUntil;

    bool MomentActive => zoomPhase != 0 || startlePhase != 0 || jumpOffPhase != 0 || huntPhase != 0 || spinPhase != 0 || climbPhase != 0 || scenePhase != 0;

    void StartLiveliness(long t)
    {
        nextSlowBlinkAt = t;
        rareLeftMs = Paced(Dice.RollMs(settings.Liveliness.Rare.IntervalMs));
        rareAt = t;
    }

    /// <summary>Forgets every rare moment in progress (he was touched, hidden, or something else took over).</summary>
    void CancelMoments()
    {
        zoomPhase = 0;
        zoomGroomAt = 0;
        startlePhase = 0;
        jumpOffPhase = 0;
        spinPhase = 0;
        climbPhase = 0;
        if (scenePhase != 0) EndScene();
        CancelPoses();
    }

    // ---------------------------------------------------------------- crouch and landing

    void BeginCrouch(Vector2I target, long window, Rect2I edge, long t)
    {
        StopWalk();
        CancelMoments();
        EndDecision(false);
        watchUntil = 0;
        prints.Clear();
        activity = null;
        crouchTarget = target;
        crouchWindow = window;
        crouchEdge = edge;
        crouchStart = t;
        crouchUntil = t + Math.Max(1, Dice.RollMs(OnFeet ? settings.Rig.Jump.CrouchMs : settings.Liveliness.Jump.CrouchMs));
        facing = target.X < Feet.X ? -1 : 1;
        if (sideShown && (facing < 0) != sideMirrored) crouchUntil += settings.Rig.FlipFastMs * 2 / 3;   // he turns to it first
        crouching = true;
        lastKey = "";
    }

    void StepCrouch(long t)
    {
        if (t >= crouchUntil)
        {
            crouching = false;
            // The target window may have closed, minimized or become unusable during the crouch: then he does not jump.
            if (crouchWindow != 0 && IsEmpty(UsableEdge(crouchWindow)))
            {
                brain.LogEvent("Jump cancelled", "the window disappeared during the crouch");
                return;
            }
            LaunchNow(crouchTarget, crouchWindow, crouchEdge, t);
            return;
        }
        var cfg = settings.Liveliness.Jump;
        double ramp = Math.Max(1.0, (crouchUntil - crouchStart) * cfg.CrouchRampShare);
        double k = Smooth((t - crouchStart) / ramp);
        if (OnFeet)
        {
            Render(new Appearance { Pose = "rig", Side = SidePose.Crouch, U = (float)k, Mirrored = facing < 0, HeartFrame = -1 });
            return;
        }
        Render(new Appearance
        {
            Pose = "hunt",
            Step = 11,
            Mirrored = facing < 0,
            HeartFrame = -1,
            Fade = true,
            SY = (float)((cfg.CrouchScaleY - 1.0) * k),
        });
    }

    void BeginLandingSquash(long t)
    {
        landAt = t;
        landMs = Math.Max(1, Dice.RollMs(settings.Liveliness.Jump.LandMs));
    }

    // ---------------------------------------------------------------- drawing: breathing, squash, twitches

    /// <summary>Adds the scale and shake of this frame to a sprite pose (not to the walk rig).</summary>
    void ApplyLiveliness(long t, bool sleeping, ref Appearance g)
    {
        if (g.Side != SidePose.None) return;
        var lv = settings.Liveliness;
        float sx = 0, sy = 0;
        bool asleepPose = sleeping && IsSleepPose(g.Pose);
        bool framedSleep = asleepPose && g.Pose != "sleep";     // the new sleeping styles breathe and twitch with frames
        if (t - landAt < landMs)
        {
            double e = Smooth((t - landAt) / (double)landMs);
            sy += (float)((lv.Jump.LandScaleY - 1.0) * (1.0 - e));
            sx += (float)((lv.Jump.LandScaleX - 1.0) * (1.0 - e));
        }
        if (pressed && dragged && t - pickUpAt < lv.Jump.PickUpMs)
        {
            // Lifted: a quick stretch up that settles back (sin over pickUpMs).
            double u = (t - pickUpAt) / (double)Math.Max(1, lv.Jump.PickUpMs);
            sy += (float)((lv.Jump.PickUpScaleY - 1.0) * Math.Sin(Math.PI * u));
        }
        bool restful = !pressed && !walking && activity == null && decPhase != DecWiggle && startlePhase == 0 && jumpOffPhase == 0
            && (g.Pose == "sit" || g.Pose == "blink" || g.Pose == "rest" || g.Pose == "look" || g.Pose == "twitch" || IsSleepPose(g.Pose));
        if (restful)
        {
            g.Breathing = true;
            float breath = Breath(t, asleepPose);
            if (framedSleep)
            {
                // Two breathing frames follow the breathing phase; the procedural breathing only adds a little.
                breath *= (float)settings.Poses.Sleep.BreathAmplitudeFactor;
                g.Step = breathPhase >= 0.25 && breathPhase < 0.75 ? 1 : 0;
            }
            sy += breath;
        }
        SleepMotion(t, asleepPose, out float twitchX, out float twitchY, out int shake);
        if (framedSleep && sleepTwitchFrame >= 0) g.Step = sleepTwitchFrame;
        g.SX = sx + twitchX;
        g.SY = sy + twitchY;
        g.ShakeX = shake;
    }

    /// <summary>Breathing: the extra height (fraction) now. The phase advances with time, so a changed period never makes it jump; recomputed every stepMs only.</summary>
    float Breath(long t, bool asleep)
    {
        var b = settings.Liveliness.Breathing;
        long dt = breathAt < 0 ? 0 : t - breathAt;
        if (breathAt >= 0 && dt < Math.Max(1, b.StepMs)) return breathValue;
        breathAt = t;
        dt = Math.Min(dt, 250);
        if (breathPeriodMs <= 0 || breathAsleep != asleep)
        {
            breathAsleep = asleep;
            breathPeriodMs = Dice.RollMs(asleep ? b.SleepPeriodMs : b.AwakePeriodMs);
        }
        breathPhase += dt / (double)Math.Max(500, breathPeriodMs);
        if (breathPhase >= 1)
        {
            breathPhase -= Math.Floor(breathPhase);
            breathPeriodMs = Dice.RollMs(asleep ? b.SleepPeriodMs : b.AwakePeriodMs);
        }
        double amplitude = asleep ? b.SleepAmplitude : b.AwakeAmplitude;
        breathValue = (float)(amplitude * (0.5 - 0.5 * Math.Cos(breathPhase * Math.Tau)));
        return breathValue;
    }

    /// <summary>Tiny movements while asleep: twitches (a 1-2 px shake or a short squash, sometimes two in a row) and now and then a dream jiggle.</summary>
    void SleepMotion(long t, bool asleep, out float scaleX, out float scaleY, out int shake)
    {
        scaleX = 0;
        scaleY = 0;
        shake = 0;
        sleepTwitchFrame = asleep && t < twitchFrameUntil ? twitchFrameIndex : -1;
        if (!asleep)
        {
            twitchFrameUntil = 0;
            twitchSleeping = false;
            twitchUntil = 0;
            twitchLeft = 0;
            dreamUntil = 0;
            return;
        }
        var c = settings.Liveliness.SleepTwitch;
        if (!twitchSleeping)
        {
            twitchSleeping = true;
            twitchLeft = 0;
            twitchUntil = 0;
            dreamUntil = 0;
            nextTwitchAt = t + Dice.RollMs(c.IntervalMs);
            nextDreamAt = t + Dice.RollMs(c.DreamIntervalMs);
        }
        if (twitchUntil == 0 && dreamUntil == 0)
        {
            if (t >= nextTwitchAt)
            {
                twitchSquash = !Dice.Chance(c.ShakeChance);
                twitchShake = (Dice.Chance(0.5) ? 1 : -1) * Math.Max(1, (int)Math.Round(Dice.Uniform(c.ShakePx)));
                twitchUntil = t + Math.Max(20, Dice.RollMs(c.DurationMs));
                if (twitchLeft == 0 && Dice.Chance(c.DoubleChance)) twitchLeft = 1;
                if (sleepStyle != "classic")
                {
                    // The new styles twitch with their own frame (ear or paw), plus the shake.
                    twitchSquash = false;
                    twitchFrameIndex = twitchFrameIndex == 2 ? 3 : 2;
                    twitchFrameUntil = Math.Max(twitchUntil, t + Dice.RollMs(settings.Poses.Sleep.TwitchFrameMs));
                }
            }
            else if (t >= nextDreamAt)
            {
                dreamUntil = t + Math.Max(50, Dice.RollMs(c.DreamMs));
                nextDreamAt = dreamUntil + Dice.RollMs(c.DreamIntervalMs);
            }
        }
        if (twitchUntil > 0)
        {
            if (t < twitchUntil)
            {
                if (twitchSquash)
                {
                    scaleY = (float)(c.SquashScaleY - 1.0);
                    scaleX = (float)(c.SquashScaleX - 1.0);
                }
                else
                {
                    shake = twitchShake;
                }
                return;
            }
            twitchUntil = 0;
            if (twitchLeft > 0)
            {
                twitchLeft--;
                nextTwitchAt = t + Dice.RollMs(c.GapMs);
            }
            else
            {
                nextTwitchAt = t + Dice.RollMs(c.IntervalMs);
            }
        }
        else if (dreamUntil > 0)
        {
            if (t < dreamUntil) shake = t / Math.Max(10, c.DreamStepMs) % 2 == 0 ? 1 : -1;
            else dreamUntil = 0;
        }
    }

    // ---------------------------------------------------------------- slow blink

    void SchedulePetBlink(long t) => postPetBlinkAt = t + Dice.RollMs(settings.Liveliness.SlowBlink.AfterPetMs);

    void StartSlowBlink(long t, string reason)
    {
        var c = settings.Liveliness.SlowBlink;
        slowBlinkUntil = t + Dice.RollMs(c.DurationMs);
        nextSlowBlinkAt = t + Dice.RollMs(c.IntervalMs);
        brain.LogEvent("Slow blink", reason);
        brain.Diary.Tell("chance.slowBlink");
    }

    void TrySlowBlink(long t, string reason)
    {
        if (t < nextSlowBlinkAt) return;
        if (!brain.Chance("slowBlink", settings.Liveliness.SlowBlink.Chance)) return;
        StartSlowBlink(t, reason);
    }

    /// <summary>When the cursor rests near his head while he sits idle (or a few seconds after a pet), he may close his eyes slowly, once.</summary>
    void StepSlowBlink(long t, bool sleeping, Vector2I mouse)
    {
        var c = settings.Liveliness.SlowBlink;
        bool near = Math.Abs(mouse.X - groundX) < catSize * c.NearHorizontal
            && Math.Abs(mouse.Y - (groundY - catSize * c.NearVerticalCenter)) < catSize * c.NearVertical;
        if (!near || Gap(mouse, stillMouse) > c.StillTolerancePx)
        {
            stillMouse = mouse;
            stillSince = t;
            stillArmed = near;
            stillNeedMs = Dice.RollMs(c.StillMs);
        }
        bool idleSit = !sleeping && !pressed && !walking && activity == null && !Deciding(t) && !Airborne
            && t - typedAt >= typingHoldMs && t - swattedAt >= settings.MouseSwat.DurationMs;
        if (postPetBlinkAt > 0 && t >= postPetBlinkAt)
        {
            postPetBlinkAt = 0;
            if (idleSit) TrySlowBlink(t, "a few seconds after a pet");
        }
        if (!idleSit)
        {
            stillSince = t;
            return;
        }
        if (!stillArmed || t - stillSince < stillNeedMs) return;
        stillArmed = false;
        TrySlowBlink(t, $"cursor rested near his head for {(t - stillSince) / 1000.0:0.0} s");
    }

    // ---------------------------------------------------------------- the moments

    void StepMoments(long t, bool sleeping, Vector2I mouse)
    {
        StepZoomies(t);
        StepStartle(t);
        StepJumpOff(t);
        StepToWall(t);
        StepScene(t);
        StepRare(t, sleeping);
        StepHabits(t, sleeping, mouse);
        StepSlowBlink(t, sleeping, mouse);
        StepPoses(t, sleeping, mouse);
    }

    /// <summary>The pose of the moments that are not walks or activities. Returns false when none applies.</summary>
    bool MomentLook(long t, ref Appearance g)
    {
        if (startlePhase == 1)
        {
            g.Pose = "sit";
            g.Mirrored = facing < 0;
            return true;
        }
        if (startlePhase == 2)
        {
            var c = settings.Liveliness.Rare.Startle;
            double u = Math.Min(1.0, (t - startleAt) / (double)Math.Max(1, startleHopMs));
            double[] at = settings.Perch.FrameAt != null && settings.Perch.FrameAt.Length >= 3 ? settings.Perch.FrameAt : new[] { 0.14, 0.43, 0.82 };
            g.Pose = "jump";
            g.Step = u < at[0] ? 0 : u < at[1] ? 1 : u < at[2] ? 2 : 3;
            g.Mirrored = facing < 0;
            Rect2I area = WorkArea;
            double height = Math.Min(catSize * c.HopHeight, Math.Max(0, groundY - area.Position.Y - catSize));
            g.HopY = -(int)(4 * u * (1 - u) * height);
            return true;
        }
        if (LeapLook(t, ref g)) return true;
        if (spinPhase != 0 || climbPhase == 2 || scenePhase != 0)
        {
            g.Side = SidePose.Stand;
            g.Mirrored = facing < 0;
            return true;
        }
        if (jumpOffPhase == 2 && OnFeet)
        {
            // Looking down over the edge, still standing side-on.
            g.Side = SidePose.Bite;
            g.U = 0.5f;
            g.Mirrored = facing < 0;
            return true;
        }
        if (jumpOffPhase == 2)
        {
            g.Pose = "bend";
            g.Step = 0;
            g.Mirrored = facing < 0;
            return true;
        }
        return false;
    }

    // Idle enough for a rare moment to start by itself.
    bool RareIdle(long t, bool sleeping) =>
        !sleeping && !hidden && !quiet && !pressed && !walking && activity == null && !Deciding(t) && !Airborne && !crouching
        && t - typedAt > afterTypingMs && t - swattedAt > afterSwatMs && t - pettedAt > afterPetMs && t >= enoughUntil;

    /// <summary>The clock only runs while he is awake, visible and roaming. When it runs out and he is idle, one rare moment is rolled.</summary>
    void StepRare(long t, bool sleeping)
    {
        var c = settings.Liveliness.Rare;
        long dt = Math.Min(250, Math.Max(0, t - rareAt));
        rareAt = t;
        if (sleeping || quiet || hidden || !Roams) return;
        rareLeftMs -= dt;
        if (rareLeftMs > 0 || !RareIdle(t, sleeping)) return;
        rareLeftMs = Paced(Dice.RollMs(c.IntervalMs));
        RollRareMoment(t);
    }

    void RollRareMoment(long t)
    {
        var weights = new Dictionary<string, double>(settings.Liveliness.Rare.Weights);
        if (perchId == 0 || IsEmpty(rail)) weights.Remove("jumpOff");
        if (!Alive) weights.Remove("tailChase");
        if (!climbs || Walls(true, true).Count == 0) weights.Remove("climb");
        string pick = brain.Decide("rare", weights, rareBoredom, t);
        if (pick == "zoomies") StartZoomies(t, "rolled by the rare-moment clock");
        else if (pick == "startle") StartStartle(t, "rolled by the rare-moment clock");
        else if (pick == "jumpOff") StartJumpOff(t, "rolled by the rare-moment clock");
        else if (pick == "climb") StartClimb(t, "rolled by the rare-moment clock");
        else if (pick == "tailChase") StartTailChase(t, "rolled by the rare-moment clock");
    }

    // ---------------------------------------------------------------- zoomies

    bool StartZoomies(long t, string reason)
    {
        var z = settings.Liveliness.Rare.Zoomies;
        Rect2I area = WalkArea;
        int pad = (int)(catSize * settings.Walk.EdgeMargin);
        double roomRight = area.End.X - pad - groundX, roomLeft = groundX - area.Position.X - pad;
        if (Math.Max(roomRight, roomLeft) < catSize) return false;
        zoomDir = roomRight >= roomLeft ? 1 : -1;
        zoomLegsLeft = Math.Max(1, (int)Math.Round(Dice.Uniform(z.Legs)));
        int legs = zoomLegsLeft;
        zoomPhase = 1;
        StartZoomLeg();
        if (!walking)
        {
            zoomPhase = 0;
            return false;
        }
        lastInteraction = t;
        brain.Event("zoomies");
        brain.Diary.Tell("rare.zoomies");
        brain.LogEvent("Zoomies", reason + $"; {legs} legs");
        return true;
    }

    void StartZoomLeg()
    {
        Rect2I area = WalkArea;
        double length = area.Size.X * Dice.Uniform(settings.Liveliness.Rare.Zoomies.LegShare);
        StartWalk(zoomDir, length, WalkKind.Zoom);
    }

    /// <summary>One leg is done: the next one goes back the other way, or the zoomies end with a sit and a groom.</summary>
    void ZoomLegDone(long t)
    {
        // Why stop at the wall?
        if (climbs && Dice.Chance(settings.Climb.ZoomChance) && StartClimb(t, "in the middle of the zoomies", wild: true))
        {
            zoomPhase = 0;
            return;
        }
        zoomLegsLeft--;
        if (zoomLegsLeft > 0)
        {
            zoomDir = -zoomDir;
            StartZoomLeg();
            if (walking) return;
        }
        zoomPhase = 2;
        zoomGroomAt = t + Dice.RollMs(settings.Liveliness.Rare.Zoomies.SitMs);
        lastInteraction = t;
        firstRest = false;
        BeginSitDown(() => SetRest(Now, 0));
        lastKey = "";
    }

    void StepZoomies(long t)
    {
        if (zoomPhase == 1)
        {
            if (!(walking && walkKind == WalkKind.Zoom)) zoomPhase = 0;
        }
        else if (zoomPhase == 2)
        {
            if (walking || pressed || snooze || activity != null || decPhase != DecNone)
            {
                zoomPhase = 0;
            }
            else if (t >= zoomGroomAt && seqKind == SeqKind.None)
            {
                StartActivity("groom", t);
                zoomPhase = activity == "groom" ? 3 : 0;
            }
        }
        else if (zoomPhase == 3 && activity != "groom")
        {
            zoomPhase = 0;
        }
    }

    // ---------------------------------------------------------------- startle at nothing

    bool StartStartle(long t, string reason)
    {
        var c = settings.Liveliness.Rare.Startle;
        startleDir = Dice.Chance(0.5) ? 1 : -1;
        facing = startleDir;
        startleAt = t;
        startleFreezeMs = Dice.RollMs(c.FreezeMs);
        startleHopMs = Math.Max(1, Dice.RollMs(c.HopMs));
        startlePhase = 1;
        lastInteraction = t;
        brain.Event("startle");
        brain.Diary.Tell("rare.startle");
        brain.LogEvent("Startled at nothing", reason);
        lastKey = "";
        return true;
    }

    void StepStartle(long t)
    {
        if (startlePhase == 0) return;
        if (pressed || snooze || hidden || Airborne || walking || activity != null || decPhase != DecNone)
        {
            startlePhase = 0;
            return;
        }
        var c = settings.Liveliness.Rare.Startle;
        if (startlePhase == 1)
        {
            if (t - startleAt < startleFreezeMs) return;
            startlePhase = 2;
            startleAt = t;
            facing = -startleDir;     // he flinches away from the spot
            if (Dice.Chance(c.SoundChance)) sounds.Say("curiosity");
        }
        else if (startlePhase == 2)
        {
            if (t - startleAt < startleHopMs) return;
            startlePhase = 3;
            facing = startleDir;      // then looks back at it, curious
            StartCurious(t);
            watchUntil = t + Dice.RollMs(c.LookMs);
            lastKey = "";
        }
        else if (t >= watchUntil)
        {
            startlePhase = 0;
        }
    }

    // ---------------------------------------------------------------- jumping off a window on purpose

    bool StartJumpOff(long t, string reason)
    {
        if (perchId == 0 || IsEmpty(rail)) return false;
        int pad = (int)(catSize * settings.Walk.EdgeMargin);
        bool rightEnd = Math.Abs(Feet.X - rail.End.X) < Math.Abs(Feet.X - rail.Position.X);
        int endX = rightEnd ? rail.End.X - pad : rail.Position.X + pad;
        jumpOffDir = rightEnd ? 1 : -1;
        double dx = endX - groundX;
        lastInteraction = t;
        jumpOffPhase = 1;
        if (Math.Abs(dx) < catSize * 0.3)
        {
            BeginLookDown(t);
        }
        else
        {
            StartWalk(dx > 0 ? 1 : -1, Math.Abs(dx), WalkKind.Edge);
            if (!walking)
            {
                jumpOffPhase = 0;
                return false;
            }
        }
        brain.Diary.Tell("rare.jumpOff");
        brain.LogEvent("Jump off", reason);
        return true;
    }

    void BeginLookDown(long t)
    {
        facing = jumpOffDir;
        jumpOffPhase = 2;
        jumpOffUntil = t + Dice.RollMs(settings.Liveliness.Rare.JumpOff.LookDownMs);
        lastKey = "";
    }

    void ArrivedAtEdge(long t)
    {
        if (jumpOffPhase == 1) BeginLookDown(t);
    }

    void StepJumpOff(long t)
    {
        if (jumpOffPhase == 0) return;
        if (jumpOffPhase == 1)
        {
            if (!(walking && walkKind == WalkKind.Edge)) jumpOffPhase = 0;
            return;
        }
        if (pressed || snooze || hidden || Airborne || walking || activity != null || decPhase != DecNone || perchId == 0 || IsEmpty(rail))
        {
            jumpOffPhase = 0;
            return;
        }
        if (t < jumpOffUntil) return;
        jumpOffPhase = 0;
        FlyDown(t);
    }

    // ---------------------------------------------------------------- test buttons (Why window)

    /// <summary>Starts a moment right now (zoomies, startle, jumpOff, slowBlink, standUp, turn, bigStretch, sleepStyle, hunt, angry, shake, knead, nuzzle, tailChase). If it cannot start, the reason goes to the Why log.</summary>
    void RunMomentTest(string id)
    {
        long t = Now;
        string title = "Test: " + id;
        if (hidden || quiet)
        {
            brain.LogEvent(title, "not possible: he is out of sight (hidden, quiet time or Do not disturb)");
            return;
        }
        if (Airborne || crouching)
        {
            brain.LogEvent(title, "not possible: he is jumping");
            return;
        }
        if (pressed)
        {
            brain.LogEvent(title, "not possible: he is being held");
            return;
        }
        if (id == "wakeUp" || id == "sleepyPet")
        {
            // These need him asleep; they must not wake him first.
            if (!IsSleeping(t))
            {
                brain.LogEvent(title, "not possible: he is not asleep");
                return;
            }
            if (id == "sleepyPet")
            {
                SleepyPet(t);
            }
            else
            {
                snooze = true;   // an automatic sleeper wakes like a manual one: through the tray / panel Wake route
                React("sleep");
            }
            lastKey = "";
            return;
        }
        if (id != "sleepStyle" && IsSleeping(t))
        {
            brain.LogEvent(title, "not possible: he is asleep (wake him first)");
            return;
        }
        if (id == "jumpOff" && (perchId == 0 || IsEmpty(rail)))
        {
            brain.LogEvent(title, "not possible: he is not sitting on a window");
            return;
        }
        CancelMoments();
        EndDecision(true);
        watchUntil = 0;
        activity = null;
        StopWalk();
        Wake();
        bool ok = true;
        facing = TowardCenter(WorkArea);
        if (id == "zoomies") ok = StartZoomies(t, "test button");
        else if (id == "startle") ok = StartStartle(t, "test button");
        else if (id == "jumpOff") ok = StartJumpOff(t, "test button");
        else if (id == "slowBlink") StartSlowBlink(t, "test button");
        else if (id == "standUp") TestStand(false);
        else if (id == "turn") TestStand(true);
        else if (id == "bigStretch") BeginBigStretch();
        else if (id == "sleepStyle") TestSleepStyle(title);
        else if (id == "fallAsleep") TestFallAsleep();
        else if (id == "walk") ok = TestWalk();
        else if (id == "gallop") ok = TestGallop(t);
        else if (id == "hunt") ok = TestHunt(t);
        else if (id == "tidy") StartTidy();
        else if (id == "tailChase") ok = StartTailChase(t, "test button");
        else if (id == "climbCalm") ok = StartClimb(t, "test", end: "slide", wild: false);
        else if (id == "climbWild") ok = StartClimb(t, "test", end: "bounce", wild: true, again: 0);
        else if (id == "suit") ok = StartScene(t, "suit", "test");
        else if (id == "suitShow")
        {
            // Developer capture: every part of the flight once.
            flightScript = "cross,shots,corkscrew,missiles,dive,orbit,beam,jump,claws,finale";
            ok = StartScene(t, "suit", "test");
        }
        else if (id == "climb") ok = StartClimb(t, "test button");
        else if (id == "shake") BeginShake(t);
        else if (id == "angry") BeginAngry(t, "test button", true);
        else if (id is "knead" or "nuzzle" or "type") StartActivity(id, t);
        if (!ok) brain.LogEvent(title, "not possible: there is no room or he could not start");
        lastKey = "";
    }
}
