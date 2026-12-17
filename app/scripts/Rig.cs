using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

public enum Gait { Walk = 0, Sniff = 1, Trot = 2 }

/// <summary>Small differences rolled once per walk: tail height, tail swing, head angle and stride length.</summary>
public sealed class RigStyle
{
    static int counter;
    public static readonly RigStyle Neutral = new();

    /// <summary>Different for every style, so a redraw is never skipped when the style changes.</summary>
    public readonly int Id = ++counter;
    /// <summary>Radians added to every tail segment angle.</summary>
    public double TailLift;
    /// <summary>Multiplier of the tail's sideways swing.</summary>
    public double TailSwing = 1;
    /// <summary>Radians added to the head's nod.</summary>
    public double HeadTilt;
    /// <summary>Multiplier of the stride length (feet and cycle length together).</summary>
    public double StrideScale = 1;
}

/// <summary>
/// Walking rig (a faithful port of the old Walk.cs).
/// Parts cut from the fur texture rotate around joints; planted feet stay fixed on the ground.
/// A gait cycle is 96 poses. Every frame is drawn live on the GPU; no images are pre-rendered.
/// Coordinates are pixels of the 384x256 texture cell.
/// </summary>
public sealed class Rig
{
    public const int PoseCount = 96;
    public const float ShadowWidth = 184;
    const float GaitScale = 0.65f;

    public delegate void PartDrawer(Part part, Transform2D transform, Color color);

    public sealed class Part
    {
        public ImageTexture Texture;
        /// <summary>Top-left corner of the texture, relative to the pivot point.</summary>
        public Vector2 Origin;
        public Vector2 Size;
        internal double Angle, Length;
    }

    struct Joint
    {
        public double X, Y;
        public Joint(double x, double y) { X = x; Y = y; }
        public Joint Rotate(double u, double v, double radians)
        {
            double c = Math.Cos(radians), s = Math.Sin(radians);
            return Offset(c * u - s * v, s * u + c * v);
        }
        public Joint Offset(double u, double v) => new(X + u, Y + v);
    }

    // The shoulder and pelvis rise over their own planted feet. In the walk the hind foot lands before the fore foot; in the trot, diagonal pairs land together.
    struct Spine
    {
        public Joint Hip, Chest, Head, TailRoot;
        public double Lean, Pelvis, NeckTurn, HeadTilt, Sway, Reach;

        public Spine(int i, Gait mode)
        {
            double t = i * 2 * Math.PI / PoseCount;
            bool trotting = mode == Gait.Trot, low = mode == Gait.Sniff;
            double fore = 2 * t - .44, hind = fore + 4 * Math.PI * .19;
            double shoulderDrop = trotting ? -7 + 9 * Math.Cos(2 * t - 2.05) : 6.3 * Math.Cos(fore);
            double hindDrop = trotting ? -6 + 9.5 * Math.Cos(2 * t - 1.5) : 6.6 * Math.Cos(hind);
            Sway = Math.Sin(t - .72);
            Reach = Math.Sin(2 * t - .91);
            Hip = new Joint(104 + 2.7 * Math.Sin(hind - .2), 131 + hindDrop + 1.9 * Math.Sin(t + 1.05));
            Chest = new Joint(239 + 2.5 * Reach, 132 + shoulderDrop + 1.65 * Sway + (low ? 10 : 0));
            Lean = Math.Atan2(Chest.Y - Hip.Y - 1, Chest.X - Hip.X);
            Pelvis = .64 * Lean + .062 * Math.Sin(t + .73);
            TailRoot = Hip.Rotate(-23, -26, Pelvis);
            NeckTurn = low ? .94 + .117 * Math.Sin(t - .5) : trotting ? .27 + .08 * Math.Sin(2 * t - 1.8) : .035 - .05 * Math.Cos(fore + .34);
            HeadTilt = low ? .95 + .12 * Math.Sin(t - .92) + .04 * Reach : trotting ? .16 + .064 * Math.Sin(2 * t - 1.8) : .048 * Math.Sin(fore - .95) + .025 * Sway;
            Head = Chest.Rotate(49, -32, NeckTurn);
            // The neck keeps the eyes steady while the shoulder blades roll underneath.
            Head.Y -= shoulderDrop * (low ? .58 : trotting ? .44 : .32);
            Head.X += low ? 2 * Math.Sin(t) : 1.5 * Math.Sin(fore + .6);
        }
    }

    static readonly Joint[] Links = { new(-11, -15), new(-5, -21), new(3, -18), new(11, -11), new(17, -3), new(17, 4) };
    static readonly Color FarTone = new(.79f, .78f, .76f, 1f);
    static readonly Color White = new(1f, 1f, 1f, 1f);

