using System;
using Godot;

namespace Tobi;

/// <summary>
/// The small movements that are laid over a posture: shaking himself, slapping, kneading, rubbing his cheek, a lashing tail, running in
/// a dream. Only the shapes of the movements; when they happen is decided in Main.Alive.cs and Main.Habits.cs. Everything is a function
/// of time (seconds) and strength (0..1), so the art viewer (tools/rigview) can show it too.
/// </summary>
public static class RigLife
{
    const float Deg = Mathf.Pi / 180f;

    static float Sin(double a) => (float)Math.Sin(a);
    static float Cos(double a) => (float)Math.Cos(a);

    /// <summary>A slow wandering value between about -1 and 1.</summary>
    public static float Drift(double seconds, double seed) =>
        Sin(seconds + seed) * 0.5f + Sin(seconds * 1.73 + seed * 2.1) * 0.3f + Sin(seconds * 0.61 + seed * 0.7) * 0.2f;

    public static void Still(ref RigPose pose, BodyTalkSettings c, double sec, float strength)
    {
        pose.ChestX += strength * (float)c.DriftPx * Drift(sec * 0.62, 1.0);
        pose.RumpX += strength * (float)c.DriftPx * 0.6f * Drift(sec * 0.47, 7.0);
        pose.Neck += strength * (float)c.DriftNeckDeg * Deg * Drift(sec * 0.8, 4.0);
        pose.Head += strength * (float)c.DriftHeadDeg * Deg * Drift(sec * 1.05, 9.0);
    }

    // ---------------------------------------------------------------- shaking himself

    /// <summary>How strongly he shakes at u (0..1 of the whole shake).</summary>
    public static float ShakeStrength(double u) => (float)(RigMath.Smooth01((u - 0.12) / 0.16) * (1.0 - RigMath.Smooth01((u - 0.7) / 0.3)));

    public static void ShakeHead(RigTurnedHead head, ShakeSettings c, double sec, float strength)
    {
        double at = sec * Math.Tau * c.Hz;
        head.Shake = strength * (float)c.HeadDeg * Deg * Sin(at);
        head.ShakeX = strength * (float)c.HeadPx * Sin(at + 0.4);
        head.EarDrag = -strength * (float)(c.EarsDrag * c.HeadDeg) * Deg * Sin(at - 0.9);
        head.EarNearGoal += strength * (float)c.EarsOutDeg * Deg;
        head.EarFarGoal += strength * (float)c.EarsOutDeg * Deg;
    }

    /// <summary>The body follows the head, the tail follows the body.</summary>
    public static void ShakeBody(ref RigPose pose, ShakeSettings c, double sec, float strength)
    {
        double at = sec * Math.Tau * c.Hz;
        pose.ChestX += strength * (float)c.BodyPx * Sin(at - 1.1);
        pose.RumpX += strength * (float)c.BodyPx * 0.8f * Sin(at - 2.3);
        pose.TailTip += strength * (float)c.TailDeg * Deg * Sin(at - 2.8);
        pose.Drop += strength * 8f;
    }

    // ---------------------------------------------------------------- the tail

    /// <summary>Angry: quick strokes with a short rest between them.</summary>
    public static void Lash(ref RigPose pose, TemperSettings c, double sec, float strength)
    {
        double a = sec * Math.Tau * c.LashHz;
        float lash = Sin(a + 0.5 * Math.Sin(a));
        pose.TailCalm *= 1f - strength;
        pose.TailTip += strength * (float)c.LashDeg * Deg * lash;
        pose.TailLean += strength * 6f * Deg * lash;
    }

    /// <summary>Happy: the tail goes up and quivers.</summary>
    public static void Quiver(ref RigPose pose, TailTalkSettings c, double sec, float strength)
    {
        pose.TailLean += strength * (float)c.HappyUpDeg * Deg;
        pose.TailTip += strength * (float)c.QuiverDeg * Deg * Sin(sec * Math.Tau * c.QuiverHz);
    }

    // ---------------------------------------------------------------- paws

    /// <summary>Making biscuits: the front paws press in turn; chest and head go along.</summary>
    public static void Knead(ref RigPose pose, Vector2[] paws, KneadSettings c, double sec, float strength)
    {
        double a = sec * Math.Tau * c.Hz;
        void Press(int leg, double at)
        {
            float up = Math.Max(0f, Sin(at));
            paws[leg] += strength * new Vector2(-(float)c.PushPx * Cos(at), -(float)c.LiftPx * up);
        }
        Press(RigSkeleton.NearFront, a);
        Press(RigSkeleton.FarFront, a + Math.PI);
        pose.ChestX += strength * (float)c.SwayPx * Cos(a);
        pose.ChestY += strength * (float)c.SwayPx * 0.7f * Cos(2 * a);
        pose.Neck += strength * 1.6f * Deg * Cos(2 * a + 0.5);
    }

