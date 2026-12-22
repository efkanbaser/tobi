using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// Phase 4, new poses: standing up and sitting down around walks, turning around, the big stretch after waking up,
/// sleeping styles, head tracking, hunting the cursor and the little twitches while he sits.
/// Sequences (a list of frames with jittered times) are played by a small sequencer; every interruption cuts them short at once.
/// All numbers are in settings.json (poses); choices go through the brain, so they appear in the Why log.
/// The images and their frames are described in content/tobi/tobi.json.
/// </summary>
public partial class Main
{
    // FallAsleep: lying down into a sleeping style (he counts as asleep). WakeUp: the wake row and the sleepy yawn. ActivityRise: standing up for a side-view activity.
    // RestChange: the front sit to the tucked loaf and back.
    enum SeqKind { None, WalkStart, PauseDown, SitDown, Stretch, HuntPrep, Test, FallAsleep, WakeUp, ActivityRise, RestChange }

    /// <summary>One frame of a sequence. Mirror: 0 = follows the way he faces, 1 = as drawn, 2 = mirrored.</summary>
    struct SeqStep
    {
        public string Pose;
        public int Step, Ms, Mirror;
    }

    static readonly string[] SleepStyles = { "curl", "belly", "loaf", "classic" };

    // The sequencer.
    readonly List<SeqStep> seqSteps = new();
    SeqKind seqKind;
    long seqStart, seqEnd;
    Action seqDone;
    bool stoodUp;              // he is standing (side view) or about to: the next walk needs no stand-up

    // Sleeping styles.
    Boredom sleepBoredom;
    string sleepStyle = "classic", forcedSleepStyle;
    int sleepTwitchFrame = -1, twitchFrameIndex = 2;
    long twitchFrameUntil;

    // Head tracking and the curious tilt.
    bool lookTracking, curiousLook;
    int lookFrame = 2;
    long lookNextChange, lookMovedAt, lookHoldMs;
    Vector2I lookMouse;

    // Twitches while sitting.
    readonly List<SeqStep> sitTwitch = new();
    long sitTwitchStart, nextSitTwitchAt;

    // Hunting. huntPhase: 1 = standing up, crouching, wiggling, getting ready (a sequence); 2 = the leap.
    int huntPhase;
    bool huntFake, huntStillArmed;
    int huntFakeX;
    long huntStillSince, huntNeedMs, nextHuntDecideAt, huntRiseEnd, huntAbortUntil, huntLeapStart, huntLeapMs;
    double huntFromX, huntToX, huntHeight;
    Vector2I huntMouse, huntStillMouse;

    void StartPoses(long t)
    {
        var c = settings.Poses;
        sleepBoredom = new Boredom(settings.Boredom);
        nextSitTwitchAt = t + Dice.RollMs(c.Twitch.IntervalMs);
        nextHuntDecideAt = t + Dice.RollMs(c.Hunt.DecideGapMs);
        lookFrame = c.Look.NeutralFrame;
        lookMouse = DisplayServer.MouseGetPosition();
        huntStillMouse = lookMouse;
    }

    /// <summary>Once per frame, after the walk and the moments: sequences, hunting, head tracking and twitches.</summary>
    void StepPoses(long t, bool sleeping, Vector2I mouse)
    {
        StepSeq(t);
        StepHunt(t, mouse);
        StepHuntTrigger(t, sleeping, mouse);
        StepLook(t, sleeping, mouse);
        StepSitTwitch(t, sleeping);
        if (activity == null) activitySit = false;
        if (!walking && seqKind == SeqKind.None && huntPhase == 0 && !activitySit) stoodUp = false;
    }

    // ---------------------------------------------------------------- the sequencer

    long SeqTotal()
    {
        long sum = 0;
        foreach (SeqStep s in seqSteps) sum += s.Ms;
        return sum;
    }

    /// <summary>Forgets the current sequence (without its follow-up) and gets ready for a new one.</summary>
    void NewSeq() => StopSeq();

    void StopSeq()
    {
        if (seqKind == SeqKind.HuntPrep) huntPhase = 0;
        seqKind = SeqKind.None;
        seqDone = null;
        seqSteps.Clear();
    }

