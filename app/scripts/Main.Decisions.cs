using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// Decisions: what he does when a window becomes active, when the cursor comes close, when you start typing
/// and when you click next to him. Each one rolls weighted dice (with boredom memory) instead of following a fixed rule.
/// </summary>
public partial class Main
{
    // Window decision phases.
    const int DecNone = 0, DecNotice = 1, DecLook = 2, DecWiggle = 3, DecUnder = 4;

    int decPhase;
    long decWindow, decUntil, wiggleStart;
    long consideredWindow, consideredUntil;
    long focusDelay = 2000;
    int jiggleX;                    // horizontal shake of the window while he wiggles his hips

    // Mouse decisions.
    bool mouseInside;
    long mouseRedecideAt, watchUntil;
    string mouseAction = "ignore";

    // Keyboard decisions.
    long lastKeyAt = -1000000, keyPauseMs = 4000;
    string typeMode = "accompany";

    // Stepping aside.
    bool prevButtonDown;
    long ownPressFrame = -10;
    readonly List<long> asideClicks = new();

    /// <summary>True while he is busy with a decision (looking, wiggling, watching the cursor): no idle moves or roaming walks start.</summary>
    bool Deciding(long t) => decPhase != DecNone || t < watchUntil || MomentActive || seqKind != SeqKind.None;

    // ---------------------------------------------------------------- windows

    /// <summary>The window has been active long enough: he notices it first.</summary>
    void BeginDecision(long t, long target, Rect2I edge)
    {
        var cfg = settings.WindowDecisions;
        StopWalk();
        CancelPoses();
        activity = null;
        decWindow = target;
        decPhase = DecNotice;
        lastInteraction = t;
        consideredWindow = target;
        consideredUntil = t + Dice.RollMs(cfg.ReconsiderMs);
        facing = edge.Position.X + edge.Size.X / 2 > Feet.X ? 1 : -1;
        StartCurious(t);
        brain.Event("notice");
        if (Dice.Chance(settings.Sounds.NoticeChirpChance)) sounds.Say("curiosity");
        decUntil = t + Dice.RollMs(cfg.NoticeMs);
        lastKey = "";
    }

    /// <summary>Ends the window decision. With stopWalk, a walk that belongs to it is stopped too.</summary>
    void EndDecision(bool stopWalk)
    {
        if (stopWalk && underPending) StopWalk();
        underPending = false;
        decPhase = DecNone;
        if (jiggleX != 0)
        {
            jiggleX = 0;
            MoveWindow();
        }
    }

    void StepDecision(long t)
    {
        if (decPhase == DecNone) return;
        if (hidden || snooze || pressed || !Roams)
        {
            EndDecision(true);
            return;
        }
        var cfg = settings.WindowDecisions;
        switch (decPhase)
        {
            case DecNotice:
                if (t >= decUntil) ChooseWindowAction(t);
                break;
            case DecLook:
                if (t >= decUntil) EndDecision(false);
                break;
            case DecWiggle:
            {
                long step = Math.Max(30, cfg.WiggleStepMs);
                int shake = (int)((t - wiggleStart) / step % 2) == 0 ? -cfg.JigglePx : cfg.JigglePx;
                if (shake != jiggleX)
                {
                    jiggleX = shake;
                    MoveWindow();
                }
                if (t >= decUntil) FinishWiggle(t);
                break;
            }
            case DecUnder:
                if (!walking) EndDecision(false);
                break;
        }
    }

    void ChooseWindowAction(long t)
    {
        var cfg = settings.WindowDecisions;
        string pick = brain.Decide("window", WindowWeights(), windowBoredom, t);
        switch (pick)
        {
            case "jump":
                StartWiggle(t);
                break;
            case "climb":
            {
                long id = decWindow;
                EndDecision(false);
                if (!StartClimb(t, "a window came to the front", id)) SetRest(t, 0);
                break;
            }
            case "walkUnder":
                StartWalkUnder(t);
                break;
            case "lookStay":
                decPhase = DecLook;
                decUntil = t + Dice.RollMs(cfg.LookStayMs);
                break;
            default:
                EndDecision(false);
                break;
        }
    }

