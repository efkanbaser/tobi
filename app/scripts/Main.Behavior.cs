using System;
using Godot;

namespace Tobi;

/// <summary>
/// Tobi's behavior (moved over from the old Tobi.cs, Behavior.cs and Variety.cs).
/// Every number is a range rolled with the dice; choices are weighted and remember what was chosen recently.
/// Decisions about windows, the mouse and the keyboard live in Main.Decisions.cs.
/// </summary>
public partial class Main
{
    /// <summary>What to draw in one frame.</summary>
    struct Appearance
    {
        public string Pose;
        public int Step, HeartFrame, HopY;
        /// <summary>Extra scale of the sprite around the feet (0 = none; -0.07 = 7% flatter), and a sideways shake in pixels.</summary>
        public float SX, SY;
        public int ShakeX;
        /// <summary>Breathing is applied (the hit region keeps room for it).</summary>
        public bool Breathing;
        public bool Mirrored, UseRig;
        public Gait Gait;
        public RigStyle Style;
        /// <summary>A change of state may cross-fade into this frame (see Render). Cut: a running cross-fade ends at once.</summary>
        public bool Fade, Cut;
        /// <summary>Drawn by the side rig doing this (None: the sprite above), U = progress or amount of the pose.</summary>
        public SidePose Side;
        public float U;
        /// <summary>No cross-fade between sprite and rig (a drag).</summary>
        public bool Snap;
        /// <summary>A sleepy pet: the heart is smaller.</summary>
        public bool SmallHeart;
    }

    /// <summary>Why he is walking: free roaming, walking under a window he noticed, or stepping aside from clicks.</summary>
    // Zoom: a leg of the zoomies. Edge: walking to the end of a window's top edge to jump off (Main.Liveliness.cs).
    enum WalkKind { Free, Under, Aside, Zoom, Edge }

    // Times are in milliseconds (since the engine started).
    long typedAt = -5000, swattedAt = -5000, pettedAt = -5000;
    long lastInteraction, nextWalk, nextPrint, nextBlink, blinkLength = 180, nextBoundsCheck, nextIdle;
    double lastWalkTick;
    int facing = 1;
    bool roam = true, leavePrints = true;
    bool snooze;               // asleep until "Wake up"
    long autoSleepEpoch = long.MinValue;   // the lastInteraction value he fell asleep at (automatic sleep)

    bool walking;
    double distance, routeLength, walkSpeed, walkRatio;
    bool strideDone;           // the last stride of this route is finished (he stops where the cycle is close to standing)
    string lastGroup = "", lastCycleId = "";   // what was drawn last (cross-fade), and the walking cycle last drawn
    Gait? forcedGait;          // test button: the next walk uses this gait
    Gait gait;
    string lastGait;
    WalkKind walkKind;
    RigStyle walkStyle = RigStyle.Neutral;
    double pauseAt = -1;       // distance at which the pause happens (-1 = none)
    long pauseUntil;           // > 0 while he is pausing on the way
    bool underPending;         // a decision is waiting for him to arrive under a window

    string activity;
    long activityStart;
    bool activitySit;          // a side-view activity: when it ends he sits down again
    int[] activityDur;         // step durations of this run (frame-time jitter)

    int restPose;
    long restStart;
    bool restMirrored, firstRest = true;
    long restHead;             // ms of the rest pose's own frames that are skipped (the sit-to-loaf transition already showed them)
    long restTransA = 195, restTransB = 495, restCycle = 6300, restFidgetA = 5090, restFidgetB = 5960;

    Boredom gaitBoredom, restBoredom, idleBoredom, windowBoredom, mouseBoredom, keyBoredom;

    // Rolled values of timings that are compared every frame.
    long sleepAfterMs = 85000, afterTypingMs = 2500, afterSwatMs = 1500, afterPetMs = 1500;
    long swatIntervalMs = 1400, swatAfterPetMs = 950, typeAfterPetMs = 1050, eyesClosedMs = 600;
    long typingHoldMs = 850, typingTapMs = 320;

    Vector2I lastMouse;
    string lastKey = "";

