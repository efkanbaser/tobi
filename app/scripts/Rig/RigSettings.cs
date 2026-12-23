using System.Collections.Generic;

namespace Tobi;

/// <summary>One point of the jump: how the body and the paws are held at this share of the flight.</summary>
public sealed class RigAirKey
{
    public double At { get; set; }
    public double PitchDeg { get; set; }
    public double FrontX { get; set; }
    public double FrontY { get; set; }
    public double HindX { get; set; }
    public double HindY { get; set; }
    /// <summary>How far the paws are folded back.</summary>
    public double FrontPawDeg { get; set; }
    public double HindPawDeg { get; set; }
    public double NeckDeg { get; set; }
}

/// <summary>The jump of the rig (settings.json: rig.jump).</summary>
public sealed class RigJumpSettings
{
    public RangeValue CrouchMs { get; set; } = new(200, 280);
    public double CrouchDrop { get; set; } = 110;
    /// <summary>Positive: the rump is up, the chest down.</summary>
    public double CrouchPitchDeg { get; set; } = 6;
    public double CrouchHeadDeg { get; set; } = -6;
    public RangeValue LandMs { get; set; } = new(280, 360);
    public double LandDrop { get; set; } = 90;
    /// <summary>Share of the landing in which the hind feet come down.</summary>
    public double LandTouchShare { get; set; } = 0.3;
    public RigAirKey[] Flight { get; set; } =
    {
        new() { At = 0.0, PitchDeg = -12, FrontX = 60, FrontY = -90, HindX = -70, HindY = 0, FrontPawDeg = 60, HindPawDeg = 40, NeckDeg = -2 },
        new() { At = 0.18, PitchDeg = -18, FrontX = 130, FrontY = -170, HindX = -170, HindY = -14, FrontPawDeg = 40, HindPawDeg = 70, NeckDeg = 4 },
        new() { At = 0.5, PitchDeg = -3, FrontX = 210, FrontY = -140, HindX = -190, HindY = -110, FrontPawDeg = 10, HindPawDeg = 80, NeckDeg = 6 },
        new() { At = 0.82, PitchDeg = 13, FrontX = 130, FrontY = -20, HindX = -30, HindY = -170, FrontPawDeg = -6, HindPawDeg = 60, NeckDeg = 0 },
        new() { At = 1.0, PitchDeg = 10, FrontX = 60, FrontY = 0, HindX = 40, HindY = -100, FrontPawDeg = 0, HindPawDeg = 20, NeckDeg = -2 },
    };
}

/// <summary>One end of the slap: the body and where the near front toe is, relative to its rest place.</summary>
public sealed class RigPawKey
{
    public double Drop { get; set; }
    public double PitchDeg { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double PawDeg { get; set; }
}

public sealed class RigSlapSettings
{
    public RigPawKey Raise { get; set; } = new() { Drop = 26, PitchDeg = -7, X = 250, Y = -470, PawDeg = -74 };
    public RigPawKey Hit { get; set; } = new() { Drop = 95, PitchDeg = 8, X = 190, Y = 0, PawDeg = -4 };
    /// <summary>Share of the windup in which the paw goes up (then it waits).</summary>
    public double RaiseShare { get; set; } = 0.7;
    /// <summary>Share of the swat in which the paw comes down (then it stays on the icon).</summary>
    public double SlamShare { get; set; } = 0.55;
    public double BlendSec { get; set; } = 0.012;
}

/// <summary>The head down to an icon.</summary>
public sealed class RigBiteSettings
{
    public double Drop { get; set; } = 115;
    public double PitchDeg { get; set; } = 14;
    public double NeckDeg { get; set; } = 40;
    public double HeadDeg { get; set; } = 8;
    /// <summary>How far below the mouth a carried icon hangs, in sizes.</summary>
    public double HoldDrop { get; set; } = 0.07;
}

/// <summary>Scratching behind the ear with the hind paw (settings.json: rig.scratch; the posture is rig.postures "scratch").</summary>
public sealed class RigScratchSettings
{
    /// <summary>Strokes per second.</summary>
    public double Hz { get; set; } = 5.4;
    /// <summary>Half a stroke: how far the paw goes (canvas pixels) and how the paw and the toes turn with it.</summary>
    public double StrokeX { get; set; } = 15;
    public double StrokeY { get; set; } = 21;
    public double PawDeg { get; set; } = 12;
    public double ToeDeg { get; set; } = 20;
    /// <summary>How much the head and the body shake along.</summary>
    public double HeadDeg { get; set; } = 1.6;
    public double BodyPx { get; set; } = 3;
    /// <summary>He leans his head into the paw.</summary>
    public double TiltDeg { get; set; } = 16;
    /// <summary>How quickly the scratching starts and stops.</summary>
    public double EaseSec { get; set; } = 0.07;
}

/// <summary>The head turned toward the viewer (settings.json: rig.head).</summary>
public sealed class RigHeadSettings
{
    /// <summary>False: he is only seen from the side.</summary>
    public bool Enabled { get; set; } = true;

