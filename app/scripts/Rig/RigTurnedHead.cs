using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>One drawing of the turned head (three-quarter or front): its place on the canvas of the side rig and its ears.</summary>
public sealed class RigHeadView
{
    public Vector2 At, EarNear, EarFar, EyeNear, EyeFar;
}

public enum RigMouth { Closed, Open, Yawn }

/// <summary>
/// The head of the side rig when it turns toward the viewer. Turn goes from 0 (side view) over 0.5 (three-quarter) and 1 (he looks
/// at you) to 1.5 (three-quarter, back over his shoulder: the same drawing mirrored). The pupils, lids, ears and the mouth are
/// separate layers. Everything moves toward its goal, so whoever uses it only sets the goals.
/// </summary>
public sealed class RigTurnedHead
{
    /// <summary>Back to front.</summary>
    public static readonly string[] Parts = { "ear_far", "head", "eyes", "pupils", "lids_half", "lids_closed", "mouth_open", "mouth_yawn", "ear_near" };

    readonly RigHeadSettings cfg;
    readonly RigHeadView[] views;
    readonly RigSkinnedLayer[][] layers = new RigSkinnedLayer[2][];
    readonly RigSkinnedLayer backHead;     // the three-quarter head for looking back: without the fur that would stick out before the chest
    readonly Vector2 centre;
    readonly List<RigSkinnedLayer> shown = new();
    float speed;

    // Goals.
    public float TurnGoal;
    /// <summary>Where he looks: -1..1, forward and down (canvas directions).</summary>
    public Vector2 GazeGoal;
    /// <summary>0 = open, 0.5 = sleepy, 1 = closed.</summary>
    public float LidsGoal;
    public RigMouth Mouth;
    /// <summary>The head tilted to the side, radians.</summary>
    public float TiltGoal;
    /// <summary>He looks up (-) or down, radians. A turned head does not take the neck along.</summary>
    public float PitchGoal;
    /// <summary>0 = narrow pupils (bright light, calm), 1 = huge ones (hunting, excited, frightened).</summary>
    public float PupilGoal = 0.25f;
    /// <summary>The ears turned outward and back, radians (angry: far; listening: a little), each by itself.</summary>
    public float EarNearGoal, EarFarGoal;

    /// <summary>He shakes his head, right now (no easing): tilted (radians), moved sideways (pixels), and the ears dragging behind.</summary>
    public float Shake, ShakeX, EarDrag;

    /// <summary>How far the far ear is laid back, radians.</summary>
    public float EarFar => earFar;

    public float Turn { get; private set; }
    Vector2 gaze;
    float lids, tilt, open, yawn, pitch, pupil = 0.25f, earNear, earFar;

    /// <summary>How much of the side view of the head still shows (1 = only that).</summary>
    public float SideAlpha { get; private set; } = 1f;
    /// <summary>He shows the side view and wants nothing else.</summary>
    public bool AtSide => Turn <= 0.001f && TurnGoal <= 0.001f;

    /// <summary>Where the front view is on the canvas.</summary>
    public Vector2 FrontAt => views[1].At;

    /// <summary>He looks back over his shoulder.</summary>
    public bool Over => Turn >= (float)cfg.BackFrom;

    /// <summary>The head goes to another view (Turning is also true while it only follows the cursor a little).</summary>
    public bool Swinging => Math.Abs(Turn - TurnGoal) > 0.05f;

    /// <summary>The head itself turns (not only eyes and ears).</summary>
    public bool Turning => Math.Abs(Turn - TurnGoal) > 0.004f;

    public bool Moving => Math.Abs(Turn - TurnGoal) > 0.004f || Math.Abs(earFar - EarFarGoal) > 0.01f || (!AtSide && ((gaze - GazeGoal).Length() > 0.02f || Math.Abs(lids - LidsGoal) > 0.02f
        || Math.Abs(tilt - TiltGoal) > 0.004f || Math.Abs(pitch - PitchGoal) > 0.004f || Math.Abs(pupil - PupilGoal) > 0.02f
        || Math.Abs(earNear - EarNearGoal) > 0.01f || Math.Abs(open - (Mouth == RigMouth.Open ? 1f : 0f)) > 0.02f || Math.Abs(yawn - (Mouth == RigMouth.Yawn ? 1f : 0f)) > 0.02f));

    public RigTurnedHead(RigData data, RigHeadSettings settings)
    {
        cfg = settings;
        views = new[] { data.Quarter, data.Front };
        centre = data.HeadCentre;
        backHead = RigSkinnedLayer.Flat(data.Layers[RigData.BackHead]);
        for (int v = 0; v < 2; v++)
        {
            layers[v] = new RigSkinnedLayer[Parts.Length];
            for (int i = 0; i < Parts.Length; i++) 
            {
                RigLayerImage image = data.Layers[RigData.HeadLayer(v, Parts[i])];
                layers[v][i] = Parts[i] == "pupils" ? RigSkinnedLayer.Pair(image, (views[v].EyeNear.X + views[v].EyeFar.X) * 0.5f) : RigSkinnedLayer.Flat(image);
            }
        }
    }

