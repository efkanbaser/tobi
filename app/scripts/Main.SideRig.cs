using System;
using Godot;

namespace Tobi;

/// <summary>
/// The side rig (Rig/): whenever Tobi is side-on (walking, standing, turning, window jumps, tidying up) he is drawn by it
/// instead of the sprites. Front views stay sprites. The two are joined by a short cross-fade.
/// Numbers are in settings.json "rig" (gaits in "rigProto"); rig.enabled = false keeps the sprites and drawn cycles.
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
    long sideFlipAt = -1, sideFadeAt, sideFadeMs;
    bool sideStill;
    bool sideFading, sideFadeToRig;
    double sideX, sideY;
    // [forward, up] in sizes: the mouth standing and biting, and where the slapping paw lands.
    double[] sideStandMouth, sideBiteMouth, sidePawPoint;
    int bottomMargin;          // window height below the ground point (only with the rig)

    /// <summary>The rig is moving (or fading in or out), so every screen refresh counts.</summary>
    bool SideMoving => sideFading || (sideShown && !sideStill);

    double[] TidyBitePoint => actor == null ? settings.Tidy.BiteMouth : sideBiteMouth;
    double[] TidyPawPoint => actor == null ? settings.Tidy.PawPoint : sidePawPoint;

    void CreateSideRig()
    {
        var cfg = settings.Rig;
        if (cfg == null || !cfg.Enabled) return;
        try
        {
            RigProtoSettings tuning = settings.RigProto ?? new RigProtoSettings();
            tuning.CanvasToSize = cfg.CanvasToSize;
            RigData data = RigData.Load();
            var created = new RigActor(data, tuning, cfg);
            RigActor.Probe(data, tuning, cfg, default, out sideStandMouth, out _);
            RigActor.Probe(data, tuning, cfg, RigPoses.For(cfg, SidePose.Bite, 1f, false), out sideBiteMouth, out _);
            RigActor.Probe(data, tuning, cfg, RigPoses.For(cfg, SidePose.SlapHit, 1f, false), out _, out sidePawPoint);
            actor = created;
            LoadPostures();
            rigView = new RigView(actor) { Visible = false };
            AddChild(rigView);
        }
        catch (Exception error)
        {
            actor = null;
            GD.PushWarning($"The side rig could not be built, Tobi uses his sprites: {error.Message}");
        }
    }

    // ---------------------------------------------------------------- poses

    static float Ease(double u) => (float)Smooth(u);

    // 1: walk, 2: trot, 3: gallop, 0: by the speed (tidying).
    int SideGait()
    {
        if (tidy != null) return 0;
        if (walkKind == WalkKind.Zoom) return walkRatio >= settings.Walk.GallopMinRatio ? 3 : 2;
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
        if (FullRig)
        {
            StepAlive(g, t);
            StepHead(g, t);
            target = ComposeFull(g, target, t);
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
            StartHandoff(true, g.Snap, t);
        }

        // Turning around: the head goes first, then the body follows past the front view while the paws step around.
        if (g.Mirrored != sideMirrored && sideFlipAt < 0)
        {
            sideFlipAt = t;
            sideFlipTo = g.Mirrored;
            sideFlipMs = spinPhase == 2 ? settings.Alive.TailChase.TurnMs : zoomPhase == 1 || startlePhase != 0 || tidy != null || crouching || Airborne ? cfg.FlipFastMs : cfg.FlipMs;
            actor.BeginTurn();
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
            else turn = (float)Math.Sin(Math.PI * u);
        }
        target.Drop += (float)cfg.FlipDrop * turn;

        double dx = groundX - sideX, dy = groundY - sideY;
        bool heart = g.HeartFrame >= 0;
        bool still = !entering && !sideFading && !(FullRig && (PostureMoving || PostureBusy || actor.Head is { Moving: true })) && sideFlipAt < 0 && !AliveBusy(t) && !heart && dx == 0 && dy == 0
            && RigPose.Near(actor.Cat.Pose, target) && AllPlanted();
        // Standing and breathing: a modest redraw rate.
        sideStill = still;
        if (still && now - sideAt < 1000.0 / Math.Max(1, cfg.BreathFps)) return;

        double dt = Math.Clamp(now - sideAt, 0, Math.Max(1, cfg.MaxStepMs)) / 1000.0;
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
        double blend = Striking(t) || g.Side == SidePose.SlapRaise || g.Side == SidePose.SlapHit ? cfg.Slap.BlendSec
            : g.Side == SidePose.Air || g.Side == SidePose.Land ? cfg.AirBlendSec : cfg.PoseBlendSec;
        actor.Advance(dt, speed, SideGait(), target, blend);
        actor.EyesShut = t - pettedAt < eyesClosedMs || t < slowBlinkUntil || (FullRig && postureEyesShut);
        if (FullRig) actor.Cat.Asleep += ((IsSleeping(t) ? 1f : 0f) - actor.Cat.Asleep) * (float)Math.Min(1.0, dt * 1.5);
        StepHang(dt);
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
        if (FullRig) view.ShowKeyboard(g.Pose == "type" ? g.Step : -1, (sideMirrored ? -1 : 1) * (float)settings.Rig.KeyboardForward * catSize, catSize);

        float shadowX = (float)((sideMirrored ? -1 : 1) * cfg.OffsetForward * catSize);
        float shadowWidth = (float)cfg.ShadowWidth;
        if (FullRig) PostureShadow(out shadowX, out shadowWidth);
        rigView.Present(shadowWidth, catSize, shadowX, actor.Cat.Pose.Air < 0.5f && actor.Cat.Pose.TailFree < 0.5f);

        sideHull.Begin();
        actor.AddPoints(sideHull);
        float half = (float)((cfg.ShadowWidth / 2.0 + 6) * catSize / 160.0), top = -13f * catSize / 160f;
        sideHull.Add(new Vector2(shadowX - half, top));
        sideHull.Add(new Vector2(shadowX + half, top));
        sideHull.Add(new Vector2(shadowX - half, 0));
        sideHull.Add(new Vector2(shadowX + half, 0));
        if (heart)
        {
            foreach (Vector2 point in Region.HeartBox(catSize)) sideHull.Add(point + heartAt);
        }
        if (!staged) AddAngerPoints(sideHull);
        if (sideFading) view.AddFramePoints(sideHull);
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

    /// <summary>A sprite is about to be drawn: if the rig was shown, it fades out over it.</summary>
    void LeaveSide(Appearance g, long t)
    {
        if (!sideShown) return;
        sideShown = false;
        sideFlipAt = -1;
        lastKey = "";
        StartHandoff(false, g.Snap, t);
    }

    /// <summary>The region of a sprite frame, with the rig still around it while the rig fades out.</summary>
    Vector2[] WithSideRegion(Vector2[] region)
    {
        Vector2[] rigRegion = sideHull.Polygon;
        if (!sideFading || rigRegion == null) return region;
        var points = new Vector2[region.Length + rigRegion.Length];
        region.CopyTo(points, 0);
        rigRegion.CopyTo(points, region.Length);
        return Geometry2D.ConvexHull(points);
    }

    // ---------------------------------------------------------------- hand-off between sprite and rig

    void StartHandoff(bool toRig, bool snap, long t)
    {
        view.CancelFade();
        if (FullRig)
        {
            // There is no drawing to fade from: the rig is all there is, and the view only shows hearts and the keyboard.
            sideFading = false;
            rigView.Visible = true;
            rigView.Modulate = view.SelfModulate = Colors.White;
            rigView.ZIndex = view.ZIndex = 0;
            return;
        }
        sideFading = true;
        sideFadeToRig = toRig;
        sideFadeAt = t;
        sideFadeMs = snap ? 0 : Math.Max(0, settings.Rig.HandoffMs);
        rigView.Visible = true;
        // The outgoing picture is on top.
        rigView.ZIndex = toRig ? 0 : 1;
        view.ZIndex = toRig ? 1 : 0;
        StepHandoff(t);
    }

    void StepHandoff(long t)
    {
        if (!sideFading) return;
        float u = sideFadeMs <= 0 ? 1f : Mathf.Clamp((t - sideFadeAt) / (float)sideFadeMs, 0f, 1f);
        // One of the two is always opaque, so he never looks see-through.
        float into = Math.Min(1f, 2f * u), away = Math.Min(1f, 2f * (1f - u));
        float rigAlpha = sideFadeToRig ? into : away, spriteAlpha = sideFadeToRig ? away : into;
        rigView.Modulate = new Color(rigAlpha, rigAlpha, rigAlpha, rigAlpha);
        view.SelfModulate = new Color(spriteAlpha, spriteAlpha, spriteAlpha, spriteAlpha);
        if (u < 1f) return;
        sideFading = false;
        view.ZIndex = 0;
        if (!sideFadeToRig)
        {
            rigView.Visible = false;
            lastKey = "";
        }
    }

    /// <summary>Forgets the rig (hidden, new size): the next side-on frame starts afresh.</summary>
    void ResetSide()
    {
        if (actor == null) return;
        sideShown = false;
        sideFading = false;
        sideFlipAt = -1;
        rigView.Visible = false;
        view.ZIndex = 0;
        view.SelfModulate = Colors.White;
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
        if (actor == null)
            return PointOnCat(feet, face, settings.Tidy.WalkMouth) + new Vector2(0, (float)(settings.Tidy.HoldDrop * catSize));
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
