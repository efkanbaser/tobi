using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Tobi;

/// <summary>How he sits at the keyboard facing you (settings.json rig.front).</summary>
public sealed class RigFrontSettings
{
    /// <summary>How long each way takes (all its drawings): from the side to you, the last bit of it, crouching, the head to the keys and to a side.</summary>
    public double TurnMs { get; set; } = 240;
    public double SettleMs { get; set; } = 1;
    public double CrouchMs { get; set; } = 210;
    public double KeysMs { get; set; } = 50;
    public double SideMs { get; set; } = 50;
    /// <summary>The first drawing comes over the rig within this time.</summary>
    public double FadeMs { get; set; } = 1;
    /// <summary>With every new drawing he gives in a little and comes up again: how much (share of his height) and how fast.</summary>
    public double Give { get; set; } = 0.035;
    public double GiveMs { get; set; } = 70;
    /// <summary>He leans toward the keys (degrees and sizes, at the end of the keyboard) and gives in a little with every key (sizes).</summary>
    public double LeanDeg { get; set; } = 3.6;
    public double LeanX { get; set; } = 0.06;
    /// <summary>The shoulder goes along with the paw (share of the way).</summary>
    public double Shoulder { get; set; } = 0.18;
    /// <summary>Crouching, the paws come up over the edge of the keyboard within this time.</summary>
    public double LiftMs { get; set; } = 300;
    public double TapDown { get; set; } = 0.005;
    /// <summary>Breathing: how much higher he gets.</summary>
    public double Breath { get; set; } = 0.006;
    /// <summary>The elbows point outward this much (share of the length of the arm).</summary>
    public double Elbow { get; set; } = 0.07;
}

public enum RigFrontView { You, Keys, Left, Right }

/// <summary>
/// Tobi from the front, sitting or crouching: whole drawings, body and head in one piece, with two arms of their own over them that reach
/// for the keys. On every way a few drawings follow one another, like in a flip book, and he gives in a little with each.
/// The ways hang together like a tree: side - turned - sitting (- keys, left, right) and turned - crouching.
/// </summary>
public sealed class RigFront
{
    // from, to, clip
    static readonly (string From, string To, string Clip)[] Ways =
    {
        ("side", "turned", "turn"), ("turned", "up", "settle"), ("turned", "low", "crouch"), ("up", "down", "keys"), ("up", "left", "left"), ("up", "right", "right"),
    };

    readonly RigFrontSettings cfg;
    readonly Dictionary<string, RigSkinnedLayer[]> clips = new(), turns = new();
    readonly Dictionary<string, RigSkinnedLayer> drawings = new();
    readonly RigSkinnedLayer half, closed, ruff;
    readonly RigSkinnedLayer[] arms;
    readonly float perSize, armScale;
    readonly Vector2 ground;
    readonly Vector2[] eyes, lowEyes, sits, crouches;
    readonly List<RigSkinnedLayer> body = new(), over = new(), behind = new();
    int way;                  // which clip he is in ...
    double at;                // ... and how far (0..1)
    bool on;
    RigSkinnedLayer shown;
    float give;
    float fade, lean, tap, armsIn, lids, lifts;
    double time;

    /// <summary>He crouches behind the keyboard instead of sitting upright.</summary>
    public bool Low;
    /// <summary>Where he looks (sides as seen on the screen).</summary>
    public RigFrontView View;
    /// <summary>The eyes are shut (a blink).</summary>
    public bool Shut;

    /// <summary>Which pictures there are: the names of the files.</summary>
    public static IEnumerable<string> Files(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        var names = new HashSet<string>();
        foreach (JsonProperty clip in doc.RootElement.GetProperty("clips").EnumerateObject())
        {
            foreach (JsonElement name in clip.Value.EnumerateArray()) names.Add("front_" + name.GetString());
        }
        foreach (JsonProperty turn in doc.RootElement.GetProperty("turns").EnumerateObject())
        {
            foreach (JsonElement name in turn.Value.EnumerateArray()) names.Add("front_" + name.GetString());
        }
        foreach (string name in new[] { "half", "closed", "ruff", "arm" }) names.Add("front_" + name);
        return names;
    }

