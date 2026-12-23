using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>State of one paw. World x is the distance walked (so a planted paw has a fixed x); y is the canvas y.</summary>
public sealed class RigLegState
{
    public bool Planted = true;
    /// <summary>Where the ball of the paw is while planted (world).</summary>
    public Vector2 Foot;
    /// <summary>Where it left the ground (world).</summary>
    public Vector2 Lift;
    /// <summary>Swing progress, 0 (lift-off) to 1 (touch-down).</summary>
    public float U;
    /// <summary>Phase of the leg when it left the ground (later than usual for the first step after standing).</summary>
    public double From;
    /// <summary>Offset that hides jumps when the gait changes; it fades out.</summary>
    public Vector2 Error;
    public Vector2 LastModel;
    /// <summary>1 = the paw is curled in under him.</summary>
    public float Tuck;
    /// <summary>The ball, the tip of the toes and the ankle (wrist or hock: the target of the two-bone IK) in canvas pixels now.</summary>
    public Vector2 Ball, Toe, Ankle;
    /// <summary>How far the paw is rolled over the ball, and the toes against their flat position (radians).</summary>
    public float Roll, ToeRoll;
    /// <summary>The roll when the paw left the ground, and how fast it rolled then (radians per second).</summary>
    public float LiftRoll, RollSpeed, LiftRollSpeed;
    /// <summary>How far the shoulder blade or the hip went along with the paw.</summary>
    public float Glide;
}

/// <summary>
/// The procedural walker of the side rig. Paws really stay where they were set down; each one lands, takes the weight, rolls over
/// its ball, leaves the ground folded and reaches forward again. Shoulder blades and hips go along, the body keeps a level line
/// and only gives as much as the legs need, the head is held steady and the tail trails behind. Everything is time based.
/// Distances are canvas pixels of the art unless a name says "sizes" (one size = the cat size = 1 / CanvasToSize canvas pixels).
/// </summary>
public sealed class RigCat
{
    readonly RigProtoSettings cfg;
    readonly RigGaitTuning[] gaits;
    readonly double[][] packed;
    // How much of walk, trot and gallop he does now, and the numbers blended from them.
    readonly double[] share = { 1, 0, 0 };
    readonly double[] gait = new double[RigGaitTuning.Count];
    readonly double[] bend, bendVelocity;
    readonly Random random = new(7);
    readonly double unit;

    public readonly RigSkeleton Skeleton;
    public readonly RigLegState[] Legs = new RigLegState[4];

    double bodyS, phase, time, breath;
    bool moving;
    double lastSpeed, accel, lastDy, rising, moveAmount;
    double lowFront, lowHind;      // how far shoulders and hips are lowered now
    double softAt, softSpeed;      // the soft middle of the body: its height (canvas pixels) and speed
    bool softReady;
    double nextBlink, blinkUntil, nextTwitch, twitchStart = -10;

    /// <summary>Laid over the gait (crouch, jump, bite, slap); all zero in the prototype.</summary>
    public RigPose Pose;
    /// <summary>0: the gait follows the speed; 1: walk; 2: walk to trot; 3: gallop.</summary>
    public int ForceGait;
    /// <summary>Legs whose paw was set down since the list was cleared.</summary>
    public readonly List<int> Plants = new();

    public string GaitName { get; private set; } = "stand";
    public bool Blinking => time < blinkUntil;

    public RigCat(RigSkeleton skeleton, RigProtoSettings settings)
    {
        cfg = settings;
        Skeleton = skeleton;
        unit = 1.0 / cfg.CanvasToSize;
        gaits = new[] { cfg.Walk, cfg.Trot, cfg.Gallop };
        packed = new[] { cfg.Walk.Pack(), cfg.Trot.Pack(), cfg.Gallop.Pack() };
        bend = new double[skeleton.TailCount];
        bendVelocity = new double[skeleton.TailCount];
        for (int i = 0; i < 4; i++) Legs[i] = new RigLegState();
        nextBlink = RandomBetween(cfg.BlinkMinSec, cfg.BlinkMaxSec);
        nextTwitch = RandomBetween(cfg.EarTwitchMinSec, cfg.EarTwitchMaxSec);
        ResetStance();
        Update(1.0 / 60.0, 0.0);
    }

    /// <summary>0 awake .. 1 asleep: he breathes slower and deeper.</summary>
    public float Asleep;
    /// <summary>He turns around: how far (0..1; below 0: not now), whether he is drawn facing the other way yet, how high he steps.</summary>
    public float TurnU = -1f;
    public bool TurnSwapped;
    public float TurnStepPx;
    /// <summary>Each paw moved by itself on top of everything else (shifting his weight, kneading, dreaming), canvas pixels.</summary>
    public readonly Vector2[] LegMove = new Vector2[4];
    /// <summary>0..1: out of breath after running; one deep breath (a sigh); the fur of the tail standing on end (fright).</summary>
    public float Puffed, Sigh, TailPuff;
    /// <summary>The ears laid back, radians: only the far ear of the side view can show it (turned heads: RigTurnedHead).</summary>
    public float EarBack;
    /// <summary>How far the head is turned (0..1): the front of the chest gives way for it.</summary>
    public float HeadTurned;
    /// <summary>How far the tongue is out (0..1).</summary>
    public float Tongue;
    /// <summary>How the ears are turned by a twitch right now, radians.</summary>
    public float EarTwitch { get; private set; }

