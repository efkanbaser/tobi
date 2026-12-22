using System;
using Godot;

namespace Tobi;

/// <summary>
/// The classic anger mark (four bent strokes, like a throbbing vein) beside his forehead. Drawn like the heart: a filled shape with a
/// light rim, normal alpha blending.
/// </summary>
public partial class AngerMark : Node2D
{
    static readonly Color Red = new(0.91f, 0.16f, 0.17f), Rim = new(1f, 0.965f, 0.95f);
    static readonly Vector2[][] Strokes = Build(0f), Rims = Build(2f);

    float shownAlpha, shownScale, shownTurn;

    /// <summary>scale: half the width of the mark in pixels.</summary>
    public void Set(float alpha, float scale, float turn, Vector2 at)
    {
        Visible = alpha > 0.004f;
        Position = at;
        if (alpha == shownAlpha && scale == shownScale && turn == shownTurn) return;
        shownAlpha = alpha;
        shownScale = scale;
        shownTurn = turn;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (shownAlpha <= 0.004f) return;
        DrawSetTransform(Vector2.Zero, shownTurn, Vector2.One * (shownScale / 20f));
        foreach (Vector2[] stroke in Rims) Fill(stroke, Rim with { A = shownAlpha });
        foreach (Vector2[] stroke in Strokes) Fill(stroke, Red with { A = shownAlpha });
        DrawSetTransform(Vector2.Zero);
    }

    void Fill(Vector2[] shape, Color color)
    {
        DrawColoredPolygon(shape[..^1], color);
        DrawPolyline(shape, color, 0.7f, true);
    }

    // Each stroke comes in from outside, bends near the middle and goes out again, thick at the bend, with round ends.
    static Vector2[][] Build(float rim)
    {
        const int Parts = 16, Cap = 6;
        Vector2 a = new(5.2f, -18.6f), bend = new(4.2f, -4.2f), b = new(18.6f, -5.2f);
        var all = new Vector2[4][];
        for (int k = 0; k < 4; k++)
        {
            var shape = new System.Collections.Generic.List<Vector2>();
            void Side(float t, float angle)
            {
                float s = 1f - t;
                Vector2 at = s * s * a + 2f * s * t * bend + t * t * b;
                Vector2 way = (2f * s * (bend - a) + 2f * t * (b - bend)).Normalized();
                float half = 1.5f + 1.7f * Mathf.Sin(Mathf.Pi * t) + rim;
                shape.Add((at + way.Rotated(angle) * half).Rotated(k * Mathf.Pi * 0.5f));
            }
            for (int i = 0; i <= Parts; i++) Side(i / (float)Parts, Mathf.Pi * 0.5f);
            for (int i = 1; i < Cap; i++) Side(1f, Mathf.Pi * (0.5f - i / (float)Cap));
            for (int i = Parts; i >= 0; i--) Side(i / (float)Parts, -Mathf.Pi * 0.5f);
            for (int i = 1; i < Cap; i++) Side(0f, -Mathf.Pi * (0.5f + i / (float)Cap));
            shape.Add(shape[0]);
            all[k] = shape.ToArray();
        }
        return all;
    }
}

/// <summary>The fly that annoys him: a dark dot with two blurred wings.</summary>
public partial class Fly : Node2D
{
    float size;
    bool wingsUp;

    public void Set(Vector2 at, float dot)
    {
        Visible = true;
        Position = at;
        size = dot;
        wingsUp = !wingsUp;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (size <= 0f) return;
        float lift = wingsUp ? 0.9f : 0.35f;
        var wing = new Color(0.82f, 0.86f, 0.92f, 0.5f);
        DrawSetTransform(new Vector2(-size * 0.75f, -size * lift), 0.6f, new Vector2(1f, 0.5f));
        DrawCircle(Vector2.Zero, size * 0.85f, wing);
        DrawSetTransform(new Vector2(size * 0.75f, -size * lift), -0.6f, new Vector2(1f, 0.5f));
        DrawCircle(Vector2.Zero, size * 0.85f, wing);
        DrawSetTransform(Vector2.Zero);
        DrawCircle(Vector2.Zero, size * 0.72f, new Color(0.08f, 0.08f, 0.1f));
        DrawArc(Vector2.Zero, size * 0.72f, 0f, Mathf.Tau, 14, new Color(0.08f, 0.08f, 0.1f), 0.8f, true);
    }
}
