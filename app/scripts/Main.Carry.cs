using System;
using Godot;

namespace Tobi;

/// <summary>
/// Carrying him by the part you grabbed: scruff, head, tail, a paw, or just around the body. That part stays under the cursor and the
/// rest of him hangs and swings from it (Rig/RigHang.cs). By the scruff he goes limp like a kitten; by the tail or a paw he protests.
/// Numbers: settings.json "rig.hang", "alive.grip"; the postures are rig.postures held...
/// </summary>
public partial class Main
{
    RigGrip pressGrip;
    int pressPart;
    Vector2 gripFrom, gripMouse;     // where his ground point was from the hand when he was lifted; the hand a frame ago
    float gripSpeed, gripPush;
    long gripAt;
    bool gripFresh;

    // Developer capture: a hand that is not the mouse carries him by one part after the other.
    static readonly (RigGrip Grip, int Part)[] CarryDemo =
        { (RigGrip.Scruff, 0), (RigGrip.Head, 0), (RigGrip.Tail, 6), (RigGrip.FrontPaw, RigSkeleton.NearFront), (RigGrip.HindPaw, RigSkeleton.NearHind), (RigGrip.Body, 0) };
    const int CarryDemoMs = 3300, CarryDemoHoldMs = 2500;
    long carryDemoAt = -1;
    int carryDemoStep = -1;
    Vector2I demoStart;
    Vector2I? demoHand;

    /// <summary>Where the hand is that presses and carries him: the mouse.</summary>
    Vector2I Hand => demoHand ?? DisplayServer.MouseGetPosition();

    void StepCarryDemo(long t)
    {
        if (carryDemoAt < 0 || !sideShown) return;
        int step = (int)((t - carryDemoAt) / CarryDemoMs);
        double ms = (t - carryDemoAt) % CarryDemoMs;
        if (step != carryDemoStep)
        {
            carryDemoStep = step;
            if (step >= CarryDemo.Length)
            {
                carryDemoAt = -1;
                carryDemoStep = -1;
                return;
            }
            var (grip, part) = CarryDemo[step];
            actor.Hang.Begin(grip, part);
            Vector2 at = actor.Local(actor.Hang.Point(actor.Cat));
            actor.Hang.Grip = RigGrip.None;
            demoStart = new Vector2I((int)Math.Round(groundX + at.X), (int)Math.Round(groundY + at.Y));
            demoHand = demoStart;
            OnPressed();
            pressGrip = grip;
            pressPart = part;
        }
        if (demoHand == null) return;
        if (ms >= CarryDemoHoldMs)
        {
            if (pressed) DragEnd();
            demoHand = null;
            return;
        }
        double up = RigMath.Smooth01(ms / 700.0), aside = Math.Sin(Math.Max(0.0, ms - 700.0) / 1800.0 * Math.Tau) * 0.8;
        demoHand = demoStart + new Vector2I((int)(aside * catSize), -(int)(up * 1.1 * catSize));
    }

    bool IsHeld => posture.StartsWith("held");
    bool InHand => pressed && dragged && actor.Hang.Grip != RigGrip.None;
    bool Limp => InHand && actor.Hang.Grip == RigGrip.Scruff;

    string HeldPosture => actor.Hang.Grip switch
    {
        RigGrip.Scruff => "heldScruff",
        RigGrip.Head => "heldHead",
        RigGrip.Tail => "heldTail",
        RigGrip.FrontPaw => "heldPaw",
        RigGrip.HindPaw => "heldHind",
        _ => "held",
    };

    /// <summary>Which part of him is under the cursor.</summary>
    void NoteGrip()
    {
        pressGrip = RigGrip.Body;
        pressPart = 0;
        if (!sideShown || posture == Standing && walking && SideGait() == 3) return;
        var reach = settings.Rig.Hang.Reach;
        RigSkeleton s = actor.Cat.Skeleton;
        Vector2 at = (Vector2)Hand - new Vector2((float)Math.Round(groundX), groundY);
        float best = 1f;
        void Try(RigGrip grip, int part, Vector2 canvasA, Vector2 canvasB, double size)
        {
            Vector2 near = Geometry2D.GetClosestPointToSegment(at, actor.Local(canvasA), actor.Local(canvasB));
            float d = near.DistanceTo(at) / (float)(size * catSize);
            if (d >= best) return;
            best = d;
            pressGrip = grip;
            pressPart = part;
        }
        RigBone neck = s.Bones[RigSkeleton.Neck], head = s.Bones[RigSkeleton.Head];
        Vector2 nape = neck.Carry(RigHang.Nape(s)), skull = head.Carry(s.RestHeadPivot + new Vector2(80, -60));
        Try(RigGrip.Scruff, 0, nape, nape, reach[0]);
        Try(RigGrip.Head, 0, skull, skull, reach[1]);
        // Not right at the root of the tail: there it is his back.
        for (int i = 1; i < s.TailCount; i++)
        {
            RigBone bone = s.Bones[s.TailFirst + i];
            Try(RigGrip.Tail, i, bone.Pos, bone.End, reach[2]);
        }
        for (int i = 0; i < 4; i++)
        {
            RigLegState leg = actor.Cat.Legs[i];
            if (leg.Tuck > 0.5f) continue;
            Try(s.Legs[i].Front ? RigGrip.FrontPaw : RigGrip.HindPaw, s.Legs[i].Front ? RigSkeleton.NearFront : RigSkeleton.NearHind, leg.Ankle, leg.Toe, reach[3]);
        }
        if (posture is "sleep" or "sleepLoaf" && pressGrip is RigGrip.FrontPaw && best > 0.6f) pressGrip = RigGrip.Body;
    }