    /// <summary>A quick flick of the ear (nothing happens while one is running).</summary>
    public void TwitchEar()
    {
        if (time - twitchStart > 0.5) twitchStart = time;
    }

    double RandomBetween(double min, double max) => min + (max - min) * random.NextDouble();

    /// <summary>All paws back to their standing places (the cat was not shown, or it turned around).</summary>
    public void ResetStance()
    {
        for (int i = 0; i < 4; i++) Rest(Legs[i], Skeleton.Legs[i]);
        moving = false;
        lastSpeed = accel = rising = moveAmount = 0.0;
        Plants.Clear();
    }

    void Rest(RigLegState leg, RigLegDef def)
    {
        leg.Planted = true;
        leg.Foot = new Vector2((float)(bodyS + def.StandBallX - Skeleton.Anchor.X), def.Ball.Y);
        leg.LastModel = leg.Foot;
        leg.Error = Vector2.Zero;
        leg.U = 1f;
        leg.Roll = leg.ToeRoll = leg.Glide = leg.RollSpeed = 0f;
    }

    /// <summary>Advances the cat by dt seconds while it walks at speedSizes (cat sizes per second). dt = 0 changes nothing.</summary>
    public void Update(double dt, double speedSizes)
    {
        dt = Math.Clamp(dt, 0.0, 0.05);
        if (dt <= 0.0) return;
        time += dt;
        speedSizes = double.IsFinite(speedSizes) ? Math.Max(0.0, speedSizes) : 0.0;
        double speedPx = speedSizes * unit;
        accel += ((speedSizes - lastSpeed) / dt - accel) * (1.0 - Math.Exp(-dt / 0.08));
        lastSpeed = speedSizes;
        bodyS += speedPx * dt;
        if (bodyS > 20000.0) Rebase(20000.0);

        BlendGait(dt, speedSizes);
        double duty = Math.Clamp(gait[RigGaitTuning.DutyShare], 0.15, 0.9);
        double legLength = 0;
        foreach (RigLegDef def in Skeleton.Legs) legLength += (def.L1 + def.L2) / 4.0;
        double pace = Math.Clamp(Math.Sqrt(speedSizes / Math.Max(0.05, gait[RigGaitTuning.SpeedAt])), 0.6, 1.3);
        double stride = Math.Clamp(gait[RigGaitTuning.Stride] * unit * pace, 50.0, 2.0 * cfg.MaxHalfSpanShare * legLength / duty);

        if (!moving && speedSizes > cfg.GoAboveSizes)
        {
            moving = true;
            StartPhase(stride, duty);
        }
        else if (moving && speedSizes < cfg.StopBelowSizes)
        {
            moving = false;
        }
        if (moving) phase = RigMath.Frac(phase + speedPx / stride * dt);
        moveAmount += (Math.Clamp(speedSizes / Math.Max(0.01, cfg.StopFactorSizes), 0.0, 1.0) - moveAmount) * (1.0 - Math.Exp(-dt / 0.1));
        GaitName = !moving ? "stand" : speedSizes < cfg.WalkBelow ? "walk" : speedSizes < cfg.TrotBelow ? "trot" : "gallop";

        UpdateLegs(dt, speedSizes, stride, duty);
        UpdateBody(dt);
        UpdateTail(dt);
        UpdateFace();
    }

    void BlendGait(double dt, double speedSizes)
    {
        double band = Math.Max(0.01, cfg.BandSizes);
        double toTrot = RigMath.Smooth01((speedSizes - (cfg.WalkBelow - band)) / (2.0 * band));
        double toGallop = RigMath.Smooth01((speedSizes - (cfg.TrotBelow - band)) / (2.0 * band));
        if (ForceGait == 1) toTrot = toGallop = 0.0;
        else if (ForceGait == 2) toGallop = 0.0;
        else if (ForceGait == 3) toTrot = toGallop = 1.0;
        double k = 1.0 - Math.Exp(-dt / Math.Max(0.001, cfg.GaitBlendSec));
        share[0] += ((1.0 - toTrot) * (1.0 - toGallop) - share[0]) * k;
        share[1] += (toTrot * (1.0 - toGallop) - share[1]) * k;
        share[2] = 1.0 - share[0] - share[1];
        for (int i = 0; i < gait.Length; i++) gait[i] = share[0] * packed[0][i] + share[1] * packed[1][i] + share[2] * packed[2][i];
    }

    // Sum over the gaits of amplitude * cos(cycles * (phase - top)), in the unit of the amplitude.
    double Wave(Func<RigGaitTuning, double> amplitude, Func<RigGaitTuning, double> cycles, Func<RigGaitTuning, double> top)
    {
        double sum = 0.0;
        for (int i = 0; i < 3; i++)
        {
            double a = amplitude(gaits[i]);
            if (a != 0.0 && share[i] > 0.001) sum += share[i] * a * Math.Cos(Math.PI * 2.0 * cycles(gaits[i]) * (phase - top(gaits[i])));
        }
        return sum * moveAmount;
    }