    public RigFront(string json, Func<string, RigLayerImage> image, RigFrontSettings settings)
    {
        cfg = settings;
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement r = doc.RootElement;
        static Vector2 Point(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle());
        Vector2[] Two(string name) => new[] { Point(r.GetProperty(name)[0]), Point(r.GetProperty(name)[1]) };
        perSize = r.GetProperty("perSize").GetSingle();
        armScale = r.GetProperty("armScale").GetSingle();
        ground = Point(r.GetProperty("ground"));
        sits = Two("shoulders");
        crouches = Two("lowShoulders");
        eyes = Two("eyes");
        lowEyes = Two("lowEyes");
        Vector2[] a = Two("arm");
        RigSkinnedLayer[] Drawings(JsonElement list)
        {
            var way = new List<RigSkinnedLayer>();
            foreach (JsonElement e in list.EnumerateArray())
            {
                string name = e.GetString();
                if (!drawings.TryGetValue(name, out RigSkinnedLayer drawing)) drawings[name] = drawing = RigSkinnedLayer.Flat(image("front_" + name));
                way.Add(drawing);
            }
            return way.ToArray();
        }
        foreach (JsonProperty clip in r.GetProperty("clips").EnumerateObject()) clips[clip.Name] = Drawings(clip.Value);
        foreach (JsonProperty turn in r.GetProperty("turns").EnumerateObject()) turns[turn.Name] = Drawings(turn.Value);
        half = RigSkinnedLayer.Flat(image("front_half"));
        closed = RigSkinnedLayer.Flat(image("front_closed"));
        ruff = RigSkinnedLayer.Flat(image("front_ruff"));
        RigLayerImage arm = image("front_arm");
        arms = new[] { RigSkinnedLayer.Strip(arm, a[0], a[1], 26), RigSkinnedLayer.Strip(arm, a[0], a[1], 26) };
    }

    public void CreateTextures()
    {
        foreach (RigSkinnedLayer drawing in drawings.Values) drawing.CreateTexture();
        half.CreateTexture();
        closed.CreateTexture();
        ruff.CreateTexture();
        foreach (RigSkinnedLayer arm in arms) arm.CreateTexture();
    }

    string Here => at <= 0.0 ? Ways[way].From : at >= 1.0 ? Ways[way].To : null;
    string Seat => Low ? "low" : View switch { RigFrontView.Keys => "down", RigFrontView.Left => "left", RigFrontView.Right => "right", _ => "up" };

    /// <summary>He faces you and sits the way he should (the head may still move).</summary>
    public bool There => on && (Low ? way == 2 && at >= 1.0 : way >= 3 || way == 1 && at >= 1.0);
    public bool On => on;
    public bool Moving => on && (at is > 0.0 and < 1.0 || Here != Seat || fade < 1f);
    /// <summary>The rig is still seen behind the first drawing.</summary>
    public bool RigSeen => !on || fade < 1f;
    /// <summary>How the head of the rig is turned where the drawings begin.</summary>
    public float HeadTurn => 0.5f;

    double Length(int which) => Math.Max(1.0, which switch { 0 => cfg.TurnMs, 1 => cfg.SettleMs, 2 => cfg.CrouchMs, 3 => cfg.KeysMs, _ => cfg.SideMs });

    static string Parent(string name)
    {
        foreach (var w in Ways)
        {
            if (w.To == name) return w.From;
        }
        return null;
    }

    static bool Under(string name, string root)
    {
        for (string n = name; n != null; n = Parent(n))
        {
            if (n == root) return true;
        }
        return false;
    }

