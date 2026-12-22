using System;
using Godot;

namespace Tobi;

/// <summary>State of one foot. World x is the distance walked (so a planted foot has a fixed x); y is the canvas y.</summary>
public sealed class RigLegState
{
    public bool Planted = true;
    /// <summary>Where the foot stands while planted (world).</summary>
    public Vector2 Foot;
    /// <summary>Where the foot left the ground (world).</summary>
    public Vector2 Lift;
    /// <summary>Swing progress, 0 (lift-off) to 1 (touch-down).</summary>
    public float U;
    /// <summary>Offset that hides jumps when the gait changes; it fades out.</summary>
    public Vector2 Error;
    public Vector2 LastModel;
    /// <summary>The toe in canvas pixels now.</summary>
    public Vector2 Toe;
    /// <summary>The ankle (wrist or hock) in canvas pixels now: the target of the two-bone IK.</summary>
    public Vector2 Ankle;
    public float PawAngle;
}

/// <summary>
/// The procedural walker: gaits with true foot planting, two-bone IK, body height from the legs, a stabilised head,
/// a springy tail, ear twitches and blinks. Everything is time based. Distances are canvas pixels of the art
/// unless a name says "sizes" (one size = the cat size = 1 / CanvasToSize canvas pixels).
/// </summary>
public sealed class RigCat
{
    // Indices of the blended gait numbers.
    const int GStride = 0, GDuty = 1, GStep = 2, GRise = 3, GFlex = 4, GFlexPhase = 5, GOffset = 6, GCount = 10;

    readonly RigProtoSettings cfg;
    readonly double[] walkGait, trotGait, gallopGait;
    readonly double[] gait = new double[GCount];
    readonly double[] target = new double[GCount];
    readonly double[] legDy = new double[4];
    readonly double[] bend, bendVelocity;
    readonly Random random = new(7);

    public readonly RigSkeleton Skeleton;
    public readonly RigLegState[] Legs = new RigLegState[4];

    double bodyS, phase, time;
    bool moving;
    double lastSpeedPx, accelX, lastDy, velocityY, riseSmooth;
    double nextBlink, blinkUntil, nextTwitch, twitchStart = -10;
    double nodWalk, nodTrot, nodGallop;   // blend weights of the head nod of each gait

    public string GaitName { get; private set; } = "stand";
    public bool Blinking => time < blinkUntil;

    public RigCat(RigSkeleton skeleton, RigProtoSettings settings)
    {
        cfg = settings;
        Skeleton = skeleton;
        double unit = 1.0 / cfg.CanvasToSize;
        walkGait = Pack(cfg.Walk, unit);
        trotGait = Pack(cfg.Trot, unit);
        gallopGait = Pack(cfg.Gallop, unit);
        Array.Copy(walkGait, gait, GCount);
        bend = new double[skeleton.TailCount];
        bendVelocity = new double[skeleton.TailCount];
        for (int i = 0; i < 4; i++)
        {
            RigLegDef def = skeleton.Legs[i];
            Legs[i] = new RigLegState { Foot = new Vector2(def.Toe.X - skeleton.Anchor.X, skeleton.GroundY) };
            Legs[i].LastModel = Legs[i].Foot;
        }
        nextBlink = RandomBetween(cfg.BlinkMinSec, cfg.BlinkMaxSec);
        nextTwitch = RandomBetween(cfg.EarTwitchMinSec, cfg.EarTwitchMaxSec);
        Update(1.0 / 60.0, 0.0);
    }

    static double[] Pack(RigGaitTuning g, double unit)
    {
        var a = new double[GCount];
        a[GStride] = g.StrideSizes * unit;
        a[GDuty] = g.Duty;
        a[GStep] = g.StepHeight;
        a[GRise] = g.FlightRise;
        a[GFlex] = g.SpineFlexDeg * Math.PI / 180.0;
        a[GFlexPhase] = g.SpineFlexPhase;
        for (int i = 0; i < 4; i++) a[GOffset + i] = g.LegOffsets != null && g.LegOffsets.Length > i ? g.LegOffsets[i] : 0.0;
        return a;
    }

