using System;
using Godot;

namespace Tobi;

/// <summary>
/// Tobi is drawn by the rig (Rig/): one layered picture, moved live. Here it is told what he does in every frame.
/// Numbers are in settings.json "rig" (gaits in "rigProto").
/// </summary>
public partial class Main
{
    RigActor actor;            // null: the rig is off
    RigView rigView;
    readonly RigHull sideHull = new();
    bool sideShown;            // the last frame drawn was the rig
    bool sideMirrored;
    double sideAt;
    bool sideFlipTo;               // the direction he turns to (mirrored or not)
    long sideFlipMs = 1;
    long sideFlipAt = -1;
    bool sideStill;
    double sideX, sideY;
    // [forward, up] in sizes: the mouth standing and biting, and where the slapping paw lands.
    double[] sideStandMouth, sideBiteMouth, sidePawPoint;
    int bottomMargin;          // window height below the ground point (only with the rig)

    bool sideFull;             // he really moves

    /// <summary>He really moves, so every screen refresh counts.</summary>
    bool SideFull => sideShown && sideFull;

    /// <summary>He goes somewhere, turns around or swings from the hand.</summary>
    bool SideTravels => walking || tidy != null || sideFlipAt >= 0 || actor.Hang.Grip != RigGrip.None;

    double[] TidyBitePoint => sideBiteMouth;
    double[] TidyPawPoint => sidePawPoint;

    void CreateSideRig()
    {
        var cfg = settings.Rig;
        RigProtoSettings tuning = settings.RigProto;
        tuning.CanvasToSize = cfg.CanvasToSize;
        RigData data = RigData.Load();
        RigActor.Probe(data, tuning, cfg, default, out sideStandMouth, out _);
        RigActor.Probe(data, tuning, cfg, RigPoses.For(cfg, SidePose.Bite, 1f, false), out sideBiteMouth, out _);
        RigActor.Probe(data, tuning, cfg, RigPoses.For(cfg, SidePose.SlapHit, 1f, false), out _, out sidePawPoint);
        actor = new RigActor(data, tuning, cfg);
        climb = new RigClimb(cfg.Climb);
        LoadPostures();
        rigView = new RigView(actor) { Visible = false };
        AddChild(rigView);
    }

    // ---------------------------------------------------------------- poses

    static float Ease(double u) => (float)Smooth(u);

    // 1: walk, 2: trot, 3: gallop, 0: by the speed (tidying).
    int SideGait()
    {
        if (tidy != null) return 0;
        if (walkKind == WalkKind.Zoom || RunsAtWall) return walkRatio >= settings.Walk.GallopMinRatio ? 3 : 2;
        return gait == Gait.Trot ? 2 : 1;
    }

    // ---------------------------------------------------------------- drawing

