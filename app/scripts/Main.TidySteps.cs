using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Tobi;

/// <summary>
/// Phase 6: the steps of one tidy job. A job is: pick the icon nearest to Tobi, choose carry or swat (brain),
/// walk to the contact point, then either carry (hesitate, bend and bite, lift, carry, set down, release, wait)
/// or swat (windup, swat, fly in an arc, bounce, watch). The timing is in settings.json "tidy".
/// </summary>
public partial class Main
{
    string tidyCycle = "walk";   // the drawn cycle of the current tidy walk

    /// <summary>Runs one frame of the tidy. Any error stops it and puts every icon back.</summary>
    void RunTidyFrame(long t)
    {
        TidyRun r = tidy;
        try
        {
            StepPatch(r, t);
            if (r.CloseIconAt > 0 && t >= r.CloseIconAt) CloseMovingIcon(r);
            if (t >= r.NextCheck)
            {
                r.NextCheck = t + settings.Tidy.StateCheckMs;
                if (DisplaySignature() != r.Display)
                    throw new InvalidOperationException(Strings.T("tidy.screenChanged"));
            }
            if (t >= r.NextTip)
            {
                r.NextTip = t + settings.Tidy.TipMs;
                tray.SetTip(TidyStatus());
            }
            if (seqKind != SeqKind.None)
            {
                // Standing up first (rig only).
                var g = new Appearance { Pose = "sit", HeartFrame = -1 };
                PlaySeq(t, ref g);
                Render(g);
                StepSeq(t);
                return;
            }
            switch (r.Step)
            {
                case TidyStep.Pick: BeginNextJob(t); break;
                case TidyStep.Walk: StepTidyWalk(t); break;
                default: StepTidyTimed(t); break;
            }
        }
        catch (Exception error)
        {
            EndTidy(Strings.T("tidy.failed", error.Message));
        }
    }

    void BeginNextJob(long t)
    {
        TidyRun r = tidy;
        if (r.Queue.Count == 0)
        {
            // Let the last icon's picture and patch finish their hold first, so the last icon does not flash either.
            if (r.CloseIconAt > 0 && t < r.CloseIconAt) return;
            StartFinish(t);
            return;
        }
        if (!r.Calibrated)
        {
            // Tobi still sits where he was; measure the icon image offset before he walks over the icons.
            if (t < r.CalibrateAt) return;
            Calibrate(r);
        }
        int size = r.IconSize;
        var centres = new List<TidyItem>(r.Items.Count);
        foreach (TidyItem item in r.Items)
        {
            centres.Add(new TidyItem { Position = new IntPoint(item.Position.X + size / 2, item.Position.Y + size / 2) });
        }
        // The icon nearest to Tobi's feet goes first, so he does not run back and forth.
        int pick = TidyLayout.Nearest(centres, r.Queue, new IntPoint((int)Math.Round(groundX), groundY));
        r.Queue.Remove(pick);
        r.Index = pick;
        r.Jobs++;
        r.Method = ChooseMethod(r, t);
        Vector2 centre = ImageCenter(r, r.Items[pick].Position);
        int face = centre.X >= groundX ? 1 : -1;
        if (r.Method == "carry")
        {
            GoWalk(t, FeetFor(centre, face, TidyBitePoint), settings.Tidy.WalkSpeed, TidyStep.Hesitate, face);
        }
        else
        {
            GoWalk(t, FeetFor(centre, face, TidyPawPoint), settings.Tidy.WalkSpeed, TidyStep.Windup, face);
        }
    }

    /// <summary>
    /// carry 67 / swat 33 by default; the brain multiplies swat by (0.5 + play) (Brain.OptionFactor, "tidyMethod").
    /// The last icon uses the method not used yet, if only one method has been used so far.
    /// </summary>
    string ChooseMethod(TidyRun r, long t)
    {
        string method;
        if (r.Queue.Count == 0 && r.UsedCarry != r.UsedSwat)
        {
            method = r.UsedCarry ? "swat" : "carry";
        }
        else
        {
            method = brain.Decide("tidyMethod", settings.Tidy.Methods, tidyBoredom, t) ?? "carry";
        }
        if (method == "swat") r.UsedSwat = true;
        else r.UsedCarry = true;
        return method;
    }