    /// <summary>One step. wanted: he should face you. headTurn: how the head of the rig is turned now (0 side, 1 to you).</summary>
    public void Step(double dt, bool wanted, float headTurn, RigTyping typing)
    {
        if (!on)
        {
            // First the head: it leads, and the drawings begin with it half turned .
            if (!wanted) return;
            if (Math.Abs(headTurn - HeadTurn) > 0.08f) return;
            on = true;
            way = 0;
            at = 0.0;
            fade = 0f;
        }
        time += dt;
        double ms = dt * 1000.0;
        string goal = wanted ? Seat : "side";
        // He begins to move while the first drawing comes in; at the end it goes out over the rig.
        bool leaves = !wanted && way == 0 && at <= 0.0;
        fade = Mathf.MoveToward(fade, leaves ? 0f : 1f, (float)(ms / Math.Max(1.0, cfg.FadeMs)));
        if (leaves && fade <= 0f)
        {
            on = false;
            shown = null;
            body.Clear();
            over.Clear();
            return;
        }
        for (int hop = 0; hop < 4 && ms > 0.0 && Here != goal; hop++)
        {
            string here = Here;
            if (here != null)
            {
                // At a joint: which way next?
                int next = -1;
                bool forward = false;
                for (int i = 0; i < Ways.Length; i++)
                {
                    if (Ways[i].From == here && Under(goal, Ways[i].To)) (next, forward) = (i, true);
                }
                if (next < 0)
                {
                    for (int i = 0; i < Ways.Length; i++)
                    {
                        if (Ways[i].To == here) next = i;
                    }
                }
                if (next < 0) break;
                way = next;
                at = forward ? 1e-6 : 1.0 - 1e-6;
            }
            bool on2 = Under(goal, Ways[way].To);
            double left = (on2 ? 1.0 - at : at) * Length(way), step = Math.Min(left, ms);
            at += (on2 ? step : -step) / Length(way);
            ms -= step;
            if (left <= step + 1e-9) at = on2 ? 1.0 : 0.0;
        }

        float aside = typing?.LooksAt ?? 0f;
        lean += (aside - lean) * (1f - (float)Math.Exp(-dt / 0.16));
        tap += ((typing is { SinceKey: < 80 } ? 1f : 0f) - tap) * (1f - (float)Math.Exp(-dt / 0.04));
        give *= (float)Math.Exp(-dt * 1000.0 / Math.Max(1.0, cfg.GiveMs));
        lids = Mathf.MoveToward(lids, Shut ? 1f : 0f, (float)(dt / 0.05));
        float board = RigMath.Smooth01(typing?.Shown ?? 0f);
        if (typing != null)
        {
            bool crouches = way == 2 && at >= 1.0;
            lifts = Mathf.MoveToward(lifts, crouches && typing.Wanted && typing.Shown > 0.9f ? 1f : 0f, (float)(dt * 1000.0 / Math.Max(1.0, cfg.LiftMs)));
            typing.PawsThere = !crouches || lifts >= 1f;
            typing.Stays = crouches && lifts > 0f;
        }
        // Sitting, the arms belong to the drawings without legs; crouching they come out for the keyboard.
        armsIn = way >= 3 ? 1f : way == 1 ? 1f : way == 2 && at >= 1.0 ? Math.Min(1f, lifts * 7f) : 0f;
    }

    RigSkinnedLayer Picture
    {
        get
        {
            RigSkinnedLayer[] clip = clips[Ways[way].Clip];
            return clip[Math.Min(clip.Length - 1, (int)(at * clip.Length))];
        }
    }

    Vector2 right, up, foot;

    Vector2 Point2(Vector2 picture) => foot + right * (picture.X - ground.X) + up * (picture.Y - ground.Y);

