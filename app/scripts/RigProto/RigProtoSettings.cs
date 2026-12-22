namespace Tobi;

/// <summary>
/// One gait of the side rig (settings.json: rigProto.walk / trot / gallop). Lengths are canvas pixels of the art unless the
/// name says "sizes"; angles are degrees; phases are shares of one full leg cycle, which starts when the near hind paw lands.
/// </summary>
public sealed class RigGaitTuning
{
    /// <summary>Length of one full leg cycle at SpeedSizes, in cat sizes. It grows and shrinks with the square root of the speed.</summary>
    public double StrideSizes { get; set; } = 0.55;
    public double SpeedSizes { get; set; } = 0.7;
    /// <summary>Share of the cycle a paw is on the ground.</summary>
    public double Duty { get; set; } = 0.64;
    /// <summary>Near hind, near front, far hind, far front: a paw lands at phase 1 - offset.</summary>
    public double[] LegOffsets { get; set; } = { 0, 0.75, 0.5, 0.25 };
    /// <summary>How high a swinging paw is lifted.</summary>
    public double StepFront { get; set; } = 48;
    public double StepHind { get; set; } = 34;
    /// <summary>How much lower than standing he carries the body.</summary>
    public double Drop { get; set; } = 7;
    /// <summary>Up and down of the body, twice per cycle; it is lowest at HeavePhase.</summary>
    public double HeavePx { get; set; }
    public double HeavePhase { get; set; }
    /// <summary>Rocking of the body (positive: chest down), highest at RockPhase, RockCycles times per cycle.</summary>
    public double RockDeg { get; set; }
    public double RockPhase { get; set; }
    public double RockCycles { get; set; } = 2;
    /// <summary>The back arches (hind legs under the body) most at FlexPhase and stretches half a cycle later.</summary>
    public double FlexDeg { get; set; }
    public double FlexPhase { get; set; }
    /// <summary>Arches per cycle: once in the gallop, with every step in the trot.</summary>
    public double FlexCycles { get; set; } = 1;
    /// <summary>The side we see becomes shorter by this much at StretchPhase and longer half a cycle later (the gallop stretches the
    /// whole cat; in the trot his body bends from side to side).</summary>
    public double StretchPx { get; set; }
    public double StretchPhase { get; set; }
    /// <summary>How freely the soft middle of the body (back and belly) swings after the bounce of the steps: 0 = stiff, 1 = loose.</summary>
    public double Loose { get; set; }
    /// <summary>How far the head is carried down and forward, and its nod.</summary>
    public double NeckDeg { get; set; }
    public double NodDeg { get; set; } = 1;
    public double NodPhase { get; set; }
    /// <summary>The shoulder blade / the hip goes along with the paw by this much.</summary>
    public double GlideFront { get; set; } = 40;
    public double GlideHind { get; set; } = 18;
    /// <summary>Middle of the step relative to the shoulder / the hip.</summary>
    public double CenterFront { get; set; } = 20;
    public double CenterHind { get; set; } = 40;
    /// <summary>How far the heel (wrist) has rolled over the ball of the paw when it leaves the ground.</summary>
    public double RollFrontDeg { get; set; } = 44;
    public double RollHindDeg { get; set; } = 42;
    /// <summary>How far the paw is folded back in the first half of the swing.</summary>
    public double CurlFrontDeg { get; set; } = 60;
    public double CurlHindDeg { get; set; } = 62;
    /// <summary>The paw opens by this much just before it lands.</summary>
    public double ReachFrontDeg { get; set; } = -6;
    public double ReachHindDeg { get; set; } = -6;
    /// <summary>In the air the paw reaches this much farther than where it lands, then comes back for the landing.</summary>
    public double OverreachPx { get; set; }
    /// <summary>The whole tail leans back (negative) / its curl opens (negative) / it waves with the steps.</summary>
    public double TailLeanDeg { get; set; }
    public double TailCurlDeg { get; set; }
    public double TailSwayDeg { get; set; } = 8;

