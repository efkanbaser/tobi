using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// A stand-in for the real art: the same joints and layers, drawn as simple shaded capsules, so the motion can be judged
/// before the painted layers arrive.
/// </summary>
public static class RigPlaceholder
{
    sealed class Capsule
    {
        public Vector2 A, B;
        public float RadiusA, RadiusB;
        public Color Color;
        public float Stripe;
        public float StripeOffset;
        public float Period = 70f;
    }

    static readonly Vector2 Light = new Vector2(-0.4f, -0.9f).Normalized();
    static readonly Color Orange = new(0.89f, 0.60f, 0.34f);
    static readonly Color Cream = new(0.96f, 0.90f, 0.80f);
    static readonly Color Pink = new(0.93f, 0.62f, 0.62f);
    static readonly Color Ink = new(0.12f, 0.10f, 0.09f);
    static readonly Color Brown = new(0.40f, 0.26f, 0.16f);

    public static RigData Build()
    {
        var data = new RigData { Placeholder = true, FeetLine = 900f };
        // The placeholder far ear is drawn behind the head.
        data.Order = new[]
        {
            "far_hind_thigh", "far_hind_foot", "far_front_upper", "far_front_lower", "tail", "body",
            "near_hind_thigh", "near_hind_foot", "near_front_upper", "near_front_lower", "far_ear", "head", "eye_closed",
        };
        var joints = new Dictionary<string, Vector2>
        {
            ["neck"] = new(1300, 540), ["headPivot"] = new(1480, 490), ["tailRoot"] = new(600, 560), ["tailTip"] = new(330, 330),
            ["nearShoulder"] = new(1235, 600), ["nearElbow"] = new(1215, 742), ["nearWrist"] = new(1262, 858), ["nearFrontToe"] = new(1300, 900),
            ["farShoulder"] = new(1195, 600), ["farElbow"] = new(1148, 745), ["farWrist"] = new(1165, 858), ["farFrontToe"] = new(1197, 900),
            ["nearHip"] = new(720, 610), ["nearKnee"] = new(800, 735), ["nearHock"] = new(735, 830), ["nearHindToe"] = new(790, 900),
            ["farHip"] = new(680, 610), ["farKnee"] = new(750, 735), ["farHock"] = new(660, 830), ["farHindToe"] = new(700, 900),
            ["earBase"] = new(1560, 405), ["eye"] = new(1595, 468),
        };
        foreach (var pair in joints) data.Joints[pair.Key] = pair.Value;
        data.AddMissingBalls();

        Add(data, "far_hind_thigh", HindThigh(joints, "far"), 0.78f);
        Add(data, "far_hind_foot", HindFoot(joints, "far"), 0.78f);
        Add(data, "far_front_upper", FrontUpper(joints, "far"), 0.78f);
        Add(data, "far_front_lower", FrontLower(joints, "far"), 0.78f);
        Add(data, "tail", TailCaps(joints), 0.9f);
        Add(data, "body", BodyCaps(), 1f);
        Add(data, "near_hind_thigh", HindThigh(joints, "near"), 1f);
        Add(data, "near_hind_foot", HindFoot(joints, "near"), 1f);
        Add(data, "near_front_upper", FrontUpper(joints, "near"), 1f);
        Add(data, "near_front_lower", FrontLower(joints, "near"), 1f);
        Add(data, "far_ear", FarEarCaps(), 0.8f);
        Add(data, "head", HeadCaps(), 1f);
        Add(data, "eye_closed", EyeClosedCaps(joints["eye"]), 1f);
        return data;
    }

    static void Add(RigData data, string name, List<Capsule> capsules, float darken) =>
        data.Layers[name] = Render(name, capsules, darken);

    static Capsule Cap(Vector2 a, Vector2 b, float ra, float rb, Color color, float stripe = 0f, float offset = 0f, float period = 70f) =>
        new() { A = a, B = b, RadiusA = ra, RadiusB = rb, Color = color, Stripe = stripe, StripeOffset = offset, Period = period };

