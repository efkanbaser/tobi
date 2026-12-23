using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Tobi;

/// <summary>One key of the keyboard he types on: its place in the picture and the scan codes that press it.</summary>
public sealed class RigKey
{
    public string Name;
    public int Row;
    public Rect2 At;
    public int[] Scans = Array.Empty<int>();
}

/// <summary>Where he is at the keyboard: facing you with both paws, or side-on with one paw, sitting or lying.</summary>
public enum RigTypePlace { Front, Side, Lie }

/// <summary>How he types (settings.json rig.type). Sizes are cat sizes.</summary>
public sealed class RigTypeSettings
{
    /// <summary>The keyboard: its width, where its middle is (forward from the ground point) and how far above the ground its front edge lies.</summary>
    public double Width { get; set; } = 0.86;
    public double Forward { get; set; } = 0;
    public double ForwardSide { get; set; } = 0.23;
    public double ForwardLie { get; set; } = 0.235;
    public double Lift { get; set; } = 0;
    /// <summary>It comes in and goes away within this time, from this far below.</summary>
    public double ShowSec { get; set; } = 0.24;
    public double ShowFrom { get; set; } = 0.03;
    /// <summary>A paw goes to the next key in this time, plus so much for every key unit of the way.</summary>
    public double TravelMs { get; set; } = 42;
    public double TravelMsPerUnit { get; set; } = 7;
    public double TravelMostMs { get; set; } = 135;
    /// <summary>How high a paw goes on the way, and how high it waits above the keys.</summary>
    public double ArcSizes { get; set; } = 0.045;
    public double HoverSizes { get; set; } = 0.022;
    /// <summary>A key stays down at least this long; its light then fades. A key that is never reported as let go goes up after StuckMs.</summary>
    public double PressMs { get; set; } = 75;
    public double FadeMs { get; set; } = 190;
    public double StuckMs { get; set; } = 2500;
    /// <summary>After this long without a key a paw comes to rest on the middle row.</summary>
    public double RestMs { get; set; } = 480;
    /// <summary>The tip of the paw goes this far past the middle of the key, so that the paw itself lies on it.</summary>
    public double ToeAhead { get; set; } = 0.024;
    /// <summary>... and this share of a key below its middle.</summary>
    public double ToeBelow { get; set; } = 0.25;
    /// <summary>How far a paw turns down when it reaches back under him (degrees).</summary>
    public double ReachBackDeg { get; set; } = 62;
    /// <summary>The chest leans toward where the paws are: this share of the way, at most so many canvas pixels.</summary>
    public double LeanShare { get; set; } = 0.05;
    /// <summary>So far (canvas pixels) the arm reaches by itself; beyond that he leans along.</summary>
    public double ReachPx { get; set; } = 300;
    public double LeanMostPx { get; set; } = 80;
    /// <summary>How fast the paws follow (time constant).</summary>
    public double BlendSec { get; set; } = 0.014;
    /// <summary>He looks down at the keys this much (degrees), and now and then up at you.</summary>
    public double LookDownDeg { get; set; } = 20;
    public RangeValue LookUpEveryMs { get; set; } = new(5000, 13000);
    public RangeValue LookUpMs { get; set; } = new(900, 2100);
}

/// <summary>
/// The keyboard in front of him, and his two front paws on it. The left half belongs to the paw on the left, the right half to the other;
/// in the middle the free one goes. It knows nothing about where a key press comes from, and keeps none: only which keys are down now.
/// </summary>
public sealed class RigTyping
{
    sealed class Paw
    {
        public Vector2 From, To, At;
        public float Aside;            // pushed away by the other paw
        public double Start, Travel, Used = -1e9;
        public float Up = 1f;
        public int Key = -1;
        public bool Hit = true, Rests = true;
    }

    readonly RigTypeSettings cfg;
    readonly RigKey[] keys;
    readonly Dictionary<int, int> byScan = new();
    readonly List<int> letters = new();
    readonly Vector2 picture;
    readonly float unit;                  // width of a normal key in the picture
    readonly bool[] down, holds;          // holds: Shift, Ctrl, Alt, Win, Fn
    readonly double[] downAt;
    readonly float[] light;
    readonly Paw[] paws = { new(), new() };
    readonly RigSkinnedLayer board, lit;
    readonly List<RigSkinnedLayer> shown = new();
    double now;
    int lastPaw;
    float lean, scale;
    double leanAt;
    Vector2 corner;

    /// <summary>0: put away, 1: there.</summary>
    public float Shown { get; private set; }
    public bool Wanted;
    /// <summary>His paws are on the keyboard; and: it stays until they are gone.</summary>
    public bool PawsThere = true, Stays;
    public RigTypePlace At = RigTypePlace.Front;
    bool OnePaw => At != RigTypePlace.Front;
    int single;                          // the paw he types with when he uses one