    public const int Stride = 0, SpeedAt = 1, DutyShare = 2, LiftFront = 3, LiftHind = 4, BodyDrop = 5, Neck = 6, SlideFront = 7, SlideHind = 8,
        MidFront = 9, MidHind = 10, RollFront = 11, RollHind = 12, CurlFront = 13, CurlHind = 14, ReachFront = 15, ReachHind = 16,
        TailLean = 17, TailCurl = 18, TailSway = 19, Overreach = 20, Soft = 21, Offsets = 22, Count = 26;

    /// <summary>The numbers that are blended between gaits (angles in radians).</summary>
    public double[] Pack()
    {
        const double Deg = System.Math.PI / 180.0;
        var a = new double[Count];
        a[Stride] = StrideSizes;
        a[SpeedAt] = SpeedSizes;
        a[DutyShare] = Duty;
        a[LiftFront] = StepFront;
        a[LiftHind] = StepHind;
        a[BodyDrop] = Drop;
        a[Neck] = NeckDeg * Deg;
        a[SlideFront] = GlideFront;
        a[SlideHind] = GlideHind;
        a[MidFront] = CenterFront;
        a[MidHind] = CenterHind;
        a[RollFront] = RollFrontDeg * Deg;
        a[RollHind] = RollHindDeg * Deg;
        a[CurlFront] = CurlFrontDeg * Deg;
        a[CurlHind] = CurlHindDeg * Deg;
        a[ReachFront] = ReachFrontDeg * Deg;
        a[ReachHind] = ReachHindDeg * Deg;
        a[TailLean] = TailLeanDeg * Deg;
        a[TailCurl] = TailCurlDeg * Deg;
        a[TailSway] = TailSwayDeg * Deg;
        a[Overreach] = OverreachPx;
        a[Soft] = Loose;
        for (int i = 0; i < 4; i++) a[Offsets + i] = LegOffsets != null && LegOffsets.Length > i ? LegOffsets[i] : 0.0;
        return a;
    }
}

/// <summary>All numbers of the side rig's walker and of the rig prototype window (settings.json: rigProto). Distances without a unit are canvas pixels of the art.</summary>
public sealed class RigProtoSettings
{
    /// <summary>Screen pixels per canvas pixel, in units of the cat size (the app uses rig.canvasToSize).</summary>
    public double CanvasToSize { get; set; } = 0.00111;
    public int WindowWidth { get; set; } = 1280;
    public int WindowHeight { get; set; } = 640;
    public int DefaultSize { get; set; } = 150;
    public int MinSize { get; set; } = 100;
    public int MaxSize { get; set; } = 235;
    public double DefaultSpeed { get; set; } = 0.7;
    public double MaxSpeed { get; set; } = 4;
    /// <summary>Speed limits of the gaits, in sizes per second.</summary>
    public double WalkBelow { get; set; } = 1.2;
    public double TrotBelow { get; set; } = 2.6;
    /// <summary>Half width of the speed band in which gaits blend.</summary>
    public double BandSizes { get; set; } = 0.25;
    /// <summary>Speed change of the walkers in the prototype window, sizes per second squared.</summary>
    public double AccelSizes { get; set; } = 3;
    public double EndPauseSec { get; set; } = 0.35;
    public double SlowMotion { get; set; } = 0.25;
    /// <summary>Time constant of the change from one gait to another.</summary>
    public double GaitBlendSec { get; set; } = 0.14;

    // Standing and stopping
    public double GoAboveSizes { get; set; } = 0.06;
    public double StopBelowSizes { get; set; } = 0.03;
    /// <summary>Below this speed the landing points move to the standing places (so he stops with tidy feet).</summary>
    public double StopFactorSizes { get; set; } = 0.4;
    public double SettleSwingSec { get; set; } = 0.28;
    public double SettleTolerancePx { get; set; } = 14;
    public double FootErrorDecay { get; set; } = 10;
    /// <summary>Where the top of each leg is shifted to, and where its paw stands relative to that top (near hind, near front, far hind,
    /// far front). The art shows him in mid-stride, with the far legs far behind.</summary>
    public double[] TopShift { get; set; } = { 0, 0, 70, 78 };
    public double[] StandX { get; set; } = { -14, 44, 110, 44 };