    public void CreateTextures()
    {
        backHead.CreateTexture();
        foreach (RigSkinnedLayer[] view in layers)
        {
            foreach (RigSkinnedLayer layer in view) layer.CreateTexture();
        }
    }

    /// <summary>Half asleep: the head turns slowly.</summary>
    public bool Drowsy;

    /// <summary>Someone else decides how far the head is turned right now (Force).</summary>
    public bool Forced;

    /// <summary>Puts the head at a place of the turn at once (while he turns around as a whole).</summary>
    public void Force(float turn)
    {
        Turn = TurnGoal = Mathf.Clamp(turn, 0f, 1.5f);
        speed = 0f;
    }

    /// <summary>He is drawn mirrored from now on: the same look, seen from the other side.</summary>
    public void Mirror()
    {
        gaze.X = -gaze.X;
        tilt = -tilt;
        (earNear, earFar) = (earFar, earNear);
    }

    public void Advance(double dt)
    {
        // The turn: quick, with a soft start and stop.
        double w = 1.0 / Math.Max(0.01, cfg.TurnSec * (Drowsy ? 2.2 : 1.0));
        int parts = Math.Max(1, (int)Math.Ceiling(dt / 0.008));
        double h = dt / parts, at = Turn, v = speed;
        for (int i = 0; i < parts; i++)
        {
            v += (w * w * (TurnGoal - at) - 2.0 * w * v) * h;
            at += v * h;
        }
        Turn = (float)at;
        speed = (float)v;
        if (Math.Abs(Turn - TurnGoal) < 0.002f && Math.Abs(speed) < 0.01f)
        {
            Turn = TurnGoal;
            speed = 0f;
        }
        float Near(double sec) => (float)(1.0 - Math.Exp(-dt / Math.Max(0.001, sec)));
        gaze = gaze.Lerp(GazeGoal, Near(cfg.GazeSec));
        tilt = Mathf.Lerp(tilt, TiltGoal, Near(cfg.TiltSec));
        pitch = Mathf.Lerp(pitch, PitchGoal, Near(cfg.GazeSec * 1.5));
        pupil = Mathf.Lerp(pupil, PupilGoal, Near(cfg.PupilSec));
        earNear = Mathf.Lerp(earNear, EarNearGoal, Near(cfg.EarSec));
        earFar = Mathf.Lerp(earFar, EarFarGoal, Near(cfg.EarSec));
        lids = Mathf.MoveToward(lids, LidsGoal, (float)(dt / Math.Max(0.001, cfg.LidSec)));
        open = Mathf.Lerp(open, Mouth == RigMouth.Open ? 1f : 0f, Near(cfg.MouthSec));
        yawn = Mathf.Lerp(yawn, Mouth == RigMouth.Yawn ? 1f : 0f, Near(cfg.MouthSec));
    }

    // While one view takes over from another, one of the two is always opaque.
    static void Hand(float turn, float at, float width, out float before, out float after)
    {
        float u = Mathf.Clamp((turn - at) / width + 0.5f, 0f, 1f);
        before = Math.Min(1f, 2f * (1f - u));
        after = Math.Min(1f, 2f * u);
    }

