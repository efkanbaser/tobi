using System;
using Godot;

namespace Tobi;

/// <summary>What he does on a wall.</summary>
public enum RigClimbStage { Off, Leap, Climb, Hang, Slide, Drop, PullUp }

/// <summary>
/// Climbing up a wall like a cat on a curtain: he jumps at it, digs his claws in and goes up in bounds (both front paws reach, then
/// the hind legs gather under him and push), hangs there, and slides down again. On the wall the ground of the art is the wall: the
/// whole picture is turned by a quarter, and a paw that holds on stays exactly where it is. Heights are sizes above the ground, for
/// the middle of his body; the wall is in front of him.
/// </summary>
public sealed class RigClimb
{
    public RigClimbStage Stage { get; private set; } = RigClimbStage.Off;
    /// <summary>The ground point: how far from the wall (sizes) and how high.</summary>
    public float Away { get; private set; }
    public float Height { get; private set; }
    /// <summary>0 on the ground, 1 on the wall (a quarter turn).</summary>
    public float Turn { get; private set; }
    /// <summary>How fast he slides (sizes per second).</summary>
    public float Speed { get; private set; }
    public bool On => Stage != RigClimbStage.Off;

    readonly RigClimbSettings cfg;
    double at, time;
    float pace = 1f;             // above 1: in a mad rush
    bool running;                // straight out of a gallop, without crouching
    float start, goal, bound, startAway, inward;
    int bounds, done;

    const float Pixels = 900f;     // canvas pixels of one size

    public RigClimb(RigClimbSettings settings) => cfg = settings;

    static float Ease(double x) => (float)RigMath.Smooth01(Math.Clamp(x, 0.0, 1.0));
    static float Bell(double x) => Mathf.Sin(Mathf.Pi * (float)Math.Clamp(x, 0.0, 1.0));

    void Go(RigClimbStage stage)
    {
        Stage = stage;
        at = 0.0;
    }

    /// <summary>He jumps at the wall and climbs until the middle of his body is this high. away: how far his ground point is from it.
    /// quick: how much faster than usual he climbs; run: he comes in a gallop and does not crouch first.</summary>
    public void Begin(float away, float height, float quick = 1f, bool run = false)
    {
        pace = Math.Max(0.3f, quick);
        running = run;
        startAway = Away = away;
        Height = Turn = Speed = 0f;
        goal = Math.Max(height, (float)cfg.LeapTo);
        float way = goal - (float)cfg.LeapTo;
        bounds = Math.Max(0, (int)Math.Round(way / cfg.Bound));
        bound = bounds > 0 ? way / bounds : 0f;
        done = 0;
        Go(RigClimbStage.Leap);
    }

    public void LetSlide()
    {
        if (Stage is not (RigClimbStage.Hang or RigClimbStage.Climb)) return;
        start = Height;
        Speed = 0f;
        Go(RigClimbStage.Slide);
    }

    /// <summary>He pulls himself up over the top edge of the wall, which is this high, and stands this far behind it.</summary>
    public void PullUp(float top, float behind)
    {
        if (Stage != RigClimbStage.Hang) return;
        start = Height;
        goal = top;
        inward = behind;
        Go(RigClimbStage.PullUp);
    }

    public void Stop() => Go(RigClimbStage.Off);

    /// <summary>Hanging still long enough to do something else.</summary>
    public double HangSec => Stage == RigClimbStage.Hang ? at : 0.0;

    // When the paws leave the wall and hold on again, as shares of one bound: near hind, near front, far hind, far front.
    static bool Front(int leg) => leg is RigSkeleton.NearFront or RigSkeleton.FarFront;

    void Swing(int leg, out double a, out double b)
    {
        bool far = leg >= RigSkeleton.FarHind;
        // The two of a pair are never quite together, and the other one leads the next time.
        double late = far == (done % 2 == 0) ? 0.09 : 0.0;
        a = (Front(leg) ? 0.03 : 0.5) + late;
        b = a + (Front(leg) ? 0.34 : 0.32);
    }

