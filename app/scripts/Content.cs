using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>Hit region computations. On Windows nothing outside the region is drawn, so it must cover everything visible.</summary>
public static class Region
{
    public static Vector2[] Compute(Vector2[] points, bool mirrored, Vector2[] extra)
    {
        var list = new List<Vector2>(points.Length + 4);
        foreach (var n in points) list.Add(mirrored ? new Vector2(-n.X, n.Y) : n);
        if (extra != null) list.AddRange(extra);
        Vector2[] hull = Geometry2D.ConvexHull(list.ToArray());
        var wide = Geometry2D.OffsetPolygon(hull, 2f, Geometry2D.PolyJoinType.Round);
        return wide.Count > 0 ? wide[0] : hull;
    }

    /// <summary>Like Compute, but the points are first scaled around (0, pivotY) and copied pad pixels to both sides.</summary>
    public static Vector2[] Compute(Vector2[] points, bool mirrored, Vector2[] extra, float scaleX, float scaleY, float pad, float pivotY)
    {
        var list = new List<Vector2>(points.Length * 3 + 4);
        foreach (var n in points)
        {
            float x = (mirrored ? -n.X : n.X) * scaleX;
            float y = pivotY + (n.Y - pivotY) * scaleY;
            list.Add(new Vector2(x, y));
            if (pad > 0)
            {
                list.Add(new Vector2(x - pad, y));
                list.Add(new Vector2(x + pad, y));
            }
        }
        if (extra != null) list.AddRange(extra);
        Vector2[] hull = Geometry2D.ConvexHull(list.ToArray());
        var wide = Geometry2D.OffsetPolygon(hull, 2f, Geometry2D.PolyJoinType.Round);
        return wide.Count > 0 ? wide[0] : hull;
    }

    /// <summary>Area covered by the heart that rises above the head when petted.</summary>
    public static Vector2[] HeartBox(int size)
    {
        float u = size / 160f;
        return new[]
        {
            new Vector2(2 * u, -221 * u), new Vector2(56 * u, -221 * u),
            new Vector2(2 * u, -159 * u), new Vector2(56 * u, -159 * u),
        };
    }

    /// <summary>Bounding box of the shadow ellipse.</summary>
    public static void AddShadow(List<Vector2> list, float shadow, float u)
    {
        if (shadow <= 0) return;
        float g = (shadow / 2f + 6) * u;
        list.Add(new Vector2(-g, -13 * u));
        list.Add(new Vector2(g, -13 * u));
        list.Add(new Vector2(-g, 0));
        list.Add(new Vector2(g, 0));
    }
}

public static class ColorUtil
{
    /// <summary>Color with premultiplied alpha (for the PremultAlpha draw material).</summary>
    public static Color Premultiplied(int r, int g, int b, float alpha)
    {
        alpha = Mathf.Clamp(alpha, 0f, 1f);
        return new Color(r / 255f * alpha, g / 255f * alpha, b / 255f * alpha, alpha);
    }
}

/// <summary>What he can do, from content/tobi/tobi.json: activities and the steps between two states. How it looks is up to the rig.</summary>
public sealed class Content
{
    readonly ContentDefinition definition;

    public Content()
    {
        definition = JsonFile.Read<ContentDefinition>("res://content/tobi/tobi.json")
            ?? throw new InvalidOperationException("content/tobi/tobi.json could not be read.");
    }

    public ActivityDefinition Activity(string id) =>
        id != null && definition.Activities.TryGetValue(id, out var a) ? a : null;

    /// <summary>The transition between two states (either direction); reversed = it plays backwards. Null when there is none.</summary>
    public TransitionDefinition FindTransition(string from, string to, out bool reversed)
    {
        reversed = false;
        if (definition.Transitions == null) return null;
        foreach (TransitionDefinition t in definition.Transitions)
        {
            if (t.Pose == null || t.Frames == null || t.Frames.Length == 0) continue;
            if (t.From == from && t.To == to) return t;
            if (t.From == to && t.To == from)
            {
                reversed = true;
                return t;
            }
        }
        return null;
    }
}

public sealed class ContentDefinition
{
    public Dictionary<string, ActivityDefinition> Activities { get; set; } = new();
    public List<TransitionDefinition> Transitions { get; set; } = new();
}

public sealed class TransitionDefinition
{
    public string From { get; set; }
    public string To { get; set; }
    public string Pose { get; set; }
    public int[] Frames { get; set; }
}

public sealed class ActivityDefinition
{
    public string Pose { get; set; }
    public int[] Steps { get; set; }
    public bool Meow { get; set; }
    public HopDefinition Hop { get; set; }
}

public sealed class HopDefinition
{
    public int StartMs { get; set; }
    public int DurationMs { get; set; } = 1;
    public double Height { get; set; }
}