    /// <summary>Typing and other input cut every sequence short except the big stretch.</summary>
    void StopSeqForInput()
    {
        if (seqKind != SeqKind.None && seqKind != SeqKind.Stretch && seqKind != SeqKind.WakeUp) StopSeq();
    }

    /// <summary>Stops a sequence and a hunt (something else took over).</summary>
    void CancelPoses()
    {
        StopSeq();
        huntPhase = 0;
    }

    void BeginSeq(SeqKind kind, Action done)
    {
        seqKind = kind;
        seqDone = done;
        seqStart = Now;
        seqEnd = seqStart + SeqTotal();
        lastKey = "";
    }

    void StepSeq(long t)
    {
        if (seqKind == SeqKind.None || t < seqEnd) return;
        Action done = seqDone;
        StopSeq();
        done?.Invoke();
    }

    /// <summary>Adds the frames first..last (either direction) spread over totalMs; every frame gets the frame-time jitter.</summary>
    void AddFrames(string pose, int first, int last, long totalMs, int mirror = 0)
    {
        int count = Math.Abs(last - first) + 1, dir = last >= first ? 1 : -1;
        var list = new int[count];
        for (int i = 0; i < count; i++) list[i] = first + i * dir;
        AddFrameList(pose, list, false, totalMs, mirror);
    }

    /// <summary>Adds the listed frames (backwards if reversed) spread over totalMs, eased and jittered like AddFrames.</summary>
    void AddFrameList(string pose, int[] list, bool reversed, long totalMs, int mirror = 0)
    {
        int count = list.Length;
        double total = Math.Max(count * 20L, totalMs);
        // Ease in and out: the first and last frames last longer than the middle ones, so a move starts and ends
        // softly instead of ticking through evenly spaced frames (which looked robotic). poses.ease = 0 is even.
        double ease = Math.Max(0, settings.Poses.Ease);
        var weights = new double[count];
        double sum = 0;
        for (int i = 0; i < count; i++)
        {
            double edge = count == 1 ? 0 : Math.Abs(2.0 * i / (count - 1) - 1.0);
            weights[i] = 1.0 + ease * edge * edge;
            sum += weights[i];
        }
        for (int i = 0; i < count; i++)
        {
            int ms = (int)Math.Max(20, Math.Round(total * weights[i] / sum * Dice.Roll(settings.FrameJitter)));
            seqSteps.Add(new SeqStep { Pose = pose, Step = list[reversed ? count - 1 - i : i], Ms = ms, Mirror = mirror });
        }
    }

    void AddHold(string pose, int step, long ms, int mirror = 0)
    {
        seqSteps.Add(new SeqStep { Pose = pose, Step = step, Ms = (int)Math.Max(20, ms), Mirror = mirror });
    }

    /// <summary>From the front-facing sit to standing, side view.</summary>
    void AddRise(int mirror = 0)
    {
        if (FullRig)
        {
            // He sits side-on already.
            AddFrames("standUp", 0, 7, Dice.RollMs(settings.Poses.StandUpMs), mirror);
            return;
        }
        AddFrames("turnSide", 0, 3, Dice.RollMs(settings.Poses.TurnSideMs), mirror);
        AddHold("turnSide", 3, Dice.RollMs(settings.Poses.SettleMs), mirror);   // a short pause between turning and rising
        AddFrames("standUp", 0, 7, Dice.RollMs(settings.Poses.StandUpMs), mirror);
        AddHold("standUp", 7, Dice.RollMs(settings.Poses.SettleMs), mirror);    // standing still a moment before the first step
    }

    /// <summary>From standing, side view, to the front-facing sit.</summary>
    void AddSit(int mirror = 0)
    {
        if (FullRig)
        {
            if (OnFeet) AddHold("rigStand", 0, settings.Rig.SettleMs, mirror);
            AddFrames("standUp", 7, 0, Dice.RollMs(settings.Poses.StandUpMs), mirror);
            return;
        }
        if (OnFeet) AddHold("rigStand", 0, settings.Rig.SettleMs, mirror);   // the rig settles its paws first
        // The standing drawing holds still while the rig fades out over it; only then he starts to sit down.
        if (seqSteps.Count > 0 && seqSteps[^1].Pose.StartsWith("rig")) AddHold("standUp", 7, settings.Rig.HandoffMs, mirror);
        AddFrames("standUp", 7, 0, Dice.RollMs(settings.Poses.StandUpMs), mirror);
        AddHold("turnSide", 3, Dice.RollMs(settings.Poses.SettleMs), mirror);
        AddFrames("turnSide", 3, 0, Dice.RollMs(settings.Poses.TurnSideMs), mirror);
    }