    /// <summary>He runs in his dream.</summary>
    public static void Dream(ref RigPose pose, Vector2[] paws, DreamSettings c, double sec, float strength)
    {
        double a = sec * Math.Tau * c.Hz;
        for (int i = 0; i < 4; i++) paws[i] += new Vector2(Sin(a - i * 1.4), -0.5f - 0.5f * Cos(a - i * 1.4)) * ((float)c.PawPx * strength);
        pose.TailTip += 10f * Deg * strength * Sin(a * 0.5);
    }

    /// <summary>He leans in and rubs his cheek along.</summary>
    public static void Nuzzle(ref RigPose pose, NuzzleSettings c, double sec, float strength)
    {
        double a = sec * Math.Tau * c.Hz;
        pose.ChestX += strength * (float)c.PushPx * (0.55f + 0.45f * Sin(a));
        pose.Neck += strength * 5f * Deg * Sin(a + 0.9);
    }

    public static float NuzzleTilt(NuzzleSettings c, double sec) => (float)c.TiltDeg * Deg * Sin(sec * Math.Tau * c.Hz + 0.4);

    public static long StrikeMs(PawSwatSettings c, int hits) => c.FirstMs + (Math.Max(1, hits) - 1) * c.NextMs + 240;

    /// <summary>From the shoulder to the place on the canvas he slaps at, as far as his paw can go.</summary>
    public static Vector2 StrikeReach(RigSkeleton skeleton, PawSwatSettings c, Vector2 canvas, out Vector2 shoulder, out float reach)
    {
        RigLegDef leg = skeleton.Legs[RigSkeleton.NearFront];
        shoulder = skeleton.Bones[leg.Upper].Pos;
        reach = (leg.L1 + leg.L2 + leg.PawLength * 0.8f) * (float)c.ReachShare;
        Vector2 to = canvas - shoulder;
        to.X = Math.Max(to.X, reach * 0.35f);
        to.Y = Math.Min(to.Y, reach * 0.55f);
        return to.Normalized() * Mathf.Clamp(to.Length(), reach * 0.6f, reach);
    }

    /// <summary>
    /// One to three quick slaps with the near front paw, ms milliseconds after they began. canvas: what he slaps at; the paw follows it
    /// until it is about to hit (to keeps the aim between frames; zero = none yet).
    /// </summary>
    public static void Strike(ref RigPose pose, RigSkeleton skeleton, PawSwatSettings c, double ms, int hits, Vector2 canvas, ref Vector2 to)
    {
        double raise = c.FirstMs * 0.45, hitsEnd = c.FirstMs + (hits - 1) * c.NextMs, all = StrikeMs(c, hits);
        // weight: how far the paw has left its place on the ground; at: 0 drawn back, 1 at the target.
        float weight = 1f, at;
        if (ms < raise)
        {
            weight = (float)RigMath.Smooth01(ms / raise);
            at = 0f;
        }
        else if (ms < c.FirstMs)
        {
            at = (float)RigMath.Smooth01((ms - raise) / (c.FirstMs - raise) * 1.6);
        }
        else if (ms < hitsEnd)
        {
            double u = (ms - c.FirstMs) / Math.Max(1, c.NextMs) % 1.0;
            at = u < 0.45 ? 1f - 0.8f * (float)RigMath.Smooth01(u / 0.45) : 0.2f + 0.8f * (float)RigMath.Smooth01((u - 0.45) / 0.35);
        }
        else
        {
            at = 1f;
            weight = 1f - (float)RigMath.Smooth01((ms - hitsEnd) / Math.Max(1.0, all - hitsEnd));
        }
        Vector2 aim = StrikeReach(skeleton, c, canvas, out Vector2 shoulder, out float reach);
        if (to == Vector2.Zero || at < 0.6f) to = aim;

        RigLegDef leg = skeleton.Legs[RigSkeleton.NearFront];
        Vector2 back = new Vector2(0.52f, 0.34f) * reach;
        Vector2 paw = back.Lerp(to, at) + new Vector2(0, -0.22f * reach * Mathf.Sin(Mathf.Pi * at));
        float turn = Mathf.Lerp(-22f * Deg, Mathf.Wrap(RigMath.AngleOf(to) - leg.PawAngle, -Mathf.Pi, Mathf.Pi) + 40f * Deg, at);
        Vector2 place = shoulder + paw - leg.StandToe;
        pose.SlapX = Mathf.Lerp(pose.SlapX, place.X, weight);
        pose.SlapY = Mathf.Lerp(pose.SlapY, place.Y, weight);
        pose.SlapPaw = Mathf.Lerp(pose.SlapPaw, turn, weight);
        pose.SlapW = Math.Max(pose.SlapW, weight);
        pose.TuckFront *= 1f - weight;
        pose.ChestX += weight * at * (float)c.LeanPx;
    }
}
