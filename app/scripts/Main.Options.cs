using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// Everything you can choose in the control panel (Phase 8): what each option does, how it is saved and what the panel shows.
/// An option has an id and a whole number: 0 or 1 for a switch, the place in the list for a choice, 0-100 for a volume, minutes for a time.
/// </summary>
public partial class Main
{
    int lively = 1;                 // calm, normal, lively
    int walkOften = 1;              // seldom, normal, often
    int jumpOften = 1;              // never onto windows, sometimes, often
    // climbs (Main.Climb.cs): he climbs up walls
    bool soloTyping = true;         // he also types by himself
    bool cursorGames = true;        // he watches and hunts the cursor
    bool mayBeCarried = true;       // the mouse can pick him up
    bool stays = false;             // he keeps his place: no walks, no jumps, no carrying
    bool petByHolding = false;      // a click does nothing, holding the button pets him
    bool quietHours = false;
    int quietFrom, quietTo;         // minutes of the day
    int dndChoice;                  // 0 off, otherwise the place in options.dndMinutes + 1
    bool openAtStart = true, showWhy = true;
    int meowVolume, purrVolume;
    long pettedByHoldingAt;

    /// <summary>He walks, jumps and has his wild moments: roaming is on and he was not told to stay.</summary>
    bool Roams => roam && !stays;

    void LoadOptions()
    {
        var o = settings.Options;
        lively = ClampInt(prefs.Lively ?? 1, 0, 2);
        walkOften = ClampInt(prefs.Walks ?? 1, 0, 2);
        jumpOften = ClampInt(prefs.WindowJumps ?? 1, 0, 2);
        climbs = prefs.Climbs ?? true;
        soloTyping = prefs.SoloTyping ?? true;
        cursorGames = prefs.CursorGames ?? true;
        mayBeCarried = prefs.Carry ?? true;
        stays = prefs.Stay ?? false;
        petByHolding = prefs.PetByHolding ?? false;
        quietHours = prefs.QuietHours ?? false;
        quietFrom = ClampInt(prefs.QuietFrom ?? o.QuietFrom, 0, 1439);
        quietTo = ClampInt(prefs.QuietTo ?? o.QuietTo, 0, 1439);
        openAtStart = prefs.OpenAtStart ?? true;
        showWhy = prefs.ShowWhy ?? true;
        meowVolume = ClampInt(prefs.MeowVolume ?? o.VolumeNormal, 0, 100);
        purrVolume = ClampInt(prefs.PurrVolume ?? o.VolumeNormal, 0, 100);
    }

    void StoreOptions()
    {
        prefs.Lively = lively;
        prefs.Walks = walkOften;
        prefs.WindowJumps = jumpOften;
        prefs.Climbs = climbs;
        prefs.SoloTyping = soloTyping;
        prefs.CursorGames = cursorGames;
        prefs.Carry = mayBeCarried;
        prefs.Stay = stays;
        prefs.PetByHolding = petByHolding;
        prefs.QuietHours = quietHours;
        prefs.QuietFrom = quietFrom;
        prefs.QuietTo = quietTo;
        prefs.OpenAtStart = openAtStart;
        prefs.ShowWhy = showWhy;
        prefs.MeowVolume = meowVolume;
        prefs.PurrVolume = purrVolume;
    }

    void ApplyVolumes()
    {
        sounds.VoiceGainDb = GainDb(meowVolume);
        sounds.PurrGainDb = GainDb(purrVolume);
    }

    // The normal volume changes nothing; 0 is silent.
    float GainDb(int volume) => volume <= 0 ? -80f : 20f * (float)Math.Log10(volume / (double)Math.Max(1, settings.Options.VolumeNormal));

    // ---------------------------------------------------------------- how often

    static double At(double[] factors, int index) => factors != null && index >= 0 && index < factors.Length ? Math.Max(0.05, factors[index]) : 1.0;

    /// <summary>A pause until the next thing he does by himself, for how lively he should be.</summary>
    long Paced(long ms) => (long)(ms * At(settings.Options.LivelyPause, lively));