    /// <summary>The turn sheet faces right in frame 0 and left in frame 5; left to right plays it mirrored.</summary>
    void AddTurnAround(int fromFacing, int toFacing)
    {
        if (actor != null)
        {
            // The rig turns by itself when the direction changes.
            if (!OnFeet) AddHold("rigStand", 0, settings.Rig.HandoffMs, Mirror(fromFacing));
            AddHold("rigStand", 0, settings.Rig.FlipMs, Mirror(toFacing));
            return;
        }
        AddFrames("turnAround", 0, 5, Dice.RollMs(settings.Poses.TurnAroundMs), fromFacing > toFacing ? 1 : 2);
    }

    static int Mirror(int direction) => direction < 0 ? 2 : 1;

    bool PlaySeq(long t, ref Appearance g)
    {
        if (seqKind == SeqKind.None || seqSteps.Count == 0) return false;
        long e = t - seqStart;
        SeqStep use = seqSteps[seqSteps.Count - 1];
        int index = 0;
        foreach (SeqStep s in seqSteps)
        {
            if (e < s.Ms)
            {
                use = s;
                break;
            }
            e -= s.Ms;
            index++;
        }
        g.Pose = use.Pose;
        g.Step = use.Step;
        g.Mirrored = use.Mirror == 0 ? facing < 0 : use.Mirror == 2;
        g.Fade = index == 0;   // the first frame of a sequence cross-fades from what was drawn before; the rest are the sequence
        if (use.Pose == "rigStand")
        {
            g.Side = SidePose.Stand;
        }
        else if (use.Pose == "rigLand")
        {
            g.Side = SidePose.Land;
            g.U = Mathf.Clamp(e / (float)Math.Max(1, use.Ms), 0f, 1f);
        }
        return true;
    }

    // ---------------------------------------------------------------- around walks

    /// <summary>A walk has just started: stand up first, or turn around in place if he already stands and now goes the other way.</summary>
    void BeginWalkTransition(int previousFacing)
    {
        if (seqKind == SeqKind.WalkStart)
        {
            stoodUp = true;
            return;
        }
        if (!stoodUp)
        {
            stoodUp = true;
            NewSeq();
            AddRise();
            if (actor != null) AddHold("rigStand", 0, settings.Rig.HandoffMs);   // the standing sprite fades into the rig
            BeginSeq(SeqKind.WalkStart, null);
        }
        else if (previousFacing != facing)
        {
            NewSeq();
            AddTurnAround(previousFacing, facing);
            BeginSeq(SeqKind.WalkStart, null);
        }
    }

    /// <summary>He sits down in the middle of a walk (a pause). Returns how long that takes.</summary>
    long BeginPauseDown()
    {
        NewSeq();
        AddSit();
        stoodUp = false;
        BeginSeq(SeqKind.PauseDown, null);
        return seqEnd - seqStart;
    }

    /// <summary>Standing to the front-facing sit, then the follow-up.</summary>
    void BeginSitDown(Action done)
    {
        NewSeq();
        AddSit();
        stoodUp = false;
        BeginSeq(SeqKind.SitDown, done);
    }

    /// <summary>A walk has ended: he sits down and then picks a rest pose.</summary>
    void RestAfterWalk() => BeginSitDown(() => NewRestPose(Now, true));

    // ---------------------------------------------------------------- waking up: the big stretch

    /// <summary>After waking up: the big stretch (or the small one). With done, it is always the big stretch (a sequence) and done runs when he sits again.</summary>
    void StartWakeStretch(long t, Action done = null)
    {
        if (done != null || brain.Chance("bigStretch", settings.Poses.BigStretch.WakeChance)) BeginBigStretch(done);
        else StartActivity("stretch", t);
    }