    /// <summary>Puts the visible drawings on screen. nod: the head up (-) or down by the posture, radians; ear: a twitch of the near
    /// ear, radians; map: where a point of the canvas is on screen; scale: of the pictures.</summary>
    public void Place(RigBone head, float nod, float ear, Func<Vector2, Vector2> map, Vector2 scale)
    {
        shown.Clear();
        SideAlpha = 1f;
        if (AtSide) return;
        // While he turns around as a whole it goes too fast for a cross-fade: two heads would show at once.
        float width = (float)cfg.HandWidth * (Forced ? 0.02f : 1f);
        Hand(Turn, (float)cfg.QuarterFrom, width, out float side, out float quarterIn);
        Hand(Turn, (float)cfg.FrontFrom, width, out float quarterOut, out float frontIn);
        Hand(Turn, (float)cfg.BackFrom, width, out float frontOut, out float backIn);
        // The head only draws back over the shoulder once it is past the front view, so that the two faces meet where they change.
        float over = RigMath.Smooth01((Turn - (float)cfg.BackFrom + 0.04f) / (1.5f - (float)cfg.BackFrom));
        float meet = (float)cfg.BackMeetPx;
        SideAlpha = side;
        float headTurn = head.Angle - head.RestAngle;
        // The later view lies on top while it comes in, the earlier one while it goes out.
        Show(0, false, Math.Min(quarterIn, quarterOut), 0.5f);
        Show(1, false, Math.Min(frontIn, frontOut), 1f);
        Show(0, true, backIn, 1.5f);

        void Show(int view, bool mirrored, float alpha, float middle)
        {
            if (alpha < 0.004f) return;
            // The same drawing cannot be on screen twice; between 0.5 and 1.5 there is always the front view.
            RigHeadView v = views[view];
            Vector2 at = v.At;
            if (mirrored) at = new Vector2(2f * views[1].At.X - at.X + Mathf.Lerp(meet, (float)cfg.BackX, over), at.Y + (float)cfg.BackY * over);
            else if (view == 1 && Turn > 1f) at.X -= meet * RigMath.Smooth01((Turn - 1f) / ((float)cfg.BackFrom - 1f));
            at.X -= (Turn - middle) * (float)cfg.ParallaxPx - ShakeX;
            // A drawing from the front cannot nod by turning: it moves up and down instead.
            float nods = view == 1 ? 0f : (float)cfg.QuarterNod;
            float lift = (nod * (1f - nods) + pitch) * (float)cfg.NodPx, most = (float)cfg.LiftMostPx;
            // Up only a little, softly held back: any further and the head leaves the ruff.
            at.Y += lift < 0f ? -most * (float)Math.Tanh(-lift / most) : lift;
            float turn = (mirrored ? -1f : 1f) * (headTurn + pitch) * nods + tilt + Shake;
            Vector2 place = head.Carry(at);
            float side = mirrored ? -1f : 1f;
            Vector2 x = RigMath.Dir(turn) * side, y = new(-Mathf.Sin(turn), Mathf.Cos(turn));

            void Put(int part, float a, Vector2 shift, Vector2 pivot, float around, float flat = 0f)
            {
                if (a < 0.004f) return;
                RigSkinnedLayer layer = part == 1 && mirrored ? backHead : layers[view][part];
                Vector2 px = x, py = y, from = pivot - centre;
                Vector2 to = place + x * (from.X + shift.X) + y * (from.Y + shift.Y);
                if (around != 0f)
                {
                    float c = Mathf.Cos(around), s = Mathf.Sin(around);
                    px = x * c + y * s;
                    py = y * c - x * s;
                }
                layer.PlaceFlat(pivot, map(place) + scale * (to - place), scale * px, scale * py * (1f - flat));
                layer.SetAlpha(a * alpha);
                shown.Add(layer);
            }

            float back = (float)cfg.YawnEarDeg * Mathf.Pi / 180f * yawn;
            float flatNear = Flat(earNear), flatFar = Flat(earFar);
            Put(0, 1f, Vector2.Zero, v.EarFar, back + earFar + EarDrag, flatFar);
            Put(1, 1f, Vector2.Zero, centre, 0f);
            Put(2, 1f, Vector2.Zero, centre, 0f);
            Vector2 look = gaze.Length() > 1f ? gaze.Normalized() : gaze;
            layers[view][3].SetPair(v.EyeNear, v.EyeFar, Mathf.Lerp((float)cfg.PupilNarrow, (float)cfg.PupilWide, pupil),
                Mathf.Lerp(1.05f, (float)cfg.PupilWide, pupil));
            Put(3, 1f, new Vector2(look.X * side * (float)cfg.PupilX, look.Y * (float)cfg.PupilY), centre, 0f);
            Put(4, lids is > 0.2f and < 0.8f ? 1f : 0f, Vector2.Zero, centre, 0f);
            Put(5, lids >= 0.8f ? 1f : 0f, Vector2.Zero, centre, 0f);
            Put(6, open, Vector2.Zero, centre, 0f);
            Put(7, yawn, Vector2.Zero, centre, 0f);
            Put(8, 1f, Vector2.Zero, v.EarNear, -back + ear - earNear + EarDrag, flatNear);
        }

        // An ear that is laid back looks shorter.
        float Flat(float angle) => Mathf.Clamp(Mathf.Abs(angle) - 0.25f, 0f, 1f) * (float)cfg.EarShorter;
    }

    /// <summary>The layers of the last Place, back to front.</summary>
    public IReadOnlyList<RigSkinnedLayer> Shown => shown;

    /// <summary>Around the head (not the corners of the pictures), for the click region.</summary>
    public void AddPoints(RigHull hull)
    {
        foreach (RigSkinnedLayer layer in shown)
        {
            if (!layer.Name.EndsWith("_head") && !layer.Name.Contains("_ear_")) continue;
            Vector2[] q = layer.Screen;
            Vector2 middle = (q[0] + q[2]) * 0.5f, a = (q[1] - q[0]) * 0.5f, b = (q[3] - q[0]) * 0.5f;
            for (int i = 0; i < 12; i++) hull.Add(middle + a * Mathf.Cos(i * Mathf.Tau / 12f) + b * Mathf.Sin(i * Mathf.Tau / 12f));
        }
    }
}
