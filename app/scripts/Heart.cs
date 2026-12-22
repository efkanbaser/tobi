using Godot;

namespace Tobi;

/// <summary>
/// The heart that rises above the head and fades when petted (as in the old version).
/// Drawn with normal alpha blending so edge smoothing works correctly.
/// </summary>
public partial class Heart : Node2D
{
    static readonly Vector2[] Shape = BuildPoints(false);
    static readonly Vector2[] Outline = BuildPoints(true);

    int frame = -1, heartSize = 150;

    /// <summary>Size of the heart relative to normal (a sleepy pet has a small one). Takes effect with the next frame.</summary>
    public float HeartScale { get; set; } = 1f;

    public void SetFrame(int newFrame, int newSize)
    {
        if (newFrame == frame && newSize == heartSize) return;
        frame = newFrame;
        heartSize = newSize;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (frame < 0) return;
        float u = heartSize / 160f;
        var pos = new Vector2(29 + Mathf.Sin(frame * .099f) * 3, -168 - frame * .602f) * u;
        float grow = Mathf.Min(1f, .5f + frame * .066f) * u * HeartScale;
        float alpha = Mathf.Clamp((59 - frame) * 12, 0, 255) / 255f;
        DrawSetTransform(pos, 0, new Vector2(grow, grow));
        DrawPolyline(Outline, new Color(1f, 248 / 255f, 246 / 255f, alpha), 2f, true);
        DrawColoredPolygon(Shape, new Color(1f, 88 / 255f, 122 / 255f, alpha));
        DrawSetTransform(Vector2.Zero);
    }

    static Vector2[] BuildPoints(bool closed)
    {
        var a = new[] { new Vector2(0, 7), new Vector2(-23, -5), new Vector2(-7, -17), new Vector2(0, -8) };
        var b = new[] { new Vector2(0, -8), new Vector2(7, -17), new Vector2(23, -5), new Vector2(0, 7) };
        const int segments = 16;
        var points = new Vector2[segments * 2 + (closed ? 1 : 0)];
        for (int i = 0; i < segments; i++)
        {
            float t = i / (float)segments;
            points[i] = Bezier(a, t);
            points[segments + i] = Bezier(b, t);
        }
        if (closed) points[^1] = points[0];
        return points;
    }

    static Vector2 Bezier(Vector2[] p, float t)
    {
        float s = 1 - t;
        return s * s * s * p[0] + 3 * s * s * t * p[1] + 3 * s * t * t * p[2] + t * t * t * p[3];
    }
}
