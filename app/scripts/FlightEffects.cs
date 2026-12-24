using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// What flies about: the trail, shots, missiles, the beam, claw marks, hits, smoke and burn marks, all in screen coordinates. Every screen that something happens on gets a
/// window of its own over it (a shot may cross from one to the next); every click goes through them.
/// </summary>
public partial class FlightEffects : Node
{
    public sealed class Bolt { public Vector2 From, To; public float Speed, Power; public double Born; public bool Done; }
    public sealed class Hit { public Vector2 At; public double Born; public Vector2[] Sparks, Mark; public float Power; }
    public sealed class Missile { public Vector2 At; public float Angle, Speed, Turn; public double Born, Life; public readonly List<(Vector2 At, double Born)> Smoke = new(); public bool Done; }
    public sealed class Claw { public Vector2 At; public float Angle, Side; public double Born; }
    public sealed class Wave { public Vector2 At; public float Power; public double Born; }

    public readonly List<Bolt> Bolts = new();
    public readonly List<Hit> Hits = new();
    public readonly List<Missile> Missiles = new();
    public readonly List<Claw> Claws = new();
    public readonly List<Wave> Waves = new();
    /// <summary>What the beam burned into the screen.</summary>
    public readonly List<(Vector2 At, double Born)> Burns = new();
    public readonly List<(Vector2 At, double Born, float Wide)>[] Trails = { new(), new(), new() };
    public (Vector2 From, Vector2 To, double Seen) Ray = (default, default, -1e9);
    public (Vector2 At, float Full, double Seen) Gathering = (default, 0f, -1e9);
    /// <summary>What the missiles are after, and the usable area of the screen at a point.</summary>
    public Func<Vector2> Aim;
    public Func<Vector2, Rect2I> AreaAt;
    public int CatSize;
    public double MarkMs;
    public IPlatform Platform;
    /// <summary>A shot arrived.</summary>
    public event Action Landed;

    readonly List<FlightLayer> layers = new();
    readonly RandomNumberGenerator dice = new();
    double idleSince;
    bool busy;

    public void Begin(Rect2I screen, int catSize, double scorchMs)
    {
        CatSize = catSize;
        MarkMs = scorchMs;
        Stop();
        foreach (var trail in Trails) trail.Clear();
        idleSince = Time.GetTicksMsec();
        busy = true;
        Cover(screen);
    }

    /// <summary>Has a window over this screen (its usable area) from now on.</summary>
    public void Cover(Rect2I screen)
    {
        if (!busy) return;
        FlightLayer free = null;
        foreach (FlightLayer layer in layers)
        {
            if (!layer.Open) free ??= layer;
            else if (layer.Screen == screen) return;
        }
        if (free == null) layers.Add(free = FlightLayer.Create(this));
        free.Show(screen);
    }

    /// <summary>strand: 0 behind him, 1 and 2 the ribbons of a corkscrew.</summary>
    public void Trail(Vector2 at, int strand = 0, float wide = 1f)
    {
        var trail = Trails[strand];
        if (trail.Count == 0 || trail[^1].At.DistanceTo(at) > CatSize * 0.05f) trail.Add((at, Time.GetTicksMsec(), wide));
    }

    // Every screen on a line, not only the last one.
    void CoverLine(Vector2 from, Vector2 to)
    {
        for (int i = 0; i < DisplayServer.GetScreenCount(); i++)
        {
            Rect2I screen = DisplayServer.ScreenGetUsableRect(i);
            for (int k = 0; k <= 32; k++)
            {
                if (!((Rect2)screen).HasPoint(from.Lerp(to, k / 32f))) continue;
                Cover(screen);
                break;
            }
        }
    }

    public void Shoot(Vector2 from, Vector2 to, float speed, float power = 1f)
    {
        CoverLine(from, to);
        Bolts.Add(new Bolt { From = from, To = to, Speed = speed, Power = power, Born = Time.GetTicksMsec() });
    }

    public void Launch(Vector2 from, float angle, double life, float turn) => Missiles.Add(new Missile { At = from, Angle = angle, Speed = CatSize * 6f, Turn = turn, Life = life, Born = Time.GetTicksMsec() });

