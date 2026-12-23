using System.Collections.Generic;

namespace Tobi;

/// <summary>
/// What makes him look alive while "nothing happens", and how he shows what he feels (Main.Alive.cs, Main.Temper.cs, Main.Habits.cs).
/// Angles are degrees, distances canvas pixels of the art unless a name says sizes.
/// </summary>
public sealed class AliveSettings
{
    public bool Enabled { get; set; } = true;
    public TemperSettings Temper { get; set; } = new();
    public EarSettings Ears { get; set; } = new();
    public PupilSettings Pupils { get; set; } = new();
    public TailTalkSettings Tail { get; set; } = new();
    public BodyTalkSettings Body { get; set; } = new();
    public TurnAroundSettings Turn { get; set; } = new();
    public ShakeSettings Shake { get; set; } = new();
    public PawSwatSettings Swat { get; set; } = new();
    public FlySettings Fly { get; set; } = new();
    public KneadSettings Knead { get; set; } = new();
    public NuzzleSettings Nuzzle { get; set; } = new();
    public TailChaseSettings TailChase { get; set; } = new();
    public SleepFaceSettings Sleep { get; set; } = new();
    public DreamSettings Dream { get; set; } = new();
    public GripSettings Grip { get; set; } = new();
}

/// <summary>Things that annoy him add up; at 1 he gets angry: anger mark, ears back, narrow eyes, lashing tail.</summary>
public sealed class TemperSettings
{
    /// <summary>How long it takes until one full portion of annoyance is forgotten.</summary>
    public double ForgetSec { get; set; } = 45;
    public RangeValue AngryMs { get; set; } = new(4500, 7500);
    /// <summary>Annoyance per event: petted although he has had enough, woken by being picked up, shaken about, carried too long.</summary>
    public double PettedAgain { get; set; } = 0.34;
    public double WokenByLifting { get; set; } = 1;
    public double Shaken { get; set; } = 0.5;
    public double CarriedTooLong { get; set; } = 1;
    /// <summary>Every swat at the cursor: teasing him long enough makes him angry.</summary>
    public double Teased { get; set; } = 0.22;
    public RangeValue CarryMs { get; set; } = new(9000, 15000);
    /// <summary>Being shaken: this many changes of direction, each faster than ShakePxPerMs, within ShakeMs.</summary>
    public int ShakeTurns { get; set; } = 4;
    public int ShakeMs { get; set; } = 1100;
    public double ShakePx { get; set; } = 40;
    /// <summary>Angry he opens his mouth for this long (with the complaint).</summary>
    public int HissMs { get; set; } = 750;
    public double EarsDeg { get; set; } = 42;
    public double LashHz { get; set; } = 0.95;
    public double LashDeg { get; set; } = 62;
    /// <summary>The anger mark: pops in, throbs, fades out; its size and place beside the forehead in sizes.</summary>
    public int MarkInMs { get; set; } = 190;
    public int MarkOutMs { get; set; } = 380;
    public int MarkThrobMs { get; set; } = 640;
    public double MarkThrob { get; set; } = 0.14;
    public double MarkSizes { get; set; } = 0.15;
    public double MarkAside { get; set; } = 0.215;
    public double MarkUp { get; set; } = 0.02;
}

/// <summary>Each ear turns by itself: a little now and then, toward a click or typing, back when he is angry or frightened.</summary>
public sealed class EarSettings
{
    public RangeValue SwivelMs { get; set; } = new(1400, 5600);
    public RangeValue SwivelDeg { get; set; } = new(5, 15);
    public double RestChance { get; set; } = 0.5;
    public int ListenMs { get; set; } = 900;
    public double ListenDeg { get; set; } = 17;
    public double SleepyDeg { get; set; } = 9;
    public double HeldDeg { get; set; } = 14;
    public double FrightDeg { get; set; } = 30;
    public double HuntDeg { get; set; } = -5;
}

/// <summary>0 = slits, 1 = as large as they get.</summary>
public sealed class PupilSettings
{
    public double Day { get; set; } = 0.16;
    public double Night { get; set; } = 0.5;
    /// <summary>Hours (local time) from which and until which it is dark.</summary>
    public int DarkFrom { get; set; } = 20;
    public int DarkUntil { get; set; } = 7;
    public double Petted { get; set; } = 0.5;
    public double Excited { get; set; } = 0.95;
    public double Breathe { get; set; } = 0.05;
}