    /// <summary>A pause until the next walk.</summary>
    long PacedWalk(long ms) => (long)(Paced(ms) * At(settings.Options.WalkPause, walkOften));

    IReadOnlyDictionary<string, double> IdleWeights()
    {
        var weights = settings.Idle.Weights;
        if (soloTyping || !weights.ContainsKey("type")) return weights;
        var without = new Dictionary<string, double>(weights);
        without.Remove("type");
        return without;
    }

    IReadOnlyDictionary<string, double> WindowWeights()
    {
        var weights = settings.WindowDecisions.Weights;
        bool often = jumpOften == 2, wall = CanClimbWindow(decWindow);
        if (!often && wall) return weights;
        var now = new Dictionary<string, double>(weights);
        if (often && now.TryGetValue("jump", out double jump)) now["jump"] = jump * settings.Options.OftenJump;
        if (!wall) now.Remove("climb");
        return now;
    }

    // ---------------------------------------------------------------- quiet hours

    bool InQuietHours()
    {
        if (!quietHours || quietFrom == quietTo) return false;
        int now = DateTime.Now.Hour * 60 + DateTime.Now.Minute;
        return quietFrom < quietTo ? now >= quietFrom && now < quietTo : now >= quietFrom || now < quietTo;
    }

    internal static string Clock(int minutes) => $"{minutes / 60 % 24:00}:{minutes % 60:00}";

    void SetDoNotDisturb(int choice)
    {
        int[] minutes = settings.Options.DndMinutes;
        dndChoice = ClampInt(choice, 0, minutes.Length);
        dndUntil = dndChoice == 0 ? 0 : Now + minutes[dndChoice - 1] * 60000L;
        CheckQuiet(Now, true);
    }

    // ---------------------------------------------------------------- petting by holding

    /// <summary>Once per frame while the button is down on him: he is petted for as long as you hold it.</summary>
    void PetWhileHeld()
    {
        if (!petByHolding || dragged || tidy != null || demoHand != null) return;
        long t = Now;
        if (t - pressedAt < settings.Options.HoldMs || t - pettedByHoldingAt < settings.Options.HoldAgainMs) return;
        pettedByHoldingAt = t;
        React("pet");
    }

    // ---------------------------------------------------------------- the panel

    /// <summary>The panel changed an option.</summary>
    void SetOption(string id, int value)
    {
        bool on = value != 0;
        switch (id)
        {
            case "roam": if (on != roam) ToggleRoam(); break;
            case "prints": if (on != leavePrints) TogglePrints(); break;
            case "typing": if (on != typing) ToggleTyping(); break;
            case "sameKeys": if (on != sameKeys) ToggleSameKeys(); break;
            case "sounds": if (on != sounds.Enabled) ToggleSounds(); break;
            case "climbs":
                climbs = on;
                if (!on && climbPhase != 0)
                {
                    climbPhase = 0;
                    StopWalk();
                }
                break;
            case "soloTyping":
                soloTyping = on;
                if (!on) soloUntil = 0;
                break;
            case "lively":
                lively = ClampInt(value, 0, 2);
                nextIdle = Now + Paced(Dice.RollMs(settings.Idle.IntervalMs));
                PlanWalk();
                break;
            case "walks":
                walkOften = ClampInt(value, 0, 2);
                PlanWalk();
                break;
            case "windows":
                jumpOften = ClampInt(value, 0, 2);
                if (jumpOften == 0)
                {
                    EndDecision(true);
                    if (perchId != 0 && !Airborne && !pressed) FlyDown(Now);
                }
                break;
            case "cursor":
                cursorGames = on;
                if (!on) watchUntil = 0;
                break;
            case "carry": mayBeCarried = on; break;
            case "stay":
                stays = on;
                if (on)
                {
                    EndDecision(true);
                    StopWalk();
                }
                PlanWalk();
                break;
            case "petting": petByHolding = value == 1; break;
            case "meowVolume":
                meowVolume = ClampInt(value, 0, 100);
                ApplyVolumes();
                break;
            case "purrVolume":
                purrVolume = ClampInt(value, 0, 100);
                ApplyVolumes();
                break;
            case "dnd": SetDoNotDisturb(value); break;
            case "quietHours":
                quietHours = on;
                CheckQuiet(Now, true);
                break;
            case "quietFrom":
                quietFrom = (value % 1440 + 1440) % 1440;
                CheckQuiet(Now, true);
                break;
            case "quietTo":
                quietTo = (value % 1440 + 1440) % 1440;
                CheckQuiet(Now, true);
                break;
            case "autostart":
                if (!platform.SetStartsWithSystem(on)) ShowMessage(Strings.T("msg.autostartFailed"));
                break;
            case "openAtStart": openAtStart = on; break;
            case "showWhy": showWhy = on; break;
            case "size":
                if (value >= 0 && value < settings.SizeOptions.Length) ChangeSize(settings.SizeOptions[value]);
                break;
            case "screen": GoToScreen(value); break;
            default: return;
        }
        // Sliders and time buttons come in quick rows: save once, a little later.
        prefsSaveAt = Now + settings.Brain.PersonalitySaveMs;
        UpdateTray();
    }

