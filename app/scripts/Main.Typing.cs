using System;
using Godot;

namespace Tobi;

/// <summary>
/// Typing with you: the keyboard in front of him (Rig/RigTyping.cs draws it and moves his paws) presses the keys you press.
/// Which key it was is used for that moment only: it is not stored, logged, counted or put together into text (Vision B.16). With "Press the
/// same keys" off the key is not even read, and he types whatever he likes.
/// </summary>
public partial class Main
{
    static readonly Random Letters = new();
    bool sameKeys = true;                     // he presses the same keys you press
    bool anyDown;
    long joinedAt, joinedMs;                  // how long he has been typing along, and when he has had enough
    long soloUntil, soloNext, soloPauseAt;    // typing by himself
    long soloSeen;
    int soloWord;
    bool keysIgnored;                        // developer capture
    long lookUpAt, lookUpUntil;
    string typePlace = "front";               // how he sits at the keyboard: front, low, side, lie (settings typing.places)
    long placeAt, placeMs;
    bool soloDemo;                            // developer capture: real keys do not count, he types by himself
    string placeDemo;                         // developer capture: the next one is this

    bool TypesFront => typePlace is "front" or "low" && actor.Front != null;

    /// <summary>What the side rig does for it: facing you he sits, and is turned to you as a whole (RigFront).</summary>
    string TypePosture => TypesFront ? "sit" : typePlace == "lie" ? "typeLie" : "typeSide";

    static bool Types(string posture) => posture is "typeSide" or "typeLie";

    /// <summary>Another way to sit at the keyboard (not the same again).</summary>
    void PickPlace(long t)
    {
        string last = typePlace;
        for (int i = 0; i < 6 && (i == 0 || typePlace == last); i++) typePlace = PickWeighted(settings.Typing.Places) ?? "front";
        if (placeDemo != null) typePlace = placeDemo;
        placeDemo = null;
        placeAt = t;
        placeMs = Dice.RollMs(settings.Typing.PlaceMs);
    }

    /// <summary>Turns him to the keyboard, and lets it come and go (once per frame, before his paws are placed).</summary>
    void StepBoard(Appearance g, double dt, long t)
    {
        RigTyping board = actor.Typing;
        if (board == null) return;
        bool types = g.Pose == "type" && !IsHeld;
        var place = TypesFront ? RigTypePlace.Front : typePlace == "lie" ? RigTypePlace.Lie : RigTypePlace.Side;
        if (board.Shown <= 0f) board.At = place;
        bool toFront = types && TypesFront && posture == "sit" && sideFlipAt < 0 && (!PostureMoving || actor.FrontOn);
        // The keyboard goes first, then he turns away; when he is picked up or runs off, at once.
        bool hurry = IsHeld || walking || Airborne || crouching;
        if (!toFront && board.Shown > 0f && actor.FrontThere && !hurry) toFront = true;
        actor.StepFront(hurry ? dt * 5.0 : dt, toFront);
        if (actor.Front != null)
        {
            actor.Front.Low = typePlace == "low";
            // At the keys while he types; at you, or after the cursor, when you pause.
            float cursor = CursorFromHead().X * (sideMirrored ? -1f : 1f);
            bool follows = headWatching && Math.Abs(cursor) > 1.1f;
            actor.Front.View = types && !LooksUp(t) ? RigFrontView.Keys : follows ? cursor < 0f ? RigFrontView.Left : RigFrontView.Right : RigFrontView.You;
            actor.Front.Shut = actor.EyesShut || actor.Cat.Blinking;
        }
        bool ready = TypesFront ? actor.FrontThere : posture == TypePosture && !actor.FrontOn;
        board.Wanted = types && ready && board.At == place;
    }

    bool TypingPose(long t) => typeMode == "accompany" && t - typedAt < typingHoldMs;

    /// <summary>His paws move, or the keyboard comes or goes.</summary>
    bool TypingBusy => actor.FrontMoving || actor.Typing is { Shown: > 0f } board && (board.Shown < 1f || !board.Wanted || board.SinceKey < 1700);

    /// <summary>A key was used somewhere. scan: which physical key, or -1 when that is not known or not allowed; pressed: down or let go.</summary>
    void OnKeyActivity(int scan, bool pressedDown)
    {
        long t = Now;
        RigTyping board = actor.Typing;
        if (!pressedDown)
        {
            if (scan >= 0) board?.Release(board.ByScan(scan));
            return;
        }
        if (soloDemo || keysIgnored || scenePhase != 0 || !typing || hidden || quiet || snooze || pressed || Airborne || tidy != null || activity == "pounce") return;
        if (t - pettedAt <= typeAfterPetMs) return;
        soloUntil = 0;
        NoteKey(t);
        activity = null;
        if (board == null || typeMode != "accompany") return;
        if (scan >= 0)
        {
            int key = board.ByScan(scan);
            board.Press(key >= 0 ? key : board.AnyKey(Letters));
            return;
        }
        // Down and up arrive as the same signal: every other one is a press.
        anyDown = !anyDown;
        if (anyDown) Tap(board);
    }