public sealed class TailTalkSettings
{
    /// <summary>The tip taps by itself while he sits or lies.</summary>
    public RangeValue TapEveryMs { get; set; } = new(4500, 14000);
    public RangeValue TapMs { get; set; } = new(380, 560);
    public int TapMost { get; set; } = 4;
    public RangeValue TapDeg { get; set; } = new(16, 34);
    /// <summary>He is happy to see you: the tail goes up and quivers.</summary>
    public double QuiverHz { get; set; } = 8.5;
    public double QuiverDeg { get; set; } = 9;
    public double HappyUpDeg { get; set; } = 14;
    /// <summary>Frightened: how quickly the fur of the tail lies down again.</summary>
    public double PuffSec { get; set; } = 1.8;
}

public sealed class BodyTalkSettings
{
    /// <summary>He is never quite still: body, neck and head drift by this much.</summary>
    public double DriftPx { get; set; } = 5;
    public double DriftNeckDeg { get; set; } = 1.4;
    public double DriftHeadDeg { get; set; } = 1.1;
    /// <summary>He lifts a front paw and puts it down again (shifting his weight).</summary>
    public RangeValue PawEveryMs { get; set; } = new(9000, 26000);
    public RangeValue PawMs { get; set; } = new(360, 520);
    public double PawPx { get; set; } = 30;
    public double PawBothChance { get; set; } = 0.35;
    /// <summary>A sigh while he lies or sleeps.</summary>
    public RangeValue SighEveryMs { get; set; } = new(45000, 110000);
    public int SighMs { get; set; } = 2600;
    /// <summary>He lifts his nose and smells the air.</summary>
    public RangeValue SniffEveryMs { get; set; } = new(30000, 90000);
    public RangeValue SniffMs { get; set; } = new(1300, 2100);
    public double SniffUpDeg { get; set; } = 11;
    public double SniffHz { get; set; } = 4.6;
    public double SniffBobDeg { get; set; } = 1.5;
    /// <summary>Out of breath: seconds of galloping until he is, seconds until he is not any more.</summary>
    public double PuffedAfterSec { get; set; } = 3.5;
    public double RecoverSec { get; set; } = 9;
    /// <summary>The eyes jump a little from one point to the next, as real eyes do.</summary>
    public RangeValue EyeJumpMs { get; set; } = new(450, 2300);
    public double EyeJump { get; set; } = 0.24;
    /// <summary>He looks at something while he walks: how often he may, how likely, how long.</summary>
    public RangeValue StrollLookEveryMs { get; set; } = new(2200, 5200);
    public double StrollLookChance { get; set; } = 0.55;
    public RangeValue StrollLookMs { get; set; } = new(650, 1500);
    public double StrollViewerChance { get; set; } = 0.35;
}

/// <summary>The cursor stays behind him: first he looks over his shoulder, then he turns around where he sits.</summary>
public sealed class TurnAroundSettings
{
    public RangeValue AfterMs { get; set; } = new(1500, 3400);
    public double Chance { get; set; } = 0.7;
    /// <summary>He starts walking only when he has turned this far (0..1).</summary>
    public double WalkFrom { get; set; } = 0.72;
}

/// <summary>He shakes himself: the head whips from side to side, the ears flap after it, the body and the tail go along.</summary>
public sealed class ShakeSettings
{
    public RangeValue Ms { get; set; } = new(950, 1250);
    public double Hz { get; set; } = 5.6;
    public double HeadDeg { get; set; } = 21;
    public double HeadPx { get; set; } = 12;
    public double EarsOutDeg { get; set; } = 18;
    public double EarsDrag { get; set; } = 1.1;
    public double BodyPx { get; set; } = 9;
    public double TailDeg { get; set; } = 26;
    /// <summary>He grumbles while he does it (mostly), from the first swing on.</summary>
    public double SoundChance { get; set; } = 0.85;
    public int SoundAfterMs { get; set; } = 60;
    public double AfterCarryChance { get; set; } = 0.45;
    public double AfterWakeChance { get; set; } = 0.35;
    public double AfterAngerChance { get; set; } = 0.4;
    public double AfterScratchChance { get; set; } = 0.4;
}