    // The sole of a paw rests on the foot line: the end of the capsule sits one radius above the toe point.
    static Vector2 PawEnd(Vector2 toe, float radius) => new(toe.X + 7f, toe.Y - radius);

    static List<Capsule> HindThigh(Dictionary<string, Vector2> j, string side) => new()
    {
        Cap(j[side + "Hip"], j[side + "Knee"], 52, 40, Orange, 0.15f, 0, 60),
        Cap(j[side + "Knee"], j[side + "Hock"], 38, 26, Orange, 0.15f, 120, 60),
    };

    static List<Capsule> HindFoot(Dictionary<string, Vector2> j, string side) => new()
    {
        Cap(j[side + "Hock"], PawEnd(j[side + "HindToe"], 24), 26, 24, Orange),
    };

    static List<Capsule> FrontUpper(Dictionary<string, Vector2> j, string side) => new()
    {
        Cap(j[side + "Shoulder"], j[side + "Elbow"], 46, 34, Orange, 0.15f, 0, 60),
    };

    static List<Capsule> FrontLower(Dictionary<string, Vector2> j, string side) => new()
    {
        Cap(j[side + "Elbow"], j[side + "Wrist"], 32, 25, Orange),
        Cap(j[side + "Wrist"], PawEnd(j[side + "FrontToe"], 24), 25, 24, Cream),
    };

    static List<Capsule> TailCaps(Dictionary<string, Vector2> j)
    {
        Vector2 p0 = j["tailRoot"], p1 = new(430, 575), p2 = new(315, 470), p3 = j["tailTip"];
        var list = new List<Capsule>();
        const int Segments = 30;
        Vector2 previous = p0 + new Vector2(60, 15);
        float traveled = 0f;
        for (int i = 0; i <= Segments; i++)
        {
            float t = i / (float)Segments, u = 1f - t;
            Vector2 p = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
            float radius = Mathf.Lerp(34f, 22f, t);
            Color color = i >= Segments - 4 ? Brown : Orange;
            list.Add(Cap(previous, p, radius, radius, color, 0.3f, traveled, 60));
            traveled += previous.DistanceTo(p);
            previous = p;
        }
        return list;
    }

    static List<Capsule> BodyCaps() => new()
    {
        Cap(new Vector2(700, 600), new Vector2(1260, 600), 145, 145, Orange, 0.2f, 0, 80),
        Cap(new Vector2(790, 690), new Vector2(1190, 690), 45, 45, Cream),
    };

    static List<Capsule> HeadCaps() => new()
    {
        Cap(new Vector2(1300, 545), new Vector2(1470, 490), 100, 96, Orange, 0.12f, 0, 60),
        Cap(new Vector2(1480, 490), new Vector2(1640, 505), 118, 102, Orange, 0.15f, 0, 60),
        Cap(new Vector2(1690, 522), new Vector2(1700, 522), 45, 40, Cream),
        Cap(new Vector2(1738, 512), new Vector2(1738, 512), 12, 12, Pink),
        Cap(new Vector2(1465, 410), new Vector2(1480, 300), 44, 8, Orange),
        Cap(new Vector2(1468, 405), new Vector2(1480, 330), 24, 4, Pink),
        Cap(new Vector2(1595, 468), new Vector2(1595, 468), 15, 15, Ink),
        Cap(new Vector2(1600, 462), new Vector2(1600, 462), 5, 5, new Color(1f, 1f, 1f)),
    };

    static List<Capsule> FarEarCaps() => new()
    {
        Cap(new Vector2(1555, 410), new Vector2(1585, 305), 40, 8, Orange),
        Cap(new Vector2(1558, 405), new Vector2(1583, 330), 22, 4, Pink),
    };

    static List<Capsule> EyeClosedCaps(Vector2 eye) => new()
    {
        Cap(eye, eye, 19, 19, Orange),
        Cap(eye + new Vector2(-17, 4), eye + new Vector2(17, 4), 4, 4, Ink),
    };