    /// <summary>One frame of the rig.</summary>
    void RenderSide(Appearance g, long t)
    {
        var cfg = settings.Rig;
        bool entering = !sideShown;
        double now = NowExact;
        bool sniff = tidy == null && g.Side == SidePose.Walk && gait == Gait.Sniff;
        RigPose target = RigPoses.For(cfg, g.Side, g.U, sniff);
        StepAlive(g, t);
        StepHead(g, t);
        target = ComposeFull(g, target, t);
        if (OnWall)
        {
            target = climbPose;
            for (int i = 0; i < 4; i++) actor.Cat.LegMove[i] = climbPaws[i];
        }
        if (entering)
        {
            actor.Cat.ResetStance();
            actor.Cat.Pose = target;
            sideShown = true;
            actor.Hang.Grip = InHand ? actor.Hang.Grip : RigGrip.None;
            sideMirrored = g.Mirrored;
            sideFlipAt = -1;
            actor.EndTurn();
            sideAt = now - refreshMs;
            sideX = groundX;
            sideY = groundY;
            rigView.Visible = true;
        }

        // Turning around: the head goes first, then the body follows past the front view while the paws step around.
        if (g.Mirrored != sideMirrored && sideFlipAt < 0 && !actor.FrontOn)
        {
            sideFlipAt = t;
            sideFlipTo = g.Mirrored;
            sideFlipMs = spinPhase == 2 ? settings.Alive.TailChase.TurnMs : zoomPhase == 1 || RunsAtWall || startlePhase != 0 || tidy != null || crouching || Airborne ? cfg.FlipFastMs : cfg.FlipMs;
            // Standing and sitting he has drawings for it; tidying up he carries something, so the rig turns.
            string how = tidy != null || Airborne || crouching ? null : posture == Standing ? "stand" : posture is "sit" or "curious" ? "sit" : null;
            if (actor.TurnDrawn(how)) sideFlipMs = spinPhase == 2 ? Math.Min(sideFlipMs, cfg.FlipDrawnMs) : zoomPhase == 1 || RunsAtWall || startlePhase != 0 ? cfg.FlipDrawnFastMs : cfg.FlipDrawnMs;
            actor.BeginTurn(how, sideFlipMs, sideMirrored);
        }
        float turn = 0f;
        if (sideFlipAt >= 0)
        {
            double u = (t - sideFlipAt) / (double)Math.Max(1, sideFlipMs);
            sideMirrored = actor.StepTurn(Math.Min(u, 1.0)) ? sideFlipTo : !sideFlipTo;
            if (u >= 1.0)
            {
                sideFlipAt = -1;
                actor.EndTurn();
            }
            else if (!actor.DrawnTurn) turn = (float)Math.Sin(Math.PI * u);
        }
        target.Drop += (float)cfg.FlipDrop * turn;

        double dx = groundX - sideX, dy = groundY - sideY;
        bool heart = g.HeartFrame >= 0;
        bool still = !entering && !ScenePlaying && !OnWall && wallLeave <= 0f && !(PostureMoving || PostureBusy || actor.Head is { Moving: true }) && sideFlipAt < 0 && !AliveBusy(t) && !heart && dx == 0 && dy == 0
            && RigPose.Near(actor.Cat.Pose, target) && AllPlanted();
        // Standing and breathing: a modest redraw rate.
        sideStill = still;
        sideFull = !still && (entering || OnWall || ScenePlaying || PostureMoving || PostureBusy || actor.Head is { Swinging: true } || sideFlipAt >= 0 || AliveLively(t) || heart || dx != 0 || dy != 0
            || g.Side is not (SidePose.Posture or SidePose.Stand) || !AllPlanted());
        if (Stats && sideFull)
        {
            CountWhy(entering ? "entering" : PostureMoving ? "posture" : PostureBusy ? "busy posture" : actor.Head is { Swinging: true } ? "head" : sideFlipAt >= 0 ? "turning around"
                : AliveLively(t) ? "lively" : heart ? "heart" : dx != 0 || dy != 0 ? "moved" : !AllPlanted() ? "paws" : g.Side.ToString());
        }
        if (still && now - sideAt < 1000.0 / Math.Max(1, IsSleeping(t) ? cfg.AsleepFps : cfg.BreathFps)) return;
        statDrawn++;

        double dt = Math.Clamp(now - sideAt, 0, Math.Max(1, sideFull ? cfg.MaxStepMs : 120)) / 1000.0;
        double speed = 0;
        if (g.Side == SidePose.Walk && dt > 0)
        {
            // The rig walks exactly as far as Tobi moved, so planted feet stay where they are.
            double moved = Math.Abs(dx) >= Math.Abs(dy) ? Math.Abs(dx) : Math.Sqrt(dx * dx + dy * dy);
            if (moved < catSize * 0.5) speed = moved / catSize / dt;
        }
        sideAt = now;
        sideX = groundX;
        sideY = groundY;
        double blend = OnWall ? cfg.Climb.BlendSec : actor.Typing is { Shown: > 0f } ? cfg.Type.BlendSec : Striking(t) || g.Side == SidePose.SlapRaise || g.Side == SidePose.SlapHit ? cfg.Slap.BlendSec
            : g.Side == SidePose.Air || g.Side == SidePose.Land ? cfg.AirBlendSec : cfg.PoseBlendSec;
        // The rig takes small steps only: a calm picture may be several of them.
        int steps = Math.Max(1, (int)Math.Ceiling(dt / 0.045));
        for (int i = 0; i < steps; i++) actor.Advance(dt / steps, speed, SideGait(), target, blend);
        actor.EyesShut = t - pettedAt < eyesClosedMs || t < slowBlinkUntil || (postureEyesShut && Peek(t) < 0.55f);
        actor.Cat.Asleep += ((IsSleeping(t) ? 1f : 0f) - actor.Cat.Asleep) * (float)Math.Min(1.0, dt * 1.5);
        StepHang(dt);
        StepWallLeave(dt);
        actor.Place(catSize, sideMirrored, (float)(groundX - Math.Round(groundX)));

        if (walking && tidy == null && g.Side == SidePose.Walk && leavePrints) DropSidePrints(t);

        Vector2 heartAt = Vector2.Zero;
        if (heart)
        {
            // The heart is drawn at (29, -168) in 160-unit space when its offset is zero.
            float unit = catSize / 160f;
            heartAt = actor.HeadTop - new Vector2(29, -156) * unit;
        }
        view.HeartScale = g.SmallHeart ? (float)settings.Petting.SleepyHeartScale : 1f;
        view.ShowHeartOnly(g.HeartFrame, catSize, heartAt);
        if (Alive) ShowAngerMark(t);

        PostureShadow(out float shadowX, out float shadowWidth);
        bool played = PresentScene();
        rigView.Present(shadowWidth, catSize, shadowX, actor.Cat.Pose.Air < 0.5f && actor.Cat.Pose.TailFree < 0.5f && actor.WallTurn < 0.1f && Math.Abs(actor.WallAt.Y) < 2f && !InHand && !(Flying && groundY < flyFloor - 2));

        sideHull.Begin();
        if (played)
        {
            foreach (Vector2 corner in sceneView.Corners()) sideHull.Add(corner);
        }
        else actor.AddPoints(sideHull);
        float half = (float)((cfg.ShadowWidth / 2.0 + 6) * catSize / 160.0), top = -13f * catSize / 160f;
        if (actor.WallTurn < 0.1f && !Flying)
        {
            sideHull.Add(new Vector2(shadowX - half, top));
            sideHull.Add(new Vector2(shadowX + half, top));
            sideHull.Add(new Vector2(shadowX - half, 0));
            sideHull.Add(new Vector2(shadowX + half, 0));
        }
        if (heart)
        {
            foreach (Vector2 point in Region.HeartBox(catSize)) sideHull.Add(point + heartAt);
        }
        if (!staged) AddAngerPoints(sideHull);
        SetHitRegion(sideHull.End((float)cfg.HullEpsilonPx));
    }