    // Legs
    /// <summary>The body goes down when a leg would have to be straighter than this share of its length.</summary>
    public double ReachShare { get; set; } = 0.982;
    public double MaxReachShare { get; set; } = 0.9985;
    /// <summary>Longest half step, as a share of the leg length.</summary>
    public double MaxHalfSpanShare { get; set; } = 0.62;
    public double PawLagSec { get; set; } = 0.012;
    /// <summary>How far a folded paw is pulled under the leg, so that its heel does not stick out behind it.</summary>
    public double HeelTuckFront { get; set; } = 26;
    public double HeelTuckHind { get; set; } = 6;
    /// <summary>A folded hind knee stays this far above the ground, by looking shorter (down to KneeShortest) as it goes out to the side.</summary>
    public double KneeRadiusPx { get; set; } = 74;
    public double KneeShortest { get; set; } = 0.45;
    /// <summary>How long a paw still looks when it is curled in under him.</summary>
    public double TuckedPaw { get; set; } = 0.55;
    /// <summary>In the air the far paws are held a little apart from the near ones.</summary>
    public double FarHoldX { get; set; } = -28;
    public double FarHoldY { get; set; } = -8;

    // Body
    public double BodyLagSec { get; set; } = 0.05;
    public double PitchGain { get; set; } = 0.8;
    public double HeadStabilise { get; set; } = 0.85;
    /// <summary>The soft middle of the body: how fast it swings back, how soon it calms down, and the farthest it goes.</summary>
    public double SoftHz { get; set; } = 4.6;
    public double SoftDamping { get; set; } = 0.3;
    public double SoftLimitPx { get; set; } = 16;
    public double NeckShare { get; set; } = 0.4;
    public double BreathHz { get; set; } = 0.35;
    public double BreathPx { get; set; } = 3;
    /// <summary>Out of breath: how much faster and deeper he breathes; and how much thicker a frightened tail is.</summary>
    public double PuffedRate { get; set; } = 2.6;
    public double PuffedDepth { get; set; } = 1.1;
    public double TailPuffed { get; set; } = 0.42;
    public double BreathDeg { get; set; } = 0.5;

    // Tail
    public int TailBones { get; set; } = 10;
    public double TailSpring { get; set; } = 70;
    public double TailDamping { get; set; } = 11;
    /// <summary>Slow waving while he stands.</summary>
    public double TailSwayDeg { get; set; } = 7;
    public double TailSwayHz { get; set; } = 0.32;
    /// <summary>How much later the wave reaches the tip, in cycles.</summary>
    public double TailWave { get; set; } = 0.4;
    /// <summary>Degrees at the tip per size/s^2 of acceleration and per size/s of rising body, and their limit.</summary>
    public double TailAccelDeg { get; set; } = 2.5;
    public double TailRiseDeg { get; set; } = 12;
    public double TailDriveLimitDeg { get; set; } = 12;
    /// <summary>Half thickness of the tail: how high its middle is when it lies on the ground.</summary>
    public double TailRadiusPx { get; set; } = 62;
    /// <summary>On the ground the tail sweeps around him toward the viewer. How round that turn is (0 = a fold, 1 = the whole tail comes
    /// around at once), and how much shorter it looks there (0..1).</summary>
    public double TailTurn { get; set; } = 0.3;
    public double TailShort { get; set; } = 0.6;
    /// <summary>The tail is this much slimmer at its root than painted, and full after this many bones.</summary>
    public double TailRootWidth { get; set; } = 0.74;
    public double TailRootReach { get; set; } = 3.2;
    /// <summary>The fur of the rump around the root of the tail goes along with the tail: how far around, and how much.</summary>
    public double DockReachPx { get; set; } = 150;
    public double DockShare { get; set; } = 0.55;

    /// <summary>Where the hind paw scratches: behind the near ear (canvas pixels, moves with the head).</summary>
    public double ScratchX { get; set; } = 1186;
    public double ScratchY { get; set; } = 235;
    /// <summary>How straight the leg looks while it goes up there (1 = quite straight).</summary>
    public double KickStraight { get; set; } = 0.97;