    readonly Part rump, barrel, neck, head, shoulder, arm, thigh, shin, hock, toes;
    readonly Part[] plume;

    public static double CycleLength(Gait gait) => gait == Gait.Sniff ? .683 : gait == Gait.Trot ? 1.09 : .816;

    /// <summary>Gait pose (0-95) for the distance covered.</summary>
    public static int PoseAt(double pixels, int size, Gait gait, double stride = 1) =>
        (int)Math.Round(pixels * PoseCount / (size * CycleLength(gait) * stride)) % PoseCount;

    /// <summary>Transform from cell coordinates to screen pixels relative to the ground point.</summary>
    public static Transform2D GroundTransform(int size, bool mirrored)
    {
        float u = size / 160f, k = GaitScale * u;
        return new Transform2D(0, new Vector2(0, -4 * u))
            * Transform2D.Identity.Scaled(new Vector2(mirrored ? -k : k, k))
            * new Transform2D(0, new Vector2(-192, -239));
    }

    public Rig(Image fur, Image foreLeg, Image hindLeg)
    {
        rump = Cut(fur, 104, 131, 105, 131, 9, 40, 132, 66, 108, 86, 93, 105, 79, 143, 72, 165, 95, 159, 180, 116, 187, 82, 179, 59, 169, 46, 153);
        barrel = Cut(fur, 104, 131, 239, 132, 9, 95, 90, 119, 65, 220, 71, 240, 81, 251, 92, 262, 114, 260, 159, 243, 177, 212, 184, 183, 200, 149, 196, 109, 182, 90, 140);
        neck = Cut(fur, 239, 132, 288, 100, 10, 196, 112, 212, 90, 240, 76, 275, 68, 297, 94, 306, 126, 290, 150, 269, 170, 237, 167, 209, 151);
        head = Cut(fur, 288, 100, 289, 100, 10, 238, 82, 265, 61, 295, 23, 346, 27, 365, 61, 366, 142, 306, 147, 282, 160, 257, 151, 242, 119);
        plume = new[]
        {
            Cut(fur, 81, 105, 70, 90, 7, 32, 68, 82, 64, 96, 89, 99, 117, 69, 126, 40, 112),
            Cut(fur, 70, 90, 65, 69, 7, 24, 59, 82, 54, 92, 77, 88, 95, 79, 105, 37, 106),
            Cut(fur, 65, 69, 68, 51, 7, 23, 37, 72, 27, 87, 50, 84, 76, 35, 90),
            Cut(fur, 68, 51, 79, 40, 7, 27, 47, 56, 5, 83, 6, 95, 48, 79, 67, 40, 72),
            Cut(fur, 79, 40, 96, 37, 6, 48, 6, 103, 2, 110, 58, 78, 60, 58, 47),
            Cut(fur, 96, 37, 113, 41, 6, 77, 6, 125, 5, 141, 66, 88, 61, 80, 43),
        };
        shoulder = Cut(foreLeg, 243, 131, 228, 179, 12, 211, 112, 236, 98, 258, 106, 270, 119, 265, 148, 250, 180, 243, 194, 233, 198, 217, 196, 207, 176, 205, 148);
        arm = Cut(foreLeg, 228, 180, 229, 222, 4, 215, 167, 236, 164, 246, 174, 246, 182, 242, 196, 240, 219, 235, 230, 217, 230, 211, 210, 211, 187);
        toes = Cut(foreLeg, 229, 223, 239, 223, 3, 210, 213, 237, 213, 244, 223, 258, 228, 259, 246, 212, 246);
        thigh = Cut(hindLeg, 105, 133, 137, 169, 15, 69, 112, 87, 97, 110, 94, 134, 105, 151, 122, 163, 145, 159, 177, 146, 192, 120, 192, 98, 183, 82, 171, 68, 149);
        shin = Cut(hindLeg, 137, 166, 128, 200, 7, 108, 149, 138, 145, 156, 158, 157, 182, 146, 199, 141, 210, 130, 216, 116, 215, 108, 207, 104, 194, 101, 168);
        hock = Cut(fur, 123, 201, 141, 225, 4, 107, 198, 116, 188, 128, 187, 138, 194, 141, 209, 151, 224, 144, 232, 127, 231, 110, 219);
    }

