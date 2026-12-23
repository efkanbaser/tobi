using System;
using Godot;

namespace Tobi;

/// <summary>
/// Phase 7, transitions: Tobi no longer jumps from one state to the next.
/// States are named like the poses (sit, sleepCurl, sleepBelly, sleepLoaf, restLoaf); tobi.json "transitions" lists the frames between
/// two of them (the reverse direction plays them backwards) and they are played through the sequencer with eased timing.
/// Where no drawing exists the drawn frame cross-fades instead (Render in Main.Behavior.cs, TobiView.BeginFade).
/// Falling asleep, waking up and the sleepy pet are built from these (settings.json poses.sleepy, poses.transitionMs, petting.sleepyPetChance).
/// </summary>
public partial class Main
{
    /// <summary>The state name of the current sleeping style.</summary>
    string SleepState => sleepStyle == "curl" ? "sleepCurl" : sleepStyle == "belly" ? "sleepBelly" : sleepStyle == "loaf" ? "sleepLoaf" : "sleep";

    /// <summary>Adds the frames of the transition between two states to the sequence (reversed when it is stored the other way round). False if there is none.</summary>
    bool AddTransition(string from, string to)
    {
        TransitionDefinition def = content.FindTransition(from, to, out bool reversed);
        if (def == null) return false;
        // Front-view drawings: shown as drawn, never mirrored with the way he faces.
        AddFrameList(def.Pose, def.Frames, reversed, Dice.RollMs(settings.Poses.TransitionFor(def.Pose)), 1);
        return true;
    }

    // ---------------------------------------------------------------- falling asleep

    /// <summary>
    /// He has just fallen asleep (and the sleeping style is chosen). From the front sit: sometimes the sleepy yawn, then the wake-up frames
    /// backwards into the style. The classic sleeping pose, and any other starting pose, cross-fade instead.
    /// </summary>
    void BeginFallAsleep(long t)
    {
        if (sleepStyle == "classic" || restPose != 0 || hidden || seqKind != SeqKind.None) return;
        var c = settings.Poses.Sleepy;
        NewSeq();
        if (Dice.Chance(c.FallAsleepYawnChance)) AddFrames("sleepySit", 0, 3, Dice.RollMs(c.YawnMs), 1);
        AddTransition("sit", SleepState);
        if (seqSteps.Count == 0) return;
        BeginSeq(SeqKind.FallAsleep, null);
    }

    // ---------------------------------------------------------------- waking up

    /// <summary>
    /// He wakes up out of the sleeping style: the wake-up frames forward into the front sit, with some chance a sleepy blink or yawn,
    /// then done runs (the stretch, the pet...). The classic sleeping pose has no frames: it cross-fades into the sit.
    /// </summary>
    void BeginWakeUp(long t, Action done)
    {
        var c = settings.Poses.Sleepy;
        NewSeq();
        activity = null;
        if (sleepStyle != "classic") AddTransition(SleepState, "sit");
        if (Dice.Chance(c.WakeSleepyChance))
        {
            if (Dice.Chance(c.WakeYawnShare)) AddFrames("sleepySit", 0, 3, Dice.RollMs(c.YawnMs), 1);
            else AddFrameList("sleepySit", new[] { 0, 1, 0 }, false, Dice.RollMs(c.BlinkMs), 1);
        }
        if (seqSteps.Count == 0)
        {
            done?.Invoke();
            return;
        }
        BeginSeq(SeqKind.WakeUp, () =>
        {
            firstRest = false;
            SetRest(Now, 0);
            done?.Invoke();
        });
    }

    // ---------------------------------------------------------------- petting a sleeper

    /// <summary>The pet itself: a heart, the purr, eyes closed for a moment.</summary>
    void PetNow(long t)
    {
        brain.Event("pet");
        brain.Diary.Tell("pet");
        pettedAt = t;
        SchedulePetBlink(t);
        eyesClosedMs = Dice.RollMs(settings.Petting.EyesClosedMs);
        sounds.Purr();
    }

    /// <summary>A click on sleeping Tobi that he sleeps through: a quiet purr, an ear twitch (or the style's twitch) and a small heart. He stays asleep.</summary>
    void SleepyPet(long t)
    {
        brain.Event("pet");
        brain.LogEvent("Sleepy pet", "he stayed asleep");
        brain.Diary.Tell("sleepyPet");
        pettedAt = t;
        sounds.Purr(force: true, quietDb: settings.Sounds.SleepyPurrDb);
        nextTwitchAt = t;   // the sleeping twitch (the style's ear or paw frame) happens now
        lastKey = "";
    }

    /// <summary>A pet that woke him (or one too many): he wakes up gently, maybe stretches, and is petted when he is up (or has had enough).</summary>
    void WakeForPet(long t, bool enough)
    {
        Action after = enough ? () => BeginEnough(Now) : () => PetNow(Now);
        bool stretch = !enough && Dice.Chance(settings.Poses.Sleepy.StretchAfterPetChance);
        BeginWakeUp(t, stretch ? () => StartWakeStretch(Now, after) : after);
    }

    // ---------------------------------------------------------------- test buttons (Why window)

    /// <summary>Lies down to sleep now: from the sit he yawns (sometimes) and curls, rolls or tucks into a style (or cross-fades into the classic pose).</summary>
    void TestFallAsleep()
    {
        snooze = true;
        sounds.Silence();
        UpdateKeyboardWatch();
    }

    /// <summary>A short walk with the drawn walk cycle.</summary>
    bool TestWalk()
    {
        forcedGait = Gait.Walk;
        StartWalk(0, catSize * 3.5);
        forcedGait = null;
        return walking;
    }

    /// <summary>One leg of zoomies: the gallop.</summary>
    bool TestGallop(long t)
    {
        Rect2I area = WalkArea;
        int pad = (int)(catSize * settings.Walk.EdgeMargin);
        double roomRight = area.End.X - pad - groundX, roomLeft = groundX - area.Position.X - pad;
        if (Math.Max(roomRight, roomLeft) < catSize) return false;
        zoomDir = roomRight >= roomLeft ? 1 : -1;
        zoomLegsLeft = 1;
        zoomPhase = 1;
        StartWalk(zoomDir, Math.Min(Math.Max(roomRight, roomLeft), catSize * 5.0), WalkKind.Zoom);
        if (!walking)
        {
            zoomPhase = 0;
            return false;
        }
        lastInteraction = t;
        brain.Event("zoomies");
        brain.LogEvent("Gallop", "test button");
        return true;
    }
}