    /// <summary>Where the tongue comes out, from the mouth of rig.json, and which way it points.</summary>
    public double TongueX { get; set; } = -8;
    public double TongueY { get; set; } = 2;
    public double TongueDeg { get; set; } = 52;
    /// <summary>He holds it more level than painted.</summary>
    public double TongueUpDeg { get; set; } = 34;

    // Throat: when the head goes down, the front of the chest gives way (place from the neck joint, reach, pixels per radian, limit).
    public double BibX { get; set; } = 170;
    public double BibY { get; set; } = 130;
    public double BibReachX { get; set; } = 190;
    public double BibReachY { get; set; } = 170;
    public double BibPerRad { get; set; } = 110;
    public double BibMaxPx { get; set; } = 70;
    /// <summary>The front of the chest goes back by this much when the head is turned.</summary>
    public double BibTurnedPx { get; set; } = 6;

    // Ears and eyes
    public double EarTwitchMinSec { get; set; } = 3;
    public double EarTwitchMaxSec { get; set; } = 8;
    public double EarTwitchDeg { get; set; } = 16;
    public double BlinkMinSec { get; set; } = 2.6;
    public double BlinkMaxSec { get; set; } = 6.9;
    public double BlinkSec { get; set; } = 0.17;

    // Mesh
    public int GridPx { get; set; } = 20;
    public int MinAlpha { get; set; } = 4;
    /// <summary>Half length of the soft bend at the knee / elbow, the ankle and the ball of the paw.</summary>
    public double[] LimbBendPx { get; set; } = { 105, 50, 24 };
    /// <summary>A leg moves with the body above (its top joint - LimbTopFrom) and by itself below (joint + LimbTopTo).</summary>
    public double LimbTopFrom { get; set; } = 40;
    public double LimbTopTo { get; set; } = 90;
    public double HeadBendPx { get; set; } = 130;
    /// <summary>Half length of the soft bend in the middle of the back.</summary>
    public double BodyBlendPx { get; set; } = 230;

    public RigGaitTuning Walk { get; set; } = new()
    {
        StepFront = 54, StepHind = 38, Drop = 14, HeavePx = 5, HeavePhase = 0.2, RockDeg = 2.6, RockPhase = 0.33, RockCycles = 2,
        FlexDeg = 4, FlexPhase = 0.05, FlexCycles = 2, StretchPx = 15, StretchPhase = 0.95, Loose = 1, NodDeg = 2.2, NodPhase = 0.4,
        GlideFront = 46, GlideHind = 24, TailSwayDeg = 12,
    };

    public RigGaitTuning Trot { get; set; } = new()
    {
        StrideSizes = 0.92, SpeedSizes = 1.9, Duty = 0.42, LegOffsets = new[] { 0.0, 0.5, 0.5, 0.0 },
        StepFront = 66, StepHind = 48, Drop = 20, HeavePx = 18, HeavePhase = 0.2, RockDeg = 2.3, RockPhase = 0.33, RockCycles = 2,
        FlexDeg = 6, FlexPhase = 0.45, FlexCycles = 2, StretchPx = 16, StretchPhase = 0.96, Loose = 1, NodDeg = 2, NodPhase = 0.27, NeckDeg = 4,
        TailLeanDeg = -8, TailCurlDeg = -20, TailSwayDeg = 7,
    };

    public RigGaitTuning Gallop { get; set; } = new()
    {
        StrideSizes = 1.9, SpeedSizes = 3.5, Duty = 0.235, LegOffsets = new[] { 0.0, 0.46, 0.9, -0.42 },
        StepFront = 96, StepHind = 72, Drop = 30, HeavePx = 18, HeavePhase = 0.13, RockDeg = 4.5, RockPhase = 0.72, RockCycles = 1,
        FlexDeg = 24, FlexPhase = 0.88, StretchPx = 34, StretchPhase = 0.88, Loose = 0.35, NodDeg = 1.5, NodPhase = 0.7, NeckDeg = 12, GlideFront = 42, GlideHind = 44,
        CenterFront = 34, CenterHind = 44, RollFrontDeg = 52, RollHindDeg = 58, CurlFrontDeg = 76, CurlHindDeg = 74, OverreachPx = 70,
        TailLeanDeg = -30, TailCurlDeg = -70, TailSwayDeg = 9,
    };
}
