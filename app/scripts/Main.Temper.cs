using System;
using Godot;

namespace Tobi;

/// <summary>
/// His temper: things that annoy him add up, and when it is too much he gets angry and shows it: the anger mark beside his forehead,
/// ears laid back, narrow eyes, a lashing tail and a complaint. It passes after a few seconds. Numbers: settings.json "alive.temper".
/// </summary>
public partial class Main
{
    double temper;                 // 0 calm .. 1 angry
    long temperAt, angryUntil, hissUntil, markAt;
    string angryWhy = "";
    bool angerShake;               // when it is over he shakes it off
    float markSide = 1f;
    AngerMark angerMark;

    // Being carried.
    bool carried, pressedOnSleeper;
    long carriedSince, carryLimitMs, carryTurnAt;
    int carryWay, carryTurns, carryFromX;

    bool IsAngry(long t) => t < angryUntil;

    /// <summary>Something annoys him by this much (1 = enough to make him angry at once).</summary>
    void Annoy(double amount, string why, long t)
    {
        if (!Alive || amount <= 0) return;
        temper = Math.Max(0.0, temper - (t - temperAt) / 1000.0 / Math.Max(1.0, settings.Alive.Temper.ForgetSec));
        temperAt = t;
        temper += amount;
        if (temper < 1.0) return;
        BeginAngry(t, why, true);
    }

    void BeginAngry(long t, string why, bool complain)
    {
        if (!Alive) return;
        var c = settings.Alive.Temper;
        bool already = IsAngry(t);
        temper = 0.35;             // he stays touchy for a while
        temperAt = t;
        angryUntil = Math.Max(angryUntil, t + Dice.RollMs(c.AngryMs));
        hissUntil = t + c.HissMs;
        markAt = t;
        angryWhy = why;
        angerShake = Dice.Chance(settings.Alive.Shake.AfterAngerChance);
        slowBlinkUntil = 0;
        if (complain)
        {
            sounds.EndPurr(settings.PetLimit.PurrCutMs / 1000.0);
            sounds.Say("complaint", force: true);
        }
        if (already) return;
        brain.LogEvent("Angry", why);
        brain.Diary.Tell("angry", "angry." + (why.StartsWith("petted") ? "petted" : why.StartsWith("picked up while") ? "woken" : why.StartsWith("shaken") ? "shaken"
            : why.StartsWith("carried") ? "carried" : why.StartsWith("grabbed") ? "grabbed" : why.StartsWith("dropped") ? "dropped" : why.StartsWith("teased") ? "teased" : "bad"));
    }

    void StepTemper(long t)
    {
        if (IsSleeping(t)) angryUntil = 0;     // he slept on it
        if (angryUntil == 0 || IsAngry(t)) return;
        angryUntil = 0;
        if (angerShake && !pressed && !walking && activity == null && !IsSleeping(t)) PlanShake(t + 250);
        angerShake = false;
    }

    /// <summary>He was lifted: from now on it counts how long he is carried and how roughly.</summary>
    void NoteLift(long t, bool wasAsleep)
    {
        if (!Alive) return;
        carried = true;
        carriedSince = t;
        carryLimitMs = Dice.RollMs(settings.Alive.Temper.CarryMs);
        carryWay = carryTurns = 0;
        carryFromX = Hand.X;
        carryTurnAt = t;
        if (wasAsleep) Annoy(settings.Alive.Temper.WokenByLifting, "picked up while he was asleep", t);
    }

    void NoteCarry(long t)
    {
        if (!Alive) return;
        if (!carried) NoteLift(t, false);
        var c = settings.Alive.Temper;
        int x = Hand.X, way = Math.Sign(x - carryFromX);
        if (way != 0 && way != carryWay && Math.Abs(x - carryFromX) > c.ShakePx)
        {
            carryTurns = t - carryTurnAt < c.ShakeMs / Math.Max(1, c.ShakeTurns) * 2 ? carryTurns + 1 : 1;
            carryWay = way;
            carryTurnAt = t;
        }
        // The turning point goes along while he moves on in the same direction.
        if (way == carryWay) carryFromX = x;
        if (carryTurns > c.ShakeTurns)
        {
            carryTurns = 0;
            Annoy(c.Shaken, "shaken about while he was carried", t);
        }
        if (Limp || t - carriedSince < carryLimitMs) return;
        carriedSince = t;
        Annoy(c.CarriedTooLong, "carried around for too long", t);
    }

    /// <summary>The anger mark: pops in, throbs, fades out. Beside his forehead, on the side he faces.</summary>
    void ShowAngerMark(long t)
    {
        if (rigView == null) return;
        if (angerMark == null)
        {
            if (!IsAngry(t)) return;
            angerMark = new AngerMark();
            rigView.AddChild(angerMark);
        }
        var c = settings.Alive.Temper;
        double since = t - markAt, left = angryUntil - t;
        float alpha = left <= 0 ? 0f : (float)Math.Min(1.0, left / Math.Max(1, c.MarkOutMs));
        if (alpha <= 0f)
        {
            if (angerMark.Visible) angerMark.Set(0f, 1f, 0f, Vector2.Zero);
            return;
        }
        // In with a little overshoot, then a throb like a pulse: quick out, slow back.
        double pop = Math.Clamp(since / Math.Max(1, c.MarkInMs), 0.0, 1.0), back = pop - 1.0;
        double grown = 1.0 + 2.7 * back * back * back + 1.7 * back * back;
        double beat = Math.Max(0.0, since - c.MarkInMs) / Math.Max(1, c.MarkThrobMs) % 1.0;
        double throb = c.MarkThrob * (beat < 0.22 ? RigMath.Smooth01(beat / 0.22) : 1.0 - RigMath.Smooth01((beat - 0.22) / 0.78));
        markSide = Mathf.MoveToward(markSide, sideMirrored ? -1f : 1f, aliveDt * 7f);
        Vector2 at = actor.HeadTop + new Vector2(markSide * (float)c.MarkAside, (float)c.MarkUp) * catSize;
        angerMark.Set(alpha, (float)(catSize * c.MarkSizes * 0.5 * grown * (1.0 + throb)), 0.12f * markSide, at);
    }

    /// <summary>The corners of the mark, for windows that only draw inside their click region.</summary>
    void AddAngerPoints(RigHull hull)
    {
        if (angerMark is not { Visible: true }) return;
        float half = (float)(catSize * settings.Alive.Temper.MarkSizes * 0.75);
        foreach (int x in new[] { -1, 1 })
        {
            foreach (int y in new[] { -1, 1 }) hull.Add(angerMark.Position + new Vector2(x, y) * half);
        }
    }
}