    void StartWiggle(long t)
    {
        var cfg = settings.WindowDecisions;
        Rect2I edge = UsableEdge(decWindow);
        if (!IsEmpty(edge)) facing = edge.Position.X + edge.Size.X / 2 > Feet.X ? 1 : -1;
        activity = null;
        decPhase = DecWiggle;
        wiggleStart = t;
        decUntil = t + Dice.RollMs(cfg.WiggleMs);
        lastKey = "";
    }

    void FinishWiggle(long t)
    {
        long id = decWindow;
        bool backOut = brain.Chance("backOut", settings.WindowDecisions.BackOutChance);
        Rect2I edge = UsableEdge(id);
        OsWindow? front = platform.ForegroundWindow();
        bool stillThere = front != null && !front.Value.IsOwn && front.Value.Id == id && !IsEmpty(edge);
        EndDecision(false);
        if (backOut || !stillThere)
        {
            if (stillThere) brain.Diary.Tell("chance.backOut");
            // Changed his mind at the last moment: sits down instead (from standing side-on: the sit-down frames).
            firstRest = false;
            if (OnFeet) BeginSitDown(() => SetRest(Now, 0));
            else SetRest(t, 0);
            lastKey = "";
            return;
        }
        brain.Event("jump");
        brain.Diary.Tell("window.jump");
        Launch(OnRail(edge, Feet.X), id, edge, t);
    }

    // Walks (normal gait, normal rules) toward the spot under the nearer end of the window's top edge.
    void StartWalkUnder(long t)
    {
        Rect2I edge = UsableEdge(decWindow);
        if (IsEmpty(edge))
        {
            EndDecision(false);
            return;
        }
        Rect2I area = WalkArea;
        int pad = (int)(catSize * settings.Walk.EdgeMargin);
        int nearEnd = Math.Abs(Feet.X - edge.Position.X) <= Math.Abs(Feet.X - edge.End.X) ? edge.Position.X : edge.End.X;
        int targetX = ClampInt(nearEnd, area.Position.X + pad, area.End.X - pad);
        double dx = targetX - groundX;
        if (Math.Abs(dx) < catSize * 0.3)
        {
            ArrivedUnder(t);
            return;
        }
        decPhase = DecUnder;
        StartWalk(dx > 0 ? 1 : -1, Math.Abs(dx), WalkKind.Under);
        if (walking) underPending = true;
        else EndDecision(false);
    }

    // He is under the window: jump or stay.
    void ArrivedUnder(long t)
    {
        string pick = brain.Decide("windowAfterWalk", settings.WindowDecisions.AfterWalkWeights, windowBoredom, t);
        if (pick == "jump" && !IsEmpty(UsableEdge(decWindow)))
        {
            StartWiggle(t);
            return;
        }
        EndDecision(false);
        RestAfterWalk();
    }

    // ---------------------------------------------------------------- mouse

    void MouseDecisions(long t, Vector2I mouse)
    {
        var swat = settings.MouseSwat;
        bool inside = Math.Abs(mouse.X - groundX) < catSize * swat.Horizontal
            && Math.Abs(mouse.Y - (groundY - catSize * swat.VerticalCenter)) < catSize * swat.Vertical;
        if (!inside)
        {
            mouseInside = false;
            return;
        }
        if (!cursorGames) return;
        if (pressed || walking || snooze || activity != null || Deciding(t) || t - pettedAt <= swatAfterPetMs
            || t - typedAt <= 950 || TypingPose(t) || mouse == lastMouse) return;

        // One decision per approach; a new one after the cursor left and came back, or after a few seconds.
        if (!mouseInside || t >= mouseRedecideAt)
        {
            mouseInside = true;
            mouseRedecideAt = t + Dice.RollMs(swat.RedecideMs);
            mouseAction = brain.Decide("mouse", NearMouseWeights(), mouseBoredom, t) ?? "ignore";
        }
        if (mouseAction == "swat")
        {
            if (t - swattedAt <= swatIntervalMs || !CanReachSide(mouse.X)) return;
            long turnMs = FaceTo(mouse.X > groundX ? 1 : -1, t);
            swattedAt = t + turnMs;
            brain.Event("swat");
            if (Alive)
            {
                BeginStrike(t + turnMs, RollHits());
                Annoy(settings.Alive.Temper.Teased, "teased with the cursor", t);
            }
            lastInteraction = t;
            RollGuards();
            PlanWalk();
        }
        else if (mouseAction == "watch")
        {
            mouseAction = "done";
            FaceTo(mouse.X > groundX ? 1 : -1, t);
            lastInteraction = t;
            watchUntil = t + Dice.RollMs(swat.WatchMs);
            StartCurious(t);
            PlanWalk();
            lastKey = "";
        }
    }