    /// <summary>Puts him on screen. lift: how far above the ground point he sits (pixels). mirrored: he came from the other side.</summary>
    public void Place(int size, bool mirrored, float lift, RigTyping typing)
    {
        body.Clear();
        over.Clear();
        behind.Clear();
        if (!on) return;
        RigSkinnedLayer picture = Picture;
        if (picture != shown) give = 1f;
        shown = picture;
        float down = (float)cfg.Give * give;
        float scale = size / perSize, dir = mirrored ? -1f : 1f, board = RigMath.Smooth01(typing?.Shown ?? 0f);
        float high = scale * (1f + (way == 0 ? 0f : (float)(cfg.Breath * Math.Sin(time * Math.Tau / 3.4))) - down);
        float angle = (float)(cfg.LeanDeg * Math.PI / 180.0) * lean * board;
        right = RigMath.Dir(angle * 0.15f) * (scale * dir * (1f + down * 0.5f));
        up = new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle)) * high;
        foot = new Vector2((float)cfg.LeanX * size * lean * board, -lift + (float)cfg.TapDown * size * tap * board);

        // Left and right are meant on the screen.
        if (mirrored && way is 4 or 5 && mirrored)
        {
            RigSkinnedLayer[] other = clips[way == 4 ? "right" : "left"];
            picture = other[Math.Min(other.Length - 1, (int)(at * other.Length))];
        }
        picture.PlaceFlat(ground, foot, right, up);
        picture.SetAlpha(RigMath.Smooth01(fade));
        body.Add(picture);

        string here = Here;
        if (lids > 0.25f && here is "up" or "low" && lids > 0.25f)
        {
            RigSkinnedLayer lid = lids > 0.7f ? closed : half;
            Vector2[] to = here == "low" ? lowEyes : eyes;
            float grown = (to[1].X - to[0].X) / (eyes[1].X - eyes[0].X);
            lid.PlaceFlat((eyes[0] + eyes[1]) * 0.5f, Point2((to[0] + to[1]) * 0.5f), right * grown, up * grown);
            lid.SetAlpha(1f);
            body.Add(lid);
        }

        if (armsIn <= 0f) return;
        Vector2[] place = way == 2 ? crouches : sits;
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            // The picture may be mirrored: the arm on the left of the screen starts at the shoulder on the left of the screen.
            Vector2 shoulder = Point2(place[i == 0 != mirrored ? 0 : 1]);
            bool hidden = false;
            // Sitting he stands on them, where the drawing before had its legs.
            Vector2 paw = new((i == 0 != mirrored ? -0.028f : 0.075f) * dir * size, -lift);
            if (way == 2)
            {
                // Crouching they come up behind the keyboard, over its edge and down on the keys, one after the other.
                float mine = Mathf.Clamp((lifts - (i == 0 ? 0f : 0.22f)) / 0.78f, 0f, 1f);
                Vector2 key = typing.PawAt(i, size) + new Vector2(0f, 0.022f * size), edge = new(Mathf.Lerp(shoulder.X, key.X, 0.45f), typing.Top - 0.012f * size);
                Vector2 below = new(shoulder.X, typing.Top + 0.07f * size);
                hidden = mine < 0.45f;
                paw = hidden ? below.Lerp(edge, RigMath.Smooth01(mine / 0.45f)) : edge.Lerp(key, RigMath.Smooth01((mine - 0.45f) / 0.55f));
                if (!hidden) paw.Y -= 0.02f * size * Mathf.Sin(Mathf.Pi * (mine - 0.45f) / 0.55f);
                shoulder.X += (paw.X - shoulder.X) * (float)cfg.Shoulder * mine;
            }
            else if (board > 0f)
            {
                // One after the other up on the keyboard, in a small bow.
                float mine = RigMath.Smooth01((typing.Shown - (i == 0 ? 0.25f : 0.45f)) / 0.55f);
                paw = paw.Lerp(typing.PawAt(i, size) + new Vector2(0f, 0.022f * size), mine);
                paw.Y -= 0.05f * size * Mathf.Sin(Mathf.Pi * mine);
                shoulder.X += (paw.X - shoulder.X) * (float)cfg.Shoulder * mine;
            }
            arms[i].Bend(shoulder, paw, scale * armScale, i == 1, (float)cfg.Elbow);
            arms[i].SetAlpha(armsIn);
            (hidden ? behind : over).Add(arms[i]);
        }
        if (way != 2) return;
        ruff.PlaceFlat(ground, foot, right, up);
        ruff.SetAlpha(1f);
        (over.Count > 0 ? over : behind).Add(ruff);
    }

    // ---------------------------------------------------------------- turning around

    /// <summary>Is there a turn for this way to be ("stand" or "sit")?</summary>
    public bool Turns(string how) => how != null && turns.ContainsKey(how);

    /// <summary>
    /// The drawing of a turn at this moment (u from 0 to 1): from the side to the front, and on in the mirror. mirrored: he faced left when
    /// he began. sinceMs: how long this drawing is shown already (he gives in a little with each, like everywhere else).
    /// </summary>
    public RigSkinnedLayer PlaceTurn(string how, double u, double lengthMs, int size, bool mirrored, float lift, float subX)
    {
        RigSkinnedLayer[] way = turns[how];
        int steps = way.Length * 2 - 1, step = Math.Clamp((int)(u * steps), 0, steps - 1);
        bool other = step >= way.Length;
        double sinceMs = (u * steps - step) / steps * lengthMs;
        float down = (float)(cfg.Give * Math.Exp(-sinceMs / Math.Max(1.0, cfg.GiveMs)));
        float s = size / perSize, dir = mirrored != other ? -1f : 1f;
        RigSkinnedLayer picture = way[other ? steps - 1 - step : step];
        picture.PlaceFlat(ground, new Vector2(subX, -lift), new Vector2(s * dir * (1f + down * 0.5f), 0f), new Vector2(0f, s * (1f - down)));
        picture.SetAlpha(1f);
        return picture;
    }

    /// <summary>His body, and what lies over the keyboard.</summary>
    public IReadOnlyList<RigSkinnedLayer> Body => body;
    public IReadOnlyList<RigSkinnedLayer> Over => over;
    /// <summary>What lies between his body and the keyboard.</summary>
    public IReadOnlyList<RigSkinnedLayer> Behind => behind;

    /// <summary>A point just above his head.</summary>
    public Vector2 HeadTop => Point2(new Vector2(ground.X, way == 2 ? Mathf.Lerp(62f, 150f, (float)at) : 62f));

    public void AddPoints(RigHull hull)
    {
        if (body.Count == 0) return;
        Vector2[] q = body[0].Screen;
        Vector2 middle = (q[0] + q[2]) * 0.5f, a = (q[1] - q[0]) * 0.5f, b = (q[3] - q[0]) * 0.5f;
        for (int i = 0; i < 16; i++) hull.Add(middle + a * Mathf.Cos(i * Mathf.Tau / 16f) + b * Mathf.Sin(i * Mathf.Tau / 16f));
    }
}