    void StartBehavior()
    {
        long t = Now;
        gaitBoredom = new Boredom(settings.Boredom);
        restBoredom = new Boredom(settings.Boredom);
        idleBoredom = new Boredom(settings.Boredom);
        windowBoredom = new Boredom(settings.Boredom);
        rareBoredom = new Boredom(settings.Boredom);
        mouseBoredom = new Boredom(settings.Boredom);
        keyBoredom = new Boredom(settings.Boredom);
        lastInteraction = t;
        RollGuards();
        sleepAfterMs = Dice.RollMs(settings.Sleep.IdleMs);
        typingHoldMs = Dice.RollMs(settings.Typing.DurationMs);
        typingTapMs = Dice.RollMs(settings.Typing.TapPhaseMs);
        eyesClosedMs = Dice.RollMs(settings.Petting.EyesClosedMs);
        RollRestTiming();
        nextIdle = t + Dice.RollMs(settings.Idle.FirstMs);
        ScheduleBlink(t, settings.Blink.IntervalMs);
        lastMouse = DisplayServer.MouseGetPosition();
        StartLiveliness(t);
        StartPoses(t);
        PlanWalk();
    }

    /// <summary>Rolls the waiting times that are compared every frame.</summary>
    void RollGuards()
    {
        var r = settings.Idle;
        afterTypingMs = Dice.RollMs(r.AfterTypingMs);
        afterSwatMs = Dice.RollMs(r.AfterSwatMs);
        afterPetMs = Dice.RollMs(r.AfterPetMs);
        swatIntervalMs = Dice.RollMs(settings.MouseSwat.IntervalMs);
        swatAfterPetMs = Dice.RollMs(settings.MouseSwat.AfterPetMs);
        typeAfterPetMs = Dice.RollMs(settings.Typing.AfterPetMs);
    }

    void ScheduleBlink(long t, RangeValue interval)
    {
        nextBlink = t + Dice.RollMs(interval);
        blinkLength = Dice.RollMs(settings.Blink.DurationMs);
    }

    void PlanWalk() => nextWalk = Now + brain.WalkIntervalMs(Dice.RollMs(settings.Walk.IntervalMs));

    void Wake()
    {
        snooze = false;
        lastInteraction = Now;
        sleepAfterMs = Dice.RollMs(settings.Sleep.IdleMs);
        PlanWalk();
        UpdateKeyboardWatch();
    }

    /// <summary>The area Tobi walks in: the top edge of the window he sits on, or the screen's work area.</summary>
    Rect2I WalkArea => perchId != 0 && !IsEmpty(rail) ? rail : WorkArea;

    int TowardCenter(Rect2I area) => groundX < area.Position.X + area.Size.X / 2 ? 1 : -1;