    /// <summary>One step. pose is laid over his standing rig, paws are the extra ways of the paws.</summary>
    public void Step(double dt, ref RigPose pose, Vector2[] paws)
    {
        if (!On) return;
        at += dt;
        time += dt;
        RigPose wall = cfg.Wall.ToPose();
        switch (Stage)
        {
            case RigClimbStage.Leap:
            {
                double crouch = running ? 0.0 : cfg.CrouchSec, fly = running ? cfg.RunLeapSec : cfg.LeapSec, u = (at - crouch) / fly;
                if (u < 0.0)
                {
                    // Looks up, sinks down and wiggles.
                    float low = Ease(at / crouch * 1.25);
                    pose = RigPose.Lerp(pose, cfg.Crouch.ToPose(), low);
                    pose.RumpY += 7f * low * (float)Math.Sin(at * Math.Tau * 4.5) * Ease((at / crouch - 0.35) * 4.0);
                    break;
                }
                u = Math.Min(1.0, u);
                float up = (float)(1.0 - Math.Pow(1.0 - u, 1.7));
                Height = (float)cfg.LeapTo * up;
                Turn = Ease(u * 1.15);
                Away = Mathf.Lerp(startAway, 0f, Ease(u * 1.1));
                RigPose reachOut = cfg.Leap.ToPose();
                pose = u < 0.6 ? RigPose.Lerp(running ? pose : cfg.Crouch.ToPose(), reachOut, Ease(u / 0.35)) : RigPose.Lerp(reachOut, wall, Ease((u - 0.6) / 0.4));
                if (u >= 1.0) Land();
                break;
            }
            case RigClimbStage.Climb:
            {
                double each = cfg.BoundSec / pace, u = at / each;
                if (u >= 1.0)
                {
                    at -= each;
                    u = at / each;
                    done++;
                    Height = start + bound;
                    start = Height;
                    if (done >= bounds)
                    {
                        Go(RigClimbStage.Hang);
                        pose = Hanging(wall, paws);
                        break;
                    }
                }
                // The hind legs push while the front paws reach; then he hangs on the front paws and gathers his hind legs.
                float moved = (float)(u - 0.62 * Math.Sin(Math.Tau * (u + 0.27)) / Math.Tau + 0.62 * Math.Sin(Math.Tau * 0.27) / Math.Tau);
                Height = start + bound * moved;
                float way = bound * Pixels, stretch = (float)Math.Cos(Math.Tau * (u - 0.3));
                for (int i = 0; i < 4; i++)
                {
                    Swing(i, out double a, out double b);
                    double s = (u - a) / (b - a);
                    paws[i] = new Vector2(way * (Ease(s) - moved), -(float)(Front(i) ? cfg.LiftFront : cfg.LiftHind) * Bell(s));
                }
                pose = wall;
                pose.ChestX += (float)cfg.StretchPx * stretch;
                pose.RumpX -= (float)cfg.StretchPx * stretch;
                pose.RumpA -= (float)(cfg.ArchDeg * Math.PI / 180.0) * stretch;
                pose.RumpY -= (float)cfg.ArchPx * Math.Max(0f, -stretch);
                pose.ChestA += (float)(cfg.ArchDeg * 0.4 * Math.PI / 180.0) * stretch;
                pose.TailLean += 0.12f * stretch;
                break;
            }
            case RigClimbStage.Hang:
                pose = Hanging(wall, paws);
                break;
            case RigClimbStage.Slide:
            {
                Speed = Math.Min((float)cfg.SlideSpeed, Speed + (float)(cfg.SlideGrow * dt));
                // The claws catch now and then: he slides in jerks.
                float jerk = 0.72f + 0.28f * (float)Math.Sin(time * Math.Tau * cfg.JerkHz);
                Height -= (float)(Speed * jerk * dt);
                float on = Ease(at / 0.3);
                pose = RigPose.Lerp(wall, cfg.Sliding.ToPose(), on);
                for (int i = 0; i < 4; i++)
                {
                    float beat = (float)Math.Sin(time * Math.Tau * cfg.ScrabbleHz + i * 1.9);
                    paws[i] = new Vector2(Front(i) ? 26f : 16f, 0f) * beat * on;
                    paws[i].Y = -14f * Math.Max(0f, beat) * on;
                }
                if (Height <= (float)cfg.DropFrom)
                {
                    start = Height;
                    Go(RigClimbStage.Drop);
                }
                break;
            }
            case RigClimbStage.PullUp:
            {
                double u = Math.Min(1.0, at / cfg.PullSec);
                Height = Mathf.Lerp(start, goal, Ease(u / 0.72));
                Turn = 1f - Ease((u - 0.24) / 0.6);
                Away = -inward * Ease((u - 0.2) / 0.75);
                RigPose over = cfg.Over.ToPose();
                pose = u < 0.45 ? RigPose.Lerp(cfg.Hanging.ToPose(), over, Ease(u / 0.42)) : RigPose.Lerp(over, pose, Ease((u - 0.6) / 0.4));
                // One hind paw after the other comes up over the edge.
                for (int i = 0; i < 4; i++)
                {
                    if (Front(i)) continue;
                    double s = (u - (i == RigSkeleton.NearHind ? 0.3 : 0.42)) / 0.4;
                    paws[i] = new Vector2(60f, -70f) * Bell(s);
                }
                if (u >= 1.0) Go(RigClimbStage.Off);
                break;
            }
            case RigClimbStage.Drop:
            {
                // Pushes himself off, hind paws first on the ground, then the front.
                double u = Math.Min(1.0, at / cfg.DropSec);
                Turn = 1f - Ease((u - 0.05) / 0.8);
                Height = start * (1f - Ease(u / 0.85));
                Away = (float)cfg.DropAway * Ease(u / 0.8);
                RigPose down = cfg.Land.ToPose();
                pose = u < 0.7 ? RigPose.Lerp(cfg.Sliding.ToPose(), down, Ease(u / 0.6)) : RigPose.Lerp(down, pose, Ease((u - 0.7) / 0.3));
                if (u >= 1.0) Go(RigClimbStage.Off);
                break;
            }
        }
    }