    public void Slash(Vector2 at, float angle, float side)
    {
        CoverLine(at, at);
        Claws.Add(new Claw { At = at, Angle = angle, Side = side, Born = Time.GetTicksMsec() });
    }

    public void Slam(Vector2 at, float power) => Waves.Add(new Wave { At = at, Power = power, Born = Time.GetTicksMsec() });

    /// <summary>Light gathers here (0 to 1). Every frame.</summary>
    public void Charge(Vector2 at, float full) => Gathering = (at, full, Time.GetTicksMsec());

    /// <summary>The beam. Every frame while it burns.</summary>
    public void Beam(Vector2 from, Vector2 to)
    {
        double now = Time.GetTicksMsec();
        CoverLine(from, to);
        Ray = (from, to, now);
        if (Burns.Count == 0 || Burns[^1].At.DistanceTo(to) > CatSize * 0.03f || now - Burns[^1].Born > 60) Burns.Add((to, now));
    }

    /// <summary>He is grabbed or gone: no more shots; what is there fades.</summary>
    public void Stop()
    {
        Bolts.Clear();
        Missiles.Clear();
        Ray.Seen = Gathering.Seen = -1e9;
    }

    void Burst(Vector2 at, float power, double now)
    {
        var hit = new Hit { At = at, Born = now, Power = power, Sparks = new Vector2[power > 1.5f ? 22 : 11], Mark = new Vector2[18] };
        for (int i = 0; i < hit.Sparks.Length; i++) hit.Sparks[i] = Vector2.FromAngle(dice.RandfRange(-Mathf.Pi, Mathf.Pi)) * dice.RandfRange(1.2f, 4.2f) * CatSize * Mathf.Sqrt(power);
        for (int i = 0; i < hit.Mark.Length; i++) hit.Mark[i] = Vector2.FromAngle(Mathf.Tau * i / hit.Mark.Length) * dice.RandfRange(0.72f, 1.25f);
        Hits.Add(hit);
        if (Hits.Count > 32) Hits.RemoveAt(0);
        Landed?.Invoke();
    }

    void StepMissiles(double now, float dt)
    {
        if (Missiles.Count == 0) return;
        Vector2 goal = Aim();
        foreach (Missile m in Missiles)
        {
            double age = now - m.Born;
            float s = CatSize;
            // First straight out of his back, then after the cursor. They cannot turn sharply: that is the way to be rid of them.
            if (age > 260) m.Angle += Mathf.Clamp(Mathf.AngleDifference(m.Angle, (goal - m.At).Angle()), -m.Turn * dt, m.Turn * dt);
            m.Angle += (float)Math.Sin(age * 0.012 + m.Life) * 0.7f * dt;
            m.Speed = Mathf.MoveToward(m.Speed, s * 10f, s * 9f * dt);
            m.At += Vector2.FromAngle(m.Angle) * m.Speed * dt;
            if (m.Smoke.Count == 0 || m.Smoke[^1].At.DistanceTo(m.At) > s * 0.045f) m.Smoke.Add((m.At - Vector2.FromAngle(m.Angle) * s * 0.1f, now));
            Cover(AreaAt(m.At));
            if (m.At.DistanceTo(goal) > s * 0.24f && age < m.Life) continue;
            m.Done = true;
            Burst(m.At, age < m.Life ? 1.25f : 0.8f, now);
            smokeLeft.Add(m);
        }
        Missiles.RemoveAll(m => m.Done);
    }

    /// <summary>The smoke of missiles that are gone.</summary>
    public IReadOnlyList<Missile> SmokeLeft => smokeLeft;
    readonly List<Missile> smokeLeft = new();

