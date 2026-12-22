using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>A pose, ready at a specific size.</summary>
public sealed class Frame
{
    public ImageTexture Texture;
    /// <summary>Top-left corner of the image, relative to the ground point.</summary>
    public Vector2 TopLeft;
    /// <summary>Convex hull of the visible pixels and the shadow, relative to the ground point.</summary>
    public Vector2[] Points;
    /// <summary>Shadow width at 160 px scale (0 = no shadow).</summary>
    public float ShadowWidth;
    /// <summary>Height of the feet line relative to the ground point (negative = above). Scaling is anchored here.</summary>
    public float FootY;

    readonly Vector2[][] regions = new Vector2[12][];

    /// <summary>
    /// Hit region, depending on whether it is mirrored and whether the heart is visible.
    /// bucket 0 = drawn unscaled; bucket 1 and 2 = drawn scaled or shaken (breathing; squash and shake): the region is
    /// enlarged by scaleX / scaleY around the feet line and by pad pixels sideways. The scale values of a bucket never change.
    /// </summary>
    public Vector2[] HitRegion(bool mirrored, bool heart, int size, int bucket = 0, float scaleX = 1f, float scaleY = 1f, float pad = 0f)
    {
        int i = (mirrored ? 1 : 0) + (heart ? 2 : 0) + 4 * Math.Clamp(bucket, 0, 2);
        if (regions[i] != null) return regions[i];
        Vector2[] extra = heart ? Region.HeartBox(size) : null;
        return regions[i] = bucket <= 0
            ? Region.Compute(Points, mirrored, extra)
            : Region.Compute(Points, mirrored, extra, scaleX, scaleY, pad, FootY);
    }
}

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

/// <summary>Reads content/tobi/tobi.json, processes the image sheets and prepares poses at the requested size.</summary>
public sealed class Content
{
    const string Folder = "res://content/tobi/";

    readonly ContentDefinition definition;
    readonly Dictionary<string, Image> sheets = new();
    readonly Dictionary<string, Frame> frames = new();
    readonly Dictionary<string, Vector2[]> rigPoints = new();
    readonly Dictionary<string, Vector2[]> rigRegions = new();
    readonly Dictionary<string, DrawnCycle> cycles = new();
    readonly List<(string pose, int step)> warmupList = new();
    int warmupSize, warmupIndex;
    Rig rig;

    /// <summary>Range of the per-walk rig style; the hit regions cover its extremes.</summary>
    public RigStyleSettings Style { get; set; }

    public Content()
    {
        definition = JsonFile.Read<ContentDefinition>(Folder + "tobi.json")
            ?? throw new InvalidOperationException("content/tobi/tobi.json could not be read.");
    }

    public ActivityDefinition Activity(string id) =>
        id != null && definition.Activities.TryGetValue(id, out var a) ? a : null;

    /// <summary>A drawn walking cycle ("walk", "trot" or "gallop"), or null when tobi.json has no usable one.</summary>
    public DrawnCycle Cycle(string id)
    {
        if (id == null) return null;
        if (cycles.TryGetValue(id, out var cached)) return cached;
        LocomotionDefinition l = definition.Locomotion;
        CycleDefinition d = l == null ? null : id == "walk" ? l.Walk : id == "trot" ? l.Trot : id == "gallop" ? l.Gallop : null;
        DrawnCycle result = null;
        if (d?.Pose != null && d.StepPx > 0 && definition.Poses.TryGetValue(d.Pose, out var p) && p.Frames != null && p.Frames.Length > 0)
            result = new DrawnCycle(d.Pose, p.Frames.Length, d.StepPx, ValueAt(p.Scale, 0, 0.65f), d.StandFrames);
        cycles[id] = result;
        return result;
    }