    /// <summary>The big stretch is drawn from the side: he turns and stands up first, and sits down again at the end.</summary>
    void BeginBigStretch(Action done = null)
    {
        var c = settings.Poses.BigStretch;
        NewSeq();
        activity = null;
        if (!stoodUp) AddRise();
        AddFrames("bigStretch", 0, 3, Dice.RollMs(c.ReachMs));
        AddHold("bigStretch", 3, Dice.RollMs(c.HoldMs));
        AddFrames("bigStretch", 4, 5, Dice.RollMs(c.ReturnMs));
        AddFrames("bigStretch", 6, 9, Dice.RollMs(c.BackLegMs));
        AddSit();
        stoodUp = false;
        BeginSeq(SeqKind.Stretch, () =>
        {
            firstRest = false;
            SetRest(Now, 0);
            done?.Invoke();
        });
        brain.Event("stretch");
    }

    /// <summary>He woke up by himself because a key was pressed: he stretches first.</summary>
    void NoteWake(long t)
    {
        if (snooze || pressed || activity != null || seqKind != SeqKind.None || t - typedAt > 700) return;
        facing = TowardCenter(WorkArea);
        BeginWakeUp(t, () => StartWakeStretch(Now));
    }

    // ---------------------------------------------------------------- sleeping styles

    /// <summary>Rolled every time he falls asleep (weights from settings, shifted by the brain, written to the Why log).</summary>
    void ChooseSleepStyle(long t)
    {
        if (forcedSleepStyle != null)
        {
            sleepStyle = forcedSleepStyle;
            forcedSleepStyle = null;
            brain.LogEvent("Sleep style: " + sleepStyle, "test button");
            return;
        }
        sleepStyle = brain.Decide("sleepStyle", settings.Poses.Sleep.Weights, sleepBoredom, t) ?? "classic";
        if (Array.IndexOf(SleepStyles, sleepStyle) < 0) sleepStyle = "classic";
    }

    void SleepLook(ref Appearance g)
    {
        g.Pose = sleepStyle == "curl" ? "sleepCurl" : sleepStyle == "belly" ? "sleepBelly" : sleepStyle == "loaf" ? "sleepLoaf" : "sleep";
    }

    static bool IsSleepPose(string pose) => pose == "sleep" || pose == "sleepCurl" || pose == "sleepBelly" || pose == "sleepLoaf";

    // ---------------------------------------------------------------- sitting: head tracking and twitches

    /// <summary>Sitting upright, front-facing, doing nothing else.</summary>
    bool SitIdle(long t, bool sleeping) =>
        !sleeping && !hidden && !quiet && !pressed && !walking && activity == null && seqKind == SeqKind.None && !Deciding(t)
        && !Airborne && !crouching && restPose == 0 && t >= slowBlinkUntil && t - typedAt >= typingHoldMs
        && t - swattedAt >= settings.MouseSwat.DurationMs && t - pettedAt >= eyesClosedMs;

    void StepLook(long t, bool sleeping, Vector2I mouse)
    {
        var c = settings.Poses.Look;
        bool moved = Gap(mouse, lookMouse) > c.StillPx;
        if (moved)
        {
            lookMouse = mouse;
            lookMovedAt = t;
        }
        if (!SitIdle(t, sleeping) || sitTwitch.Count > 0)
        {
            lookTracking = false;
            return;
        }
        double size = catSize;
        double dx = mouse.X - groundX, dy = groundY - c.HeadHeight * size - mouse.Y;
        bool near = Math.Sqrt(dx * dx + dy * dy) <= c.Radius * size;
        if (!lookTracking)
        {
            if (!moved || !near) return;
            lookTracking = true;
            lookFrame = c.NeutralFrame;
            lookNextChange = t + Dice.RollMs(c.ChangeMs);
            lookHoldMs = Dice.RollMs(c.MovedMs);
        }
        bool following = near && t - lookMovedAt <= lookHoldMs;
        int want = following ? LookDirection(dx, dy) : c.NeutralFrame;
        if (want == lookFrame)
        {
            // Back at the neutral frame and the cursor is no longer interesting: the old sit pose returns.
            if (!following) lookTracking = false;
            return;
        }
        if (t < lookNextChange) return;
        lookFrame = NextLookStep(lookFrame, want);
        lookNextChange = t + Dice.RollMs(c.ChangeMs);
    }