    public override void _Process(double delta)
    {
        if (!busy) return;
        double now = Time.GetTicksMsec();
        foreach (Bolt b in Bolts)
        {
            if (b.Done || (now - b.Born) / 1000.0 * b.Speed < b.From.DistanceTo(b.To)) continue;
            b.Done = true;
            Burst(b.To, b.Power, now);
        }
        int steps = Math.Clamp((int)Math.Ceiling(delta / 0.01), 1, 12);
        for (int i = 1; i <= steps; i++) StepMissiles(now - (steps - i) * delta * 1000.0 / steps, (float)(delta / steps));
        Bolts.RemoveAll(b => b.Done);
        Hits.RemoveAll(h => now - h.Born > MarkMs);
        bool trails = false;
        foreach (var trail in Trails)
        {
            trail.RemoveAll(p => now - p.Born > 750);
            trails |= trail.Count > 0;
        }
        foreach (Missile m in Missiles) m.Smoke.RemoveAll(p => now - p.Born > 900);
        foreach (Missile m in smokeLeft) m.Smoke.RemoveAll(p => now - p.Born > 900);
        smokeLeft.RemoveAll(m => m.Smoke.Count == 0);
        Claws.RemoveAll(c => now - c.Born > FlightLayer.ClawMs);
        Waves.RemoveAll(w => now - w.Born > FlightLayer.WaveMs);
        Burns.RemoveAll(p => now - p.Born > MarkMs);
        if (trails || Bolts.Count + Hits.Count + Missiles.Count + smokeLeft.Count + Claws.Count + Waves.Count + Burns.Count > 0) idleSince = now;
        else if (now - idleSince > 6000) busy = false;
        foreach (FlightLayer layer in layers)
        {
            if (!layer.Open) continue;
            if (busy) layer.QueueRedraw();
            else layer.Close();
        }
    }
}

/// <summary>The window over one screen, and what of the flight is to be seen on it.</summary>
public partial class FlightLayer : Node2D
{
    static readonly Color Light = new(0.75f, 0.97f, 1f), Blue = new(0.2f, 0.72f, 1f), Ember = new(1f, 0.5f, 0.12f);

    FlightEffects all;
    Window window;
    bool prepared;
    int size;

    /// <summary>The usable area of the screen it is on.</summary>
    public Rect2I Screen { get; private set; }
    public bool Open { get; private set; }