    // The world is shifted back so that the numbers stay small.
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

    // The middle of the step of a leg, relative to the anchor of the body.
    double Middle(RigLegDef def) => def.TopX + gait[def.Front ? RigGaitTuning.MidFront : RigGaitTuning.MidHind] - Skeleton.Anchor.X;

    // Starts the cycle where it fits the way he stands: no leg may be in the middle of a swing, and the others should stand about
    // where the gait expects them.
    void StartPhase(double stride, double duty)
    {
        double bestCost = double.MaxValue, half = stride * duty * 0.5;
        for (int k = 0; k < 48; k++)
        {
            double candidate = k / 48.0, cost = 0.0;
            for (int i = 0; i < 4; i++)
            {
                double p = RigMath.Frac(candidate + gait[RigGaitTuning.Offsets + i]);
                double at = Legs[i].Foot.X - bodyS - Middle(Skeleton.Legs[i]);
                if (p < duty)
                {
                    double off = (at - (half - p / duty * 2.0 * half)) / half;
                    // Standing too far back is worse than too far forward.
                    cost += off * off * (off < 0 ? 1.6 : 1.0);
                }
                else
                {
                    double u = (p - duty) / (1.0 - duty);
                    cost += 0.5 + (u > 0.5 ? 100.0 : 2.0 * u) + (at > 0 ? at / half : 0.0);
                }
            }
            if (cost >= bestCost) continue;
            bestCost = cost;
            phase = candidate;
        }
    }

    static void LiftPaw(RigLegState leg)
    {
        leg.Planted = false;
        leg.Lift = leg.Foot;
        leg.LiftRoll = leg.Roll;
        leg.LiftRollSpeed = leg.RollSpeed;
        leg.U = 0f;
    }

    void Land(int index, double x)
    {
        RigLegState leg = Legs[index];
        leg.Planted = true;
        leg.Foot = new Vector2((float)x, Skeleton.Legs[index].Ball.Y);
        leg.U = 1f;
        Plants.Add(index);
    }

    // The roll of the paw over its ball: on the ground (s = 0 landing, 1 leaving) and in the air (u).
    static double RollOnGround(double s, double reach, double roll)
    {
        const double Flat = 0.25;
        if (s < Flat) return reach * (1.0 - RigMath.Smooth01(s / Flat));
        double k = (s - Flat) / (1.0 - Flat);
        return roll * k * k;
    }

    // from, speed: the roll when the paw left the ground and how fast it was rolling (per swing), so that it goes on smoothly.
    static double RollInAir(double u, double reach, double from, double speed, double curl)
    {
        const double Peak = 0.38, Open = 0.92;
        if (u < Peak)
        {
            double t = u / Peak, t2 = t * t, t3 = t2 * t;
            return from * (2 * t3 - 3 * t2 + 1) + speed * Peak * (t3 - 2 * t2 + t) + curl * (3 * t2 - 2 * t3);
        }
        if (u < Open) return curl + (reach - curl) * RigMath.Smooth01((u - Peak) / (Open - Peak));
        return reach;
    }