    double RandomBetween(double min, double max) => min + (max - min) * random.NextDouble();

    /// <summary>Advances the cat by dt seconds while it walks at speedSizes (cat sizes per second). dt = 0 changes nothing.</summary>
    public void Update(double dt, double speedSizes)
    {
        dt = Math.Clamp(dt, 0.0, 0.05);
        if (dt <= 0.0) return;
        time += dt;
        double unit = 1.0 / cfg.CanvasToSize;
        double speedPx = speedSizes * unit;
        double rawAccel = (speedPx - lastSpeedPx) / dt;
        lastSpeedPx = speedPx;
        accelX += (rawAccel - accelX) * (1.0 - Math.Exp(-dt / 0.08));
        bodyS += speedPx * dt;
        if (bodyS > 20000.0) Rebase(20000.0);

        // Gait: parameters blend smoothly with the speed.
        double band = Math.Max(0.01, cfg.BandSizes);
        double t1 = RigMath.Smooth01((speedSizes - (cfg.WalkBelow - band)) / (2.0 * band));
        double t2 = RigMath.Smooth01((speedSizes - (cfg.TrotBelow - band)) / (2.0 * band));
        for (int k = 0; k < GCount; k++)
        {
            double walkTrot = walkGait[k] + (trotGait[k] - walkGait[k]) * t1;
            target[k] = walkTrot + (gallopGait[k] - walkTrot) * t2;
        }
        double blend = 1.0 - Math.Exp(-dt / Math.Max(0.001, cfg.GaitBlendSec));
        for (int k = 0; k < GCount; k++) gait[k] += (target[k] - gait[k]) * blend;
        nodWalk = (1.0 - t1) * (1.0 - t2);
        nodTrot = t1 * (1.0 - t2);
        nodGallop = t2;

        double duty = Math.Clamp(gait[GDuty], 0.15, 0.9);
        double legLength = 0;
        foreach (RigLegDef def in Skeleton.Legs) legLength += def.L1 + def.L2;
        legLength /= 4.0;
        double stride = Math.Max(50.0, Math.Min(gait[GStride], 2.0 * cfg.MaxHalfSpanShare * legLength / duty));

        if (!moving && speedSizes > cfg.GoAboveSizes)
        {
            moving = true;
            StartPhase(duty);
        }
        else if (moving && speedSizes < cfg.StopBelowSizes)
        {
            moving = false;
        }
        if (moving) phase = RigMath.Frac(phase + speedPx / stride * dt);
        double moveAmt = Math.Clamp(speedSizes / 0.3, 0.0, 1.0);
        GaitName = !moving && speedSizes < cfg.StopBelowSizes ? "stand" : speedSizes < cfg.WalkBelow ? "walk" : speedSizes < cfg.TrotBelow ? "trot" : "gallop";

        UpdateLegs(dt, speedSizes, stride, duty);
        UpdateBody(dt, moveAmt, duty);
        UpdateTail(dt, moveAmt);
        UpdateFace();
    }

    // The new world is shifted back so that the numbers stay small.
    void Rebase(double shift)
    {
        bodyS -= shift;
        foreach (RigLegState leg in Legs)
        {
            leg.Foot.X -= (float)shift;
            leg.Lift.X -= (float)shift;
            leg.LastModel.X -= (float)shift;
        }
    }

    // Starts the cycle where as few legs as possible are in the middle of a swing.
    void StartPhase(double duty)
    {
        double bestCost = double.MaxValue, bestPhase = 0.0;
        for (int k = 0; k < 4; k++)
        {
            double candidate = RigMath.Frac(duty - gait[GOffset + k]);
            double cost = 0.0;
            for (int j = 0; j < 4; j++)
            {
                double p = RigMath.Frac(candidate + gait[GOffset + j]);
                if (p >= duty) cost = Math.Max(cost, (p - duty) / (1.0 - duty));
            }
            if (cost >= bestCost) continue;
            bestCost = cost;
            bestPhase = candidate;
        }
        phase = bestPhase;
    }