    public static FlightLayer Create(FlightEffects all)
    {
        var window = new Window
        {
            Title = "Tobi",
            Borderless = true,
            Transparent = true,
            TransparentBg = true,
            AlwaysOnTop = true,
            Unfocusable = true,
            Unresizable = true,
            Visible = false,
            Size = new Vector2I(2, 2),
        };
        var layer = new FlightLayer { all = all, window = window, Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.PremultAlpha } };
        window.AddChild(layer);
        all.AddChild(window);
        return layer;
    }

    public void Show(Rect2I screen)
    {
        Screen = screen;
        Open = true;
        size = all.CatSize;
        // One pixel less than the screen: a window that covers all of it could be taken for a full-screen program.
        window.Size = screen.Size - new Vector2I(0, 1);
        window.Position = screen.Position;
        Position = -screen.Position;      // everything is drawn in screen coordinates
        window.Visible = true;
        if (!prepared)
        {
            prepared = true;
            all.Platform.PrepareWindow(window);
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled, window.GetWindowId());
        }
        if (all.Platform.SetClickThrough(window, true)) window.MousePassthroughPolygon = Array.Empty<Vector2>();
        else window.MousePassthroughPolygon = new[] { Vector2.Zero, new Vector2(1, 0), new Vector2(0, 1) };
        window.Position = screen.Position;
        QueueRedraw();
    }

    public void Close()
    {
        Open = false;
        window.Visible = false;
    }

    static Color Pre(Color c, float a) => new(c.R * a, c.G * a, c.B * a, a);

    void Glow(Vector2 at, float r, Color c, float a) => DrawTextureRect(Glowing.Texture, new Rect2(at - new Vector2(r, r), new Vector2(2 * r, 2 * r)), false, Pre(c, a));

    public override void _Draw()
    {
        double now = Time.GetTicksMsec();
        DrawBurns(now);
        foreach (FlightEffects.Claw c in all.Claws) DrawClaw(c, (float)(now - c.Born));
        foreach (FlightEffects.Hit h in all.Hits) DrawMark(h, (float)(now - h.Born));
        foreach (FlightEffects.Wave w in all.Waves) DrawWave(w, (float)(now - w.Born));
        foreach (FlightEffects.Missile m in all.SmokeLeft) DrawSmoke(m, now);
        foreach (FlightEffects.Missile m in all.Missiles) DrawSmoke(m, now);
        // The pieces of two flights do not belong together.
        foreach (var trail in all.Trails)
        {
            for (int from = 0, i = 1; i <= trail.Count; i++)
            {
                if (i < trail.Count && trail[i].Born - trail[i - 1].Born < 300 && trail[i].At.DistanceTo(trail[i - 1].At) < size) continue;
                if (i - from > 1) DrawTrail(trail, from, i, now);
                from = i;
            }
        }
        foreach (FlightEffects.Missile m in all.Missiles) DrawMissile(m, now);
        foreach (FlightEffects.Bolt b in all.Bolts)
        {
            float way = (float)((now - b.Born) / 1000.0) * b.Speed, size = this.size * b.Power;
            Vector2 dir = (b.To - b.From).Normalized(), tip = b.From + dir * way;
            if (way < size * 1.2f) Glow(b.From, size * 0.3f * (1f - way / (size * 1.2f)) + size * 0.04f, Light, 0.8f * (1f - way / (size * 1.2f)));
            DrawSetTransform(tip - dir * Math.Min(way, size * 0.3f) * 0.5f, dir.Angle(), new Vector2(1f, 0.3f));
            Glow(Vector2.Zero, size * 0.34f, Blue, 0.9f);
            Glow(Vector2.Zero, size * 0.22f, Light, 1f);
            Glow(new Vector2(size * 0.05f, 0), size * 0.13f, Colors.White, 1f);
            DrawSetTransform(Vector2.Zero);
        }
        foreach (FlightEffects.Hit h in all.Hits) DrawHit(h, (float)(now - h.Born));
        if (now - all.Gathering.Seen < 60) DrawCharge(all.Gathering.At, all.Gathering.Full, now);
        if (now - all.Ray.Seen < 60) DrawBeam(all.Ray.From, all.Ray.To, now);
    }

    static readonly (float Width, float Light, float Alpha)[] TrailLayers = { (0.23f, 0f, 0.07f), (0.17f, 0f, 0.1f), (0.12f, 0.2f, 0.16f), (0.075f, 0.6f, 0.3f), (0.035f, 1f, 0.75f) };

    void DrawTrail(List<(Vector2 At, double Born, float Wide)> trail, int from, int to, double now)
    {
        float wide = trail[to - 1].Wide;
        var points = new Vector2[to - from];
        var colors = new Color[points.Length];
        foreach (var layer in TrailLayers)
        {
            for (int i = 0; i < points.Length; i++)
            {
                float left = Mathf.Clamp(1f - (float)(now - trail[from + i].Born) / 750f, 0f, 1f);
                points[i] = trail[from + i].At;
                colors[i] = Pre(Blue.Lerp(Light, layer.Light), layer.Alpha * left * left);
            }
            if (wide == 1f) DrawPolylineColors(points, colors, size * layer.Width);
            else
            {
                // A ribbon gets thicker and thinner on its way.
                for (int i = 1; i < points.Length; i++) DrawLine(points[i - 1], points[i], colors[i], size * layer.Width * trail[from + i].Wide * 1.5f);
            }
        }
    }

    // A burn mark: dark in the middle, glowing at its edge for a moment, and then it fades away.
    void DrawMark(FlightEffects.Hit h, float ms)
    {
        float fade = Mathf.Clamp((float)(all.MarkMs - ms) / 1400f, 0f, 1f) * Mathf.Clamp(ms / 60f, 0f, 1f), r = size * 0.13f * h.Power, hot = Mathf.Clamp(1f - ms / 1500f, 0f, 1f);
        Glow(h.At, r * 2.4f, new Color(0.05f, 0.04f, 0.04f), 0.55f * fade);
        if (hot > 0f) Fill(h, r * 1.12f, Pre(Ember, 0.85f * hot * fade));
        Fill(h, r, Pre(new Color(0.1f, 0.07f, 0.06f), 0.8f * fade));
        Fill(h, r * 0.62f, Pre(new Color(0.02f, 0.02f, 0.02f), 0.9f * fade));
    }

    void Fill(FlightEffects.Hit h, float r, Color c)
    {
        var shape = new Vector2[h.Mark.Length];
        for (int i = 0; i < shape.Length; i++) shape[i] = h.At + h.Mark[i] * r;
        DrawColoredPolygon(shape, c);
    }

    void DrawHit(FlightEffects.Hit h, float ms)
    {
        float size = this.size * h.Power;
        if (ms < 420f)
        {
            float u = ms / 420f, left = 1f - u;
            Glow(h.At, size * (0.3f + 0.35f * u), Blue, 0.7f * left * left);
            Glow(h.At, size * (0.16f + 0.14f * u), Light, 0.95f * left * left);
            DrawArc(h.At, size * (0.1f + 0.5f * (1f - left * left)), 0f, Mathf.Tau, 40, Pre(Light, 0.7f * left), size * 0.03f * left + 0.5f, true);
        }
        if (ms < 620f)
        {
            float s = ms / 1000f, left = 1f - ms / 620f;
            foreach (Vector2 v in h.Sparks)
            {
                Vector2 Way(float q) => h.At + v * q * (1f - 0.7f * q) + new Vector2(0, 5f * size * q * q);
                DrawLine(Way(Math.Max(0f, s - 0.035f)), Way(s), Pre(Ember.Lerp(Light, left * left), left), Math.Max(1f, size * 0.022f * left), true);
            }
        }
        if (ms < 1500f)
        {
            float u = ms / 1500f;
            for (int i = 0; i < 3; i++) Glow(h.At + new Vector2((i - 1) * size * 0.09f * (1f + u), -size * (0.1f + 0.55f * u + 0.07f * i)), size * (0.12f + 0.22f * u), new Color(0.42f, 0.42f, 0.45f), 0.3f * (1f - u) * Math.Min(1f, ms / 150f));
        }
    }

    // ---------------------------------------------------------------- missiles

    void DrawSmoke(FlightEffects.Missile m, double now)
    {
        for (int i = 1; i < m.Smoke.Count; i++)
        {
            float u = (float)(now - m.Smoke[i].Born) / 900f, left = 1f - u;
            if (u is < 0f or >= 1f) continue;
            // Fire right behind it, then smoke that grows and thins out.
            Glow(m.Smoke[i].At + new Vector2(0, -size * 0.12f * u), size * (0.075f + 0.14f * u), new Color(0.86f, 0.87f, 0.9f), 0.42f * left * left);
            if (u < 0.13f) Glow(m.Smoke[i].At, size * 0.085f * (1f - u / 0.13f), Ember, 0.95f);
        }
    }

    static readonly Vector2[] Shell = { new(0.13f, 0), new(0.095f, 0.026f), new(0.04f, 0.036f), new(-0.09f, 0.036f), new(-0.09f, -0.036f), new(0.04f, -0.036f), new(0.095f, -0.026f) };
    static readonly Vector2[] Nose = { new(0.13f, 0), new(0.095f, 0.026f), new(0.055f, 0.034f), new(0.055f, -0.034f), new(0.095f, -0.026f) };
    static readonly Vector2[] Fins = { new(-0.045f, 0), new(-0.12f, 0.075f), new(-0.1f, 0), new(-0.12f, -0.075f) };

    void DrawMissile(FlightEffects.Missile m, double now)
    {
        float flicker = 1f + 0.25f * (float)Math.Sin(now * 0.09 + m.Life);
        DrawSetTransform(m.At, m.Angle, new Vector2(size, size));
        Glow(new Vector2(-0.14f, 0), 0.11f * flicker, Ember, 0.9f);
        Glow(new Vector2(-0.12f, 0), 0.06f * flicker, Colors.White, 0.95f);
        DrawColoredPolygon(Fins, new Color(0.78f, 0.58f, 0.22f));
        DrawColoredPolygon(Shell, new Color(0.62f, 0.07f, 0.09f));
        DrawColoredPolygon(Nose, new Color(0.9f, 0.7f, 0.3f));
        DrawLine(new Vector2(-0.085f, -0.017f), new Vector2(0.05f, -0.017f), Pre(Colors.White, 0.45f), 0.012f);
        DrawSetTransform(Vector2.Zero);
    }

    // ---------------------------------------------------------------- the beam

    void DrawCharge(Vector2 at, float full, double now)
    {
        float shake = 1f + 0.07f * (float)Math.Sin(now * 0.05) + 0.05f * (float)Math.Sin(now * 0.083);
        Glow(at, size * (0.12f + 0.5f * full) * shake, Blue, 0.75f * full);
        Glow(at, size * (0.05f + 0.24f * full) * shake, Light, 0.95f);
        Glow(at, size * (0.02f + 0.12f * full) * shake, Colors.White, 1f);
        // Light that is drawn in from all sides, always the same rays, each at its own time.
        for (int i = 0; i < 16; i++)
        {
            float u = (float)((now / 520.0 + i * 0.381) % 1.0), far = size * (1.15f - 0.2f * (i % 4)) * (1f - u * u);
            Vector2 dir = Vector2.FromAngle(i * 2.39996f + 0.5f * u);
            DrawLine(at + dir * far, at + dir * (far + size * 0.16f * u), Pre(Light, 0.8f * u * Math.Min(1f, full * 3f)), size * 0.014f, true);
        }
    }

    void DrawBeam(Vector2 from, Vector2 to, double now)
    {
        float pulse = 1f + 0.12f * (float)Math.Sin(now * 0.07) + 0.08f * (float)Math.Sin(now * 0.131);
        for (int i = 0; i < 7; i++)
        {
            float u = i / 6f, w = size * Mathf.Lerp(0.34f, 0.045f, u) * pulse;
            DrawLine(from, to, Pre(Blue.Lerp(u < 0.8f ? Light : Colors.White, u), 0.07f + 0.8f * u * u * u), w, true);
        }
        // Bright knots that run along it.
        float far = from.DistanceTo(to);
        Vector2 dir = far > 1f ? (to - from) / far : Vector2.Right;
        for (float at = (float)(now * size * 0.02 % (size * 0.8)); at < far; at += size * 0.8f) Glow(from + dir * at, size * 0.13f, Light, 0.7f);
        Glow(from, size * 0.42f * pulse, Blue, 0.8f);
        Glow(from, size * 0.24f * pulse, Colors.White, 1f);
        Glow(to, size * 0.62f * pulse, Ember, 0.6f);
        Glow(to, size * 0.4f * pulse, Light, 0.9f);
        Glow(to, size * 0.18f * pulse, Colors.White, 1f);
        for (int i = 0; i < 14; i++)
        {
            float u = (float)((now / (190.0 + 13 * i) + i * 0.618) % 1.0), turn = i * 2.39996f + (float)Math.Floor(now / (190.0 + 13 * i) + i * 0.618) * 1.7f;
            Vector2 v = Vector2.FromAngle(turn) * size * (0.6f + 0.09f * (i % 6));
            Vector2 Way(float q) => to + v * q + new Vector2(0, size * 0.5f * q * q);
            DrawLine(Way(Math.Max(0f, u - 0.16f)), Way(u), Pre(Ember.Lerp(Colors.White, 1f - u), 1f - u), size * 0.022f, true);
        }
    }

    // What it wrote: white, then orange, then only burned.
    void DrawBurns(double now)
    {
        var burns = all.Burns;
        for (int from = 0, i = 1; i <= burns.Count; i++)
        {
            if (i < burns.Count && burns[i].Born - burns[i - 1].Born < 500 && burns[i].At.DistanceTo(burns[i - 1].At) < size * 1.5f) continue;
            if (i - from > 1) DrawBurn(from, i, now);
            from = i;
        }
    }

    void DrawBurn(int from, int to, double now)
    {
        var points = new Vector2[to - from];
        var colors = new Color[points.Length];
        for (int i = 0; i < points.Length; i++) points[i] = all.Burns[from + i].At;
        for (int layer = 0; layer < 6; layer++)
        {
            for (int i = 0; i < points.Length; i++)
            {
                float ms = (float)(now - all.Burns[from + i].Born), fade = Mathf.Clamp((float)(all.MarkMs - ms) / 1400f, 0f, 1f), hot = Mathf.Clamp(1f - ms / 2300f, 0f, 1f), white = Mathf.Clamp(1f - ms / 500f, 0f, 1f);
                colors[i] = layer switch
                {
                    0 => Pre(Ember, 0.1f * hot),
                    1 => Pre(Ember, 0.16f * hot),
                    2 => Pre(new Color(0.05f, 0.04f, 0.04f), 0.35f * fade),
                    3 => Pre(new Color(0.04f, 0.03f, 0.03f), 0.85f * fade),
                    4 => Pre(Ember, 0.95f * hot * fade),
                    _ => Pre(new Color(1f, 0.9f, 0.6f), Math.Max(white, 0.5f * hot * hot)),
                };
            }
            DrawPolylineColors(points, colors, size * (layer switch { 0 => 0.3f, 1 => 0.2f, 2 => 0.13f, 3 => 0.07f, 4 => 0.045f, _ => 0.022f }), true);
        }
    }

    // ---------------------------------------------------------------- claws

    public const double ClawMs = 2600, WaveMs = 1500;

    /// <summary>Three tears in the screen, open for a moment, light in them.</summary>
    void DrawClaw(FlightEffects.Claw c, float ms)
    {
        float open = 1f - Mathf.Pow(1f - Mathf.Clamp(ms / 150f, 0f, 1f), 3f), close = Mathf.Clamp(((float)ClawMs - ms) / 1300f, 0f, 1f), hot = Mathf.Clamp(1f - (ms - 100f) / 1500f, 0f, 1f);
        DrawSetTransform(c.At, c.Angle, new Vector2(c.Side, 1f));
        for (int k = 0; k < 3; k++)
        {
            float half = size * (k == 1 ? 1.75f : 1.45f), away = size * 0.5f * (k - 1), wide = size * (k == 1 ? 0.1f : 0.085f) * (0.35f + 0.65f * close);
            const int n = 28;
            void Tear(float grow, Color color)
            {
                var shape = new Vector2[2 * n - 2];
                for (int i = 0; i < n; i++)
                {
                    float u = i / (n - 1f), along = u * open;
                    // Thick where the claw goes in, thin where it leaves; a little bent, and not quite even.
                    float w = (wide + grow) * Mathf.Pow(Mathf.Sin(Mathf.Pi * Mathf.Pow(u, 0.7f)), 0.8f) * (1f + 0.09f * Mathf.Sin(u * 23f + k * 2f));
                    var p = new Vector2((along * 2f - 1f) * half, away + size * 0.34f * (along * 2f - 1f) * (along * 2f - 1f));
                    if (i == 0 || i == n - 1)
                    {
                        shape[i == 0 ? 0 : n - 1] = p;
                        continue;
                    }
                    shape[i] = p + new Vector2(0, -w);
                    shape[2 * n - 2 - i] = p + new Vector2(0, w);
                }
                DrawColoredPolygon(shape, color);
            }
            Tear(size * 0.075f, Pre(Blue, 0.18f * hot));
            Tear(size * 0.04f, Pre(Blue, 0.35f * hot));
            Tear(size * 0.016f, Pre(Light, Math.Max(0.95f * hot, 0f)));
            Tear(0f, Pre(new Color(0.02f, 0.03f, 0.05f), 0.92f * close));
            Tear(-wide * 0.45f, Pre(Blue, 0.9f * hot));
            Tear(-wide * 0.72f, Pre(Light.Lerp(Colors.White, hot), hot));
        }
        if (ms < 260f) Glow(new Vector2((open * 2f - 1f) * size * 1.7f, size * 0.3f), size * 0.7f, Light, 0.9f * (1f - ms / 260f));
        DrawSetTransform(Vector2.Zero);
    }

    // ---------------------------------------------------------------- the landing

    void DrawWave(FlightEffects.Wave w, float ms)
    {
        float s = size * w.Power;
        if (ms < 420f)
        {
            float left = 1f - ms / 420f;
            Glow(w.At, s * (1.2f - 0.4f * left), Blue, 0.75f * left);
            Glow(w.At, s * 0.6f, Colors.White, 0.95f * left * left);
        }
        if (ms < 950f)
        {
            float u = ms / 950f, left = 1f - u, far = s * 6.5f * (1f - left * left);
            // A flat ring round him, and a wall of light that runs away to both sides.
            for (int k = 0; k < 3; k++)
            {
                DrawSetTransform(w.At, 0f, new Vector2(1f, 0.13f));
                DrawArc(Vector2.Zero, far * (1f - 0.09f * k), -Mathf.Pi, 0f, 72, Pre(k == 0 ? Light : Blue, (0.85f - 0.25f * k) * left), s * 0.11f * left + 1f);
                DrawSetTransform(Vector2.Zero);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                for (int k = 0; k < 9; k++)
                {
                    float back = k / 8f, high = s * 0.55f * left * (1f - back * 0.75f) * (0.8f + 0.2f * Mathf.Sin(ms * 0.05f + k * 2f));
                    var at = new Vector2(w.At.X + side * (far - back * s * 1.1f * (0.3f + left)), w.At.Y);
                    if ((at.X - w.At.X) * side < 0f) continue;
                    DrawSetTransform(at, 0f, new Vector2(s * 0.14f, high + 1f));
                    Glow(Vector2.Zero, 1f, k == 0 ? Light : Blue, (0.95f - 0.6f * back) * left);
                }
            }
            DrawSetTransform(Vector2.Zero);
        }
        // Dust, and cracks that glow for a moment.
        float d = ms / (float)WaveMs, rest = Math.Max(0f, 1f - d);
        for (int i = 0; i < 14; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f, away = 0.3f + 0.24f * i;
            Glow(w.At + new Vector2(side * s * away * (1f - rest * rest), -s * (0.05f + (0.12f + 0.035f * (i % 5)) * d)), s * (0.12f + 0.3f * d), new Color(0.55f, 0.54f, 0.53f), 0.34f * rest * Math.Min(1f, ms / 90f));
        }
    }
}