    void UpdateLegs(double dt, double speedSizes, double stride, double duty)
    {
        double stop = Math.Clamp(speedSizes / Math.Max(0.01, cfg.StopFactorSizes), 0.0, 1.0);
        double half = stride * duty * 0.5;
        double swingSec = moving ? Math.Min(1.0, (1.0 - duty) * stride / Math.Max(1.0, speedSizes * unit)) : cfg.SettleSwingSec;

        float held = Math.Max(Pose.Air, Pose.Hold);
        if (!moving && held <= 0.001f && Pose.SlapW <= 0.001f)
        {
            // Standing: one paw at a time steps to its place until he stands tidily.
            bool swinging = false;
            foreach (RigLegState leg in Legs) swinging |= !leg.Planted;
            int worst = -1;
            double worstError = cfg.SettleTolerancePx;
            for (int i = 0; i < 4 && !swinging; i++)
            {
                double error = Math.Abs(Legs[i].Foot.X - (bodyS + Skeleton.Legs[i].StandBallX - Skeleton.Anchor.X));
                if (error <= worstError) continue;
                worstError = error;
                worst = i;
            }
            if (worst >= 0) LiftPaw(Legs[worst]);
        }

        for (int i = 0; i < 4; i++)
        {
            RigLegState leg = Legs[i];
            RigLegDef def = Skeleton.Legs[i];
            bool front = def.Front;
            double stand = def.StandBallX - Skeleton.Anchor.X, middle = Middle(def);
            double rel = stand + (middle - stand) * stop;
            // Where the ball will land, seen from now: the body still moves on during the rest of the swing (left, a share of the cycle).
            double Landing(double left) => bodyS + rel + stride * (left + duty * 0.5) * stop;

            bool changed = false;
            bool slapping = i == RigSkeleton.NearFront && Pose.SlapW > 0.001f;
            if (!moving && (held > 0.001f || slapping)) Rest(leg, def);

            double onGround = 0.0;     // progress of the stance
            double left = 0.0;
            if (moving)
            {
                double p = RigMath.Frac(phase + gait[RigGaitTuning.Offsets + i]);
                if (leg.Planted && p >= duty)
                {
                    LiftPaw(leg);
                    leg.From = Math.Min(p, 1.0 - (1.0 - duty) * 0.5);
                    changed = true;
                }
                if (!leg.Planted)
                {
                    if (p < duty)
                    {
                        Land(i, Landing(0.0));
                        changed = true;
                    }
                    else
                    {
                        leg.U = (float)Math.Clamp((p - leg.From) / (1.0 - leg.From), 0.0, 1.0);
                        left = 1.0 - p;
                    }
                }
                onGround = Math.Clamp(p / duty, 0.0, 1.0);
            }
            else if (!leg.Planted)
            {
                leg.U += (float)(dt / Math.Max(0.05, cfg.SettleSwingSec));
                if (leg.U >= 1f)
                {
                    Land(i, Landing(0.0));
                    changed = true;
                }
            }

            double roll = gait[front ? RigGaitTuning.RollFront : RigGaitTuning.RollHind] * stop;
            double curl = gait[front ? RigGaitTuning.CurlFront : RigGaitTuning.CurlHind] * (0.45 + 0.55 * stop);
            double reach = gait[front ? RigGaitTuning.ReachFront : RigGaitTuning.ReachHind] * stop;
            Vector2 model;
            double rollGoal, toeGoal;
            if (leg.Planted)
            {
                model = leg.Foot;
                rollGoal = moving ? RollOnGround(onGround, reach, roll) : 0.0;
                toeGoal = 0.0;
            }
            else
            {
                double u = leg.U, ease = RigMath.Smooth01(u);
                double lift = gait[front ? RigGaitTuning.LiftFront : RigGaitTuning.LiftHind] * (0.5 + 0.5 * stop);
                double over = gait[RigGaitTuning.Overreach] * stop * Math.Pow(Math.Sin(Math.PI * Math.Clamp((u - 0.35) / 0.65, 0.0, 1.0)), 2.0);
                model = new Vector2((float)(leg.Lift.X + (Landing(left) - leg.Lift.X) * ease + over),
                    (float)(def.Ball.Y - lift * Math.Pow(Math.Sin(Math.PI * Math.Pow(u, 0.8)), 1.7)));
                rollGoal = RollInAir(u, reach, leg.LiftRoll, Math.Clamp(leg.LiftRollSpeed * swingSec, -4.0, 8.0), curl);
                toeGoal = 0.55 * curl * Math.Pow(Math.Sin(Math.PI * Math.Min(1.0, Math.Pow(u / 0.86, 0.75))), 1.5) - (u > 0.86 ? 0.12 * Math.Sin(Math.PI * (u - 0.86) / 0.14) : 0.0);
            }
            if (changed) leg.Error += leg.LastModel - model;
            leg.LastModel = model;
            leg.Error *= (float)Math.Exp(-cfg.FootErrorDecay * dt);
            Vector2 shown = model + leg.Error;
            leg.Ball = new Vector2(Skeleton.Anchor.X + (float)(shown.X - bodyS), shown.Y);
            float lag = (float)(1.0 - Math.Exp(-dt / Math.Max(0.001, cfg.PawLagSec)));
            float rolled = ((float)rollGoal - leg.Roll) * lag;
            leg.Roll += rolled;
            leg.RollSpeed = rolled / (float)dt;
            leg.ToeRoll += ((float)toeGoal - leg.ToeRoll) * lag;
            double swung = Math.Clamp((leg.Ball.X - Skeleton.Anchor.X - middle) / Math.Max(20.0, half), -1.2, 1.2);
            float glide = (float)(gait[front ? RigGaitTuning.SlideFront : RigGaitTuning.SlideHind] * swung * moveAmount);

            // The poses: held relative to the standing paw.
            float pawAngle = def.PawAngle + leg.Roll, toeAngle = def.ToeAngle + leg.ToeRoll;
            if (held > 0.001f)
            {
                var place = front ? new Vector2(Pose.FrontX, Pose.FrontY) : new Vector2(Pose.HindX, Pose.HindY);
                if (i >= RigSkeleton.FarHind)
                {
                    place += Pose.Air * new Vector2((float)cfg.FarHoldX, (float)cfg.FarHoldY);
                    place += front ? new Vector2(Pose.FarFrontX, Pose.FarFrontY) : new Vector2(Pose.FarHindX, Pose.FarHindY);
                }
                float turn = !front ? Pose.PawHind : i >= RigSkeleton.FarHind ? Pose.PawFront + Pose.FarPaw : Pose.PawFront;
                Hold(leg, def, def.StandToe + place, turn, turn + (front ? Pose.ToeFront : Pose.ToeHind), held, ref pawAngle, ref toeAngle);
                glide *= 1f - held;
            }
            if (slapping) Hold(leg, def, def.StandToe + new Vector2(Pose.SlapX, Pose.SlapY), Pose.SlapPaw, Pose.SlapPaw, Pose.SlapW, ref pawAngle, ref toeAngle);
            Vector2 stir = LegMove[i];
            if (TurnU >= 0f)
            {
                // Turning on the spot, one paw after the other: the front paw that is nearer, the other front paw, then the hind paws.
                bool first = (i < RigSkeleton.FarHind) != TurnSwapped;
                float from = front ? (first ? 0.04f : 0.3f) : first ? 0.62f : 0.4f;
                float step = Mathf.Clamp((TurnU - from) / 0.32f, 0f, 1f), high = Mathf.Sin(step * Mathf.Pi);
                stir.Y -= TurnStepPx * high * (front ? 1f : 0.8f - 0.5f * held);
            }
            if (stir != Vector2.Zero)
            {
                // A paw that is lifted hangs down a little.
                leg.Ball += stir;
                float hang = Mathf.Clamp(-stir.Y / 90f, 0f, 1f);
                pawAngle += hang;
                toeAngle += 0.7f * hang;
            }
            leg.Glide = glide;
            leg.Ankle = leg.Ball - RigMath.Dir(pawAngle) * def.PawLength;
            float size = 1f;
            leg.Tuck = front ? Pose.TuckFront : Pose.TuckHind;
            if (leg.Tuck > 0.001f)
            {
                // Curled in: the place is where the wrist lies, and the paw folds under it, away from the viewer.
                Vector2 place = front ? new Vector2(Pose.FrontX, Pose.FrontY) : new Vector2(Pose.HindX, Pose.HindY);
                if (i >= RigSkeleton.FarHind) place += front ? new Vector2(Pose.FarFrontX, Pose.FarFrontY) : new Vector2(Pose.FarHindX, Pose.FarHindY);
                Vector2 wrist = def.StandToe - RigMath.Dir(def.ToeAngle) * def.ToeLength - RigMath.Dir(def.PawAngle) * def.PawLength + place;
                leg.Ankle = leg.Ankle.Lerp(wrist, leg.Tuck);
                size = Mathf.Lerp(1f, (float)cfg.TuckedPaw, leg.Tuck);
                leg.Ball = leg.Ankle + RigMath.Dir(pawAngle) * (def.PawLength * size);
            }
            leg.Toe = leg.Ball + RigMath.Dir(toeAngle) * (def.ToeLength * size);
            if (leg.Tuck > 0.001f)
            {
                // On the way in the toes curl over the ground, not through it.
                float below = Math.Max(0f, Math.Max(leg.Toe.Y, leg.Ball.Y) - def.StandToe.Y);
                leg.Ankle.Y -= below;
                leg.Ball.Y -= below;
                leg.Toe.Y -= below;
            }
            Skeleton.Bones[def.Paw].Angle = pawAngle;
            Skeleton.Bones[def.Toes].Angle = toeAngle;
            Skeleton.Bones[def.Paw].Size = Skeleton.Bones[def.Toes].Size = size;
        }
    }

