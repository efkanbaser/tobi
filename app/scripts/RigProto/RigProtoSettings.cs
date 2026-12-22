namespace Tobi;

/// <summary>Tuning of one gait of the rig prototype (settings.json: rigProto.walk / trot / gallop).</summary>
public sealed class RigGaitTuning
{
    /// <summary>Length of one full leg cycle, in cat sizes (it is shortened when the legs could not reach it).</summary>
    public double StrideSizes { get; set; } = 0.5;
    /// <summary>Fraction of the cycle a foot is planted.</summary>
    public double Duty { get; set; } = 0.7;
    /// <summary>Phase offset of each leg: near hind, near front, far hind, far front (left hind, left front, right hind, right front).</summary>
    public double[] LegOffsets { get; set; } = { 0, 0.25, 0.5, 0.75 };
    /// <summary>How high a swinging foot is lifted, in canvas pixels of the 2048 x 1024 art.</summary>
    public double StepHeight { get; set; } = 55;
    /// <summary>How far the body rises while no foot touches the ground, in canvas pixels.</summary>
    public double FlightRise { get; set; } = 0;
    /// <summary>Head nod in degrees.</summary>
    public double NodDeg { get; set; } = 1.5;
    /// <summary>Nods per cycle.</summary>
    public double NodCycles { get; set; } = 2;
    /// <summary>Back arch / extension in degrees (gallop).</summary>
    public double SpineFlexDeg { get; set; } = 0;
    /// <summary>Phase of the spine flex within the cycle.</summary>
    public double SpineFlexPhase { get; set; } = 0;
}

/// <summary>All numbers of the rig prototype window (settings.json: rigProto). Distances without a unit are canvas pixels of the art.</summary>
public sealed class RigProtoSettings
{
    /// <summary>Screen pixels per canvas pixel, in units of the cat size (a 1400 px cat is about 1.2 sizes long).</summary>
    public double CanvasToSize { get; set; } = 0.00085;
    public int WindowWidth { get; set; } = 1280;
    public int WindowHeight { get; set; } = 640;
    public int DefaultSize { get; set; } = 150;
    public int MinSize { get; set; } = 100;
    public int MaxSize { get; set; } = 235;
    public double DefaultSpeed { get; set; } = 0.8;
    public double MaxSpeed { get; set; } = 4;
    /// <summary>Speed limits of the gaits, in sizes per second.</summary>
    public double WalkBelow { get; set; } = 1.2;
    public double TrotBelow { get; set; } = 2.6;
    /// <summary>Half width of the speed band in which gait parameters blend.</summary>
    public double BandSizes { get; set; } = 0.25;
    /// <summary>Speed change of the walkers, sizes per second squared.</summary>
    public double AccelSizes { get; set; } = 3;
    public double EndPauseSec { get; set; } = 0.35;
    public double SlowMotion { get; set; } = 0.25;
    /// <summary>Time constant of the smoothing of gait parameters.</summary>
    public double GaitBlendSec { get; set; } = 0.12;

    // Standing and stopping
    public double GoAboveSizes { get; set; } = 0.06;
    public double StopBelowSizes { get; set; } = 0.03;
    /// <summary>Below this speed the landing points move to the rest positions (so he stops with tidy feet).</summary>
    public double StopFactorSizes { get; set; } = 0.35;
    public double SettleSwingSec { get; set; } = 0.3;
    public double SettleTolerancePx { get; set; } = 14;
    public double FootErrorDecay { get; set; } = 10;

    // Legs
    public double PawCurlFront { get; set; } = 0.5;
    public double PawCurlHind { get; set; } = 0.35;
    public double MaxReachShare { get; set; } = 0.995;
    /// <summary>Largest distance a planted foot may be from its rest position, as a share of the leg length.</summary>
    public double MaxHalfSpanShare { get; set; } = 0.62;

    // Body
    public double BobGain { get; set; } = 1.0;
    public double PitchGain { get; set; } = 0.9;
    public double FlightRiseSec { get; set; } = 0.05;
    public double HeadStabilise { get; set; } = 0.8;
    public double NeckShare { get; set; } = 0.35;
    public double BreathHz { get; set; } = 0.35;
    public double BreathPx { get; set; } = 3;
    public double BreathDeg { get; set; } = 0.5;

    // Tail
    public int TailBones { get; set; } = 9;
    public double TailSpring { get; set; } = 60;
    public double TailDamping { get; set; } = 5.5;
    public double TailCoupling { get; set; } = 0.55;
    public double TailSwayDeg { get; set; } = 4;
    public double TailGaitSwayDeg { get; set; } = 3;
    public double TailSwayHz { get; set; } = 0.55;
    public double TailAccelGain { get; set; } = 0.00004;
    public double TailRiseGain { get; set; } = 0.0006;
    public double TailBendLimitDeg { get; set; } = 22;

    // Ears and eyes
    public double EarTwitchMinSec { get; set; } = 3;
    public double EarTwitchMaxSec { get; set; } = 8;
    public double EarTwitchDeg { get; set; } = 16;
    public double BlinkMinSec { get; set; } = 2.6;
    public double BlinkMaxSec { get; set; } = 6.9;
    public double BlinkSec { get; set; } = 0.17;

    // Mesh
    public int GridPx { get; set; } = 24;
    public int MinAlpha { get; set; } = 8;
    public double FalloffPx { get; set; } = 50;
    public double BodyBlendPx { get; set; } = 190;

    public RigGaitTuning Walk { get; set; } = new()
    {
        StrideSizes = 0.5, Duty = 0.7, LegOffsets = new[] { 0.0, 0.25, 0.5, 0.75 },
        StepHeight = 55, FlightRise = 0, NodDeg = 1.5, NodCycles = 2, SpineFlexDeg = 0, SpineFlexPhase = 0,
    };

    public RigGaitTuning Trot { get; set; } = new()
    {
        StrideSizes = 0.85, Duty = 0.46, LegOffsets = new[] { 0.0, 0.5, 0.5, 0.0 },
        StepHeight = 75, FlightRise = 16, NodDeg = 2, NodCycles = 2, SpineFlexDeg = 1.5, SpineFlexPhase = 0,
    };

    public RigGaitTuning Gallop { get; set; } = new()
    {
        StrideSizes = 1.2, Duty = 0.3, LegOffsets = new[] { 0.5, 0.12, 0.62, 0.0 },
        StepHeight = 95, FlightRise = 55, NodDeg = 3, NodCycles = 1, SpineFlexDeg = 9, SpineFlexPhase = 0.1,
    };
}