    static void Tap(RigTyping board)
    {
        board.ReleaseAll();
        board.Press(board.AnyKey(Letters));
    }

    /// <summary>A burst of typing begins, or goes on: does he (still) want to type along?</summary>
    void DecideTyping(long t, bool begins)
    {
        if (!begins && t < joinedAt + joinedMs) return;
        if (!begins && typeMode == "accompany")
        {
            // Long enough. He goes on watching, or does something else, and may come back later.
            typeMode = Dice.Chance(0.5) ? "watch" : "ignore";
            joinedAt = t;
            joinedMs = Dice.RollMs(settings.Typing.AwayMs);
            return;
        }
        typeMode = brain.Decide("typing", settings.Typing.Weights, keyBoredom, t) ?? "accompany";
        if (typeMode == "accompany") PickPlace(t);
        joinedAt = t;
        joinedMs = Dice.RollMs(typeMode == "accompany" ? settings.Typing.SessionMs : settings.Typing.AwayMs);
    }

    // ---------------------------------------------------------------- by himself

    /// <summary>He writes something of his own: letters by chance, in words, with pauses to think.</summary>
    void StartSolo(long t)
    {
        soloUntil = t + Dice.RollMs(settings.Typing.SoloMs);
        soloNext = t + 700;
        soloWord = 3 + Letters.Next(5);
        typeMode = "accompany";
        PickPlace(t);
        typingHoldMs = Dice.RollMs(settings.Typing.DurationMs);
        typedAt = t;
        activity = null;
        brain.LogEvent("Types something by himself", "");
        brain.Diary.Tell("idle.type");
    }

    /// <summary>Once per frame.</summary>
    void StepTyping(long t)
    {
        long passed = Math.Clamp(t - soloSeen, 0, 1000);
        soloSeen = t;
        if (soloUntil <= 0) return;
        // In the middle of a movement (waking up, stretching, getting up): first that, then he types.
        bool waits = seqKind != SeqKind.None || activity == "stretch";
        if (pressed || hidden || quiet || snooze || Airborne || tidy != null || walking || decPhase != DecNone || t < watchUntil || MomentActive || t - pettedAt < 1500 && pettedAt > 0)
        {
            soloUntil = 0;
            return;
        }
        typedAt = t;
        if (waits)
        {
            soloUntil += passed;
            soloNext += passed;
            return;
        }
        if (t < soloNext || actor.Typing == null) return;
        if (t >= soloUntil)
        {
            // Done: a firm Enter.
            actor.Typing.ReleaseAll();
            actor.Typing.Press(actor.Typing.Find("enter"));
            soloUntil = 0;
            return;
        }
        if (--soloWord > 0) Tap(actor.Typing);
        else
        {
            actor.Typing.ReleaseAll();
            actor.Typing.Press(actor.Typing.Find("space"));
            soloWord = 3 + Letters.Next(6);
        }
        soloNext = t + Dice.RollMs(soloWord == 1 && Dice.Chance(0.4) ? settings.Typing.SoloThinkMs : settings.Typing.SoloKeyMs);
    }

    // ---------------------------------------------------------------- his head

    /// <summary>He looks at the keys, and now and then up at you.</summary>
    void AimTyping(RigTurnedHead head, long t)
    {
        RigTypeSettings c = settings.Rig.Type;
        headZone = Viewer;
        if (t >= lookUpAt)
        {
            if (lookUpAt > 0 && lookUpUntil < lookUpAt) lookUpUntil = t + Dice.RollMs(c.LookUpMs);
            lookUpAt = Math.Max(t, lookUpUntil) + Dice.RollMs(c.LookUpEveryMs);
        }
        float aside = actor.Typing == null ? 0f : actor.Typing.LooksAt * (sideMirrored ? -1f : 1f);
        if (actor.FrontOn) aside = 0f;
        head.TurnGoal = LooksUp(t) ? 1f : 1f - aside * 0.1f;
        head.GazeGoal = LooksUp(t) ? new Vector2(0f, -0.15f) : new Vector2(aside, 0.8f);
        head.LidsGoal = actor.EyesShut || actor.Cat.Blinking ? 1f : LooksUp(t) ? 0f : 0.18f;
        if (sounds.Speaking && Math.Sin(NowExact / 1000.0 * Math.Tau * settings.Rig.Head.MeowHz) > -0.5) head.Mouth = RigMouth.Open;
        headGlanceAt = t + 600;
        headGlance = "viewer";
        headGlanceGaze = Vector2.Zero;
        headGlanceTilt = 0f;
    }

    // Also when you stop: what now?
    bool LooksUp(long t) => t < lookUpUntil || actor.Typing is { SinceKey: > 1300 };
}
