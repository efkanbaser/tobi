using System;
using Godot;

namespace Tobi;

/// <summary>
/// How he lies while he sleeps. A sleeping cat is still for a long while; then he moves once, slowly, and settles down again: a paw
/// pulled in or stretched out, the head lower or on the other side, the tail laid differently. Now and then he opens his eyes a slit,
/// lifts his head and puts it down again, or changes from one way of sleeping to the other. Numbers: settings.json "alive.sleep".
/// </summary>
public partial class Main
{
    const int LiePaw = 0, LieFarPaw = 1, LieHind = 2, LieChestX = 3, LieChestY = 4, LieRump = 5, LieNeck = 6, LiePitch = 7, LieTilt = 8, LieTail = 9, LieTip = 10, LieCount = 11;
    // How far each of these goes, to one side and to the other (canvas pixels, degrees).
    static readonly (float Least, float Most)[] LieRange =
        { (-46, 24), (-34, 30), (-22, 24), (-14, 14), (-8, 3), (-10, 10), (-5, 5), (-20, 8), (-9, 9), (-24, 20), (-30, 26) };

    readonly float[] lieFrom = new float[LieCount], lieTo = new float[LieCount], lie = new float[LieCount];
    long lieNext, lieStart = -1, lieMs = 1;
    long peekStart = -1, peekMs = 1;
    bool peekTurn;
    bool sleepSwap;                // he has changed to the other way of sleeping

    bool LieBusy => lieStart >= 0 || peekStart >= 0;

    /// <summary>He has just lain down to sleep: this time a little differently from the last.</summary>
    void BeginLying(long t)
    {
        RollLying(LieCount);
        lieTo.CopyTo(lie, 0);
        lieStart = peekStart = -1;
        lieNext = t + Dice.RollMs(settings.Alive.Sleep.ShiftEveryMs);
    }

    void EndLying()
    {
        Array.Clear(lie);
        Array.Clear(lieTo);
        lieStart = peekStart = -1;
        sleepSwap = false;
    }

    void RollLying(int parts)
    {
        for (int n = 0; n < parts; n++)
        {
            int i = parts >= LieCount ? n : Dice.Int(LieCount);
            lieTo[i] = (float)Dice.Range(LieRange[i].Least, LieRange[i].Most);
        }
    }

    void StepLying(long t)
    {
        if (!sleepFace || !IsSleeping(t)) return;
        var c = settings.Alive.Sleep;
        if (lieStart >= 0)
        {
            float u = (float)RigMath.Smooth01((NowExact - lieStart) / lieMs);
            for (int i = 0; i < LieCount; i++) lie[i] = Mathf.Lerp(lieFrom[i], lieTo[i], u);
            if (t - lieStart >= lieMs) lieStart = -1;
        }
        if (peekStart >= 0)
        {
            if (peekTurn && t - peekStart > peekMs * 0.45)
            {
                peekTurn = false;
                sleepZone = sleepZone == Viewer ? Quarter : Viewer;
            }
            if (t - peekStart >= peekMs) peekStart = -1;
        }
        if (LieBusy || t < lieNext || PostureMoving || dreamRunStart >= 0) return;
        double what = Dice.Range(0, 1);
        if (what < c.SwapChance) ShiftSleep("swap", t);
        else if (what < c.SwapChance + c.PeekChance) ShiftSleep("peek", t);
        else ShiftSleep("move", t);
    }

    /// <summary>He moves once in his sleep: "move" (one to four parts of him), "peek" (eyes a slit, the head up and down again) or "swap".</summary>
    void ShiftSleep(string what, long t)
    {
        var c = settings.Alive.Sleep;
        lie.CopyTo(lieFrom, 0);
        lie.CopyTo(lieTo, 0);
        lieStart = t;
        lieMs = Math.Max(1, Dice.RollMs(c.ShiftMs));
        lieNext = t + lieMs + Dice.RollMs(c.ShiftEveryMs);
        // Often a sigh follows, when he has settled again.
        if (sighStart < 0 && Dice.Chance(c.SighChance)) sighAt = t + lieMs + 500;
        if (what == "swap")
        {
            sleepSwap = !sleepSwap;
            RollLying(LieCount);
        }
        else if (what == "peek")
        {
            peekStart = t;
            peekMs = Math.Max(1, Dice.RollMs(c.PeekMs));
            peekTurn = Dice.Chance(0.6);
            RollLying(2);
        }
        else
        {
            RollLying(1 + Dice.Int(4));
        }
    }

    // How far he has lifted his head to look (0..1).
    float Peek(long t) => Mathf.Min(1f, 1.5f * Bump(t, peekStart, peekMs));

    void LieBody(ref RigPose pose, long t)
    {
        if (!sleepFace) return;
        float inside = (float)RigMath.Smooth01((NowExact - postureAt) / postureMs);
        float On(int i) => lie[i] * inside;
        pose.FrontX += On(LiePaw) * (1f - pose.TuckFront);
        pose.FarFrontX += (On(LieFarPaw) - On(LiePaw)) * (1f - pose.TuckFront);
        pose.HindX += On(LieHind);
        pose.ChestX += On(LieChestX);
        pose.ChestY += On(LieChestY);
        pose.RumpX += On(LieRump);
        pose.Neck += On(LieNeck) * Deg;
        pose.TailCurl += On(LieTail) * Deg;
        pose.TailTip += On(LieTip) * Deg;
        // Looking up: chest and neck go along.
        float peek = Peek(t);
        pose.ChestY -= 30f * peek;
        pose.ChestA -= 4f * Deg * peek;
        pose.Neck -= (posture == "sleep" ? 26f : 10f) * Deg * peek;
    }
}