    // Draws the capsules (back to front, shaded like lit tubes) into a cropped straight-alpha layer.
    static RigLayerImage Render(string name, List<Capsule> capsules, float darken)
    {
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach (Capsule c in capsules)
        {
            float r = Math.Max(c.RadiusA, c.RadiusB) + 5f;
            minX = Math.Min(minX, Math.Min(c.A.X, c.B.X) - r);
            minY = Math.Min(minY, Math.Min(c.A.Y, c.B.Y) - r);
            maxX = Math.Max(maxX, Math.Max(c.A.X, c.B.X) + r);
            maxY = Math.Max(maxY, Math.Max(c.A.Y, c.B.Y) + r);
        }
        int ox = (int)Math.Floor(minX), oy = (int)Math.Floor(minY);
        int w = (int)Math.Ceiling(maxX) - ox + 1, h = (int)Math.Ceiling(maxY) - oy + 1;
        var accum = new float[w * h * 4];

        foreach (Capsule c in capsules)
        {
            Vector2 ab = c.B - c.A;
            float lengthSquared = ab.LengthSquared(), length = Mathf.Sqrt(lengthSquared);
            float reach = Math.Max(c.RadiusA, c.RadiusB) + 2f;
            int x0 = Math.Max(0, (int)Math.Floor(Math.Min(c.A.X, c.B.X) - reach) - ox);
            int x1 = Math.Min(w - 1, (int)Math.Ceiling(Math.Max(c.A.X, c.B.X) + reach) - ox);
            int y0 = Math.Max(0, (int)Math.Floor(Math.Min(c.A.Y, c.B.Y) - reach) - oy);
            int y1 = Math.Min(h - 1, (int)Math.Ceiling(Math.Max(c.A.Y, c.B.Y) + reach) - oy);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(ox + x + 0.5f, oy + y + 0.5f);
                    float t = lengthSquared < 0.0001f ? 0f : Mathf.Clamp((p - c.A).Dot(ab) / lengthSquared, 0f, 1f);
                    Vector2 closest = c.A + ab * t;
                    float radius = Mathf.Lerp(c.RadiusA, c.RadiusB, t);
                    Vector2 away = p - closest;
                    float distance = away.Length();
                    float coverage = Mathf.Clamp(radius - distance + 0.5f, 0f, 1f);
                    if (coverage <= 0f) continue;

                    Vector2 normal = radius > 0.01f ? away / radius : Vector2.Zero;
                    if (normal.LengthSquared() > 1f) normal = normal.Normalized();
                    float lit = Mathf.Clamp(0.5f + 0.5f * normal.Dot(Light), 0f, 1f);
                    float shade = (0.6f + 0.5f * lit) * darken;
                    if (c.Stripe > 0f)
                    {
                        float wave = 0.5f + 0.5f * Mathf.Sin((c.StripeOffset + t * length) / c.Period * Mathf.Tau);
                        shade *= 1f - c.Stripe * RigMath.Smooth01((wave - 0.55f) / 0.3f);
                    }

                    int i = (y * w + x) * 4;
                    float keep = 1f - coverage;
                    accum[i] = Math.Min(1f, c.Color.R * shade) * coverage + accum[i] * keep;
                    accum[i + 1] = Math.Min(1f, c.Color.G * shade) * coverage + accum[i + 1] * keep;
                    accum[i + 2] = Math.Min(1f, c.Color.B * shade) * coverage + accum[i + 2] * keep;
                    accum[i + 3] = coverage + accum[i + 3] * keep;
                }
            }
        }

        var rgba = new byte[w * h * 4];
        for (int i = 0; i < accum.Length; i += 4)
        {
            float a = accum[i + 3];
            if (a <= 0.002f) continue;
            rgba[i] = (byte)Mathf.Clamp(accum[i] / a * 255f, 0f, 255f);
            rgba[i + 1] = (byte)Mathf.Clamp(accum[i + 1] / a * 255f, 0f, 255f);
            rgba[i + 2] = (byte)Mathf.Clamp(accum[i + 2] / a * 255f, 0f, 255f);
            rgba[i + 3] = (byte)Mathf.Clamp(a * 255f, 0f, 255f);
        }
        return new RigLayerImage { Name = name, Width = w, Height = h, Offset = new Vector2I(ox, oy), Rgba = rgba };
    }
}