    // Blends a paw to a place for its toes, with the paw and the toes turned by an angle.
    static void Hold(RigLegState leg, RigLegDef def, Vector2 toe, float turn, float toeTurn, float weight, ref float pawAngle, ref float toeAngle)
    {
        pawAngle = Mathf.Lerp(pawAngle, def.PawAngle + turn, weight);
        toeAngle = Mathf.Lerp(toeAngle, def.ToeAngle + toeTurn, weight);
        Vector2 ball = toe - RigMath.Dir(def.ToeAngle + toeTurn) * def.ToeLength;
        leg.Ball = leg.Ball.Lerp(ball, weight);
    }

    void UpdateBody(double dt)
    {
        RigBone[] bones = Skeleton.Bones;
        double deg = Math.PI / 180.0;

        // Shoulders and hips keep one height; they only go down as far as the most stretched leg needs.
        double carried = gait[RigGaitTuning.BodyDrop] * moveAmount;
        double needFront = double.MinValue, needHind = double.MinValue;
        for (int i = 0; i < 4; i++)
        {
            RigLegDef def = Skeleton.Legs[i];
            RigLegState leg = Legs[i];
            if (i == RigSkeleton.NearFront && Pose.SlapW > 0.001f) continue;
            double reach = (def.L1 + def.L2) * cfg.ReachShare;
            double dx = Math.Clamp(leg.Ankle.X - def.TopX - leg.Glide, -reach * 0.95, reach * 0.95);
            double need = leg.Ankle.Y - Math.Sqrt(reach * reach - dx * dx) - def.J0.Y;
            if (def.Front) needFront = Math.Max(needFront, need);
            else needHind = Math.Max(needHind, need);
        }
        double follow = 1.0 - Math.Exp(-dt / Math.Max(0.005, cfg.BodyLagSec));
        lowFront += (SoftMax(carried, needFront) - lowFront) * follow;
        lowHind += (SoftMax(carried, needHind) - lowHind) * follow;
        double free = 1.0 - Math.Max(Pose.Air, Pose.Hold);
        double front = lowFront * free, hind = lowHind * free;

        breath += dt * cfg.BreathHz * (1.0 - 0.4 * Asleep) * (1.0 + cfg.PuffedRate * Puffed);
        double breathe = Math.Sin(Math.PI * 2.0 * breath) * (1.0 - moveAmount) * (1.0 + 1.3 * Asleep + cfg.PuffedDepth * Puffed) - 2.4 * Sigh;
        double heave = Wave(g => g.HeavePx, _ => 2.0, g => g.HeavePhase);
        double bodyDy = (front + hind) * 0.5 + heave + breathe * cfg.BreathPx + Pose.Drop;
        double rock = Wave(g => g.RockDeg, g => g.RockCycles, g => g.RockPhase) * deg;
        float pitch = (float)(cfg.PitchGain * Math.Atan2(front - hind, Skeleton.RestChest.X - Skeleton.RestRump.X) + rock) + Pose.Pitch;
        // A cat's back arches much more than it hollows.
        double flexed = Wave(g => g.FlexDeg, g => g.FlexCycles, g => g.FlexPhase) * deg;
        if (flexed < 0) flexed *= 0.35;
        float flex = (float)flexed;
        float stretch = (float)-Wave(g => g.StretchPx, _ => 1.0, g => g.StretchPhase);
        float breathAngle = (float)(breathe * cfg.BreathDeg * deg);

        rising += ((lastDy - bodyDy) / dt / unit - rising) * (1.0 - Math.Exp(-dt / 0.05));
        lastDy = bodyDy;

        var center = new Vector2(Skeleton.Anchor.X, Skeleton.Anchor.Y + (float)bodyDy);
        float rumpAngle = pitch - flex * 0.6f, chestAngle = pitch + flex * 0.4f + breathAngle;
        Vector2 rumpMove = new(Pose.RumpX, Pose.RumpY), chestMove = new(Pose.ChestX, Pose.ChestY);
        bones[RigSkeleton.Rump].SetPose(center + RigMath.Rotate(Skeleton.RestRump - Skeleton.Anchor + new Vector2(-stretch, 0), rumpAngle) + rumpMove, rumpAngle + Pose.RumpA);
        rumpAngle += Pose.RumpA;
        bones[RigSkeleton.Chest].SetPose(center + RigMath.Rotate(Skeleton.RestChest - Skeleton.Anchor + new Vector2(stretch, 0), chestAngle) + chestMove, chestAngle + Pose.ChestA);
        chestAngle += Pose.ChestA;

        // The middle of the body hangs between rump and chest like a spring: it goes on a little when the body stops falling or rising.
        Vector2 joint = (bones[RigSkeleton.Rump].Carry(Skeleton.Anchor) + bones[RigSkeleton.Chest].Carry(Skeleton.Anchor)) * 0.5f;
        double between = joint.Y;
        if (!softReady || dt > 0.045)
        {
            softReady = true;
            softAt = between;
            softSpeed = 0.0;
        }
        double w0 = Math.PI * 2.0 * cfg.SoftHz;
        int parts = Math.Max(1, (int)Math.Ceiling(dt / (1.0 / 240.0)));
        for (int i = 0; i < parts; i++)
        {
            softSpeed += (w0 * w0 * (between - softAt) - 2.0 * cfg.SoftDamping * w0 * softSpeed) * dt / parts;
            softAt += softSpeed * dt / parts;
        }
        double swing = cfg.SoftLimitPx * Math.Tanh((softAt - between) / Math.Max(1.0, cfg.SoftLimitPx)) * gait[RigGaitTuning.Soft] * moveAmount;
        bones[Skeleton.Middle].SetPose(new Vector2(joint.X, (float)(between + swing)), (rumpAngle + chestAngle) * 0.5f);

        // Head: nods a little with the steps, and is held steady against the pitch of the body.
        double nod = Wave(g => g.NodDeg, _ => 2.0, g => g.NodPhase) * deg;
        float headAngle = (float)(nod + gait[RigGaitTuning.Neck] * 0.25 * moveAmount) + (1f - (float)cfg.HeadStabilise) * chestAngle;
        float neckAngle = chestAngle + (float)cfg.NeckShare * (headAngle - chestAngle) + (float)(gait[RigGaitTuning.Neck] * moveAmount) + Pose.Neck;
        headAngle += Pose.Neck + Pose.Head;
        bones[RigSkeleton.Neck].SetPose(bones[RigSkeleton.Chest].Carry(Skeleton.RestNeck), neckAngle);
        bones[RigSkeleton.Head].SetPose(bones[RigSkeleton.Neck].Carry(Skeleton.RestHeadPivot), headAngle);

        double twitchAge = time - twitchStart;
        float twitch = twitchAge < 0.3 ? (float)(Math.Sin(twitchAge * Math.PI * 2.0 * 7.0) * (1.0 - twitchAge / 0.3) * cfg.EarTwitchDeg * deg) : 0f;
        EarTwitch = twitch;
        RigBone ear = bones[RigSkeleton.FarEar];
        ear.SetPose(bones[RigSkeleton.Head].Carry(Skeleton.RestEarBase), ear.RestAngle + headAngle + twitch - EarBack);

        RigBone tongue = bones[Skeleton.Tongue];
        tongue.SetPose(bones[RigSkeleton.Head].Carry(tongue.RestPos), tongue.RestAngle + headAngle - (float)(cfg.TongueUpDeg * deg));
        tongue.Size = Math.Max(0.02f, Tongue);

        // The throat gives way when the head goes down against the chest (else the chest would stick out like a shelf), and comes
        // forward a little when he looks up.
        float down = (neckAngle + headAngle) * 0.5f - chestAngle;
        float give = down > 0f ? (float)(cfg.BibMaxPx * Math.Tanh(down * cfg.BibPerRad / Math.Max(1.0, cfg.BibMaxPx))) : down * (float)cfg.BibPerRad * 0.15f;
        give = Mathf.Lerp(give, Math.Max(0f, give) + (float)cfg.BibTurnedPx, HeadTurned);
        give *= 1f - 0.85f * (float)moveAmount;    // in a gait the ruff has to cover the shoulders
        RigBone chest = bones[RigSkeleton.Chest];
        bones[Skeleton.Bib].SetPose(chest.Carry(bones[Skeleton.Bib].RestPos) + RigMath.Rotate(new Vector2(-give, give * 0.25f), chestAngle), chestAngle + down * 0.2f);

        // Legs: two-bone IK from the carried top joint to the ankle, then the paw and the toes.
        for (int i = 0; i < 4; i++)
        {
            RigLegDef def = Skeleton.Legs[i];
            RigLegState leg = Legs[i];
            Vector2 top = bones[def.Parent].Carry(new Vector2(def.TopX + leg.Glide, def.J0.Y));
            Vector2 mid = Vector2.Zero, end = Vector2.Zero;
            if (i == RigSkeleton.NearHind && Pose.KickW > 0.001f)
            {
                // Scratching: the hind paw goes to the ear, wherever the head is.
                float pawAngle = def.PawAngle + Pose.KickPaw, toeAngle = def.ToeAngle + Pose.KickToe;
                Vector2 toe = bones[RigSkeleton.Head].Carry(new Vector2((float)cfg.ScratchX, (float)cfg.ScratchY)) + new Vector2(Pose.KickX, Pose.KickY);
                bones[def.Paw].Angle = pawAngle = Mathf.Lerp(bones[def.Paw].Angle, pawAngle, Pose.KickW);
                bones[def.Toes].Angle = toeAngle = Mathf.Lerp(bones[def.Toes].Angle, toeAngle, Pose.KickW);
                leg.Toe = leg.Toe.Lerp(toe, Pose.KickW);
                leg.Ball = leg.Toe - RigMath.Dir(toeAngle) * def.ToeLength;
                leg.Ankle = leg.Ball - RigMath.Dir(pawAngle) * def.PawLength;
            }
            SolveTwoBone(top, def.L1, def.L2, leg.Ankle, def.BendSign, (float)cfg.MaxReachShare, ref mid, ref end);
            // Sitting and lying, the knee goes out to the side, toward the viewer: the leg looks shorter then, and the knee stays above
            // the ground.
            float seen = 1f, floor = Skeleton.GroundY - (float)cfg.KneeRadiusPx;
            if (!def.Front && Pose.Hold > 0.001f && mid.Y > floor)
            {
                float low = (float)cfg.KneeShortest, high = 1f;
                for (int step = 0; step < 9; step++)
                {
                    seen = (low + high) * 0.5f;
                    SolveTwoBone(top, def.L1 * seen, def.L2 * seen, leg.Ankle, def.BendSign, (float)cfg.MaxReachShare, ref mid, ref end);
                    if (mid.Y > floor) high = seen;
                    else low = seen;
                }
                seen = Mathf.Lerp(1f, low, RigMath.Smooth01(Pose.Hold));
                SolveTwoBone(top, def.L1 * seen, def.L2 * seen, leg.Ankle, def.BendSign, (float)cfg.MaxReachShare, ref mid, ref end);
            }
            if (i == RigSkeleton.NearHind && Pose.KickW > 0.001f)
            {
                // The leg goes up at his side, the knee toward the viewer: it looks as long as the way from the hip to the paw.
                float way = (leg.Ankle - top).Length() / ((def.L1 + def.L2) * (float)cfg.KickStraight);
                seen = Mathf.Lerp(seen, Mathf.Clamp(way, (float)cfg.KneeShortest, 1f), RigMath.Smooth01(Pose.KickW * 4f));
                SolveTwoBone(top, def.L1 * seen, def.L2 * seen, leg.Ankle, def.BendSign, (float)cfg.MaxReachShare, ref mid, ref end);
            }
            // A folded paw: its sole lies in line with the back of the leg instead of sticking out behind it. The leg goes back for
            // it by as much as the paw comes forward, so the toes stay where they are.
            float pawTurn = bones[def.Paw].Angle - def.PawAngle, legTurn = RigMath.AngleOf(end - mid) - bones[def.Lower].RestAngle;
            float fold = Mathf.Wrap(pawTurn - legTurn, -Mathf.Pi, Mathf.Pi);
            Vector2 tuck = Vector2.Zero;
            if (fold > 0f)
            {
                double most = def.Front ? cfg.HeelTuckFront : cfg.HeelTuckHind;
                most *= 1.0 - leg.Tuck;
                tuck = RigMath.Rotate(new Vector2(0, -(float)(most * Math.Sin(Math.Min(fold, Mathf.Pi * 0.5f)))), pawTurn);
                SolveTwoBone(top, def.L1 * seen, def.L2 * seen, leg.Ankle - tuck, def.BendSign, (float)cfg.MaxReachShare, ref mid, ref end);
            }
            bones[def.Upper].Size = bones[def.Lower].Size = seen;
            bones[def.Upper].SetPose(top, RigMath.AngleOf(mid - top));
            bones[def.Lower].SetPose(mid, RigMath.AngleOf(end - mid));
            bones[def.Paw].SetPose(end + tuck, bones[def.Paw].Angle);
            bones[def.Toes].SetPose(bones[def.Paw].End, bones[def.Toes].Angle);
        }
    }