    /// <summary>The mouse weights without hunt: hunting is only decided while the cursor rests farther away (Main.Poses.cs).</summary>
    Dictionary<string, double> NearMouseWeights()
    {
        var weights = new Dictionary<string, double>(settings.MouseSwat.Weights);
        weights.Remove("hunt");
        return weights;
    }

    // ---------------------------------------------------------------- keyboard

    /// <summary>A key was used. After a typing pause he decides what to do for the whole burst.</summary>
    void NoteKey(long t)
    {
        bool burstStart = t - lastKeyAt >= keyPauseMs;
        lastKeyAt = t;
        keyPauseMs = Dice.RollMs(settings.Typing.PauseMs);
        DecideTyping(t, burstStart);
        // A little pause in a long session: he makes himself comfortable in another way.
        if (!burstStart && typeMode == "accompany" && t - typedAt > settings.Typing.PlacePauseMs && t - placeAt > placeMs) PickPlace(t);
        if (burstStart)
        {
            HearSound(new Vector2((float)groundX + (sideMirrored ? -1 : 1) * catSize, groundY), t);
            typingHoldMs = Dice.RollMs(settings.Typing.DurationMs);
        }
        typedAt = t;
        if (typeMode == "accompany") brain.Event("typing");
        if (typeMode == "watch")
        {
            // Looks at you (toward the middle of the screen) while the burst lasts.
            facing = TowardCenter(WorkArea);
            if (restPose != 3 || t - restStart > 60000) StartCurious(t);
            else restMirrored = facing < 0;
            lastKey = "";
        }
    }

    // ---------------------------------------------------------------- stepping aside

    /// <summary>Two clicks close to him, which did not hit his own window, and he walks away from the spot.</summary>
    void PollOutsideClicks(long t)
    {
        bool isDown = platform.IsLeftButtonDown() == true;
        bool rising = isDown && !prevButtonDown;
        prevButtonDown = isDown;
        if (!rising) return;
        if ((long)Engine.GetProcessFrames() - ownPressFrame <= 2) return;   // the press reached Tobi's own window
        if (pressed || hidden || quiet || Airborne || IsSleeping(t)) return;

        var cfg = settings.StepAside;
        Vector2I m = DisplayServer.MouseGetPosition();
        // Clicks on Tobi's own panel do not count.
        if (panel != null && panel.Visible && new Rect2I(panel.Position, panel.Size).HasPoint(m)) return;
        if (whyWindow != null && whyWindow.Visible && new Rect2I(whyWindow.Position, whyWindow.Size).HasPoint(m)) return;
        HearSound(m, t);
        if (Math.Abs(m.X - groundX) > catSize * cfg.Horizontal || m.Y > groundY || m.Y < groundY - catSize * cfg.Vertical) return;

        asideClicks.Add(t);
        asideClicks.RemoveAll(c => t - c > cfg.WindowMs);
        if (asideClicks.Count < cfg.Clicks) return;
        asideClicks.Clear();
        if (stays) return;
        StepAside(m.X, t);
    }

    void StepAside(int clickX, long t)
    {
        var cfg = settings.StepAside;
        EndDecision(true);
        watchUntil = 0;
        Rect2I area = WalkArea;
        int pad = (int)(catSize * settings.Walk.EdgeMargin);
        double RoomToward(int d) => d > 0 ? area.End.X - pad - groundX : groundX - area.Position.X - pad;

        int dir = clickX < groundX ? 1 : clickX > groundX ? -1 : (Dice.Chance(0.5) ? 1 : -1);
        double wanted = catSize * Dice.Uniform(cfg.Distance);
        double room = RoomToward(dir);
        if (room < wanted)
        {
            double other = RoomToward(-dir);
            if (other > room)
            {
                dir = -dir;
                room = other;
            }
        }
        if (room < catSize * 0.25) return;   // nowhere to go
        activity = null;
        lastInteraction = t;
        StartWalk(dir, Math.Min(wanted, room), WalkKind.Aside);
    }
}