    // How it is drawn. The turn goes from 0 (side) over 0.5 (three-quarter) and 1 (at you) to 1.5 (over the shoulder).
    public double QuarterFrom { get; set; } = 0.26;
    public double FrontFrom { get; set; } = 0.74;
    public double BackFrom { get; set; } = 1.26;
    /// <summary>Over how much of the turn one drawing takes over from the other.</summary>
    public double HandWidth { get; set; } = 0.16;
    /// <summary>How far a drawing slides against the turn, in canvas pixels per unit.</summary>
    public double ParallaxPx { get; set; } = 90;
    /// <summary>Time constant of the turn (it takes about four times as long).</summary>
    public double TurnSec { get; set; } = 0.06;
    public double GazeSec { get; set; } = 0.07;
    public double TiltSec { get; set; } = 0.18;
    /// <summary>From open to closed eyes.</summary>
    public double LidSec { get; set; } = 0.07;
    public double MouthSec { get; set; } = 0.06;
    /// <summary>How far the pupils move, in canvas pixels.</summary>
    public double PupilX { get; set; } = 5.5;
    public double PupilY { get; set; } = 4;
    /// <summary>The three-quarter head nods with this share of the side head; the rest is a shift of NodPx per radian.</summary>
    public double QuarterNod { get; set; } = 0.4;
    public double NodPx { get; set; } = 70;
    public double YawnEarDeg { get; set; } = 14;
    /// <summary>A turned head that looks up rises at most this far (canvas pixels).</summary>
    public double LiftMostPx { get; set; } = 20;
    /// <summary>Looking back over his shoulder the head sits this much further back and lower (canvas pixels).</summary>
    public double BackX { get; set; } = -55;
    public double BackY { get; set; } = 10;
    /// <summary>How far the front view and the look over the shoulder come toward each other where one takes over (canvas pixels).</summary>
    public double BackMeetPx { get; set; } = 6;
    /// <summary>How much less the neck goes along when a turned head looks up or down (0..1).</summary>
    public double NeckStays { get; set; } = 0.85;
    /// <summary>Width of the pupils compared with the drawing: narrow and wide open; and how quickly they change.</summary>
    public double PupilNarrow { get; set; } = 0.6;
    public double PupilWide { get; set; } = 2.1;
    public double PupilSec { get; set; } = 0.22;
    public double EarSec { get; set; } = 0.07;
    /// <summary>How much shorter an ear looks that is laid back by a radian.</summary>
    public double EarShorter { get; set; } = 0.35;