    /// <summary>Walks straight to a point (feet position). Its speed is rolled once; it eases in and out.</summary>
    void GoWalk(long t, Vector2 to, RangeValue speed, TidyStep next, int face)
    {
        TidyRun r = tidy;
        Vector2 from = FeetF;
        double dist = from.DistanceTo(to);
        r.WalkFrom = from;
        r.WalkTo = to;
        r.WalkDist = dist;
        r.Walked = 0;
        r.Next = next;
        r.Carrying = next == TidyStep.SetDown;
        r.Step = TidyStep.Walk;
        r.StepStart = t;
        walkStyle = RollStyle();
        if (face != 0) facing = face;
        else if (Math.Abs(to.X - from.X) > 1) facing = to.X > from.X ? 1 : -1;
        r.ArriveFace = facing;
        // The rig walks the way it moves (no walking backwards); at the end it turns to the icon.
        if (actor != null && Math.Abs(to.X - from.X) > catSize * 0.2) facing = to.X > from.X ? 1 : -1;
        double sizesPerSecond = Dice.Roll(speed);
        tidyCycle = settings.Walk.CycleForSpeed(sizesPerSecond);   // the drawn cycle that fits this speed (feet locked)
        double pxPerSecond = Math.Max(1.0, sizesPerSecond * catSize);
        if (FullRig && sideShown && (facing < 0) != sideMirrored) r.StepStart += (long)(settings.Rig.FlipFastMs * settings.Alive.Turn.WalkFrom);   // he turns around first
        r.StepEnd = r.StepStart + Math.Max(settings.Tidy.MinWalkMs, (long)Math.Round(dist / pxPerSecond * 1000));
        if (dist < 1) ArriveWalk(t);
    }

    void StepTidyWalk(long t)
    {
        TidyRun r = tidy;
        double u = Math.Clamp((NowExact - r.StepStart) / Math.Max(1.0, r.StepEnd - r.StepStart), 0.0, 1.0);
        double p = 0.5 - 0.5 * Math.Cos(Math.PI * u);
        Vector2 at = r.WalkFrom.Lerp(r.WalkTo, (float)p);
        groundX = at.X;
        groundY = (int)Math.Round(at.Y);
        r.Walked = r.WalkDist * p;
        if (actor != null)
        {
            MoveWindow();
            Render(new Appearance { Pose = "rig", Side = SidePose.Walk, Mirrored = facing < 0, HeartFrame = -1, Cut = true });
            if (r.Carrying) MoveIconTo(r, HeldCenter(at, facing));   // after drawing: the mouth of this frame
            if (u < 1) return;
            // He turns to the icon before he does anything with it.
            facing = r.ArriveFace;
            if (!FullRig || t - r.StepEnd > 1500 || (sideFlipAt < 0 && (facing < 0) == sideMirrored)) ArriveWalk(t);
            return;
        }
        if (r.Carrying) MoveIconTo(r, HeldCenter(at, facing));
        DrawnCycle cycle = settings.Walk.DrawnCycles ? content.Cycle(tidyCycle) : null;
        if (cycle != null)
        {
            // Drawn cycle, the frame follows the distance walked so his paws stay on the ground (also while he eases in and out).
            Render(new Appearance
            {
                Pose = cycle.Pose,
                Step = cycle.FrameAt(r.Walked, catSize),
                Mirrored = facing < 0,
                HeartFrame = -1,
                Cut = true,
            });
        }
        else
        {
            Render(new Appearance
            {
                UseRig = true,
                Gait = Gait.Walk,
                Step = Rig.PoseAt(r.Walked, catSize, Gait.Walk, walkStyle.StrideScale),
                Style = walkStyle,
                Mirrored = facing < 0,
                HeartFrame = -1,
                Cut = true,
            });
        }
        MoveWindow();
        if (u >= 1) ArriveWalk(t);
    }

    void ArriveWalk(long t)
    {
        TidyRun r = tidy;
        groundX = r.WalkTo.X;
        groundY = (int)Math.Round(r.WalkTo.Y);
        facing = r.ArriveFace;
        MoveWindow();
        if (r.Carrying) MoveIconTo(r, HeldCenter(r.WalkTo, facing));
        if (r.Next == TidyStep.Return) EndTidyHome(t);
        else GoStep(t, r.Next);
    }