    /// <summary>Where he looks on the keyboard: -1 its left end, 1 its right end.</summary>
    public float LooksAt { get; private set; }

    public double SinceKey => now - Math.Max(paws[0].Used, paws[1].Used);

    public RigTyping(string json, RigLayerImage up, RigLayerImage pressed, RigTypeSettings settings)
    {
        cfg = settings;
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement size = doc.RootElement.GetProperty("size");
        picture = new Vector2(size[0].GetSingle(), size[1].GetSingle());
        var list = new List<RigKey>();
        foreach (JsonElement e in doc.RootElement.GetProperty("keys").EnumerateArray())
        {
            JsonElement at = e.GetProperty("at"), scans = e.GetProperty("scan");
            var key = new RigKey { Name = e.GetProperty("key").GetString(), Row = e.GetProperty("row").GetInt32(), At = new Rect2(at[0].GetSingle(), at[1].GetSingle(), at[2].GetSingle(), at[3].GetSingle()) };
            key.Scans = new int[scans.GetArrayLength()];
            for (int i = 0; i < key.Scans.Length; i++) byScan[key.Scans[i] = scans[i].GetInt32()] = list.Count;
            if (key.Name.Length == 1 && char.IsLetter(key.Name[0]) || key.Name == "space") letters.Add(list.Count);
            list.Add(key);
        }
        keys = list.ToArray();
        unit = keys[Find("g")].At.Size.X;
        down = new bool[keys.Length];
        holds = Array.ConvertAll(keys, k => k.Name is "lshift" or "rshift" or "lctrl" or "rctrl" or "lalt" or "win" or "fn");
        downAt = new double[keys.Length];
        light = new float[keys.Length];
        board = RigSkinnedLayer.Flat(up);
        lit = RigSkinnedLayer.Cells(pressed, 12);
        paws[0].At = paws[0].From = paws[0].To = Home(0);
        paws[1].At = paws[1].From = paws[1].To = Home(1);
    }

    public void CreateTextures()
    {
        board.CreateTexture();
        lit.CreateTexture();
    }

    public int Find(string name) => Array.FindIndex(keys, k => k.Name == name);

    /// <summary>The key with this scan code, or -1.</summary>
    public int ByScan(int scan) => byScan.TryGetValue(scan, out int key) ? key : -1;

    /// <summary>Some letter near the last one (when he does not know, or may not know, which key it was).</summary>
    public int AnyKey(Random random) => letters[random.Next(letters.Count)];

    Vector2 Home(int paw) => keys[Find(paw == 0 ? "f" : "l")].At.GetCenter();

    // ---------------------------------------------------------------- keys

    /// <summary>A key goes down.</summary>
    public void Press(int key)
    {
        if (key < 0 || key >= keys.Length) return;
        bool repeated = down[key];
        down[key] = true;
        downAt[key] = now;
        if (repeated) return;
        Rect2 at = keys[key].At;
        int which = Choose(key, at);
        Paw paw = paws[which];
        // So fast that this paw has not got to its last key yet: that key is down all the same.
        if (!paw.Hit && Ready) Strike(paw);
        // Somewhere on a wide key, where it is nearest; in the middle of a normal one.
        float room = Math.Max(0f, (at.Size.X - unit) * 0.5f), middle = at.GetCenter().X;
        float x = middle + Mathf.Clamp(paw.At.X - middle, -room, room);
        // On the space bar each paw stays on its own side.
        if (!OnePaw && room > unit) x = which == 0 ? Math.Min(x, Middle - 1.05f * unit) : Math.Max(x, Middle + 1.05f * unit);
        Send(paw, new Vector2(x, at.GetCenter().Y));
        paw.Key = key;
        paw.Hit = false;
        paw.Rests = false;
        paw.Used = now;
        lastPaw = which;

        // The paws do not cross: the other one makes room.
        if (OnePaw) return;
        Paw other = paws[1 - which];
        float apart = 2.1f * unit, gap = which == 0 ? other.To.X - paw.To.X : paw.To.X - other.To.X;
        if (gap >= apart || !other.Hit) return;
        float aside = Mathf.Clamp(paw.To.X + (which == 0 ? apart : -apart), unit, picture.X - unit);
        Send(other, new Vector2(aside, other.To.Y));
        other.Key = -1;
    }

    public void Release(int key)
    {
        if (key >= 0 && key < keys.Length) down[key] = false;
    }

    public void ReleaseAll() => Array.Clear(down);

    float Middle => picture.X * 0.5f;
    bool Ready => Shown >= 0.97f && PawsThere;

