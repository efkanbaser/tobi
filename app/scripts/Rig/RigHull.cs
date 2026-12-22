using System;
using Godot;

namespace Tobi;

/// <summary>
/// A cheap convex region around many points: the farthest point in 16 directions. The polygon always contains every point
/// that was added, and it is only rebuilt when the points leave it or become much smaller than it.
/// </summary>
public sealed class RigHull
{
    const int Sides = 16;
    readonly Vector2[] normals = new Vector2[Sides];
    readonly float[] now = new float[Sides];
    readonly float[] held = new float[Sides];
    Vector2[] polygon;

    public RigHull()
    {
        for (int i = 0; i < Sides; i++) normals[i] = new Vector2(Mathf.Cos(Mathf.Tau * i / Sides), Mathf.Sin(Mathf.Tau * i / Sides));
    }

    public Vector2[] Polygon => polygon;

    public void Begin() => Array.Fill(now, float.NegativeInfinity);

    public void Add(Vector2 point)
    {
        for (int i = 0; i < Sides; i++)
        {
            float d = point.X * normals[i].X + point.Y * normals[i].Y;
            if (d > now[i]) now[i] = d;
        }
    }

    /// <summary>The polygon for the added points; the same array as before while it still fits.</summary>
    public Vector2[] End(float epsilon)
    {
        bool rebuild = polygon == null;
        for (int i = 0; i < Sides && !rebuild; i++) rebuild = now[i] > held[i] - 1f || held[i] - now[i] > 2f * epsilon + 1f;
        if (!rebuild) return polygon;
        for (int i = 0; i < Sides; i++) held[i] = now[i] + epsilon + 1f;
        polygon = new Vector2[Sides];
        float det = Mathf.Sin(Mathf.Tau / Sides);
        for (int i = 0; i < Sides; i++)
        {
            int j = (i + 1) % Sides;
            Vector2 a = normals[i], b = normals[j];
            polygon[i] = new Vector2((held[i] * b.Y - held[j] * a.Y) / det, (a.X * held[j] - b.X * held[i]) / det);
        }
        return polygon;
    }
}