    /// <summary>Starts a timed step: sets its length and does what has to happen on entry.</summary>
    void GoStep(long t, TidyStep step)
    {
        TidyRun r = tidy;
        var cfg = settings.Tidy;
        r.Step = step;
        r.StepStart = t;
        r.StepEnd = t + 1;
        switch (step)
        {
            case TidyStep.Hesitate:
                if (!brain.Chance("tidyHesitate", cfg.HesitateChance))
                {
                    GoStep(t, TidyStep.Bend);
                    return;
                }
                r.StepEnd = t + Dice.RollMs(cfg.HesitateMs);
                break;
            case TidyStep.Bend:
                if (IconMovedByYou(r, PositionNow(r), cfg.MoveTolerancePx))
                {
                    r.Skipped.Add(r.Index);
                    brain.LogEvent(Strings.T("tidy.why.moved"), r.Items[r.Index].Name);
                    r.Index = -1;
                    GoStep(t, TidyStep.Pick);
                    return;
                }
                r.BendMs = Dice.RollMs(cfg.BendMs);
                r.StepEnd = t + Dice.RollMs(cfg.BiteMs);
                if (staged) PreparePatch(r, r.Index);
                break;
            case TidyStep.Lift:
                OpenMovingIcon(r, r.Index, true);
                r.IconFrom = ImageCenter(r, r.Items[r.Index].Position);
                r.IconTo = HeldCenter(FeetF, facing);
                r.StepEnd = t + Dice.RollMs(cfg.LiftMs);
                break;
            case TidyStep.SetDown:
                r.IconFrom = HeldCenter(FeetF, facing);
                r.IconTo = r.GoalCenter;
                r.StepEnd = t + Dice.RollMs(cfg.SetDownMs);
                break;
            case TidyStep.Release:
                PlaceIcon(r);
                r.StepEnd = t + Dice.RollMs(cfg.ReleaseMs);
                break;
            case TidyStep.Wait:
                // The picture in his window stays until Explorer has drawn the icon; he looks at it that long.
                r.StepEnd = Math.Max(t + Dice.RollMs(cfg.WaitMs), stageIcon != null ? r.CloseIconAt : 0);
                break;
            case TidyStep.Windup:
                r.StepEnd = t + Dice.RollMs(cfg.WindupMs);
                break;
            case TidyStep.Swat:
                OpenMovingIcon(r, r.Index, false);
                r.IconFrom = ImageCenter(r, r.Items[r.Index].Position);
                r.IconTo = ImageCenter(r, r.Targets[r.Index]);
                r.StepEnd = t + Dice.RollMs(cfg.SwatMs);
                break;
            case TidyStep.Fly:
            {
                // Longer distances take longer, from FlyMs.Min (short) to FlyMs.Max (across half the desktop).
                double dist = r.IconFrom.DistanceTo(r.IconTo);
                double ratio = Math.Clamp(dist / Math.Max(1.0, r.Area.Width * 0.5), 0.0, 1.0);
                double ms = (cfg.FlyMs.Min + (cfg.FlyMs.Max - cfg.FlyMs.Min) * ratio) * Dice.Uniform(new RangeValue(0.92, 1.08));
                r.StepEnd = t + (long)Math.Round(ms);
                r.ArcHeight = Math.Min(cfg.ArcShare * dist, cfg.ArcMaxSizes * catSize);
                break;
            }
            case TidyStep.Bounce:
                r.StepEnd = t + Dice.RollMs(cfg.BounceMs);
                break;
            case TidyStep.Watch:
                PlaceIcon(r);
                r.StepEnd = t + Dice.RollMs(cfg.WatchMs);
                break;
        }
    }

    /// <summary>After a timed step: the next step of the job, or the next job.</summary>
    void LeaveStep(long t)
    {
        switch (tidy.Step)
        {
            case TidyStep.Hesitate: GoStep(t, TidyStep.Bend); break;
            case TidyStep.Bend: GoStep(t, TidyStep.Lift); break;
            case TidyStep.Lift: GoCarry(t); break;
            case TidyStep.SetDown: GoStep(t, TidyStep.Release); break;
            case TidyStep.Release: GoStep(t, TidyStep.Wait); break;
            case TidyStep.Wait: GoStep(t, TidyStep.Pick); break;
            case TidyStep.Windup: GoStep(t, TidyStep.Swat); break;
            case TidyStep.Swat: GoStep(t, TidyStep.Fly); break;
            case TidyStep.Fly: GoStep(t, TidyStep.Bounce); break;
            case TidyStep.Bounce: GoStep(t, TidyStep.Watch); break;
            case TidyStep.Watch: GoStep(t, TidyStep.Pick); break;
        }
    }