    double TargetX(double rel, double u, double stride, double duty, double stopFactor) =>
        bodyS + rel + stride * ((1.0 - duty) * (1.0 - u) + duty * 0.5) * stopFactor;

    static void Lift(RigLegState leg)
    {
        leg.Planted = false;
        leg.Lift = leg.Foot;
        leg.U = 0f;
    }

    void Land(RigLegState leg, double x)
    {
        leg.Planted = true;
        leg.Foot = new Vector2((float)x, Skeleton.GroundY);
        leg.U = 1f;
    }

    void UpdateLegs(double dt, double speedSizes, double stride, double duty)
    {
        float ground = Skeleton.GroundY;
        double stopFactor = Math.Clamp(speedSizes / Math.Max(0.01, cfg.StopFactorSizes), 0.0, 1.0);
        double stepHeight = gait[GStep];

        if (!moving)
        {
            // Standing: one foot at a time steps to its rest position until all feet are tidy.
            bool anySwing = false;
            foreach (RigLegState leg in Legs) anySwing |= !leg.Planted;
            if (!anySwing)
            {
                int worst = -1;
                double worstError = cfg.SettleTolerancePx;
                for (int i = 0; i < 4; i++)
                {
                    double rest = bodyS + Skeleton.Legs[i].Toe.X - Skeleton.Anchor.X;
                    double error = Math.Abs(Legs[i].Foot.X - rest);
                    if (error <= worstError) continue;
                    worstError = error;
                    worst = i;
                }
                if (worst >= 0) Lift(Legs[worst]);
            }
        }

        for (int i = 0; i < 4; i++)
        {
            RigLegState leg = Legs[i];
            RigLegDef def = Skeleton.Legs[i];
            double rel = def.Toe.X - Skeleton.Anchor.X;
            bool changed = false;

            if (moving)
            {
                double p = RigMath.Frac(phase + gait[GOffset + i]);
                if (leg.Planted && p >= duty)
                {
                    Lift(leg);
                    changed = true;
                }
                if (!leg.Planted)
                {
                    if (p < duty)
                    {
                        Land(leg, TargetX(rel, 1.0, stride, duty, stopFactor));
                        changed = true;
                    }
                    else
                    {
                        leg.U = (float)Math.Clamp((p - duty) / (1.0 - duty), 0.0, 1.0);
                    }
                }
            }
            else if (!leg.Planted)
            {
                leg.U += (float)(dt / Math.Max(0.05, cfg.SettleSwingSec));
                if (leg.U >= 1f)
                {
                    Land(leg, TargetX(rel, 1.0, stride, duty, stopFactor));
                    changed = true;
                }
            }

            Vector2 model;
            if (leg.Planted)
            {
                model = leg.Foot;
            }
            else
            {
                double u = leg.U;
                double ease = RigMath.Smooth01(u);
                double x = leg.Lift.X + (TargetX(rel, u, stride, duty, stopFactor) - leg.Lift.X) * ease;
                double y = leg.Lift.Y + (ground - leg.Lift.Y) * ease - stepHeight * Math.Sin(Math.PI * Math.Pow(u, 0.8));
                model = new Vector2((float)x, (float)y);
            }
            if (changed) leg.Error += leg.LastModel - model;
            leg.LastModel = model;
            leg.Error *= (float)Math.Exp(-cfg.FootErrorDecay * dt);
            Vector2 shown = model + leg.Error;
            leg.Toe = new Vector2(Skeleton.Anchor.X + (float)(shown.X - bodyS), shown.Y);

            float swing = leg.Planted ? 0f : Mathf.Sin(Mathf.Pi * Mathf.Clamp(leg.U, 0f, 1f));
            leg.PawAngle = def.PawAngle + def.Curl * swing;
            leg.Ankle = leg.Toe - RigMath.Dir(leg.PawAngle) * def.PawLength;
        }
    }

