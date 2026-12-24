using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>A smooth way across the screen: maybe a full loop, a half loop at the far side, and back a part of the way.</summary>
public sealed class FlightPath
{
    readonly List<Vector2> points = new();
    readonly List<bool> loops = new();
    readonly List<double> ways = new();

    public double Length => ways.Count > 0 ? ways[^1] : 0.0;

    void Add(Vector2 p, bool loop)
    {
        if (points.Count > 0 && points[^1].DistanceTo(p) < 0.5f) return;
        ways.Add(points.Count == 0 ? 0.0 : ways[^1] + points[^1].DistanceTo(p));
        points.Add(p);
        loops.Add(loop);
    }

    double twistTo;
    int twists;

    /// <summary>Whether he goes round his own way here (corkscrew): how far round, and how wide.</summary>
    public bool Twist(double way, float size, out float phase, out float wide)
    {
        phase = wide = 0f;
        if (twists == 0 || way >= twistTo) return false;
        double u = way / twistTo;
        phase = (float)(Math.Tau * twists * u);
        wide = size * 0.42f * (float)(RigMath.Smooth01(Math.Min(1.0, u / 0.15)) * RigMath.Smooth01(Math.Min(1.0, (1.0 - u) / 0.15)));
        return true;
    }

    /// <summary>One bow from a place and direction to another; room: the whole of it stays in there.</summary>
    public static FlightPath Between(Vector2 from, Vector2 along, Vector2 to, Vector2 alongThere, float size, Rect2? room = null)
    {
        var path = new FlightPath();
        float reach = Math.Max(size * 1.2f, from.DistanceTo(to) * 0.42f);
        Vector2 a = from + along.Normalized() * reach, b = to - alongThere.Normalized() * reach;
        if (room != null)
        {
            a = new Vector2(Mathf.Clamp(a.X, room.Value.Position.X, room.Value.End.X), Mathf.Clamp(a.Y, room.Value.Position.Y, room.Value.End.Y));
            b = new Vector2(Mathf.Clamp(b.X, room.Value.Position.X, room.Value.End.X), Mathf.Clamp(b.Y, room.Value.Position.Y, room.Value.End.Y));
        }
        for (int i = 0; i <= 64; i++) path.Add(from.BezierInterpolate(a, b, to, i / 64f), false);
        return path;
    }

    void Curve(Vector2 a, Vector2 b, float outX, float inX)
    {
        for (int i = 0; i <= 48; i++)
        {
            float u = i / 48f;
            Add(a.BezierInterpolate(a + new Vector2(outX, 0), b - new Vector2(inX, 0), b, u), false);
        }
    }

    // Round a middle, from its lowest point upward: he comes in along side.
    void Loop(Vector2 middle, float r, float side, float turns)
    {
        int n = (int)(64 * turns);
        for (int i = 1; i <= n; i++)
        {
            float a = Mathf.Tau * turns * i / n;
            Add(middle + new Vector2(Mathf.Sin(a) * side, Mathf.Cos(a)) * r, true);
        }
    }

    public static FlightPath Across(Vector2 from, float side, Rect2 area, float size, bool loop, double where, double end, bool twist = false)
    {
        var path = new FlightPath();
        float r = Math.Min(size * 1.35f, area.Size.Y * 0.3f), back = Math.Min(size * 0.95f, area.Size.Y * 0.24f);
        float far = side > 0 ? area.End.X - back : area.Position.X + back;
        Vector2 at = from;
        float room = Math.Abs(far - from.X);
        if (loop && room > size * 5f)
        {
            var low = new Vector2(from.X + side * (size * 1.8f + (room - size * 3.6f) * (float)(0.25 + 0.5 * where)), Mathf.Clamp(from.Y + size * 0.8f, area.Position.Y + 2f * r, area.End.Y));
            path.Curve(at, low, side * Math.Abs(low.X - at.X) * 0.45f, side * Math.Abs(low.X - at.X) * 0.45f);
            path.Loop(low - new Vector2(0, r), r, side, 1f);
            at = low;
        }
        var turn = new Vector2(far, Mathf.Clamp(at.Y + size * (float)(where - 0.4) * 2f, area.Position.Y + 2f * back, area.End.Y));
        float reach = Math.Abs(turn.X - at.X) * 0.45f;
        path.Curve(at, turn, side * reach, side * reach);
        if (twist)
        {
            path.twistTo = path.Length;
            path.twists = Math.Max(1, (int)Math.Round(path.Length / (size * 3.6)));
        }
        path.Loop(turn - new Vector2(0, back), back, side, 0.5f);
        at = turn - new Vector2(0, 2f * back);
        var stop = new Vector2(far - side * Math.Max(size * 2.5f, area.Size.X * (float)end), Mathf.Clamp(at.Y + size * (float)(where - 0.2) * 2f, area.Position.Y + size * 0.3f, area.End.Y - size * 0.5f));
        stop.X = Mathf.Clamp(stop.X, area.Position.X, area.End.X);
        reach = Math.Abs(stop.X - at.X) * 0.45f;
        path.Curve(at, stop, -side * reach, -side * reach);
        return path;
    }

    public void At(double way, out Vector2 point, out Vector2 along, out bool looping)
    {
        int i = ways.BinarySearch(way);
        if (i < 0) i = ~i;
        i = Math.Clamp(i, 1, points.Count - 1);
        double span = ways[i] - ways[i - 1];
        float u = span > 0 ? (float)Math.Clamp((way - ways[i - 1]) / span, 0.0, 1.0) : 0f;
        point = points[i - 1].Lerp(points[i], u);
        Vector2 Dir(int k) => (points[Math.Clamp(k + 1, 1, points.Count - 1)] - points[Math.Clamp(k, 0, points.Count - 2)]).Normalized();
        along = Dir(i - 1).Lerp(Dir(i), u).Normalized();
        looping = loops[i];
    }
}