    /// <summary>The transition between two states (either direction); reversed = it plays backwards. Null when there is none.</summary>
    public TransitionDefinition FindTransition(string from, string to, out bool reversed)
    {
        reversed = false;
        if (definition.Transitions == null) return null;
        foreach (TransitionDefinition t in definition.Transitions)
        {
            if (t.Pose == null || t.Frames == null || t.Frames.Length == 0 || !definition.Poses.ContainsKey(t.Pose)) continue;
            if (t.From == from && t.To == to) return t;
            if (t.From == to && t.To == from)
            {
                reversed = true;
                return t;
            }
        }
        return null;
    }

    public Rig Rig
    {
        get
        {
            if (rig != null) return rig;
            var i = definition.Rig ?? new RigDefinition();
            rig = new Rig(Cell(i.Sheet, i.Fur), Cell(i.Sheet, i.ForeLeg), Cell(i.Sheet, i.HindLeg));
            return rig;
        }
    }

    public Vector2[] RigRegion(Gait gait, int size, bool mirrored, bool heart)
    {
        string key = $"{(int)gait}@{size}:{mirrored}:{heart}";
        if (rigRegions.TryGetValue(key, out var cached)) return cached;
        string pointsKey = $"{(int)gait}@{size}";
        if (!rigPoints.TryGetValue(pointsKey, out var points))
            rigPoints[pointsKey] = points = Rig.Points(gait, size, Style);
        var area = Region.Compute(points, mirrored, heart ? Region.HeartBox(size) : null);
        rigRegions[key] = area;
        return area;
    }

    public Frame GetFrame(string pose, int step, int size)
    {
        string key = $"{pose}:{step}@{size}";
        if (frames.TryGetValue(key, out var cached)) return cached;
        if (!definition.Poses.TryGetValue(pose, out var p) || p.Frames == null || p.Frames.Length == 0)
            throw new InvalidOperationException($"Pose '{pose}' is missing or invalid in tobi.json.");
        step = Math.Clamp(step, 0, p.Frames.Length - 1);

        var s = SheetDef(p.Sheet);
        Rect2I area = CellRect(s, p.Frames[step]);
        Image piece = SheetImage(p.Sheet).GetRegion(area);

        float scale = ValueAt(p.Scale, step, 0.45f), center = ValueAt(p.Center, step, 0), baseY = ValueAt(p.Base, step, 0);
        float shadow = ValueAt(p.Shadows, step, p.Shadow);
        float k = scale * size / 160f;   // image pixels to screen pixels
        float u = size / 160f;           // 160-unit scale to screen pixels
        int w = Math.Max(1, (int)Math.Round(area.Size.X * k));
        int h = Math.Max(1, (int)Math.Round(area.Size.Y * k));
        piece.Resize(w, h, Image.Interpolation.Lanczos);

        var topLeft = new Vector2(Mathf.Round(-center * k), Mathf.Round(p.Foot * u - baseY * k));
        var frame = new Frame
        {
            Texture = ImageTexture.CreateFromImage(piece),
            TopLeft = topLeft,
            ShadowWidth = shadow,
            FootY = p.Foot * u,
            Points = Hull(piece, topLeft, shadow, u, pose == "type"),
        };
        frames[key] = frame;
        return frame;
    }

    /// <summary>While Tobi is idle, prepares one frame per call so there is no stutter on first display.</summary>
    public void Warm(int size)
    {
        if (warmupSize != size)
        {
            warmupSize = size;
            warmupIndex = 0;
            warmupList.Clear();
            foreach (var (id, p) in definition.Poses)
                for (int i = 0; i < (p.Frames?.Length ?? 0); i++) warmupList.Add((id, i));
        }
        if (warmupIndex < warmupList.Count)
        {
            var (id, i) = warmupList[warmupIndex++];
            GetFrame(id, i, size);
            return;
        }
        int gaitIndex = warmupIndex - warmupList.Count;
        if (gaitIndex < 3)
        {
            warmupIndex++;
            RigRegion((Gait)gaitIndex, size, false, false);
        }
    }

    static float ValueAt(float[] array, int i, float fallback) =>
        array == null || array.Length == 0 ? fallback : array[Math.Min(i, array.Length - 1)];