    void UpdateBody(double dt, double moveAmt, double duty)
    {
        RigBone[] bones = Skeleton.Bones;
        float ground = Skeleton.GroundY;

        // How far the body must move so that each leg keeps its rest length: the body rides on the legs like an inverted pendulum.
        double front = 0, hind = 0;
        int planted = 0;
        for (int i = 0; i < 4; i++)
        {
            RigLegDef def = Skeleton.Legs[i];
            RigLegState leg = Legs[i];
            float groundAnkleY = ground - (float)Math.Sin(def.PawAngle) * def.PawLength;
            float reach = def.RestReach;
            float dx = Mathf.Clamp(leg.Ankle.X - def.J0.X, -reach * 0.97f, reach * 0.97f);
            double need = groundAnkleY - Math.Sqrt(reach * reach - dx * dx);
            legDy[i] = need - def.J0.Y;
            if (def.Front) front += legDy[i] * 0.5;
            else hind += legDy[i] * 0.5;
            if (leg.Planted) planted++;
        }
        double averageDy = (front + hind) * 0.5;

        double riseTarget = planted == 0 ? gait[GRise] : 0.0;
        riseSmooth += (riseTarget - riseSmooth) * (1.0 - Math.Exp(-dt / Math.Max(0.005, cfg.FlightRiseSec)));

        double breathe = Math.Sin(Math.PI * 2.0 * cfg.BreathHz * time) * (1.0 - moveAmt);
        double bodyDy = averageDy * cfg.BobGain - riseSmooth + breathe * cfg.BreathPx;
        float pitch = (float)(cfg.PitchGain * Math.Atan2(front - hind, Skeleton.RestChest.X - Skeleton.RestRump.X));
        float flex = (float)(gait[GFlex] * Math.Sin(Math.PI * 2.0 * (phase + gait[GFlexPhase])) * moveAmt);
        float breathAngle = (float)(breathe * cfg.BreathDeg * Math.PI / 180.0);

        velocityY += ((bodyDy - lastDy) / dt - velocityY) * (1.0 - Math.Exp(-dt / 0.05));
        lastDy = bodyDy;

        var center = new Vector2(Skeleton.Anchor.X, Skeleton.Anchor.Y + (float)bodyDy);
        float rumpAngle = pitch - flex * 0.5f, chestAngle = pitch + flex * 0.5f + breathAngle;
        bones[RigSkeleton.Rump].SetPose(center + RigMath.Rotate(Skeleton.RestRump - Skeleton.Anchor, rumpAngle), rumpAngle);
        bones[RigSkeleton.Chest].SetPose(center + RigMath.Rotate(Skeleton.RestChest - Skeleton.Anchor, chestAngle), chestAngle);

        // Head: nods a little with the steps, and is held steady against the pitch of the body.
        double nod = 0.0;
        double nodPhase = Math.PI * 2.0 * phase;
        nod += nodWalk * cfg.Walk.NodDeg * Math.Sin(nodPhase * cfg.Walk.NodCycles);
        nod += nodTrot * cfg.Trot.NodDeg * Math.Sin(nodPhase * cfg.Trot.NodCycles);
        nod += nodGallop * cfg.Gallop.NodDeg * Math.Sin(nodPhase * cfg.Gallop.NodCycles);
        float headAngle = (float)(nod * moveAmt * Math.PI / 180.0) + (1f - (float)cfg.HeadStabilise) * chestAngle;
        float neckAngle = chestAngle + (float)cfg.NeckShare * (headAngle - chestAngle);
        bones[RigSkeleton.Neck].SetPose(bones[RigSkeleton.Chest].Carry(Skeleton.RestNeck), neckAngle);
        bones[RigSkeleton.Head].SetPose(bones[RigSkeleton.Neck].Carry(Skeleton.RestHeadPivot), headAngle);

        double twitchAge = time - twitchStart;
        float twitch = twitchAge < 0.3 ? (float)(Math.Sin(twitchAge * Math.PI * 2.0 * 7.0) * (1.0 - twitchAge / 0.3) * cfg.EarTwitchDeg * Math.PI / 180.0) : 0f;
        RigBone ear = bones[RigSkeleton.FarEar];
        ear.SetPose(bones[RigSkeleton.Head].Carry(Skeleton.RestEarBase), ear.RestAngle + headAngle + twitch);

        // Legs: two-bone IK from the carried top joint to the ankle.
        for (int i = 0; i < 4; i++)
        {
            RigLegDef def = Skeleton.Legs[i];
            RigLegState leg = Legs[i];
            Vector2 top = bones[def.Parent].Carry(def.J0);
            Vector2 mid = Vector2.Zero, end = Vector2.Zero;
            SolveTwoBone(top, def.L1, def.L2, leg.Ankle, def.BendSign, (float)cfg.MaxReachShare, ref mid, ref end);
            bones[def.Upper].SetPose(top, RigMath.AngleOf(mid - top));
            bones[def.Lower].SetPose(mid, RigMath.AngleOf(end - mid));
            bones[def.Paw].SetPose(end, leg.PawAngle);
        }
    }