    void GoToScreen(int screen)
    {
        if (quiet || screen < 0 || screen >= DisplayServer.GetScreenCount() || screen == FindScreen(Ground)) return;
        if (userHidden) ToggleHidden();
        Wake();
        Recall(screen);
    }

    /// <summary>All options as they were at first. His place, his character, your purr sound and your desktop layouts stay.</summary>
    void ResetOptions()
    {
        foreach (string id in new[] { "roam", "prints", "typing", "sameKeys", "sounds", "climbs", "soloTyping", "cursor", "carry", "openAtStart", "showWhy", "lively", "walks", "windows" })
            SetOption(id, 1);
        foreach (string id in new[] { "stay", "petting", "quietHours", "dnd" }) SetOption(id, 0);
        SetOption("quietFrom", settings.Options.QuietFrom);
        SetOption("quietTo", settings.Options.QuietTo);
        SetOption("meowVolume", settings.Options.VolumeNormal);
        SetOption("purrVolume", settings.Options.VolumeNormal);
        SetOption("size", Array.IndexOf(settings.SizeOptions, settings.ValidSize(settings.Size)));
        ShowMessage(Strings.T("msg.optionsReset"));
    }

    void ResetMind()
    {
        brain.Reset();
        SavePrefs();
        ShowMessage(Strings.T("msg.mindReset"));
    }

    void FillOptions(PanelInfo i)
    {
        var v = i.Values;
        static int N(bool on) => on ? 1 : 0;
        v["roam"] = N(roam);
        v["prints"] = N(leavePrints);
        v["typing"] = N(typing);
        v["sameKeys"] = N(sameKeys);
        v["climbs"] = N(climbs);
        v["soloTyping"] = N(soloTyping);
        v["sounds"] = N(sounds.Enabled);
        v["lively"] = lively;
        v["walks"] = walkOften;
        v["windows"] = jumpOften;
        v["cursor"] = N(cursorGames);
        v["carry"] = N(mayBeCarried);
        v["stay"] = N(stays);
        v["petting"] = N(petByHolding);
        v["meowVolume"] = meowVolume;
        v["purrVolume"] = purrVolume;
        v["dnd"] = dndUntil > 0 ? dndChoice : 0;
        v["quietHours"] = N(quietHours);
        v["quietFrom"] = quietFrom;
        v["quietTo"] = quietTo;
        v["autostart"] = N(startsWithSystem);
        v["openAtStart"] = N(openAtStart);
        v["showWhy"] = N(showWhy);
        v["size"] = Array.IndexOf(settings.SizeOptions, catSize);
        v["screen"] = FindScreen(Ground);
    }

    // Asked now and then, not in every refresh of the panel.
    bool startsWithSystem, canStartWithSystem;
    long nextStartCheck;

    void LookAtAutostart(long t)
    {
        if (t < nextStartCheck) return;
        nextStartCheck = t + 1000;
        bool? starts = platform.StartsWithSystem;
        canStartWithSystem = starts != null;
        startsWithSystem = starts == true;
    }
}