    /// <summary>Draws one gait pose: far legs first (darker), then tail, body, near legs and head.</summary>
    public void Draw(int i, Gait mode, Transform2D ground, PartDrawer draw, RigStyle style = null)
    {
        style ??= RigStyle.Neutral;
        double cycle = i / (double)PoseCount, t = cycle * 2 * Math.PI;
        var o = new Spine(i, mode);
        Leg(cycle, false, true, o, mode, ground, FarTone, draw, style);
        Leg(cycle, true, true, o, mode, ground, FarTone, draw, style);
        DrawTail(o.TailRoot, t, mode, ground, draw, style);
        Place(rump, o.Hip, o.Pelvis, 1, ground, White, draw);
        Link(barrel, o.Hip, o.Chest, ground, White, draw);
        Link(neck, o.Chest, o.Head, ground, White, draw);
        Leg(cycle, false, false, o, mode, ground, White, draw, style);
        Leg(cycle, true, false, o, mode, ground, White, draw, style);
        Place(head, o.Head, o.HeadTilt + style.HeadTilt, 1, ground, White, draw);
    }

    /// <summary>Convex hull of the area visible across all poses of a gait (shadow included), relative to the ground point.
    /// With a style range, the hull covers the extremes of the style (all min/max combinations of tail lift, head tilt and tail swing at the largest stride).</summary>
    public Vector2[] Points(Gait gait, int size, RigStyleSettings range = null)
    {
        var ground = GroundTransform(size, false);
        var list = new List<Vector2>();
        var styles = new List<RigStyle>();
        if (range == null)
        {
            styles.Add(RigStyle.Neutral);
        }
        else
        {
            double[] lifts = { range.TailLift.Min, range.TailLift.Max };
            double[] tilts = { range.HeadTilt.Min, range.HeadTilt.Max };
            double[] swings = { range.TailSwing.Min, range.TailSwing.Max };
            foreach (double lift in lifts)
                foreach (double tilt in tilts)
                    foreach (double swing in swings)
                        styles.Add(new RigStyle { TailLift = lift, HeadTilt = tilt, TailSwing = swing, StrideScale = range.StrideScale.Max });
        }
        foreach (var style in styles)
        {
            for (int i = 0; i < PoseCount; i++)
            {
                Draw(i, gait, ground, (p, m, _) =>
                {
                    list.Add(m * p.Origin);
                    list.Add(m * (p.Origin + new Vector2(p.Size.X, 0)));
                    list.Add(m * (p.Origin + new Vector2(0, p.Size.Y)));
                    list.Add(m * (p.Origin + p.Size));
                }, style);
            }
        }
        Region.AddShadow(list, ShadowWidth, size / 160f);
        return Geometry2D.ConvexHull(list.ToArray());
    }

    void Place(Part p, Joint point, double rotation, double stretch, Transform2D ground, Color color, PartDrawer draw)
    {
        var m = new Transform2D((float)rotation, new Vector2((float)point.X, (float)point.Y));
        if (stretch != 1)
        {
            float angle = (float)p.Angle;
            m = m * new Transform2D(angle, Vector2.Zero)
                  * Transform2D.Identity.Scaled(new Vector2((float)stretch, 1))
                  * new Transform2D(-angle, Vector2.Zero);
        }
        draw(p, ground * m, color);
    }

