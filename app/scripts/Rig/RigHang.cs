using System;
using Godot;

namespace Tobi;

/// <summary>What he is held by.</summary>
public enum RigGrip { None, Body, Scruff, Head, Tail, FrontPaw, HindPaw }

/// <summary>
/// He hangs from the point he is held by: that point stays under the cursor and the rest of him swings below it like a pendulum.
/// Works on the finished picture (every vertex is turned around the point), so any posture can hang.
/// </summary>
public sealed class RigHang
{
    public RigGrip Grip;
    /// <summary>The leg he is held by, or the piece of the tail (0 = root).</summary>
    public int Part;
    /// <summary>Where the hand is, in pixels from the ground point.</summary>
    public Vector2 To;
    /// <summary>1: he hangs; 0: he stands by himself.</summary>
    public float Weight;
    /// <summary>How far the picked point still is from the hand (it slides there).</summary>
    public Vector2 Slip;
    public float Angle { get; private set; }

    float speed, rest;
    bool settled, loose;

    public void Begin(RigGrip grip, int part)
    {
        Grip = grip;
        Part = part;
        Weight = 1f;
        Angle = speed = rest = 0f;
        Slip = Vector2.Zero;
        settled = loose = false;
    }

    /// <summary>He was not upright when he was picked (on a wall): he swings down from there.</summary>
    public void StartAt(float angle)
    {
        Angle = rest = angle;
        loose = angle != 0f;
    }

    /// <summary>The point of the art he is held by.</summary>
    public Vector2 Point(RigCat cat)
    {
        RigSkeleton s = cat.Skeleton;
        switch (Grip)
        {
            case RigGrip.Scruff: return s.Bones[RigSkeleton.Neck].Carry(Nape(s));
            case RigGrip.Head: return s.Bones[RigSkeleton.Head].Carry(s.RestHeadPivot + new Vector2(70, -90));
            case RigGrip.Tail: return s.Bones[s.TailFirst + Part].End;
            case RigGrip.FrontPaw:
            case RigGrip.HindPaw: return cat.Legs[Part].Ball;
            default: return s.Bones[s.Middle].Pos;
        }
    }

    public static Vector2 Nape(RigSkeleton s) => s.RestNeck.Lerp(s.RestHeadPivot, 0.1f) + new Vector2(-55, -50);

    /// <summary>The body swings on. push: how the hand speeds up sideways, in sizes per second squared.</summary>
    public void Swing(double dt, float push, RigHangSettings c)
    {
        if (Weight <= 0f) return;
        float goal = Grip is RigGrip.Body or RigGrip.None ? 0f : rest;
        double w = Math.Tau * c.Hz, damping = Grip == RigGrip.Scruff ? c.ScruffDamping : c.Damping;
        int parts = Math.Max(1, (int)Math.Ceiling(dt / 0.004));
        float h = (float)(dt / parts);
        for (int i = 0; i < parts; i++)
        {
            speed += (float)(w * w * Math.Sin(Mathf.Clamp(goal - Angle, -1.5f, 1.5f)) + push * c.Push - 2.0 * damping * w * speed) * h;
            Angle += speed * h;
        }
        if (loose && Math.Abs(Angle - goal) < 0.8f) loose = false;
        Angle = Mathf.Clamp(Angle, goal - (float)c.MostRad - (loose ? 2f : 0f), goal + (float)c.MostRad + (settled ? 0f : 2f));
    }

    /// <summary>from: the picked point where the picture has it; middle: the middle of his body there.</summary>
    public void Aim(Vector2 from, Vector2 middle)
    {
        Vector2 way = middle - from;
        if (way.LengthSquared() < 1f) return;
        float angle = Mathf.Pi * 0.5f - RigMath.AngleOf(way);
        // The short way round, seen from where he hangs now.
        rest = Angle + Mathf.Wrap(angle - Angle, -Mathf.Pi, Mathf.Pi);
        if (Math.Abs(rest - Angle) < 0.3f) settled = true;
    }
}

/// <summary>How he swings when he is carried (settings.json "rig.hang").</summary>
public sealed class RigHangSettings
{
    public double Hz { get; set; } = 1.05;
    public double Damping { get; set; } = 0.2;
    /// <summary>Held by the scruff he goes limp: he hardly swings.</summary>
    public double ScruffDamping { get; set; } = 0.5;
    public double Push { get; set; } = 1.3;
    public double MostRad { get; set; } = 1.1;
    /// <summary>How long the picked point takes to slide under the cursor, and he to come upright when he is let go.</summary>
    public double SlipSec { get; set; } = 0.09;
    public double LetGoSec { get; set; } = 0.24;
    /// <summary>How high the hand is above his ground point, in sizes: scruff, head, tail, front paw, hind paw.</summary>
    public double[] Heights { get; set; } = { 0.95, 1.1, 1.3, 1.3, 1.25 };
    /// <summary>How close to a part the cursor has to be, in sizes: scruff, head, tail, paws.</summary>
    public double[] Reach { get; set; } = { 0.13, 0.2, 0.11, 0.13 };
}