    SheetDefinition SheetDef(string id)
    {
        if (id == null || !definition.Sheets.TryGetValue(id, out var s))
            throw new InvalidOperationException($"Sheet '{id}' not found in tobi.json.");
        return s;
    }

    static Rect2I CellRect(SheetDefinition s, int n)
    {
        int counter = 0;
        for (int r = 0; r + 1 < s.Rows.Length; r++)
        {
            int[] cols = s.Columns[Math.Min(r, s.Columns.Length - 1)];
            int cellCount = cols.Length - 1;
            if (n < counter + cellCount)
            {
                int c = n - counter;
                return new Rect2I(cols[c], s.Rows[r], cols[c + 1] - cols[c], s.Rows[r + 1] - s.Rows[r]);
            }
            counter += cellCount;
        }
        throw new InvalidOperationException($"Cell {n} does not exist in {s.File}.");
    }

    Image Cell(string sheetId, int n) => SheetImage(sheetId).GetRegion(CellRect(SheetDef(sheetId), n));

    // Loads the sheet; removes the white background and edge fringes, and premultiplies alpha.
    Image SheetImage(string id)
    {
        if (sheets.TryGetValue(id, out var cached)) return cached;
        var s = SheetDef(id);
        var texture = GD.Load<Texture2D>(Folder + s.File)
            ?? throw new InvalidOperationException($"{s.File} could not be loaded.");
        Image img = texture.GetImage();
        if (img.IsCompressed()) img.Decompress();
        img.Convert(Image.Format.Rgba8);

        byte[] d = img.GetData();
        int threshold = s.AlphaThreshold, range = Math.Max(1, s.AlphaRange);
        for (int i = 0; i < d.Length; i += 4)
        {
            int a = d[i + 3];
            if (s.WhiteMatte)
            {
                int darkest = Math.Min(d[i], Math.Min(d[i + 1], d[i + 2]));
                int coverage = Math.Clamp((242 - darkest) * 255 / 65, 0, 255);
                if (coverage > 0 && coverage < 255)
                    for (int j = i; j < i + 3; j++) d[j] = (byte)Math.Max(0, 255 - (255 - d[j]) * 255 / coverage);
                a = Math.Min(a, coverage);
            }
            a = Math.Clamp((a - threshold) * 255 / range, 0, 255);
            d[i] = (byte)(d[i] * a / 255);
            d[i + 1] = (byte)(d[i + 1] * a / 255);
            d[i + 2] = (byte)(d[i + 2] * a / 255);
            d[i + 3] = (byte)a;
        }
        var processed = Image.CreateFromData(img.GetWidth(), img.GetHeight(), false, Image.Format.Rgba8, d);
        sheets[id] = processed;
        return processed;
    }

    // Convex hull of the visible pixels and the shadow.
    static Vector2[] Hull(Image image, Vector2 topLeft, float shadow, float u, bool keyboard)
    {
        int w = image.GetWidth(), h = image.GetHeight();
        byte[] d = image.GetData();
        var points = new List<Vector2>();
        for (int y = 0; y < h; y++)
        {
            int rowStart = y * w * 4, left = -1, right = -1;
            for (int x = 0; x < w; x++) if (d[rowStart + x * 4 + 3] > 8) { left = x; break; }
            if (left < 0) continue;
            for (int x = w - 1; x >= left; x--) if (d[rowStart + x * 4 + 3] > 8) { right = x; break; }
            points.Add(topLeft + new Vector2(left, y));
            points.Add(topLeft + new Vector2(left, y + 1));
            points.Add(topLeft + new Vector2(right + 1, y));
            points.Add(topLeft + new Vector2(right + 1, y + 1));
        }
        Region.AddShadow(points, shadow, u);
        if (keyboard)
        {
            // The keyboard in front of Tobi (160-unit space: x -67..67, y -41..-1).
            points.Add(new Vector2(-67 * u, -41 * u));
            points.Add(new Vector2(67 * u, -41 * u));
            points.Add(new Vector2(-67 * u, -1 * u));
            points.Add(new Vector2(67 * u, -1 * u));
        }
        if (points.Count < 3)
        {
            points.Add(Vector2.Zero);
            points.Add(new Vector2(1, 0));
            points.Add(new Vector2(0, -1));
        }
        return Geometry2D.ConvexHull(points.ToArray());
    }
}

