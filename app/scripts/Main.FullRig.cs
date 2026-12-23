using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// Full rig: Tobi is only ever drawn by the side rig. His behaviour still asks for the drawings of before by name (sit, rest, sleep,
/// groom...); here every one of them becomes a posture of the rig, and he moves smoothly from one posture to the next.
/// The postures are in settings.json "rig.postures", the time to get into each in "rig.postureMs".
/// </summary>
public partial class Main
{
    const string Standing = "stand";
    const double LickHz = 1.9;

    readonly Dictionary<string, RigPose> postures = new();
    string posture = Standing;
    RigPose postureFrom, postureNow;
    double postureAt, postureMs = 1;
    int lastRiseStep = -1;         // the step of the last stand-up / lie-down frame: tells rising from sitting down
    bool riseUp;
    bool postureEyesShut;
    bool scratchOn;                // the hind paw is scratching right now (between two bouts it waits at the ear)
    float scratching;              // the same, eased (0..1)
    float lookPitch;               // head up (negative) or down toward the cursor, radians
    double lookAt;

    /// <summary>He stands on all fours, side-on (and could walk or jump at once).</summary>
    bool OnFeet => sideShown && posture == Standing;

    void LoadPostures()
    {
        postures.Clear();
        if (settings.Rig.Postures == null) return;
        foreach (var pair in settings.Rig.Postures) postures[pair.Key] = pair.Value.ToPose();
    }

    /// <summary>Turns a drawing of before into something the rig does.</summary>
    void TranslateToRig(ref Appearance g)
    {
        string want = "sit";
        bool shut = false;
        int step = g.Step;
        scratchOn = false;
        switch (g.Pose)
        {
            case "look": want = step == 7 ? "curious" : "sit"; break;
            case "type": want = TypePosture; break;
            case "sleepySit": shut = step > 0; break;
            case "standUp":
                if (Rising(step, 7)) want = Standing;
                break;
            case "turnAround": want = Standing; break;
            case "rest":
                want = step / 4 == 0 ? "loaf" : step / 4 == 1 ? "lie" : "curious";
                break;
            case "sitToLoaf":
                if (Rising(step, 3)) want = "loaf";
                break;
            case "sleep":
            case "sleepLoaf": want = "sleepLoaf"; shut = true; break;
            case "sleepCurl":
            case "sleepBelly": want = "sleep"; shut = true; break;
            case "wakeLoaf":
            case "wakeCurl":
            case "wakeBelly":
                shut = step < 2;
                if (!Rising(step, 3)) want = g.Pose == "wakeLoaf" ? "sleepLoaf" : "sleep";
                break;
            case "stretch": want = step == 3 ? Standing : "bow"; break;
            case "bigStretch": want = step <= 4 ? "bow" : step <= 8 ? "reach" : Standing; shut = step is >= 2 and <= 4; break;
            case "groom": want = step < 2 ? "lick" : "wipe"; shut = step >= 2; break;
            case "givePaw": want = step == 1 ? "givePaw" : "sit"; break;
            case "scratch": want = step == 3 ? "sit" : "scratch"; scratchOn = step == 1; break;
            case "roll": want = "rub"; shut = step is 1 or 2; break;
            case "knead": want = step == 1 ? "knead" : "sit"; break;
            case "nuzzle": want = step == 1 ? "nuzzle" : "sit"; break;
            case "fly": want = step is 1 or 2 ? "curious" : "sit"; NoteFlyStep(step, Now); break;
            case "swatArc": want = posture is "lie" or "curious" ? posture : posture == "loaf" ? "lie" : "sit"; break;
            case "hunt": want = "hunt"; break;
            case "pounce":
                if (step == 2) Fly(ref g, 0.45f);
                else if (step == 3) Fly(ref g, 0.95f);
                want = step >= 2 ? Standing : "hunt";
                break;
            case "jump":
                Fly(ref g, step switch { 0 => 0.1f, 1 => 0.3f, 2 => 0.65f, _ => 1f });
                want = Standing;
                break;
            case "bend": g.Side = SidePose.Bite; g.U = 0.5f; want = Standing; break;
        }
        if (sleepSwap && want is "sleep" or "sleepLoaf") want = want == "sleep" ? "sleepLoaf" : "sleep";
        if (g.Pose is not ("standUp" or "sitToLoaf" or "wakeLoaf" or "wakeCurl" or "wakeBelly")) lastRiseStep = -1;
        if (pressed && dragged) want = HeldPosture;
        if (g.Side == SidePose.None) g.Side = SidePose.Posture;
        // Sitting or lying he keeps the direction he faces; he turns when he is on his feet.
        bool seatedTurn = Now < faceFreeUntil && posture is "sit" or "curious";
        if (want != Standing && sideShown && !seatedTurn) g.Mirrored = sideMirrored;
        else g.Mirrored = facing < 0;
        postureEyesShut = shut;
        TakePosture(want);
    }