    /// <summary>He is lifted by the part that was pressed.</summary>
    void BeginGrip(long t)
    {
        actor.Hang.Begin(pressGrip, pressPart);
        gripMouse = Hand;
        gripFrom = new Vector2((float)pressX, pressY) - (Vector2)pressMouse;
        if (grabbedAt != 0f)
        {
            // From the wall: he hangs in the hand as he hung there, and swings upright.
            actor.Hang.StartAt(grabbedAt);
            if (pressGrip == RigGrip.Body) gripFrom = RigMath.Rotate(gripFrom, -grabbedAt);
            grabbedAt = 0f;
        }
        gripSpeed = gripPush = 0f;
        gripAt = t;
        gripFresh = true;
        if (!Alive) return;
        var g = settings.Alive.Grip;
        double annoys = pressGrip switch { RigGrip.Tail => g.Tail, RigGrip.HindPaw => g.HindPaw, RigGrip.FrontPaw => g.FrontPaw, RigGrip.Head => g.Head, _ => 0.0 };
        if (annoys > 0.0)
        {
            // By the scruff he can be held for as long as you like; the tail is over quickly.
            carryLimitMs = (long)(carryLimitMs * g.Patience);
            Annoy(annoys, "grabbed by the " + pressGrip switch { RigGrip.Tail => "tail", RigGrip.Head => "head", _ => "paw" }, t);
            if (!IsAngry(t)) sounds.Say("complaint");
        }
        brain.Diary.Tell("pickedUp." + pressGrip switch { RigGrip.Scruff => "scruff", RigGrip.Tail => "tail", RigGrip.Head => "head", RigGrip.Body => "body", _ => "paw" });
        if (pressGrip != RigGrip.Body) brain.LogEvent("Picked up", "by the " + pressGrip switch { RigGrip.Scruff => "scruff: he goes limp", RigGrip.Tail => "tail", RigGrip.Head => "head", _ => "paw" });
    }

    /// <summary>His ground point while he is carried: below the hand, as deep as he hangs.</summary>
    void CarryAlong(Vector2I mouse, long t)
    {
        RigHang hang = actor.Hang;
        Vector2 from = gripFrom;
        if (hang.Grip != RigGrip.Body)
        {
            var goal = new Vector2(0f, (float)settings.Rig.Hang.Heights[(int)hang.Grip - 2] * catSize);
            from = gripFrom.Lerp(goal, (float)RigMath.Smooth01((t - gripAt) / 220.0));
        }
        groundX = mouse.X + from.X;
        groundY = (int)Math.Round(mouse.Y + from.Y);
    }

    /// <summary>Once per drawn frame, before he is placed.</summary>
    void StepHang(double dt)
    {
        RigHang hang = actor.Hang;
        if (hang.Grip == RigGrip.None) return;
        var c = settings.Rig.Hang;
        if (!InHand)
        {
            // Let go: he comes upright.
            hang.Weight = Mathf.MoveToward(hang.Weight, 0f, (float)(dt / Math.Max(0.01, c.LetGoSec)));
            if (hang.Weight <= 0f) hang.Grip = RigGrip.None;
            return;
        }
        Vector2 mouse = Hand;
        hang.To = mouse - new Vector2((float)Math.Round(groundX), groundY);
        if (gripFresh)
        {
            // The picked point is not exactly where he was pressed: it slides under the cursor.
            gripFresh = false;
            if (hang.Grip != RigGrip.Body) hang.Slip = actor.Local(hang.Point(actor.Cat)) - hang.To;
        }
        hang.Slip *= (float)Math.Exp(-dt / Math.Max(0.001, c.SlipSec));
        if (dt > 0)
        {
            float speed = (mouse.X - gripMouse.X) / catSize / (float)dt, before = gripSpeed;
            gripSpeed += (speed - gripSpeed) * (1f - (float)Math.Exp(-dt / 0.05));
            gripPush = Mathf.Clamp((gripSpeed - before) / (float)dt, -40f, 40f);
            gripMouse = mouse;
        }
        hang.Swing(dt, gripPush, c);
    }

    /// <summary>What he does while he hangs: limp by the scruff, struggling by the tail or a paw.</summary>
    void HangBody(ref RigPose pose, Vector2[] paws, double sec)
    {
        if (!InHand || Limp || actor.Hang.Grip == RigGrip.Body) return;
        var g = settings.Alive.Grip;
        double a = sec * Math.Tau * g.StruggleHz;
        // In bursts, harder when he is angry.
        float hard = (0.35f + 0.65f * (float)RigMath.Smooth01(0.5 + Math.Sin(sec * 1.9))) * (0.7f + 0.6f * anger) * (float)g.StrugglePx;
        for (int i = 0; i < 4; i++)
        {
            if (i == actor.Hang.Part && actor.Hang.Grip is RigGrip.FrontPaw or RigGrip.HindPaw) continue;
            paws[i] += new Vector2((float)Math.Sin(a + i * 1.7), 0.6f * (float)Math.Cos(a + i * 1.7)) * hard;
        }
        pose.RumpA += 0.05f * hard / 30f * (float)Math.Sin(a * 0.5);
    }

    void HangHead(RigTurnedHead head, long t)
    {
        if (!InHand) return;
        // He tries to keep his face upright.
        head.TiltGoal -= Mathf.Clamp(actor.Hang.Angle * (sideMirrored ? -1f : 1f), -1.8f, 1.8f) * (float)settings.Alive.Grip.HeadUpright;
        if (!Limp || IsAngry(t)) return;
        head.LidsGoal = 0.5f;
        head.GazeGoal = new Vector2(0f, 0.2f);
        head.TiltGoal = 0f;
    }
}