/// <summary>The paw goes to where the cursor (or the fly) is, one to three quick slaps.</summary>
public sealed class PawSwatSettings
{
    public int FirstMs { get; set; } = 430;
    public int NextMs { get; set; } = 210;
    public double SecondChance { get; set; } = 0.45;
    public double ThirdChance { get; set; } = 0.35;
    public double ReachShare { get; set; } = 0.98;
    public double LeanPx { get; set; } = 26;
}

/// <summary>A fly buzzes around his head: he follows it with his eyes and slaps at it.</summary>
public sealed class FlySettings
{
    public bool Shown { get; set; } = true;
    public double AheadSizes { get; set; } = 0.42;
    public double UpSizes { get; set; } = 0.2;
    public double RoomX { get; set; } = 0.5;
    public double RoomY { get; set; } = 0.24;
    public double DotSizes { get; set; } = 0.02;
}

/// <summary>Making biscuits: the front paws press in turn, he purrs with half-closed eyes.</summary>
public sealed class KneadSettings
{
    public double Hz { get; set; } = 0.95;
    public double LiftPx { get; set; } = 50;
    public double PushPx { get; set; } = 24;
    public double SwayPx { get; set; } = 9;
    public double QuietDb { get; set; } = -6;
}

/// <summary>The cursor rests at his cheek: he rubs his head on it.</summary>
public sealed class NuzzleSettings
{
    public RangeValue RestMs { get; set; } = new(1100, 1900);
    public double Chance { get; set; } = 0.75;
    public RangeValue AgainMs { get; set; } = new(14000, 30000);
    /// <summary>Where the cursor has to be, seen from between his eyes, in sizes: ahead and below, and how far around that point.</summary>
    public double AheadSizes { get; set; } = 0.2;
    public double RoomX { get; set; } = 0.34;
    public double RoomY { get; set; } = 0.3;
    public double Hz { get; set; } = 0.8;
    public double TiltDeg { get; set; } = 13;
    public double PushPx { get; set; } = 26;
}

/// <summary>He discovers his tail and spins after it, then he is dizzy.</summary>
public sealed class TailChaseSettings
{
    public RangeValue NoticeMs { get; set; } = new(900, 1400);
    public RangeValue Turns { get; set; } = new(4, 7);
    public int TurnMs { get; set; } = 330;
    public RangeValue DizzyMs { get; set; } = new(1500, 2100);
}

/// <summary>Asleep his face is turned to you, tilted a little; lying down, his chin is on his paws.</summary>
public sealed class SleepFaceSettings
{
    public double ViewerChance { get; set; } = 0.5;
    public RangeValue TiltDeg { get; set; } = new(5, 13);
    public double PitchDeg { get; set; } = 48;
    /// <summary>He lies still for this long, then moves once, over ShiftMs.</summary>
    public RangeValue ShiftEveryMs { get; set; } = new(25000, 110000);
    public RangeValue ShiftMs { get; set; } = new(1500, 2800);
    /// <summary>Instead of a small move: the other way of sleeping; eyes a slit and the head up for a moment.</summary>
    public double SwapChance { get; set; } = 0.16;
    public double PeekChance { get; set; } = 0.2;
    public RangeValue PeekMs { get; set; } = new(2200, 3600);
    public double PeekUpDeg { get; set; } = 50;
    public double SighChance { get; set; } = 0.55;
}

/// <summary>Dreaming: the paws run a little, the tail twitches.</summary>
public sealed class DreamSettings
{
    public RangeValue EveryMs { get; set; } = new(16000, 48000);
    public RangeValue Ms { get; set; } = new(1300, 2800);
    public double Hz { get; set; } = 3.4;
    public double PawPx { get; set; } = 13;
}

/// <summary>Carried by a part of him: how much each grip annoys him (1 = angry at once), how he struggles.</summary>
public sealed class GripSettings
{
    public double Tail { get; set; } = 0.7;
    public double HindPaw { get; set; } = 0.5;
    public double FrontPaw { get; set; } = 0.25;
    public double Head { get; set; } = 0.45;
    /// <summary>His patience while he is held like that, as a share of alive.temper.carryMs.</summary>
    public double Patience { get; set; } = 0.4;
    public double StruggleHz { get; set; } = 2.6;
    public double StrugglePx { get; set; } = 30;
    /// <summary>How much of the way he turns his face back upright (0..1).</summary>
    public double HeadUpright { get; set; } = 0.35;
}