    bool AllPlanted()
    {
        foreach (RigLegState leg in actor.Cat.Legs)
        {
            if (!leg.Planted) return false;
        }
        return true;
    }

    /// <summary>Forgets the rig (hidden, new size): the next side-on frame starts afresh.</summary>
    void ResetSide()
    {
        sideShown = false;
        sideFlipAt = -1;
        rigView.Visible = false;
    }

    // ---------------------------------------------------------------- paw prints, mouth

    void DropSidePrints(long t)
    {
        int printSize = Math.Max(settings.PawPrints.MinSize, catSize / 10);
        foreach (int leg in actor.Cat.Plants)
        {
            bool far = leg == RigSkeleton.FarHind || leg == RigSkeleton.FarFront;
            var pos = new Vector2I(
                (int)Math.Round(Math.Round(groundX) + actor.Toe(leg).X) - printSize / 2,
                groundY - printSize - (far ? settings.Rig.FarPrintLiftPx : 0));
            prints.Add(pos, printSize, sideMirrored ? -1 : 1, t);
        }
    }

    /// <summary>The centre of a carried icon for a cat whose feet are at this point and who faces this way.</summary>
    Vector2 HeldCenter(Vector2 feet, int face)
    {
        var drop = new Vector2(0, (float)(settings.Rig.Bite.HoldDrop * catSize));
        if (!sideShown) return PointOnCat(feet, face, sideStandMouth) + drop;
        // The rig is placed on whole pixels plus its own fraction of a pixel, which the mouth already contains.
        return feet.Round() + actor.Mouth + drop;
    }

    // ---------------------------------------------------------------- sequences

    /// <summary>A pet while he stands side-on: he keeps standing for the heart, then sits down.</summary>
    void BeginSidePet()
    {
        int mirror = Mirror(facing);
        NewSeq();
        AddHold("rigStand", 0, settings.Petting.HeartMs, mirror);
        AddSit(mirror);
        stoodUp = false;
        BeginSeq(SeqKind.SitDown, () => SetRest(Now, 0));
    }

    /// <summary>After a flight: front paws first, the legs take the weight, then he sits down.</summary>
    void BeginSideLanding()
    {
        int mirror = Mirror(facing);
        NewSeq();
        AddHold("rigLand", 0, Dice.RollMs(settings.Rig.Jump.LandMs), mirror);
        AddSit(mirror);
        stoodUp = false;
        BeginSeq(SeqKind.SitDown, () =>
        {
            firstRest = false;
            SetRest(Now, 0);
            nextIdle = Now + Dice.RollMs(settings.Perch.AfterLandingMs);
        });
    }

    // ---------------------------------------------------------------- tidying

    /// <summary>The timed steps of a tidy job, played by the rig.</summary>
    void SideTidyStep(TidyRun r, long t, double u)
    {
        var s = settings.Rig.Slap;
        SidePose pose = SidePose.Stand;
        float amount = 0f;
        switch (r.Step)
        {
            case TidyStep.Hesitate:
            case TidyStep.Fly:
            case TidyStep.Bounce:
            case TidyStep.Watch:
                pose = SidePose.Look;
                amount = 1f;
                break;
            case TidyStep.Bend:
                pose = SidePose.Bite;
                amount = Ease((t - r.StepStart) / (double)Math.Max(1L, r.BendMs));
                break;
            case TidyStep.Lift:
                pose = SidePose.Bite;
                amount = 1f - Ease(u);
                break;
            case TidyStep.SetDown:
                pose = SidePose.Bite;
                amount = Ease(u);
                break;
            case TidyStep.Release:
                pose = SidePose.Bite;
                amount = 1f - Ease(u);
                break;
            case TidyStep.Windup:
                pose = SidePose.SlapRaise;
                amount = Ease(u / Math.Max(0.05, s.RaiseShare));
                break;
            case TidyStep.Swat:
            {
                // Accelerating down, like a real slap.
                double k = Math.Min(1.0, u / Math.Max(0.05, s.SlamShare));
                pose = SidePose.SlapHit;
                amount = (float)(k * k);
                break;
            }
        }
        Render(new Appearance { Pose = "rig", Side = pose, U = amount, Mirrored = facing < 0, HeartFrame = -1, Cut = true });
    }
}
