using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Tobi;

/// <summary>
/// Paw prints. The prints Tobi leaves behind while walking are drawn in a separate transparent window.
/// The window is a thin strip as wide as the screen being walked on. Clicks go through it; where that is not possible,
/// they are captured only on the prints.
/// </summary>
public partial class PawPrints : Node2D
{
    sealed class Footprint
    {
        public Vector2 Pos;   // inside the window, top-left corner of the print
        public int Size, Facing;
        public long Born;
    }

    static readonly Rect2[] Toes =
    {
        new(-6, 0, 12, 8), new(-9, -4, 4, 5), new(-4, -8, 4, 6), new(1, -8, 4, 6), new(6, -4, 4, 5),
    };
    static readonly Vector2[][] Fills = Toes.Select(r => Ellipse(r, false)).ToArray();
    static readonly Vector2[][] Outlines = Toes.Select(r => Ellipse(r, true)).ToArray();
    static readonly Vector2[] Empty = { Vector2.Zero, new(1, 0), new(0, 1) };

    readonly List<Footprint> marks = new();
    Window window;
    PawPrintSettings cfg = new();
    Rect2I strip;
    bool clicksPass;

    public static PawPrints Create(Node parent, PawPrintSettings cfg)
    {
        var window = new Window
        {
            Title = Strings.T("prints.windowTitle"),
            Borderless = true,
            Transparent = true,
            TransparentBg = true,
            AlwaysOnTop = true,
            Unfocusable = true,
            Unresizable = true,
            Size = new Vector2I(2, 2),
            Position = Vector2I.Zero,
        };
        var layer = new PawPrints { cfg = cfg ?? new PawPrintSettings(), window = window };
        window.AddChild(layer);
        parent.AddChild(window);
        layer.UpdateHitRegion();
        return layer;
    }

    public void PrepareWindow(IPlatform platform)
    {
        platform.PrepareWindow(window);
        // Only Tobi's own window waits for the screen refresh; more waiting windows would slow him down.
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled, window.GetWindowId());
        clicksPass = platform.SetClickThrough(window, true);
        if (clicksPass) window.MousePassthroughPolygon = Array.Empty<Vector2>();
    }

    /// <summary>At the start of a walk, places the strip as wide as the screen, just above the ground line.</summary>
    public void BeginWalk(Rect2I screen, int ground, int catSize)
    {
        marks.Clear();
        int printSize = Math.Max(cfg.MinSize, catSize / 10);
        int h = printSize + 8;
        strip = new Rect2I(screen.Position.X, ground - h, screen.Size.X, h);
        window.Size = strip.Size;
        window.Position = strip.Position;
        UpdateHitRegion();
        QueueRedraw();
    }

    public void Add(Vector2I screenPos, int printSize, int facing, long t)
    {
        marks.Add(new Footprint
        {
            Pos = new Vector2(screenPos.X - strip.Position.X, screenPos.Y - strip.Position.Y),
            Size = printSize,
            Facing = facing,
            Born = t,
        });
        UpdateHitRegion();
        QueueRedraw();
    }

    public void Clear()
    {
        if (marks.Count == 0) return;
        marks.Clear();
        UpdateHitRegion();
        QueueRedraw();
    }

    public void Tick(long t)
    {
        if (marks.Count == 0) return;
        int before = marks.Count;
        marks.RemoveAll(mark => t - mark.Born >= cfg.LifeMs);
        if (marks.Count != before) UpdateHitRegion();
        // The oldest print is the first; until it starts to fade nothing changes.
        if (marks.Count != before || t - marks[0].Born >= cfg.LifeMs - cfg.FadeMs) QueueRedraw();
    }

    public override void _Draw()
    {
        long t = Main.Now;
        foreach (var mark in marks)
        {
            long age = t - mark.Born;
            float opacity = cfg.Opacity / 255f;
            long fadeStart = cfg.LifeMs - cfg.FadeMs;
            if (age > fadeStart) opacity *= Smooth((cfg.LifeMs - age) / (float)Math.Max(1, cfg.FadeMs));
            if (opacity <= 0) continue;
            float s = mark.Size;
            DrawSetTransform(mark.Pos + new Vector2(s / 2, s / 2), Mathf.DegToRad(65 * mark.Facing), new Vector2(s / 20f, s / 20f));
            for (int i = 0; i < Fills.Length; i++)
            {
                DrawPolyline(Outlines[i], new Color(1f, 250 / 255f, 242 / 255f, 170 / 255f * opacity), 1f, true);
                DrawColoredPolygon(Fills[i], new Color(64 / 255f, 51 / 255f, 60 / 255f, opacity));
            }
        }
        DrawSetTransform(Vector2.Zero);
    }

    // A single polygon: the print boxes in a comb shape joined by 1 px bridges at the bottom.
    // On Windows nothing outside this region is drawn; each print stays inside its own box.
    void UpdateHitRegion()
    {
        if (window == null || clicksPass) return;
        if (marks.Count == 0)
        {
            window.MousePassthroughPolygon = Empty;
            return;
        }
        float width = window.Size.X, bottom = window.Size.Y;
        var boxes = new List<(float left, float right, float top)>();
        foreach (var mark in marks.OrderBy(i => i.Pos.X))
        {
            float left = Math.Max(0, mark.Pos.X - 2), right = Math.Min(width, mark.Pos.X + mark.Size + 2), top = Math.Max(0, mark.Pos.Y - 2);
            if (boxes.Count > 0 && left <= boxes[^1].right + 1)
            {
                var last = boxes[^1];
                boxes[^1] = (last.left, Math.Max(last.right, right), Math.Min(last.top, top));
            }
            else boxes.Add((left, right, top));
        }
        var points = new List<Vector2> { new(boxes[0].left, bottom) };
        for (int i = 0; i < boxes.Count; i++)
        {
            var k = boxes[i];
            bool last = i == boxes.Count - 1;
            points.Add(new Vector2(k.left, k.top));
            points.Add(new Vector2(k.right, k.top));
            points.Add(new Vector2(k.right, last ? bottom : bottom - 1));
            if (!last) points.Add(new Vector2(boxes[i + 1].left, bottom - 1));
        }
        window.MousePassthroughPolygon = points.ToArray();
    }

    static float Smooth(float u)
    {
        u = Mathf.Clamp(u, 0, 1);
        return u * u * (3 - 2 * u);
    }

    static Vector2[] Ellipse(Rect2 r, bool closed)
    {
        const int count = 16;
        var c = r.GetCenter();
        var points = new Vector2[count + (closed ? 1 : 0)];
        for (int i = 0; i < count; i++)
        {
            float a = Mathf.Tau * i / count;
            points[i] = c + new Vector2(Mathf.Cos(a) * r.Size.X / 2, Mathf.Sin(a) * r.Size.Y / 2);
        }
        if (closed) points[^1] = points[0];
        return points;
    }
}