/// <summary>The light at his muzzle, in front of him (the effects themselves are behind him).</summary>
public partial class MuzzleView : Node2D
{
    float size, power;
    Vector2 along;
    bool burning;

    public MuzzleView() => Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.PremultAlpha };

    /// <summary>gathered: 0 to 1 while it loads; ray: where the beam goes, zero without one.</summary>
    public void Show(float pixels, float gathered, Vector2 ray)
    {
        size = pixels;
        power = gathered;
        along = ray.Normalized();
        burning = ray != Vector2.Zero;
        Visible = burning || gathered > 0f;
        if (Visible) QueueRedraw();
    }

    public override void _Draw()
    {
        double now = Time.GetTicksMsec();
        float shake = 1f + 0.09f * (float)Math.Sin(now * 0.07);
        void Glow(Vector2 at, float r, Color c, float a) => DrawTextureRect(Glowing.Texture, new Rect2(at - new Vector2(r, r), new Vector2(2 * r, 2 * r)), false, new Color(c.R * a, c.G * a, c.B * a, a));
        var light = new Color(0.75f, 0.97f, 1f);
        float full = burning ? 1f : power;
        // The first piece of the beam, thinner and thinner: there it is already clear of him.
        if (burning)
        {
            for (int i = 0; i < 14; i++) Glow(along * size * 0.075f * i, size * 0.1f, light, 0.8f * (1f - i / 14f));
        }
        Glow(Vector2.Zero, size * (0.06f + 0.3f * full) * shake, new Color(0.2f, 0.72f, 1f), 0.6f * full);
        Glow(Vector2.Zero, size * (0.04f + 0.16f * full) * shake, light, 0.9f * full);
        Glow(Vector2.Zero, size * (0.02f + 0.09f * full) * shake, Colors.White, full);
    }
}