    // sign +1: the middle joint bends to the back when the leg points down (front elbow), -1: to the front (hind knee).
    static void SolveTwoBone(Vector2 root, float l1, float l2, Vector2 goal, float sign, float maxShare, ref Vector2 mid, ref Vector2 end)
    {
        Vector2 toGoal = goal - root;
        float baseAngle = toGoal.LengthSquared() < 0.0001f ? Mathf.Pi * 0.5f : RigMath.AngleOf(toGoal);
        float d = Mathf.Clamp(toGoal.Length(), Math.Abs(l1 - l2) + 1f, (l1 + l2) * maxShare);
        float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
        float a1 = baseAngle + sign * Mathf.Acos(cosA);
        mid = root + RigMath.Dir(a1) * l1;
        end = root + RigMath.Dir(baseAngle) * d;
    }

    // The tail is a chain of damped springs: each joint follows a gentle sway and the previous joint, and is pushed by the
    // acceleration of the body.
    void UpdateTail(double dt, double moveAmt)
    {
        int n = Skeleton.TailCount;
        double deg = Math.PI / 180.0;
        double limit = cfg.TailBendLimitDeg * deg;
        double drive = (-accelX * cfg.TailAccelGain + velocityY * cfg.TailRiseGain) * 1.5 / n;
        int steps = Math.Max(1, (int)Math.Ceiling(dt / (1.0 / 120.0)));
        double h = dt / steps;
        for (int s = 0; s < steps; s++)
        {
            for (int i = 0; i < n; i++)
            {
                double sway = cfg.TailSwayDeg * deg * Math.Sin(Math.PI * 2.0 * cfg.TailSwayHz * time - 0.45 * i)
                    + cfg.TailGaitSwayDeg * deg * moveAmt * Math.Sin(Math.PI * 2.0 * phase - 0.5 * i);
                double goal = (sway + drive) * (0.5 + 0.5 * i / Math.Max(1, n - 1)) + (i > 0 ? cfg.TailCoupling * bend[i - 1] : 0.0);
                double acceleration = -cfg.TailSpring * (bend[i] - goal) - cfg.TailDamping * bendVelocity[i];
                bendVelocity[i] += acceleration * h;
                bend[i] = Math.Clamp(bend[i] + bendVelocity[i] * h, -limit, limit);
            }
        }

        RigBone[] bones = Skeleton.Bones;
        RigBone rump = bones[RigSkeleton.Rump];
        Vector2 position = rump.Carry(Skeleton.TailPoints[0]);
        float carried = rump.Angle - rump.RestAngle;
        float sum = 0f;
        for (int i = 0; i < n; i++)
        {
            RigBone bone = bones[Skeleton.TailFirst + i];
            sum += (float)bend[i];
            float angle = bone.RestAngle + carried + sum;
            bone.SetPose(position, angle);
            position += RigMath.Dir(angle) * bone.Length;
        }
    }

    void UpdateFace()
    {
        if (time >= nextBlink)
        {
            blinkUntil = time + cfg.BlinkSec;
            nextBlink = time + cfg.BlinkSec + RandomBetween(cfg.BlinkMinSec, cfg.BlinkMaxSec);
        }
        if (time >= nextTwitch)
        {
            twitchStart = time;
            nextTwitch = time + RandomBetween(cfg.EarTwitchMinSec, cfg.EarTwitchMaxSec);
        }
    }
}