    /// <summary>The frame of look.png for the cursor direction: 0-4 = far left to far right, 5 = up, 6 = down. The current frame keeps its area a little larger.</summary>
    int LookDirection(double dx, double dy)
    {
        var c = settings.Poses.Look;
        double s = catSize, h = c.Hysteresis * s;
        bool vertical = lookFrame == 5 || lookFrame == 6;
        double band = c.VerticalBand * s + (vertical ? -h : h);
        double ax = Math.Abs(dx), ay = Math.Abs(dy);
        if (ay > band && ay > ax) return dy > 0 ? 5 : 6;
        double center = c.CenterBand * s, far = c.FarBand * s;
        if (lookFrame == 2) center += h;
        else if (lookFrame == 1 || lookFrame == 3) { center -= h; far += h; }
        else if (lookFrame == 0 || lookFrame == 4) far -= h;
        if (ax <= center) return 2;
        if (ax <= far) return dx < 0 ? 1 : 3;
        return dx < 0 ? 0 : 4;
    }

    /// <summary>One frame toward the wanted one: sideways frames move along the row, up and down go through the middle.</summary>
    static int NextLookStep(int current, int target)
    {
        if (current == target) return current;
        bool currentSideways = current <= 4, targetSideways = target <= 4;
        if (currentSideways && targetSideways) return current + Math.Sign(target - current);
        if (currentSideways) return current == 2 ? target : current + Math.Sign(2 - current);
        return 2;
    }

    void StepSitTwitch(long t, bool sleeping)
    {
        var c = settings.Poses.Twitch;
        if (sitTwitch.Count > 0)
        {
            if (!SitIdle(t, sleeping))
            {
                sitTwitch.Clear();
                nextSitTwitchAt = t + Dice.RollMs(c.IntervalMs);
            }
            else if (t - sitTwitchStart >= TwitchTotal())
            {
                sitTwitch.Clear();
                nextSitTwitchAt = t + Dice.RollMs(c.IntervalMs);
            }
            return;
        }
        if (t < nextSitTwitchAt) return;
        if (lookTracking || !SitIdle(t, sleeping))
        {
            nextSitTwitchAt = t + 1000;
            return;
        }
        string pick = PickWeighted(c.Weights);
        sitTwitchStart = t;
        if (pick == "tail")
        {
            for (int f = 4; f <= 7; f++) AddTwitchStep(f, Dice.RollMs(c.TailFrameMs));
        }
        else
        {
            int first = pick == "earRight" ? 2 : 0;
            AddTwitchStep(first, Dice.RollMs(c.EarFrameMs));
            AddTwitchStep(first + 1, Dice.RollMs(c.EarFrameMs));
        }
    }

    void AddTwitchStep(int frame, long ms)
    {
        sitTwitch.Add(new SeqStep { Pose = "twitch", Step = frame, Ms = (int)Math.Max(40, ms) });
    }

    long TwitchTotal()
    {
        long sum = 0;
        foreach (SeqStep s in sitTwitch) sum += s.Ms;
        return sum;
    }

    bool TwitchLook(long t, ref Appearance g)
    {
        if (sitTwitch.Count == 0) return false;
        long e = t - sitTwitchStart;
        foreach (SeqStep s in sitTwitch)
        {
            if (e < s.Ms)
            {
                g.Pose = s.Pose;
                g.Step = s.Step;
                return true;
            }
            e -= s.Ms;
        }
        return false;
    }

    static string PickWeighted(IReadOnlyDictionary<string, double> weights)
    {
        var keys = new List<string>();
        var values = new List<double>();
        foreach (var pair in weights)
        {
            keys.Add(pair.Key);
            values.Add(pair.Value);
        }
        return keys.Count == 0 ? null : keys[Dice.Pick(values)];
    }

    // ---------------------------------------------------------------- hunting the cursor

    bool OverOwnWindow(Vector2I m) =>
        (panel != null && panel.Visible && new Rect2I(panel.Position, panel.Size).HasPoint(m))
        || (whyWindow != null && whyWindow.Visible && new Rect2I(whyWindow.Position, whyWindow.Size).HasPoint(m));

