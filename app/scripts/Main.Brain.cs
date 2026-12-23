using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// The brain's connection to the behavior: needs and mood (Brain.cs), saying "enough" when petted too much,
/// greeting you after a break, and the "Why did he do that?" window.
/// </summary>
public partial class Main
{
    Brain brain;
    WhyWindow whyWindow;
    bool brainAsleep;
    long prefsSaveAt;

    // Petting limit.
    readonly List<long> petTimes = new();
    double petLimitBase;
    long petWindowMs, enoughUntil, enoughWalkAt;
    int enoughMouseX;

    // Greeting after a break.
    long nextGreetCheck, nextGreetAllowed, greetUntil, greetPendingSince, greetNeededMs, quietSince;
    double lastIdleMs;
    bool greetPending, wasQuiet, quietWasDnd;
    string greetReason = "";

    void StartBrain()
    {
        brain = new Brain(settings.Brain, prefs);
        petLimitBase = Dice.Roll(settings.PetLimit.Limit);
        petWindowMs = Dice.RollMs(settings.PetLimit.WindowMs);
        greetNeededMs = Dice.RollMs(settings.Greeting.BreakMs);
    }

    void CreateWhy()
    {
        whyWindow = new WhyWindow { Source = brain, Provider = BuildPanelInfo, RefreshMs = settings.Brain.WhyRefreshMs };
        whyWindow.TestRequested += RunMomentTest;
        AddChild(whyWindow);
    }

    void OpenWhy() => whyWindow?.Open(DisplayServer.MouseGetPosition());

    /// <summary>Once per frame: needs, greeting, delayed prefs saving and the walk away after "enough".</summary>
    void BrainStep(long t)
    {
        brain.Tick(t, brainAsleep);
        CheckGreeting(t);
        if (prefsSaveAt > 0 && t >= prefsSaveAt)
        {
            prefsSaveAt = 0;
            SavePrefs();
        }
        if (enoughWalkAt > 0 && t >= enoughWalkAt)
        {
            enoughWalkAt = 0;
            if (Roams && !hidden && !quiet && !pressed && !Airborne && !snooze && !walking) StepAside(enoughMouseX, t);
        }
    }

    void OnPersonalityChanged(string id, double value)
    {
        value = Math.Max(0.0, Math.Min(1.0, value));
        if (id == "energetic") prefs.Energetic = value;
        else if (id == "brave") prefs.Brave = value;
        else if (id == "clingy") prefs.Clingy = value;
        else return;
        prefsSaveAt = Now + settings.Brain.PersonalitySaveMs;
    }

    /// <summary>The automatic sleep threshold: the rolled idle time shifted by energy and the daily rhythm.</summary>
    long SleepAfter => brain.SleepIdleMs(sleepAfterMs);

    /// <summary>Tells the brain whether he sleeps, and logs the moment he falls asleep by himself.</summary>
    void NoteSleep(bool sleeping, long t)
    {
        if (sleeping == brainAsleep) return;
        brainAsleep = sleeping;
        if (!sleeping && Alive && Dice.Chance(settings.Alive.Shake.AfterWakeChance)) PlanShake(t + 2500);
        if (sleeping)
        {
            ChooseSleepStyle(t);
            brain.Diary.Tell("sleepStyle." + sleepStyle, snooze ? "youAsked" : null);
            BeginFallAsleep(t);
        }
        else
        {
            brain.Diary.Tell("wake");
            NoteWake(t);
        }
        if (sleeping && !snooze)
            brain.LogEvent("Fell asleep", $"no interaction for {(t - lastInteraction) / 1000} s; threshold {SleepAfter / 1000} s (rolled {sleepAfterMs / 1000} s)");
    }

    // ---------------------------------------------------------------- enough petting

    /// <summary>Counts a pet in the sliding window. True when it is one too many.</summary>
    bool NotePet(long t)
    {
        var cfg = settings.PetLimit;
        petTimes.Add(t);
        petTimes.RemoveAll(p => t - p > petWindowMs);
        double limit = petLimitBase * (cfg.ClingyBase + cfg.ClingySpan * brain.Clingy)
            * (cfg.AttentionBase + cfg.AttentionSpan * brain.Need("attention"));
        if (petTimes.Count <= limit) return false;
        brain.Diary.Tell("enough");
        brain.LogEvent("Enough petting!", $"{petTimes.Count} pets in {petWindowMs / 1000} s; limit {limit:0.0} (rolled {petLimitBase:0.0} x clingy {brain.Clingy:0.00} x attention {brain.Need("attention"):0.00})");
        return true;
    }