    void Land()
    {
        Height = start = (float)cfg.LeapTo;
        Turn = 1f;
        Away = 0f;
        Go(bounds > 0 ? RigClimbStage.Climb : RigClimbStage.Hang);
    }

    // He hangs on his front claws: sinks a little, breathes, and now and then a hind paw looks for a better hold.
    RigPose Hanging(RigPose wall, Vector2[] paws)
    {
        RigPose p = RigPose.Lerp(wall, cfg.Hanging.ToPose(), Ease(at / 0.45));
        float breath = (float)Math.Sin(time * Math.Tau * 0.75);
        p.ChestY -= 3f * breath;
        double step = (at - 0.9) % 2.3;
        int leg = (int)((at - 0.9) / 2.3) % 2 == 0 ? RigSkeleton.NearHind : RigSkeleton.FarHind;
        if (at > 0.9 && step < 0.55) paws[leg] = new Vector2(-46f * Bell(step / 0.55 * 0.9), -34f * Bell(step / 0.275 % 1.0));
        return p;
    }
}

/// <summary>How he climbs (settings.json "rig.climb"). Postures as in rig.postures, laid on the wall: x is up, y is into the wall.</summary>
public sealed class RigClimbSettings
{
    /// <summary>How closely he follows the movement (seconds).</summary>
    public double BlendSec { get; set; } = 0.03;
    public double CrouchSec { get; set; } = 0.62;
    public double LeapSec { get; set; } = 0.34;
    public double RunLeapSec { get; set; } = 0.27;
    /// <summary>How high the leap takes him (sizes, middle of the body).</summary>
    public double LeapTo { get; set; } = 0.95;
    /// <summary>One bound: how far (sizes) and how long.</summary>
    public double Bound { get; set; } = 0.36;
    public double BoundSec { get; set; } = 0.33;
    public double LiftFront { get; set; } = 70;
    public double LiftHind { get; set; } = 48;
    public double StretchPx { get; set; } = 26;
    public double ArchDeg { get; set; } = 9;
    public double ArchPx { get; set; } = 26;
    public double SlideSpeed { get; set; } = 1.5;
    public double SlideGrow { get; set; } = 1.6;
    public double JerkHz { get; set; } = 3.1;
    public double ScrabbleHz { get; set; } = 4.2;
    /// <summary>Lower than this he pushes himself off the wall.</summary>
    public double DropFrom { get; set; } = 0.8;
    public double DropSec { get; set; } = 0.42;
    public double DropAway { get; set; } = 0.7;
    public double PullSec { get; set; } = 0.68;
    public RigPosture Crouch { get; set; } = new() { RumpX = 40, RumpY = 118, RumpDeg = 4, ChestX = -30, ChestY = 150, ChestDeg = -14, HindX = 70, HindPawDeg = -6, FarHindX = -30, FrontX = 20, FarFrontX = 40, NeckDeg = -22, HeadDeg = -22, TailLeanDeg = -70, TailCurlDeg = -50, TailTipDeg = 40 };
    public RigPosture Leap { get; set; } = new() { RumpY = 10, ChestX = 36, ChestY = 10, HindX = -170, HindY = -30, HindPawDeg = 44, FarHindX = -24, FrontX = 260, FrontY = -170, FrontPawDeg = -50, FarFrontX = 30, FarFrontY = 24, NeckDeg = 26, HeadDeg = -20, TailLeanDeg = -40, TailCurlDeg = 0, TailFree = true };
    public RigPosture Wall { get; set; } = new() { RumpY = 112, RumpDeg = 4, ChestY = 118, ChestX = 14, ChestDeg = -6, HindX = 40, FarHindX = 60, FrontX = 190, FrontPawDeg = -14, FarFrontX = 50, NeckDeg = 44, HeadDeg = -40, TailLeanDeg = -48, TailCurlDeg = -40, TailFree = true };
    public RigPosture Hanging { get; set; } = new() { RumpX = -34, RumpY = 128, RumpDeg = 10, ChestX = -10, ChestY = 104, ChestDeg = -4, HindX = 60, FarHindX = 62, FrontX = 215, FrontPawDeg = -14, FarFrontX = 40, NeckDeg = 36, HeadDeg = -30, TailLeanDeg = -52, TailCurlDeg = -88, TailTipDeg = 46, TailFree = true };
    public RigPosture Sliding { get; set; } = new() { RumpX = -34, RumpY = 124, RumpDeg = 6, ChestX = -30, ChestY = 116, HindX = 90, FarHindX = 44, FrontX = 230, FrontPawDeg = -14, FarFrontX = 40, NeckDeg = 34, HeadDeg = -20, TailLeanDeg = -6, TailCurlDeg = -20, TailFree = true };
    public RigPosture Over { get; set; } = new() { RumpX = -10, RumpY = 84, RumpDeg = 16, ChestX = 20, ChestY = 92, ChestDeg = 4, HindX = 60, HindPawDeg = 10, FarHindX = -40, FrontX = 60, FrontY = -10, FarFrontX = 70, NeckDeg = 10, HeadDeg = -10, TailLeanDeg = -30, TailCurlDeg = -40, TailFree = true };
    public RigPosture Land { get; set; } = new() { RumpY = 86, ChestY = 30, ChestDeg = -10, RumpDeg = -8, HindX = 40, FrontX = 40, FarFrontX = 30, NeckDeg = 4, TailLeanDeg = -20, TailCurlDeg = -20 };
}