    /// <summary>The cursor rests on his ground level, a few sizes to the side: the mouse decision may pick "hunt" (or ignore it).</summary>
    void StepHuntTrigger(long t, bool sleeping, Vector2I mouse)
    {
        var c = settings.Poses.Hunt;
        double size = catSize, ax = Math.Abs(mouse.X - groundX);
        bool inBand = ax >= c.MinDistance * size && ax <= c.MaxDistance * size
            && mouse.Y <= groundY + c.BelowFeet * size && mouse.Y >= groundY - c.AboveFeet * size;
        if (!inBand || Gap(mouse, huntStillMouse) > c.StillPx)
        {
            huntStillMouse = mouse;
            huntStillSince = t;
            huntStillArmed = inBand;
            huntNeedMs = Dice.RollMs(c.RestMs);
            return;
        }
        if (!huntStillArmed || t - huntStillSince < huntNeedMs) return;
        huntStillArmed = false;    // one decision per rest of the cursor
        if (t < nextHuntDecideAt || !roam || !RareIdle(t, sleeping) || OverOwnWindow(mouse)) return;
        nextHuntDecideAt = t + Dice.RollMs(c.DecideGapMs);
        var weights = new Dictionary<string, double>();
        foreach (var pair in settings.MouseSwat.Weights)
        {
            if (pair.Key == "hunt" || pair.Key == "ignore") weights[pair.Key] = pair.Value;
        }
        string pick = brain.Decide("mouse", weights, mouseBoredom, t);
        if (pick == "hunt") StartHunt(t, mouse.X, false, $"the cursor rested {(t - huntStillSince) / 1000.0:0.0} s, {ax / size:0.0} sizes away");
    }

    /// <summary>The distance he can leap toward targetX: up to stopShort sizes before it, and not out of the walk area.</summary>
    double LeapTravel(int dir, int targetX)
    {
        Rect2I area = WalkArea;
        int pad = (int)(catSize * settings.Walk.EdgeMargin);
        double room = dir > 0 ? area.End.X - pad - groundX : groundX - area.Position.X - pad;
        return Math.Min(Math.Abs(targetX - groundX) - settings.Poses.Hunt.StopShort * catSize, room);
    }

    bool StartHunt(long t, int cursorX, bool fake, string reason)
    {
        var c = settings.Poses.Hunt;
        int dir = cursorX > groundX ? 1 : -1;
        if (LeapTravel(dir, cursorX) < catSize * 0.4) return false;
        facing = dir;
        huntFake = fake;
        huntFakeX = cursorX;
        huntMouse = DisplayServer.MouseGetPosition();
        lastInteraction = t;

        NewSeq();
        activity = null;
        if (!stoodUp) AddRise();
        huntRiseEnd = SeqTotal();
        AddFrames("hunt", 0, 3, Dice.RollMs(c.CrouchMs));
        long wiggleMs = Dice.RollMs(c.WiggleMs), wiggled = 0;
        for (int i = 0; wiggled < wiggleMs; i++)
        {
            int ms = (int)Math.Max(30, Dice.RollMs(c.WiggleFrameMs));
            seqSteps.Add(new SeqStep { Pose = "hunt", Step = 4 + i % 4, Ms = ms });
            wiggled += ms;
        }
        huntAbortUntil = SeqTotal();
        AddFrames("hunt", 8, 11, Dice.RollMs(c.ReadyMs));
        BeginSeq(SeqKind.HuntPrep, () => BeginLeap(Now));
        huntRiseEnd += seqStart;
        huntAbortUntil += seqStart;
        huntPhase = 1;
        stoodUp = true;
        brain.LogEvent("Hunt", reason);
        return true;
    }

    void StepHunt(long t, Vector2I mouse)
    {
        if (huntPhase == 1 && seqKind == SeqKind.HuntPrep)
        {
            if (huntFake || t >= huntAbortUntil) return;
            if (Gap(mouse, huntMouse) <= settings.Poses.Hunt.DriftSize * catSize) return;
            brain.LogEvent("Gave up hunting", "the cursor moved away");
            if (t < huntRiseEnd)
            {
                StopSeq();
                stoodUp = false;
                NewRestPose(t);
            }
            else
            {
                BeginSitDown(() => NewRestPose(Now, true));
            }
        }
        else if (huntPhase == 2)
        {
            double u = Math.Min(1.0, (t - huntLeapStart) / (double)Math.Max(1, huntLeapMs));
            groundX = huntFromX + (huntToX - huntFromX) * Smooth(u);
            MoveWindow();
            if (u >= 1.0) EndLeap(t);
        }
    }