public sealed class ContentDefinition
{
    public Dictionary<string, SheetDefinition> Sheets { get; set; } = new();
    public Dictionary<string, PoseDefinition> Poses { get; set; } = new();
    public Dictionary<string, ActivityDefinition> Activities { get; set; } = new();
    public RigDefinition Rig { get; set; }
    public LocomotionDefinition Locomotion { get; set; }
    public List<TransitionDefinition> Transitions { get; set; } = new();
}

public sealed class LocomotionDefinition
{
    public CycleDefinition Walk { get; set; }
    public CycleDefinition Trot { get; set; }
    public CycleDefinition Gallop { get; set; }
}

public sealed class CycleDefinition
{
    public string Pose { get; set; }
    /// <summary>Cell pixels the planted paws slide back per frame.</summary>
    public double StepPx { get; set; }
    /// <summary>Frames in which the cycle is close to standing (a walk can end there).</summary>
    public int[] StandFrames { get; set; }
}

public sealed class TransitionDefinition
{
    public string From { get; set; }
    public string To { get; set; }
    public string Pose { get; set; }
    public int[] Frames { get; set; }
}

/// <summary>
/// A drawn walking cycle. The planted paws slide back StepPx cell pixels per frame in the drawings, so moving Tobi forward by
/// the same distance on screen (StepScreen) keeps his paws on the ground: the frame follows the distance walked, at any speed.
/// </summary>
public sealed class DrawnCycle
{
    public readonly string Pose;
    public readonly int Frames;
    readonly double stepPx, scale;
    readonly int[] standFrames;

    public DrawnCycle(string pose, int frames, double stepPx, double scale, int[] standFrames)
    {
        Pose = pose;
        Frames = frames;
        this.stepPx = stepPx;
        this.scale = scale;
        this.standFrames = standFrames ?? Array.Empty<int>();
    }

    /// <summary>Screen pixels one frame of the cycle covers at this Tobi size.</summary>
    public double StepScreen(int size) => stepPx * scale * size / 160.0;

    public int FrameAt(double distance, int size)
    {
        int n = (int)Math.Floor(Math.Max(0, distance) / StepScreen(size));
        return n % Frames;
    }

    /// <summary>How much farther he must walk until the cycle shows a frame close to standing (0 if it does already).</summary>
    public double DistanceToStand(double distance, int size)
    {
        if (standFrames.Length == 0) return 0;
        double step = StepScreen(size), phase = Math.Max(0, distance) / step, whole = Math.Floor(phase);
        if (Array.IndexOf(standFrames, (int)whole % Frames) >= 0) return 0;
        for (int j = 1; j <= Frames; j++)
        {
            if (Array.IndexOf(standFrames, (int)(whole + j) % Frames) >= 0) return (whole + j - phase) * step;
        }
        return 0;
    }
}

public sealed class SheetDefinition
{
    public string File { get; set; }
    public int AlphaThreshold { get; set; }
    public int AlphaRange { get; set; } = 255;
    public bool WhiteMatte { get; set; }
    public int[] Rows { get; set; }
    public int[][] Columns { get; set; }
}

public sealed class PoseDefinition
{
    public string Sheet { get; set; }
    public int[] Frames { get; set; }
    public float[] Center { get; set; }
    public float[] Base { get; set; }
    public float[] Scale { get; set; }
    public float Foot { get; set; } = -4;
    public float Shadow { get; set; } = 117;
    /// <summary>Optional shadow width per frame (replaces Shadow for the frames it covers).</summary>
    public float[] Shadows { get; set; }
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

public sealed class RigDefinition
{
    public string Sheet { get; set; } = "fur";
    public int Fur { get; set; }
    public int ForeLeg { get; set; } = 1;
    public int HindLeg { get; set; } = 2;
}