    /// <summary>Walks to the spot for setting the icon down: his feet are where his bite reaches the target.</summary>
    void GoCarry(long t)
    {
        TidyRun r = tidy;
        Vector2 goal = ImageCenter(r, r.Targets[r.Index]);
        r.GoalCenter = goal;
        int face = goal.X >= groundX ? 1 : -1;
        GoWalk(t, FeetFor(goal, face, TidyBitePoint), settings.Tidy.CarrySpeed, TidyStep.SetDown, face);
    }

    Vector2I PositionNow(TidyRun r) => r.Desk.PositionOf(r.Index);

    /// <summary>Per-frame drawing and movement of the timed steps.</summary>
    void StepTidyTimed(long t)
    {
        TidyRun r = tidy;
        double u = TidyProgress(r, t);
        int quarter = Math.Min(3, (int)(u * 4));
        if (actor != null)
        {
            SideTidyStep(r, t, u);
            // The icon hangs at the mouth while the head moves.
            if (r.Step == TidyStep.Lift) MoveIconTo(r, r.IconFrom.Lerp(HeldCenter(FeetF, facing), Ease(u * 1.6)));
            else if (r.Step == TidyStep.SetDown) MoveIconTo(r, HeldCenter(FeetF, facing).Lerp(r.GoalCenter, Ease((u - 0.5) * 2.0)));
            else if (r.Step == TidyStep.Fly) MoveIconTo(r, FlyCentre(r, u));
            else if (r.Step == TidyStep.Bounce) MoveIconTo(r, r.IconTo - new Vector2(0, (float)(settings.Tidy.BounceSizes * catSize * Math.Sin(Math.PI * u))));
            if (t >= r.StepEnd) LeaveStep(t);
            return;
        }
        switch (r.Step)
        {
            case TidyStep.Hesitate:
                TidyShow("look", 7);
                break;
            case TidyStep.Bend:
                TidyShow("bend", (int)Math.Min(3L, (t - r.StepStart) * 4 / Math.Max(1L, r.BendMs)));
                break;
            case TidyStep.Lift:
                TidyShow("bend", 3 - quarter);
                MoveIconTo(r, r.IconFrom.Lerp(r.IconTo, (float)Smooth(u)));
                break;
            case TidyStep.SetDown:
                TidyShow("bend", quarter);
                MoveIconTo(r, r.IconFrom.Lerp(r.IconTo, (float)Smooth(u)));
                break;
            case TidyStep.Release:
                TidyShow("bend", 3 - quarter);
                break;
            case TidyStep.Wait:
                TidyShow("sit", 0);
                break;
            case TidyStep.Windup:
                TidyShow("slap", quarter);
                break;
            case TidyStep.Swat:
                TidyShow("slap", 4 + quarter);
                break;
            case TidyStep.Fly:
                TidyShow("look", 7);
                MoveIconTo(r, FlyCentre(r, u));
                break;
            case TidyStep.Bounce:
                TidyShow("look", 7);
                MoveIconTo(r, r.IconTo - new Vector2(0, (float)(settings.Tidy.BounceSizes * catSize * Math.Sin(Math.PI * u))));
                break;
            case TidyStep.Watch:
                TidyShow("look", 7);
                break;
        }
        if (t >= r.StepEnd) LeaveStep(t);
    }

    static Vector2 FlyCentre(TidyRun r, double u)
    {
        Vector2 c = r.IconFrom.Lerp(r.IconTo, (float)Smooth(u));
        return c - new Vector2(0, (float)(r.ArcHeight * 4 * u * (1 - u)));
    }

    void TidyShow(string pose, int step)
    {
        Render(new Appearance { Pose = pose, Step = step, Mirrored = facing < 0, HeartFrame = -1, Cut = true });
    }
}