    /// <summary>Asleep by choice, or after no interaction for the brain-adjusted threshold. Once he fell asleep by himself he stays asleep until the next interaction.</summary>
    bool IsSleeping(long t)
    {
        if (snooze) return true;
        if (pressed || walking || activity != null || (seqKind != SeqKind.None && seqKind != SeqKind.FallAsleep)) return false;
        if (autoSleepEpoch == lastInteraction) return true;
        if (t - lastInteraction > SleepAfter)
        {
            autoSleepEpoch = lastInteraction;
            return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- every frame

    void BehaviorStep(long t)
    {
        if (tidy != null)
        {
            RunTidyFrame(t);
            return;
        }
        if (crouching)
        {
            StepCrouch(t);
            return;
        }
        CheckWindow(t);
        if (Airborne)
        {
            FlyToLedge(t);
            return;
        }
        StepDecision(t);

        Vector2I mouse = DisplayServer.MouseGetPosition();
        Rect2I area = WorkArea;

        // If the screen layout changes, Tobi returns to the inside of the screen.
        if (t > nextBoundsCheck && !pressed)
        {
            nextBoundsCheck = t + 1500;
            if (!area.HasPoint(new Vector2I(Ground.X, groundY - 1))) Settle();
        }

        // While you type, he stops walking and keeps you company (or watches, or pretends not to care).
        if (t - typedAt < typingHoldMs)
        {
            lastInteraction = t;
            StopWalk();
            StopSeqForInput();
            PlanWalk();
        }

        // If the mouse wanders around his head, Tobi decides what to do: swat, watch or ignore.
        MouseDecisions(t, mouse);
        lastMouse = mouse;

        // If free roaming is on, goes for a walk now and then (if there was interaction recently).
        if (!walking && !pressed && roam && !snooze && activity == null && !Deciding(t) && t > nextWalk
            && t - lastInteraction < SleepAfter)
            StartWalk();
        if (walking) WalkStep(t);
        DropPrint(t);

        if (t > nextBlink + blinkLength) ScheduleBlink(t, settings.Blink.IntervalMs);
        bool sleeping = IsSleeping(t);
        NoteSleep(sleeping, t);
        StepMoments(t, sleeping, mouse);

        // When idle, at random: change the rest pose or do an activity.
        var r = settings.Idle;
        if (!sleeping && !pressed && !walking && activity == null && !Deciding(t) && t > nextIdle
            && t - typedAt > afterTypingMs && t - swattedAt > afterSwatMs && t - pettedAt > afterPetMs)
        {
            string choice = brain.Decide("idle", r.Weights, idleBoredom, t);
            RollGuards();
            nextIdle = t + Dice.RollMs(r.IntervalMs);
            if (choice == null || choice == "changePose") NewRestPose(t);
            else StartActivity(choice, t);
            facing = TowardCenter(area);
        }

        var swat = settings.MouseSwat;
        var g = new Appearance { Pose = "sit" };
        if (pressed && dragged)
        {
            g.Pose = "sit";
            g.Cut = true;
            g.Snap = true;
        }
        else if (seqKind == SeqKind.FallAsleep && PlaySeq(t, ref g)) { }
        else if (sleeping)
        {
            SleepLook(ref g);
            g.Fade = true;
        }
        else if (seqKind != SeqKind.None && PlaySeq(t, ref g)) { }
        else if (walking)
        {
            g.Mirrored = facing < 0;
            if (pauseUntil > 0) g.Pose = t > nextBlink ? "blink" : "sit";
            else WalkLook(ref g);
        }
        else if (MomentLook(t, ref g)) { }
        else if (PlayActivity(t, ref g)) { }
        else if (decPhase == DecWiggle && OnFeet)
        {
            // He stands side-on (walked under the window): the rig crouches.
            g.Side = SidePose.Crouch;
            g.U = Ease((t - wiggleStart) / 200.0);
            g.Mirrored = facing < 0;
        }
        else if (decPhase == DecWiggle)
        {
            g.Pose = "hunt";
            g.Step = 4 + (int)((t - wiggleStart) / Math.Max(30, settings.WindowDecisions.WiggleStepMs) % 4);
            g.Mirrored = facing < 0;
        }
        else if (decPhase == DecNotice || decPhase == DecLook || t < watchUntil) ShowRest(t, ref g);
        else if (t - typedAt < typingHoldMs && typeMode == "accompany")
        {
            g.Pose = "type";
            g.Step = t - typedAt < typingTapMs ? (int)(t / Math.Max(1, settings.Typing.TapFrameMs) % 2) : 2;
            g.Cut = true;
        }
        else if (t - swattedAt < (Alive ? strikeMs : swat.DurationMs))
        {
            // The swat arc (paw.png 6-11): each frame takes its share of the swat's duration (poses.swatShares).
            // The drawn paw reaches to the viewer's left, so he is mirrored when the cursor is on his right.
            double swatU = (t - swattedAt) / (double)Math.Max(1, swat.DurationMs);
            double[] shares = settings.Poses.SwatShares;
            int swatStep = 0;
            double sum = 0, all = 0;
            foreach (double share in shares) all += share;
            for (int f = 0; f < shares.Length; f++)
            {
                sum += shares[f] / Math.Max(1e-6, all);
                swatStep = f;
                if (swatU < sum) break;
            }
            g.Pose = "swatArc";
            g.Step = swatStep;
            g.Mirrored = facing > 0;
            g.Cut = true;
        }
        else ShowRest(t, ref g);

        ApplyLiveliness(t, sleeping, ref g);
        g.HeartFrame = t - pettedAt < settings.Petting.HeartMs ? (int)((t - pettedAt) / 16.667) : -1;
        g.SmallHeart = sleeping;
        Render(g);

        if (!FullRig && !walking && !pressed && !sleeping && activity == null) content.Warm(catSize);
    }

    void Render(Appearance g)
    {
        if (g.HopY != hopOffsetY)
        {
            hopOffsetY = g.HopY;
            MoveWindow();
        }
        long now = Now;
        StepHandoff(now);
        if (FullRig)
        {
            if (g.Side == SidePose.None) TranslateToRig(ref g);
            else TakePosture(Standing);
        }
        if (actor != null && g.Side != SidePose.None)
        {
            RenderSide(g, now);
            lastGroup = "side";
            lastKey = "";
            return;
        }
        LeaveSide(g, now);
        // Scale changes are rounded to a quantum, so the sprite is only redrawn when the change is visible (low CPU).
        float quantum = (float)Math.Max(0.0005, settings.Liveliness.Breathing.Quantum);
        int qx = (int)Math.Round(g.SX / quantum), qy = (int)Math.Round(g.SY / quantum);
        int bucket = qx != 0 || g.ShakeX != 0 || qy < 0 ? 2 : qy > 0 || g.Breathing ? 1 : 0;
        string key = g.UseRig
            ? $"y{(int)g.Gait}:{g.Step}:{g.Mirrored}:{g.HeartFrame}:{g.Style?.Id ?? 0}"
            : $"{g.Pose}:{g.Step}:{g.Mirrored}:{g.HeartFrame}:{qx}:{qy}:{g.ShakeX}:{bucket}";
        if (key == lastKey) return;
        lastKey = key;

        // A change of drawn state with no frames of its own between the two cross-fades (the old frame fades out on top).
        // Walking cycles, sequence frames, typing and swat frames, tidying and dragging never fade.
        string group = FadeGroup(g);
        if (g.Fade)
        {
            if (group != lastGroup && lastGroup.Length > 0 && lastGroup != "side" && !g.UseRig) view.BeginFade(Dice.RollMs(settings.Poses.CrossFadeMs));
        }
        else if (g.Cut)
        {
            view.CancelFade();
        }
        lastGroup = group;
        view.HeartScale = g.SmallHeart ? (float)settings.Petting.SleepyHeartScale : 1f;

        bool showHeart = g.HeartFrame >= 0;
        if (g.UseRig)
        {
            view.ShowRig(content.Rig, g.Gait, g.Step, g.Mirrored, catSize, g.HeartFrame, g.Style);
            SetHitRegion(WithSideRegion(content.RigRegion(g.Gait, catSize, g.Mirrored, showHeart)));
        }
        else
        {
            var frame = content.GetFrame(g.Pose, g.Step, catSize);
            view.ShowFrame(frame, g.Mirrored, catSize, g.HeartFrame, g.Pose == "type" ? g.Step : -1, 1f + qx * quantum, 1f + qy * quantum, g.ShakeX);
            SetHitRegion(WithSideRegion(FrameRegion(frame, g.Mirrored, showHeart, bucket)));
        }
    }

    /// <summary>The state a frame belongs to. The cross-fade runs when it changes (a blink stays in the sit, rest poses are told apart by their number).</summary>
    static string FadeGroup(Appearance g)
    {
        if (g.UseRig) return "rig";
        string pose = g.Pose == "blink" ? "sit" : g.Pose;
        if (pose == "rest") pose = "rest" + g.Step / 4;
        return g.Mirrored ? pose + "m" : pose;
    }

    /// <summary>
    /// The drawn walking cycle of this walk: walk (and sniff), trot, and for zoomies the gallop (a trot while the speed ramps at the ends of a leg).
    /// Null when drawn cycles are off or missing: the puppet rig walks.
    /// </summary>
    DrawnCycle WalkCycle()
    {
        if (!settings.Walk.DrawnCycles) return null;
        string id = gait == Gait.Trot ? "trot" : "walk";
        if (walkKind == WalkKind.Zoom) id = walkRatio >= settings.Walk.GallopMinRatio ? "gallop" : "trot";
        return content.Cycle(id) ?? content.Cycle("walk");
    }

    /// <summary>One frame of a walk: the cycle frame that belongs to the distance walked (feet locked), or the rig.</summary>
    void WalkLook(ref Appearance g)
    {
        g.Cut = true;
        if (actor != null)
        {
            g.Pose = "rig";
            g.Side = SidePose.Walk;
            return;
        }
        DrawnCycle cycle = WalkCycle();
        if (cycle == null)
        {
            g.UseRig = true;
            g.Gait = gait;
            g.Style = walkStyle;
            g.Step = Rig.PoseAt(distance, catSize, gait, walkStyle.StrideScale);
            return;
        }
        g.Pose = cycle.Pose;
        g.Step = cycle.FrameAt(distance, catSize);
        g.Fade = lastCycleId.Length > 0 && lastCycleId != cycle.Pose;   // only when he changes between walk, trot and gallop
        lastCycleId = cycle.Pose;
    }

    // ---------------------------------------------------------------- reactions (click and tray menu)

    void React(string what)
    {
        if (quiet || Airborne || crouching || tidy != null) return;
        if (what == "pet" && !snooze && (Now < enoughUntil || (Alive && IsAngry(Now))))
        {
            // He has had enough: no heart, no purr, and his swat or walk away goes on. The click still counts as interaction.
            lastInteraction = Now;
            if (Alive) Annoy(settings.Alive.Temper.PettedAgain, "petted although he does not want to be", Now);
            return;
        }
        // A pet on sleeping Tobi: usually a sleepy pet (he stays asleep), otherwise he wakes up gently and is petted when he is up.
        // Either way the pet counts toward "enough" (Main.Transitions.cs).
        bool sleeper = what == "pet" && !userHidden && IsSleeping(Now), sleeperEnough = false;
        if (sleeper)
        {
            sleeperEnough = NotePet(Now);
            if (!sleeperEnough && brain.Chance("sleepyPet", settings.Petting.SleepyPetChance))
            {
                SleepyPet(Now);
                return;
            }
        }
        if (userHidden) ToggleHidden();
        bool wasAsleep = snooze;
        bool wasSideOn = OnFeet && !sleeper;
        int sideFacing = facing;
        EndDecision(true);
        watchUntil = 0;
        StopWalk();
        CancelMoments();
        prints.Clear();
        activity = null;
        Wake();
        typedAt = swattedAt = pettedAt = -5000;
        faceFreeUntil = 0;
        facing = TowardCenter(WorkArea);
        long t = Now;
        switch (what)
        {
            case "pet":
                if (sleeper)
                {
                    WakeForPet(t, sleeperEnough);
                    break;
                }
                if (NotePet(t))
                {
                    BeginEnough(t);
                    break;
                }
                PetNow(t);
                if (wasSideOn)
                {
                    facing = sideFacing;
                    BeginSidePet();
                }
                break;
            case "sleep":
                if (!wasAsleep)
                {
                    snooze = true;
                    sounds.Silence();
                }
                else
                {
                    // Waking up: the wake-up frames, maybe a yawn, then the stretch (mostly the big one) and a meow (sometimes a greeting).
                    BeginWakeUp(t, () =>
                    {
                        StartWakeStretch(Now);
                        if (!Dice.Chance(settings.Sounds.WakeGreetingChance) || !sounds.Say("greeting", force: true)) sounds.Meow(force: true);
                    });
                }
                break;
            case "walk":
                StartWalk();
                break;
            case "rest":
                NewRestPose(t);
                break;
            case "tailChase":
                StartTailChase(t, "you asked for it");
                break;
            case "shake":
                BeginShake(t);
                break;
            default:
                var a = content.Activity(what);
                if (a == null) break;
                StartActivity(what, t);
                if (a.Meow) sounds.Meow(force: true);
                break;
        }
        nextIdle = t + Dice.RollMs(settings.Idle.RestChangeIntervalMs);
        lastKey = "";
        UpdateKeyboardWatch();
    }

    // ---------------------------------------------------------------- activities

    /// <summary>Starts an activity. Every step lasts a little longer or shorter than written (frame-time jitter), fixed for this run.</summary>
    void StartActivity(string id, long t)
    {
        if (id == "shake")
        {
            BeginShake(t);
            return;
        }
        if ((id == "scratch" && !FullRig) || (RigHabit(id) && !Alive)) id = "groom";   // there are no drawings of these
        BeginHabit(id, t);
        var a = content.Activity(id);
        if (a?.Steps == null || a.Steps.Length < 2) return;
        int count = a.Steps.Length / 2;
        activityDur = new int[count];
        for (int i = 0; i < count; i++)
        {
            int original = a.Steps[i * 2 + 1];
            double d = Math.Max(20, original * Dice.Roll(settings.FrameJitter));
            activityDur[i] = (int)Math.Round(d);
        }
        brain.Event(id);
        if (Array.IndexOf(settings.Poses.SideActivities, id) >= 0)
        {
            // Drawn from the side: turn and stand up first (unless he stands already), sit down again when it is over.
            string playId = id;
            int[] playDur = activityDur;
            activity = null;
            NewSeq();
            if (!stoodUp) AddRise();
            stoodUp = true;
            if (seqSteps.Count > 0)
            {
                BeginSeq(SeqKind.ActivityRise, () =>
                {
                    activity = playId;
                    activityStart = Now;
                    activityDur = playDur;
                    activitySit = true;
                });
                return;
            }
            activitySit = true;
        }
        activity = id;
        activityStart = t;
    }

    bool PlayActivity(long t, ref Appearance g)
    {
        if (activity == null) return false;
        var a = content.Activity(activity);
        if (a?.Steps == null)
        {
            activity = null;
            return false;
        }
        int passed = (int)(t - activityStart), remaining = passed;
        double writtenBefore = 0;  // written (unjittered) time of the steps already played
        for (int j = 0, n = 0; j + 1 < a.Steps.Length; j += 2, n++)
        {
            int original = a.Steps[j + 1];
            int duration = activityDur != null && n < activityDur.Length ? activityDur[n] : original;
            if (remaining < duration)
            {
                g.Pose = a.Pose;
                g.Step = a.Steps[j];
                g.Mirrored = facing < 0;
                g.Fade = true;
                if (a.Hop != null)
                {
                    // Map this run's time back to written time step by step, so the hop stays on the frames it was written for.
                    double writtenNow = writtenBefore + original * (remaining / (double)Math.Max(1, duration));
                    double u = Math.Clamp((writtenNow - a.Hop.StartMs) / Math.Max(1, a.Hop.DurationMs), 0, 1);
                    Rect2I area = WorkArea;
                    double hopHeight = Math.Min(catSize * a.Hop.Height, Math.Max(0, groundY - area.Position.Y - catSize));
                    g.HopY = -(int)(4 * u * (1 - u) * hopHeight);
                }
                return true;
            }
            remaining -= duration;
            writtenBefore += original;
        }
        if (activity == "scratch" && Dice.Chance(settings.Alive.Shake.AfterScratchChance)) PlanShake(t + 200);
        activity = null;
        if (activitySit)
        {
            // A side-view activity is over: he sits down (and turns back to the front) before he rests.
            activitySit = false;
            BeginSitDown(() =>
            {
                firstRest = false;
                SetRest(Now, 0);
            });
            return PlaySeq(t, ref g);
        }
        return false;
    }

    // ---------------------------------------------------------------- rest poses

    void RollRestTiming()
    {
        var o = settings.Rest;
        restTransA = Dice.RollMs(o.TransitionMs);
        restTransB = restTransA + Dice.RollMs(o.SettleMs);
        restCycle = Math.Max(1, Dice.RollMs(o.FidgetCycleMs));
        restFidgetA = Dice.RollMs(o.FidgetStartMs);
        restFidgetB = restFidgetA + Dice.RollMs(o.FidgetLengthMs);
    }

    /// <summary>Picks a new rest pose. fromSit: he has just sat down in front (after a walk or an activity), whatever the old rest pose was.</summary>
    void NewRestPose(long t, bool fromSit = false)
    {
        int pick;
        if (firstRest)
        {
            pick = 1;
            restBoredom.Remember("1", t);
        }
        else if (!int.TryParse(restBoredom.Pick(t, settings.Rest.PoseWeights, restPose.ToString()), out pick))
        {
            pick = restPose == 0 ? 1 : 0;
        }
        firstRest = false;
        pick = Math.Clamp(pick, 0, 3);
        if (pick == restPose) pick = (pick + 1) % 4;    // a pose never repeats immediately
        if (seqKind == SeqKind.None && !hidden)
        {
            // Between the front sit and the tucked loaf (rest pose 1) there are drawings; every other change cross-fades.
            if ((fromSit || restPose == 0) && pick == 1 && BeginRestTransition(false)) return;
            if (!fromSit && restPose == 1 && pick == 0 && BeginRestTransition(true)) return;
        }
        SetRest(t, pick);
    }

    bool BeginRestTransition(bool toSit)
    {
        NewSeq();
        if (!(toSit ? AddTransition("restLoaf", "sit") : AddTransition("sit", "restLoaf")))
        {
            seqSteps.Clear();
            return false;
        }
        int target = toSit ? 0 : 1;
        BeginSeq(SeqKind.RestChange, () =>
        {
            firstRest = false;
            SetRest(Now, target);
            if (target == 1) restHead = restTransB;   // the transition ended on the loaf's open-eyes frame
        });
        return true;
    }

    void SetRest(long t, int pose)
    {
        restPose = pose;
        curiousLook = false;
        restStart = t;
        restHead = 0;
        Rect2I area = WorkArea;
        restMirrored = restPose > 1 && groundX >= area.Position.X + area.Size.X * .5;
        RollRestTiming();
        ScheduleBlink(t, settings.Rest.FirstBlinkMs);
        nextIdle = t + Dice.RollMs(settings.Idle.RestChangeIntervalMs);
    }

    /// <summary>The curious look (rest pose 3), facing the way he currently faces.</summary>
    void StartCurious(long t)
    {
        activity = null;
        firstRest = false;
        SetRest(t, 3);
        restMirrored = facing < 0;
        curiousLook = Dice.Chance(settings.Poses.Look.CuriousChance);
    }

    // 0: upright sit (blinks). 1-3: resting poses (two transition frames, eyes open, eyes closed).
    void ShowRest(long t, ref Appearance g)
    {
        bool eyesClosed = t > nextBlink || t - pettedAt < eyesClosedMs || t < slowBlinkUntil;
        g.Fade = true;
        if (restPose == 0)
        {
            // While he follows the cursor or twitches, the body of look.png / twitch.png is shown and he does not blink (no closed-eyes frame).
            if (lookTracking)
            {
                g.Pose = "look";
                g.Step = lookFrame;
                return;
            }
            if (TwitchLook(t, ref g))
            {
                g.Fade = false;   // a twitch is quick; fading into it would hide it
                return;
            }
            g.Pose = eyesClosed ? "blink" : "sit";
            return;
        }
        if (restPose == 3 && curiousLook)
        {
            g.Pose = "look";
            g.Step = 7;
            g.Mirrored = restMirrored;
            return;
        }
        long age = t - restStart + restHead;
        int frame = age < restTransA ? 0 : age < restTransB ? 1 : eyesClosed ? 3 : 2;
        long cycle = age % Math.Max(1, restCycle);
        if (frame == 2 && restPose != 1 && cycle > restFidgetA && cycle < restFidgetB) frame = 1;
        g.Pose = "rest";
        g.Step = 4 * (restPose - 1) + frame;
        g.Mirrored = restMirrored;
    }

    // ---------------------------------------------------------------- walking

    static Gait ParseGait(string name) => name == "sniff" ? Gait.Sniff : name == "trot" ? Gait.Trot : Gait.Walk;

    RigStyle RollStyle()
    {
        var s = settings.Walk.RigStyle;
        return new RigStyle
        {
            TailLift = Dice.Roll(s.TailLift),
            TailSwing = Dice.Roll(s.TailSwing),
            HeadTilt = Dice.Roll(s.HeadTilt),
            StrideScale = Dice.Roll(s.StrideScale),
        };
    }

    /// <summary>Starts a walk. dir 0 = toward the middle of the area; length below 0 = rolled from the gait.</summary>
    void StartWalk(int dir = 0, double length = -1, WalkKind kind = WalkKind.Free)
    {
        if (pressed || snooze || hidden || Airborne) return;
        prints.Clear();
        Rect2I area = WalkArea;
        long t = Now;
        int previousFacing = facing;
        facing = dir != 0 ? dir : TowardCenter(area);
        if (kind == WalkKind.Aside)
        {
            gait = Gait.Walk;
        }
        else if (kind == WalkKind.Zoom)
        {
            gait = Gait.Trot;
        }
        else if (forcedGait != null)
        {
            gait = forcedGait.Value;   // test button
        }
        else
        {
            lastGait = brain.Decide("gait", settings.Walk.GaitWeights, gaitBoredom, t, lastGait);
            gait = ParseGait(lastGait);
        }
        if (kind != WalkKind.Zoom)
        {
            // The zoomies have their own event.
            brain.Event("walk");
            if (gait == Gait.Sniff) brain.Event("sniff");
            else if (gait == Gait.Trot) brain.Event("trot");
        }
        var gaitCfg = settings.Walk.ForGait(gait);
        walkSpeed = Dice.Roll(gaitCfg.Speed) * Dice.Roll(settings.Walk.SpeedMultiplier);
        if (kind == WalkKind.Zoom) walkSpeed *= Dice.Roll(settings.Liveliness.Rare.Zoomies.SpeedMultiplier);
        int margin = (int)(catSize * settings.Walk.EdgeMargin);
        double room = facing > 0 ? area.End.X - margin - groundX : groundX - area.Position.X - margin;
        double wanted = length >= 0 ? length : catSize * Dice.Roll(gaitCfg.Length);
        routeLength = Math.Max(0, Math.Min(wanted, room));
        walkKind = kind;
        underPending = false;
        pauseUntil = 0;
        var pause = settings.Walk.Pause;
        pauseAt = (kind == WalkKind.Free || kind == WalkKind.Under) && routeLength > catSize && brain.Chance("walkPause", pause.Chance)
            ? routeLength * Dice.Uniform(pause.AtRoute)
            : -1;
        walkStyle = RollStyle();
        lastWalkTick = NowExact;
        nextPrint = t;
        distance = 0;
        walkRatio = 0;
        strideDone = false;
        lastCycleId = "";
        walking = true;
        prints.BeginWalk(WorkArea, groundY, catSize);
        BeginWalkTransition(previousFacing);
    }

    void StopWalk()
    {
        if (!walking) return;
        if (seqKind == SeqKind.WalkStart || seqKind == SeqKind.PauseDown) StopSeq();
        walking = false;
        underPending = false;
        pauseUntil = 0;
        pauseAt = -1;
        walkKind = WalkKind.Free;
        Settle();
        PlanWalk();
    }

    void WalkStep(long t)
    {
        if (seqKind == SeqKind.WalkStart)
        {
            // Standing up or turning around first: he does not move yet.
            lastWalkTick = NowExact;
            return;
        }
        if (pauseUntil > 0)
        {
            // Pausing on the way: sitting (and blinking). Afterwards he may change his mind and walk back; he stands up first.
            lastWalkTick = NowExact;
            if (t < pauseUntil) return;
            pauseUntil = 0;
            int previousFacing = facing;
            if (walkKind == WalkKind.Free && Dice.Chance(settings.Walk.Pause.TurnBackChance)) TurnBack();
            BeginWalkTransition(previousFacing);
            return;
        }

        if (TurningFirst())
        {
            // First he turns around, then he goes.
            lastWalkTick = NowExact;
            return;
        }

        Rect2I area = WalkArea;
        double remaining = routeLength - distance;
        double ramp = Math.Min(1, Math.Min(distance, remaining) / (catSize * settings.Walk.Ramp));
        double ratio = Math.Sqrt(.08 + .92 * Math.Max(0, ramp));
        walkRatio = ratio;
        double stepDist = Math.Min(Math.Max(0, NowExact - lastWalkTick), 48) * catSize * .001 * walkSpeed * ratio;
        lastWalkTick = NowExact;
        int margin = (int)(catSize * settings.Walk.EdgeMargin);
        double room = facing > 0 ? area.End.X - margin - groundX : groundX - area.Position.X - margin;
        stepDist = Math.Max(0, Math.Min(stepDist, Math.Min(room, remaining)));
        distance += stepDist;
        groundX += facing * stepDist;
        MoveWindow();
        bool atEnd = room <= stepDist || distance >= routeLength - .001;
        if (atEnd && !strideDone && room > stepDist + .001)
        {
            // The route is walked: he finishes the stride he is in, so he stops where the cycle is close to standing.
            strideDone = true;
            DrawnCycle cycle = actor != null ? null : WalkCycle();   // the rig settles its feet by itself
            double extra = cycle == null ? 0 : cycle.DistanceToStand(distance, catSize);
            if (extra > .5 && room - stepDist > extra)
            {
                routeLength = distance + extra;
                atEnd = false;
            }
        }
        if (atEnd)
        {
            bool arrived = underPending, zoom = walkKind == WalkKind.Zoom, edge = walkKind == WalkKind.Edge;
            StopWalk();
            if (zoom) ZoomLegDone(t);
            else if (edge) ArrivedAtEdge(t);
            else if (arrived) ArrivedUnder(t);
            else RestAfterWalk();
            return;
        }
        if (pauseAt >= 0 && distance >= pauseAt)
        {
            pauseAt = -1;
            pauseUntil = t + Dice.RollMs(settings.Walk.Pause.DurationMs) + BeginPauseDown();
            lastWalkTick = NowExact;
        }
    }

    // He changes his mind and walks a new route the other way (only if there is room).
    void TurnBack()
    {
        Rect2I area = WalkArea;
        int dir = -facing;
        int margin = (int)(catSize * settings.Walk.EdgeMargin);
        double room = dir > 0 ? area.End.X - margin - groundX : groundX - area.Position.X - margin;
        var gaitCfg = settings.Walk.ForGait(gait);
        double length = Math.Min(catSize * Dice.Roll(gaitCfg.Length), room);
        if (length < catSize * 0.8) return;
        facing = dir;
        routeLength = length;
        distance = 0;
        pauseAt = -1;
        strideDone = false;
        walkSpeed = Dice.Roll(gaitCfg.Speed) * Dice.Roll(settings.Walk.SpeedMultiplier);
        lastWalkTick = NowExact;
    }

    void DropPrint(long t)
    {
        if (actor != null) return;   // the rig drops a print wherever it sets a foot down
        if (!walking || pauseUntil > 0 || seqKind == SeqKind.WalkStart || !leavePrints || t < nextPrint) return;
        long printMs = Dice.RollMs(settings.Walk.ForGait(gait).PrintMs);
        if (walkKind == WalkKind.Zoom) printMs = (long)Math.Round(printMs * settings.Liveliness.Rare.Zoomies.PrintFactor);
        nextPrint = t + Math.Max(20, printMs);
        int printSize = Math.Max(settings.PawPrints.MinSize, catSize / 10);
        var pos = new Vector2I(
            Ground.X - facing * catSize * 53 / 100 - printSize / 2,
            groundY - printSize - ((int)(distance / (catSize * .23)) % 2) * 4);
        prints.Add(pos, printSize, facing, t);
    }
}