    /// <summary>Ready: the leap toward the cursor (or the imaginary one), with the pounce frames.</summary>
    void BeginLeap(long t)
    {
        var c = settings.Poses.Hunt;
        int cursorX = huntFake ? huntFakeX : DisplayServer.MouseGetPosition().X;
        double travel = LeapTravel(facing, cursorX);
        if (travel < catSize * 0.2)
        {
            BeginSitDown(() => NewRestPose(Now, true));
            return;
        }
        Rect2I area = WorkArea;
        huntFromX = groundX;
        huntToX = groundX + facing * travel;
        huntLeapMs = Math.Max(120, Dice.RollMs(c.LeapMs) + (long)Math.Round(travel / catSize * Dice.Roll(c.LeapMsPerSize)));
        huntHeight = Math.Min(catSize * c.LeapHeight, Math.Max(0, groundY - area.Position.Y - catSize));
        huntLeapStart = t;
        huntPhase = 2;
        lastInteraction = t;
        brain.Event("hunt");
        lastKey = "";
    }

    void EndLeap(long t)
    {
        huntPhase = 0;
        Settle();
        BeginLandingSquash(t);
        lastInteraction = t;
        NewSeq();
        AddHold("pounce", 3, Dice.RollMs(settings.Poses.Hunt.LandHoldMs));
        AddSit();
        stoodUp = false;
        BeginSeq(SeqKind.SitDown, () => NewRestPose(Now, true));
    }

    /// <summary>The pose of the leap (called by MomentLook).</summary>
    bool LeapLook(long t, ref Appearance g)
    {
        if (huntPhase != 2) return false;
        var c = settings.Poses.Hunt;
        double u = Math.Min(1.0, (t - huntLeapStart) / (double)Math.Max(1, huntLeapMs));
        g.Pose = "pounce";
        g.Step = u < c.LeapCoilShare ? 1 : u < c.LeapLandShare ? 2 : 3;
        g.Mirrored = facing < 0;
        g.HopY = -(int)(4 * u * (1 - u) * huntHeight);
        return true;
    }

    // ---------------------------------------------------------------- test buttons (Why window)

    /// <summary>Stand up, (turn around,) sit down again, right now.</summary>
    void TestStand(bool turn)
    {
        int was = facing, m = Mirror(was);
        NewSeq();
        activity = null;
        AddRise(m);
        AddHold("standUp", 7, 250, m);
        int now = was;
        if (turn)
        {
            now = -was;
            AddTurnAround(was, now);
            if (actor == null) AddHold("turnAround", 5, 250, was > now ? 1 : 2);
            facing = now;
        }
        AddSit(Mirror(now));
        stoodUp = true;
        BeginSeq(SeqKind.Test, () =>
        {
            firstRest = false;
            SetRest(Now, 0);
        });
    }

    /// <summary>Goes to sleep in the next sleeping style (or changes the style while he sleeps).</summary>
    void TestSleepStyle(string title)
    {
        string next = SleepStyles[(Array.IndexOf(SleepStyles, sleepStyle) + 1) % SleepStyles.Length];
        if (brainAsleep)
        {
            sleepStyle = next;
            brain.LogEvent(title, "sleep style: " + next);
        }
        else
        {
            forcedSleepStyle = next;
        }
        snooze = true;
        sounds.Silence();
        UpdateKeyboardWatch();
    }

    /// <summary>Hunts the cursor if it is a valid target, otherwise an imaginary mouse a few sizes away toward the middle of the screen.</summary>
    bool TestHunt(long t)
    {
        var c = settings.Poses.Hunt;
        Vector2I mouse = DisplayServer.MouseGetPosition();
        double ax = Math.Abs(mouse.X - groundX);
        if (ax >= c.MinDistance * catSize && ax <= c.MaxDistance * catSize && !OverOwnWindow(mouse))
            return StartHunt(t, mouse.X, false, "test button, at the cursor");
        int x = (int)Math.Round(groundX + TowardCenter(WalkArea) * c.TestDistance * catSize);
        return StartHunt(t, x, true, "test button, at an imaginary mouse (the cursor is not 1.5-5 sizes to his side)");
    }
}