    // The larger one, with a soft corner.
    static double SoftMax(double a, double b)
    {
        const double Soft = 5.0;
        double top = Math.Max(a, b), under = Math.Min(a, b);
        return top + Soft * Math.Log(1.0 + Math.Exp((under - top) / Soft)) * Math.Min(1.0, top > 0 ? 1.0 : 0.0);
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

    // The tail is a row of damped springs. Each one follows its share of the pose (leaning back, opening its curl) and of a wave
    // that runs to the tip, and is pushed a little when he speeds up, slows down, rises or sinks.
    void UpdateTail(double dt)
    {
        int n = Skeleton.TailCount;
        double deg = Math.PI / 180.0, turn = Math.PI * 2.0;
        double push = Math.Clamp(-accel * cfg.TailAccelDeg + rising * cfg.TailRiseDeg, -cfg.TailDriveLimitDeg, cfg.TailDriveLimitDeg) * deg;
        double lean = gait[RigGaitTuning.TailLean] * moveAmount + Pose.TailLean, curl = gait[RigGaitTuning.TailCurl] * moveAmount + Pose.TailCurl;
        double calm = 1.0 - Pose.TailCalm;
        double still = cfg.TailSwayDeg * deg * (1.0 - moveAmount) * calm, walking = gait[RigGaitTuning.TailSway] * moveAmount;
        int steps = Math.Max(1, (int)Math.Ceiling(dt / (1.0 / 120.0)));
        double h = dt / steps;
        for (int i = 0; i < n; i++)
        {
            double at = (i + 0.5) / n, late = cfg.TailWave * at;
            // More of the bend is near the tip.
            double part = 2.0 * at / n;
            double wave = still * Math.Sin(turn * (cfg.TailSwayHz * time - late)) + walking * Math.Sin(turn * (phase - late));
            double goal = (i == 0 ? lean * 0.5 : i == 1 ? lean * 0.5 : 0.0) + curl / n + (wave + push * calm + Pose.TailTip) * part;
            for (int s = 0; s < steps; s++)
            {
                bendVelocity[i] += (-cfg.TailSpring * (bend[i] - goal) - cfg.TailDamping * bendVelocity[i]) * h;
                bend[i] += bendVelocity[i] * h;
            }
        }

        RigBone[] bones = Skeleton.Bones;
        RigBone rump = bones[RigSkeleton.Rump];
        Vector2 position = rump.Carry(Skeleton.TailPoints[0]);
        float sum = rump.Angle - rump.RestAngle;
        // On the ground the tail cannot swing down and forward through the floor: it sweeps over it, around him on the viewer's side.
        float sweep = RigMath.Smooth01(Pose.Hold) * (1f - RigMath.Smooth01(Pose.TailFree));
        for (int i = 0; i < n; i++)
        {
            RigBone bone = bones[Skeleton.TailFirst + i];
            sum += (float)bend[i];
            float angle = RigSkeleton.Through(bone.RestAngle) + sum, seen = angle, size = 1f, lowest = 1f;
            if (sweep > 0.001f && angle < Mathf.Pi)
            {
                // As far as there is room it does go down. The rest of the turn is toward the viewer: that piece looks shorter, and the
                // turn is quick from bone to bone, so the tail always has its full thickness.
                lowest = (Skeleton.GroundY - (float)cfg.TailRadiusPx - position.Y) / bone.Length;
                Vector2 way = RigMath.Dir(angle);
                if (way.Y > 0.001f) way.Y *= Mathf.Clamp(lowest / way.Y, (float)cfg.TailTurn, 1f);
                size = Mathf.Lerp(1f, way.Length(), (float)cfg.TailShort * sweep);
                seen = angle + Mathf.Wrap(RigMath.AngleOf(way) - angle, -Mathf.Pi, Mathf.Pi) * sweep;
                lowest = Mathf.Lerp(1f, Math.Max(lowest, -0.6f), sweep);
            }
            bone.SetPose(position, seen);
            bone.Size = size;
            Vector2 step = RigMath.Dir(seen) * size;
            step.Y = Math.Min(step.Y, lowest);
            position += step * bone.Length;
        }
        Skeleton.TailEnd = position;
        Skeleton.TailThick = 1f + (float)cfg.TailPuffed * TailPuff;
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