    static void Fly(ref Appearance g, float u)
    {
        g.Side = SidePose.Air;
        g.U = u;
    }

    // Frames that go from low to high steps get him up (or on), the other way round down (or back).
    bool Rising(int step, int last)
    {
        if (lastRiseStep >= 0 && step != lastRiseStep) riseUp = step > lastRiseStep;
        else if (lastRiseStep < 0) riseUp = step >= last;
        lastRiseStep = step;
        return riseUp;
    }

    void TakePosture(string name)
    {
        if (name != Standing && !postures.ContainsKey(name)) name = postures.ContainsKey("sit") ? "sit" : Standing;
        if (name == posture) return;
        postureFrom = postureNow;
        postureAt = NowExact;
        var times = settings.Rig.PostureMs;
        var ms = new RangeValue(600, 800);
        foreach (string key in new[] { posture + ">" + name, name, "default" })
        {
            if (times == null || !times.TryGetValue(key, out RangeValue found)) continue;
            ms = found;
            break;
        }
        postureMs = Math.Max(1, Dice.RollMs(ms));
        posture = name;
    }

    /// <summary>The pose of this frame: the posture, what he does with it, and where he looks.</summary>
    RigPose ComposeFull(Appearance g, RigPose move, long t)
    {
        double now = NowExact;
        RigPose goal = posture == Standing ? default : postures[posture];
        double u = Math.Clamp((now - postureAt) / postureMs, 0.0, 1.0);
        postureNow = RigPose.Lerp(postureFrom, goal, (float)RigMath.Smooth01(u));
        RigPose pose = RigPose.Add(postureNow, move);
        double sec = now / 1000.0;
        float inside = (float)RigMath.Smooth01(u);

        switch (posture)
        {
            case "lick":
                // The tongue: the head goes down along the paw and up again.
                pose.Neck += 0.10f * inside * (float)Math.Sin(sec * Math.Tau * LickHz);
                pose.SlapY += 10f * inside * (float)Math.Sin(sec * Math.Tau * LickHz + 1.0);
                break;
            case "wipe":
            {
                // The wet paw goes round over ear and cheek.
                double a = sec * Math.Tau * 1.15;
                pose.SlapX += 34f * inside * (float)Math.Cos(a);
                pose.SlapY += 78f * inside * (float)Math.Sin(a);
                pose.Neck += 0.12f * inside * (float)Math.Sin(a + 0.6);
                break;
            }
            case "scratch":
            {
                // Quick strokes behind the ear; the toes follow a little later, and head and body shake along.
                var s = settings.Rig.Scratch;
                double a = sec * Math.Tau * s.Hz, rad = Math.PI / 180.0;
                scratching = Mathf.Lerp(scratching, scratchOn ? 1f : 0f, (float)(1.0 - Math.Exp(-Math.Clamp(now - lookAt, 0.0, 100.0) / 1000.0 / Math.Max(0.001, s.EaseSec))));
                float amount = scratching * inside, stroke = amount * (float)Math.Sin(a);
                pose.KickX += stroke * (float)s.StrokeX;
                pose.KickY -= stroke * (float)s.StrokeY;
                pose.KickPaw += stroke * (float)(s.PawDeg * rad);
                pose.KickToe += amount * (float)(Math.Sin(a - 0.7) * s.ToeDeg * rad);
                pose.Neck += amount * (float)(Math.Sin(a - 0.4) * s.HeadDeg * rad);
                pose.ChestX += amount * (float)(Math.Sin(a - 0.9) * s.BodyPx);
                break;
            }
            case "givePaw":
                pose.SlapY += 9f * inside * (float)Math.Sin(sec * Math.Tau * 0.7);
                break;
            case "rub":
                pose.Neck += 0.22f * inside * (float)Math.Sin(sec * Math.Tau * 0.8);
                pose.ChestX += 26f * inside * (float)Math.Sin(sec * Math.Tau * 0.8 + 0.9);
                break;
            case "hunt":
                // Getting ready to jump: the hips swing, then the tip of the tail.
                if (g.Pose == "hunt" && g.Step is >= 4 and <= 7 || decPhase == DecWiggle)
                {
                    pose.RumpX += 13f * inside * (float)Math.Sin(sec * Math.Tau * 3.6);
                    pose.RumpY += 7f * inside * (float)Math.Cos(sec * Math.Tau * 7.2);
                }
                pose.TailTip += 0.35f * inside * (float)Math.Sin(sec * Math.Tau * 1.7);
                break;
            case "held":
            case "heldHead":
                pose.FrontY += 12f * inside * (float)Math.Sin(sec * Math.Tau * 0.9);
                pose.HindX += 14f * inside * (float)Math.Sin(sec * Math.Tau * 0.7);
                break;
        }

        // A soft landing or being set down: he gives in the knees.
        if (g.SY < 0 && posture != "hunt") pose.Drop += -g.SY * (float)settings.Rig.SquashPx;
        if (g.ShakeX != 0) pose.RumpX += 6f * g.ShakeX;
        if (g.Pose == "twitch" || (IsSleepPose(g.Pose ?? "") && g.Step >= 2)) actor.Cat.TwitchEar();

        // The head follows the cursor up and down while he watches it.
        double wanted = 0.0;
        if (headWatching)
        {
            Vector2 to = watchedAt;
            wanted = Math.Clamp(Math.Atan2(to.Y, Math.Max(Math.Abs(to.X), 0.6)), -settings.Rig.LookUpDeg * Math.PI / 180.0, settings.Rig.LookDownDeg * Math.PI / 180.0);
        }
        if (Types(posture)) wanted = (LooksUp(t) ? 0.0 : settings.Rig.Type.LookDownDeg) * Math.PI / 180.0;
        if (Alive && posture == "sleep") wanted = (settings.Alive.Sleep.PitchDeg + lie[LiePitch]) * Math.PI / 180.0 * inside;   // the chin on his paws
        if (Alive && sleepFace) wanted -= Peek(t) * (posture == "sleep" ? 1.0 : 0.4) * settings.Alive.Sleep.PeekUpDeg * Math.PI / 180.0;
        double dt = Math.Clamp(now - lookAt, 0.0, 100.0);
        lookAt = now;
        lookPitch += (float)((wanted - lookPitch) * (1.0 - Math.Exp(-dt / 160.0)));
        actor.Look(ref pose, lookPitch + SniffPitch(t));
        AliveBody(ref pose, t);
        StepBoard(g, dt / 1000.0, t);
        actor.Type(ref pose, dt / 1000.0, catSize, sideMirrored);
        return pose;
    }

    /// <summary>He is on his way from one posture to another.</summary>
    bool PostureMoving => NowExact - postureAt < postureMs + 60;

    bool PostureBusy => posture is "lick" or "wipe" or "scratch" or "rub" or "hunt" || TypingBusy || IsHeld;

    /// <summary>The shadow under what touches the ground: from the rump or the hind paws to the front paws (screen pixels around the ground point).</summary>
    void PostureShadow(out float x, out float width)
    {
        if (actor.DrawnTurn)
        {
            (x, width) = actor.TurnShadow;
            return;
        }
        if (actor.FrontThere)
        {
            x = 0f;
            width = 95f;
            return;
        }
        RigSkeleton skeleton = actor.Cat.Skeleton;
        float a = actor.Local(skeleton.Bones[RigSkeleton.Rump].Pos - new Vector2(90, 0)).X;
        float b = Math.Max(Math.Abs(actor.Toe(RigSkeleton.NearFront).X - a), Math.Abs(actor.Toe(RigSkeleton.FarFront).X - a));
        float end = a + (sideMirrored ? -b : b);
        x = (a + end) / 2f;
        width = Mathf.Round(Math.Abs(end - a) * 160f / catSize / 5f) * 5f + 20f;
    }
}