    int Choose(int key, Rect2 at)
    {
        if (OnePaw) return single;
        float middle = Middle, x = at.GetCenter().X;
        int nearer = x < middle ? 0 : 1, other = 1 - nearer;
        // Fast typing presses the next key before the last one is let go; only the keys one really holds keep a paw.
        bool Holds(Paw p) => p.Key >= 0 && p.Hit && down[p.Key] && holds[p.Key];
        bool Travels(Paw p) => !p.Hit;
        // One paw keeps Shift down, the other one types.
        if (Holds(paws[nearer]) && !Holds(paws[other]) && Math.Abs(x - middle) < 5f * unit) return other;
        // Only right in the middle either paw may go, else his arms would cross.
        bool central = Math.Abs(x - middle) < 0.75f * unit || at.Position.X < middle - unit && at.End.X > middle + unit;
        if (!central || paws[nearer].Key == key) return nearer;
        if (Travels(paws[nearer]) != Travels(paws[other])) return Travels(paws[nearer]) ? other : nearer;
        return lastPaw == nearer ? other : nearer;
    }

    void Send(Paw paw, Vector2 to)
    {
        paw.From = paw.At;
        paw.To = to;
        paw.Start = now;
        paw.Travel = Math.Min(cfg.TravelMostMs, cfg.TravelMs + cfg.TravelMsPerUnit * (to - paw.At).Length() / unit);
    }

    void Strike(Paw paw)
    {
        paw.Hit = true;
        if (paw.Key < 0) return;
        light[paw.Key] = 1f;
        downAt[paw.Key] = now;
    }

    // ---------------------------------------------------------------- every frame

    public void Step(double dt)
    {
        now += dt * 1000.0;
        Shown = Mathf.MoveToward(Shown, Wanted || Stays ? 1f : 0f, (float)(dt / Math.Max(0.01, cfg.ShowSec)));
        if (Shown <= 0f)
        {
            ReleaseAll();
            Array.Clear(light);
            return;
        }
        for (int i = 0; i < 2; i++)
        {
            Paw paw = paws[i];
            // Not before the keyboard and his paws are there.
            if (!paw.Hit && !Ready) paw.Start = now;
            double u = paw.Travel <= 0 ? 1.0 : Math.Clamp((now - paw.Start) / paw.Travel, 0.0, 1.0);
            float way = (float)RigMath.Smooth01(u), far = (paw.To - paw.From).Length() / unit;
            paw.At = paw.From.Lerp(paw.To, way);
            bool presses = paw.Key >= 0 && (down[paw.Key] || now - downAt[paw.Key] < cfg.PressMs);
            if (!paw.Hit)
            {
                // Over to the key in a small bow, then straight down on it.
                float arc = (float)cfg.ArcSizes * Math.Min(1f, 0.35f + far * 0.2f) * Mathf.Sin(Mathf.Pi * way);
                float over = (float)cfg.HoverSizes * (1f - RigMath.Smooth01((float)(u - 0.55) / 0.45f));
                paw.Up = over + arc;
                if (u >= 1.0) Strike(paw);
            }
            else
            {
                float goal = presses || paw.Rests && u >= 1.0 ? 0f : (float)cfg.HoverSizes;
                paw.Up += (goal - paw.Up) * (1f - (float)Math.Exp(-dt / (presses ? 0.01 : 0.045)));
            }
            if (paw.Hit && !presses && !paw.Rests && now - paw.Used > cfg.RestMs)
            {
                paw.Rests = true;
                paw.Key = -1;
                Send(paw, Home(i));
                paw.Travel *= 2.4;
            }
        }
        KeepApart(dt);
        for (int i = 0; i < keys.Length; i++)
        {
            if (down[i] && now - downAt[i] > cfg.StuckMs) down[i] = false;
            if (light[i] <= 0f) continue;
            if (down[i] || now - downAt[i] < cfg.PressMs) continue;
            light[i] = Mathf.MoveToward(light[i], 0f, (float)(dt * 1000.0 / Math.Max(1.0, cfg.FadeMs)));
        }
        float x = paws[lastPaw].To.X / picture.X * 2f - 1f;
        LooksAt += (x - LooksAt) * (1f - (float)Math.Exp(-dt / 0.12));
    }

    // Two paws need room side by side: the one that is not at work gives way, whatever the keys are.
    void KeepApart(double dt)
    {
        for (int i = 0; i < 2; i++) paws[i].Aside *= (float)Math.Exp(-dt / 0.09);
        if (OnePaw) return;
        float gap = (paws[1].At.X + paws[1].Aside) - (paws[0].At.X + paws[0].Aside), lacks = PawWidth * unit - gap;
        if (lacks <= 0f) return;
        int idle = 1 - lastPaw;
        paws[idle].Aside += idle == 0 ? -lacks : lacks;
    }