    /// <summary>He swats once toward the cursor, complains, stops purring and ignores pets for a while; sometimes he walks away.</summary>
    void BeginEnough(long t)
    {
        var cfg = settings.PetLimit;
        petTimes.Clear();
        enoughUntil = t + Dice.RollMs(cfg.IgnoreMs);
        Vector2I mouse = DisplayServer.MouseGetPosition();
        long turnMs = FaceTo(mouse.X > groundX ? 1 : -1, t);
        swattedAt = t + turnMs;
        if (Alive)
        {
            if (CanReachSide(mouse.X)) BeginStrike(t + turnMs, 2 + Dice.Int(2), false);
            BeginAngry(t, "petted too much", false);
        }
        lastInteraction = t;
        RollGuards();
        sounds.EndPurr(cfg.PurrCutMs / 1000.0);
        sounds.Say("complaint", force: true);
        brain.SetNeed("attention", 0);
        if (Roams && brain.Chance("enoughWalkAway", cfg.WalkAwayChance))
        {
            enoughWalkAt = t + cfg.WalkAwayDelayMs;
            brain.Diary.Tell("walkedOff");
            enoughMouseX = mouse.X;
        }
        lastKey = "";
    }

    // ---------------------------------------------------------------- greeting after a break

    void QueueGreeting(long t, string reason)
    {
        greetPending = true;
        greetPendingSince = t;
        greetReason = reason;
    }

    /// <summary>Polls the system idle time. A break (no input, or a locked screen) of a few minutes ends: he greets you, unless he is out of sight; then he waits.</summary>
    void CheckGreeting(long t)
    {
        var cfg = settings.Greeting;
        if (t < nextGreetCheck) return;
        nextGreetCheck = t + Math.Max(100, cfg.CheckMs);

        // Quiet time that was not Do not disturb (a locked screen, a full-screen app) counts as a break when it ends.
        if (quiet && !wasQuiet)
        {
            quietSince = t;
            quietWasDnd = dndUntil > 0;
        }
        else if (!quiet && wasQuiet && !quietWasDnd && t - quietSince >= greetNeededMs)
        {
            QueueGreeting(t, $"quiet time or locked screen for {(t - quietSince) / 60000.0:0.0} min");
        }
        wasQuiet = quiet;

        double? idle = platform.SystemIdleSeconds();
        if (idle != null)
        {
            double ms = idle.Value * 1000.0;
            if (lastIdleMs >= greetNeededMs && ms < lastIdleMs) QueueGreeting(t, $"input resumed after {lastIdleMs / 60000.0:0.0} min without input");
            lastIdleMs = ms;
        }

        if (!greetPending) return;
        if (t - greetPendingSince > cfg.PendingMaxMs)
        {
            greetPending = false;
            return;
        }
        if (hidden || quiet || pressed || Airborne) return;
        if (t < nextGreetAllowed)
        {
            greetPending = false;
            brain.LogEvent("Greeting skipped", "greeted you a short while ago");
            return;
        }
        Greet(t);
    }

    void Greet(long t)
    {
        var cfg = settings.Greeting;
        greetPending = false;
        nextGreetAllowed = t + Dice.RollMs(cfg.CooldownMs);
        greetNeededMs = Dice.RollMs(cfg.BreakMs);
        bool wasAsleep = IsSleeping(t);
        if (wasAsleep)
        {
            EndDecision(true);
            watchUntil = 0;
            StopWalk();
            CancelPoses();
            activity = null;
        }
        Wake();
        facing = TowardCenter(WorkArea);
        if (wasAsleep) BeginWakeUp(t, () => StartWakeStretch(Now));
        pettedAt = t;   // the heart above his head
        sounds.Say("greeting", force: true);
        greetUntil = t + cfg.StatusMs;
        brain.Event("greet");
        brain.Diary.Tell("greeted");
        brain.LogEvent("Greeted you", greetReason + (wasAsleep ? "; woke up first" : ""));
        lastKey = "";
    }
}