    // When he turns it. Weights and times while he sits, lies or stands around.
    public Dictionary<string, double> Glances { get; set; } = new() { ["viewer"] = 5, ["quarter"] = 4, ["ahead"] = 3, ["back"] = 1 };
    public RangeValue GlanceMs { get; set; } = new(1800, 6500);
    /// <summary>Chance that he tilts his head when he looks at you, and how far.</summary>
    public double TiltChance { get; set; } = 0.18;
    public RangeValue TiltDeg { get; set; } = new(7, 13);
    /// <summary>The cursor ahead of him by less than this (in sizes): three-quarter; less than FrontSizes: at you; behind him: over the shoulder.</summary>
    public double QuarterSizes { get; set; } = 1.7;
    public double FrontSizes { get; set; } = 0.55;
    public double BackSizes { get; set; } = 0.7;
    /// <summary>The cursor has to go this much further before he turns again.</summary>
    public double HysteresisSizes { get; set; } = 0.15;
    /// <summary>He watches the cursor within this distance (in sizes), and this long after it moved.</summary>
    public double WatchSizes { get; set; } = 3.2;
    public RangeValue WatchMs { get; set; } = new(2500, 5000);
    /// <summary>The time between two changes of direction.</summary>
    public RangeValue ChangeMs { get; set; } = new(160, 380);
    /// <summary>The mouth opens and closes this often while he meows.</summary>
    public double MeowHz { get; set; } = 2.2;
}

/// <summary>Tobi drawn by the side rig (settings.json: rig). The gait numbers are those of rigProto.</summary>
public sealed class RigSettings
{
    /// <summary>False: the sprites and drawn cycles as before.</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>Screen pixels per canvas pixel of the art, in units of the cat size.</summary>
    public double CanvasToSize { get; set; } = 0.00111;
    /// <summary>Where the rig stands relative to the ground point, forward, in sizes (lines it up with the standing sprite).</summary>
    public double OffsetForward { get; set; } = -0.185;
    /// <summary>Height of the feet line above the ground point in 160-unit space (the sprites use 4).</summary>
    public double GroundLift { get; set; } = 4;
    /// <summary>Shadow width in 160-unit space.</summary>
    public double ShadowWidth { get; set; } = 170;
    /// <summary>Cross-fade between a sprite and the rig.</summary>
    public int HandoffMs { get; set; } = 150;
    /// <summary>Standing still this long after a walk, so the paws settle, before he sits down.</summary>
    public int SettleMs { get; set; } = 450;
    /// <summary>Turning around, past the front view: how long it takes and how much he crouches.</summary>
    public int FlipMs { get; set; } = 640;
    /// <summary>The same when he is in a hurry (zoomies, a startle).</summary>
    public int FlipFastMs { get; set; } = 400;
    /// <summary>The same with drawings, standing or sitting (five of them): normal, and when he is in a hurry.</summary>
    public int FlipDrawnMs { get; set; } = 400;
    public int FlipDrawnFastMs { get; set; } = 260;
    /// <summary>He hangs from whatever he is held by.</summary>
    public RigHangSettings Hang { get; set; } = new();
    public RigClimbSettings Climb { get; set; } = new();
    public double FlipDrop { get; set; } = 22;
    /// <summary>Seen from the front: the width of the body and of a leg compared with the side view, how far the legs are apart
    /// (half, canvas pixels), how much larger the head is because it is nearer, and how high the paws step.</summary>
    public double FrontBody { get; set; } = 0.3;
    public double FrontLeg { get; set; } = 0.64;
    public double FrontHead { get; set; } = 0.85;
    public double FrontApart { get; set; } = 62;
    public double FrontNearer { get; set; } = 0.05;
    public double TurnStepPx { get; set; } = 46;
    /// <summary>Redraw rate while he only stands and breathes.</summary>
    public int BreathFps { get; set; } = 30;
    /// <summary>Longest time step of the animation.</summary>
    public int MaxStepMs { get; set; } = 48;
    /// <summary>The click region is rebuilt when the cat leaves it, or has become this many pixels (twice) smaller.</summary>
    public double HullEpsilonPx { get; set; } = 4;
    /// <summary>True: his window is a click-through strip across all screens in which he moves (smooth). False: a small window that moves along.</summary>
    public bool StageWindow { get; set; } = true;
    /// <summary>Pause of the main loop while nothing moves, in microseconds.</summary>
    public int IdleSleepUsec { get; set; } = 28000;
    /// <summary>The same while only ears, eyes or the tail move, and while he sleeps; pictures per second of his breathing asleep.</summary>
    public int OnTheSpotSleepUsec { get; set; } = 11000;
    public int CalmSleepUsec { get; set; } = 22000;
    public int AsleepSleepUsec { get; set; } = 40000;
    public int AsleepFps { get; set; } = 12;
    public double WindowWidthSizes { get; set; } = 2.5;
    /// <summary>Extra window height below the ground point, in sizes.</summary>
    public double BottomMarginSizes { get; set; } = 0.6;
    /// <summary>Room above the ground line: held by the tail he is taller than standing.</summary>
    public double TopMarginSizes { get; set; } = 1.9;
    public double PoseBlendSec { get; set; } = 0.05;
    public double AirBlendSec { get; set; } = 0.025;
    public double SniffNeckDeg { get; set; } = 26;
    public double SniffHeadDeg { get; set; } = 6;
    public double SniffDrop { get; set; } = 15;
    public double SniffPitchDeg { get; set; } = 4;
    /// <summary>Head tilt while he looks at an icon.</summary>
    public double LookNeckDeg { get; set; } = 12;
    /// <summary>Prints of the far paws are this many pixels higher.</summary>
    public int FarPrintLiftPx { get; set; } = 4;
    public Dictionary<string, RigPosture> Postures { get; set; } = new();
    /// <summary>How long he takes to get into a posture, by its name, or "from>to"; "default" for the others.</summary>
    public Dictionary<string, RangeValue> PostureMs { get; set; } = new() { ["default"] = new(650, 850) };
    /// <summary>How far the head follows the cursor, in degrees.</summary>
    public double LookUpDeg { get; set; } = 34;
    public double LookDownDeg { get; set; } = 30;
    /// <summary>A tail laid around him goes behind him first; from here to here (in tail bones) it comes in front of him.</summary>
    public double TailFrontFrom { get; set; } = 2.2;
    public double TailFrontTo { get; set; } = 3.6;
    /// <summary>How deep he goes for a soft landing, for a full squash (100%), in canvas pixels.</summary>
    public double SquashPx { get; set; } = 700;
    public RigHeadSettings Head { get; set; } = new();
    public RigScratchSettings Scratch { get; set; } = new();
    public RigTypeSettings Type { get; set; } = new();
    public RigFrontSettings Front { get; set; } = new();
    public RigJumpSettings Jump { get; set; } = new();
    public RigSlapSettings Slap { get; set; } = new();
    public RigBiteSettings Bite { get; set; } = new();
}