    const float PawWidth = 2.15f;

    /// <summary>Puts the keyboard on the ground in front of him (screen pixels around the ground point; it is never mirrored).</summary>
    public void Place(int size, bool mirrored)
    {
        shown.Clear();
        single = mirrored ? 0 : 1;
        scale = (float)(size * cfg.Width / picture.X);
        float middle = (mirrored ? -1f : 1f) * (float)(At == RigTypePlace.Side ? cfg.ForwardSide : At == RigTypePlace.Lie ? cfg.ForwardLie : cfg.Forward) * size, away = 1f - RigMath.Smooth01(Shown);
        corner = new Vector2(middle - picture.X * 0.5f * scale, (float)(-cfg.Lift + cfg.ShowFrom * away) * size - picture.Y * scale);
        if (Shown <= 0f) return;
        Vector2 x = new(scale, 0f), y = new(0f, scale);
        board.PlaceFlat(Vector2.Zero, corner, x, y);
        // It comes up in its place: from further below it would come out of the taskbar, or be cut off by it.
        float solid = Math.Min(1f, Shown * 2f);
        board.SetAlpha(solid);
        shown.Add(board);
        int used = 0;
        for (int i = 0; i < keys.Length && used < lit.CellCount; i++)
        {
            if (light[i] > 0f) lit.SetCell(used++, keys[i].At, corner, scale, light[i] * solid);
        }
        for (int i = used; i < lit.CellCount; i++) lit.SetCell(i, new Rect2(0, 0, 0, 0), corner, 0f, 0f);
        if (used > 0) shown.Add(lit);
    }

    public IReadOnlyList<RigSkinnedLayer> Layers => shown;

    /// <summary>The far edge of the keyboard on the screen.</summary>
    public float Top => corner.Y;

    public void AddPoints(RigHull hull)
    {
        if (Shown <= 0f) return;
        foreach (Vector2 point in board.Screen) hull.Add(point);
    }

    /// <summary>Where the tip of a paw is, from the front (0: the one on the left of the screen).</summary>
    public Vector2 PawAt(int paw, int size) => corner + new Vector2(Mathf.Clamp(paws[paw].At.X + paws[paw].Aside, 0.95f * unit, picture.X - 0.95f * unit), paws[paw].At.Y + (float)cfg.ToeBelow * unit) * scale - new Vector2(0f, paws[paw].Up * size);

    /// <summary>Side-on he types with the near front paw; the other one stays where it stands. canvas: a point on the screen (around the
    /// ground point) in the art of the cat.</summary>
    public void Apply(ref RigPose pose, RigSkeleton skeleton, bool mirrored, int size, Func<Vector2, Vector2> canvas)
    {
        float on = RigMath.Smooth01(Shown);
        if (on <= 0f || scale <= 0f || !OnePaw) return;
        RigLegDef leg = skeleton.Legs[RigSkeleton.NearFront];
        Vector2 tip = PawAt(single, size);
        float ahead = (mirrored ? -1f : 1f) * (float)cfg.ToeAhead * size;
        float back = Back(canvas(tip + new Vector2(ahead, 0f)));
        // A paw that lies flat has its toes past the key; one that points down does not.
        Vector2 toe = canvas(tip + new Vector2(ahead * (1f - 0.9f * back), 0f)), place = toe - leg.StandToe;
        pose.SlapX = Mathf.Lerp(pose.SlapX, place.X, on);
        pose.SlapY = Mathf.Lerp(pose.SlapY, place.Y, on);
        pose.SlapPaw = Mathf.Lerp(pose.SlapPaw, (float)(cfg.ReachBackDeg * Math.PI / 180.0) * back, on);
        pose.SlapW = Math.Max(pose.SlapW, on);
        float from = skeleton.Bones[leg.Upper].Pos.X - lean;
        // The arm does the reaching; the body only helps where the arm is too short.
        float way = toe.X - from, beyond = Math.Max(0f, Math.Abs(way) - (float)cfg.ReachPx) * Math.Sign(way);
        float want = Mathf.Clamp(way * (float)cfg.LeanShare + beyond, -(float)cfg.LeanMostPx, (float)cfg.LeanMostPx);
        lean += (want - lean) * (1f - (float)Math.Exp(-(now - leanAt) / 170.0));
        leanAt = now;
        pose.ChestX += lean * on;

        float Back(Vector2 at) => RigMath.Smooth01((skeleton.Bones[leg.Upper].Pos.X + 40f - at.X) / 260f);
    }
}