    void Link(Part p, Joint a, Joint b, Transform2D ground, Color color, PartDrawer draw)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        Place(p, a, Math.Atan2(dy, dx) - p.Angle, Math.Sqrt(dx * dx + dy * dy) / p.Length, ground, color, draw);
    }

    static Joint Bend(Joint root, Joint tip, double upper, double lower, int sign)
    {
        double dx = tip.X - root.X, dy = tip.Y - root.Y, d = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        double along = (upper * upper - lower * lower + d * d) / (2 * d);
        double sq = upper * upper - along * along;
        double shift = sign * Math.Sqrt((sq + Math.Sqrt(sq * sq + 3600)) * .5);
        return root.Offset(dx * along / d + dy * shift / d, (dy * along - dx * shift) / d);
    }

    // A six-segment tail that tapers toward the tip. The wave travels from root to tip with a delay and flares slightly sideways.
    void DrawTail(Joint joint, double t, Gait mode, Transform2D ground, PartDrawer draw, RigStyle style)
    {
        bool trotting = mode == Gait.Trot, low = mode == Gait.Sniff;
        for (int j = 0; j < plume.Length; j++)
        {
            double q = t - .35 - j * .43;
            double angle = style.TailLift + (trotting ? -1.14 : low ? -.51 : -.23) + (trotting ? .22 : .425 + .047 * j) * Math.Sin(q) * style.TailSwing
                + .095 * Math.Sin(2 * q - .8) + (trotting ? -.29 * j : 0);
            double flare = .43 * Math.Sin(t + .9 - .27 * j);
            Place(plume[j], joint, angle, Math.Cos(flare), ground, White, draw);
            joint = joint.Rotate(Links[j].X * Math.Cos(flare), Links[j].Y * Math.Cos(flare), angle);
        }
    }

    void Leg(double cycle, bool fore, bool far, Spine o, Gait mode, Transform2D ground, Color color, PartDrawer draw, RigStyle style)
    {
        bool trotting = mode == Gait.Trot, low = mode == Gait.Sniff;
        double p = cycle + (fore ? 0 : trotting ? .5 : .19) + (far ? .5 : 0);
        p -= Math.Floor(p);
        double contact = trotting ? .395 : low ? .61 : .565;
        double u = Math.Max(0, (p - contact) / (1 - contact));
        double swing = Math.Sin(Math.PI * u);
        double lift = (fore ? 26 : 22) * (trotting ? 1.59 : low ? .79 : 1) * swing * swing;
        // Soft lift-off and landing. While planted, the local X exactly cancels the body's forward motion.
        double dx = (contact / 2 - p + u * u * (3 - 2 * u)) * CycleLength(mode) * style.StrideScale * 160 / .65;
        double y = 223 - lift - (far ? 2 : 0), curl = swing * swing * (1.32 - 1.52 * u);
        double sway = (far ? -1 : 1) * o.Sway;
        var foot = new Joint((fore ? 236 : 98) + dx, y);
        if (fore)
        {
            var socket = o.Chest.Offset(dx * .29 + 1.7 * sway, -2.7 * sway - 3 * swing);
            var elbow = Bend(socket, foot, 49, 51, -1);
            Link(arm, elbow, foot, ground, color, draw);
            Link(shoulder, socket, elbow, ground, color, draw);
        }
        else
        {
            var hip = o.Hip.Offset(dx * .13 - 1.7 * sway, 2.3 * sway);
            double flex = .45 + dx * .006 + swing * .33;
            var ankle = foot.Offset(-34 * Math.Sin(flex), -34 * Math.Cos(flex));
            var knee = Bend(hip, ankle, 48, 43, 1);
            Link(hock, ankle, foot, ground, color, draw);
            Link(shin, knee, ankle, ground, color, draw);
            Link(thigh, hip, knee, ground, color, draw);
        }
        Place(toes, foot, curl, 1, ground, color, draw);
    }

    // A texture piece cut to a polygon with softened edges.
    static Part Cut(Image sheet, double x, double y, double bx, double by, double feather, params int[] xy)
    {
        int n = xy.Length / 2;
        var p = new Vector2[n];
        int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
        for (int i = 0; i < n; i++)
        {
            p[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            minX = Math.Min(minX, xy[i * 2]); maxX = Math.Max(maxX, xy[i * 2]);
            minY = Math.Min(minY, xy[i * 2 + 1]); maxY = Math.Max(maxY, xy[i * 2 + 1]);
        }
        int ox = minX - 2, oy = minY - 2, w = maxX - minX + 4, h = maxY - minY + 4;
        int sw = sheet.GetWidth(), sh = sheet.GetHeight();
        byte[] src = sheet.GetData();
        var d = new byte[w * h * 4];
        for (int j = 0; j < h; j++)
        {
            for (int i = 0; i < w; i++)
            {
                double px = ox + i + .5, py = oy + j + .5;
                if (!Contains(p, px, py)) continue;
                int sx = Math.Clamp(ox + i, 0, sw - 1), sy = Math.Clamp(oy + j, 0, sh - 1);
                int k = (sy * sw + sx) * 4, dst = (j * w + i) * 4;
                if (src[k + 3] == 0) continue;
                double nearest = feather * feather;
                for (int e = 0; e < n; e++)
                {
                    var a = p[e];
                    var b = p[(e + 1) % n];
                    double dx = b.X - a.X, dy = b.Y - a.Y, qx = px - a.X, qy = py - a.Y;
                    double lenSq = dx * dx + dy * dy;
                    double f = lenSq < 1e-9 ? 0 : Math.Max(0, Math.Min(1, (qx * dx + qy * dy) / lenSq));
                    qx -= dx * f; qy -= dy * f;
                    nearest = Math.Min(nearest, qx * qx + qy * qy);
                }
                double opacity = Math.Min(1, Math.Sqrt(nearest) / feather);
                for (int c = 0; c < 4; c++) d[dst + c] = (byte)Math.Round(src[k + c] * opacity);
            }
        }
        var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, d);
        img.GenerateMipmaps();
        return new Part
        {
            Texture = ImageTexture.CreateFromImage(img),
            Origin = new Vector2((float)(ox - x), (float)(oy - y)),
            Size = new Vector2(w, h),
            Angle = Math.Atan2(by - y, bx - x),
            Length = Math.Sqrt((x - bx) * (x - bx) + (y - by) * (y - by)),
        };
    }

    static bool Contains(Vector2[] poly, double x, double y)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            double xi = poly[i].X, yi = poly[i].Y, xj = poly[j].X, yj = poly[j].Y;
            if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
        }
        return inside;
    }
}
