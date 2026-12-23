using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Tobi;

/// <summary>Default settings: res://content/settings.json. Behavior numbers are ranges (see RangeValue).</summary>
public sealed class Settings
{
    public int Size { get; set; } = 150;
    public int[] SizeOptions { get; set; } = { 100, 125, 150, 190, 235 };
    public StartSettings Start { get; set; } = new();
    public BlinkSettings Blink { get; set; } = new();
    public IdleSettings Idle { get; set; } = new();
    public RestSettings Rest { get; set; } = new();
    public WalkSettings Walk { get; set; } = new();
    public PawPrintSettings PawPrints { get; set; } = new();
    public SleepSettings Sleep { get; set; } = new();
    public MouseSwatSettings MouseSwat { get; set; } = new();
    public PettingSettings Petting { get; set; } = new();
    public SoundSettings Sounds { get; set; } = new();
    public TypingSettings Typing { get; set; } = new();
    public PerchSettings Perch { get; set; } = new();
    public ClimbSettings Climb { get; set; } = new();
    public WindowDecisionSettings WindowDecisions { get; set; } = new();
    public StepAsideSettings StepAside { get; set; } = new();
    public BoredomSettings Boredom { get; set; } = new();
    /// <summary>Every step of an activity lasts this many times its written duration (rolled per step, per run).</summary>
    public RangeValue FrameJitter { get; set; } = new(0.85, 1.15);
    public QuietSettings Quiet { get; set; } = new();
    public PanelSettings Panel { get; set; } = new();
    public OptionSettings Options { get; set; } = new();
    public BrainSettings Brain { get; set; } = new();
    public PetLimitSettings PetLimit { get; set; } = new();
    public GreetingSettings Greeting { get; set; } = new();
    public LivelinessSettings Liveliness { get; set; } = new();
    public PoseSettings Poses { get; set; } = new();
    public TidySettings Tidy { get; set; } = new();
    /// <summary>Numbers of the rig prototype window (tobi.exe --rig-prototype).</summary>
    public RigProtoSettings RigProto { get; set; } = new();
    /// <summary>Tobi drawn by the side rig whenever he is side-on.</summary>
    public RigSettings Rig { get; set; } = new();
    /// <summary>Signs of life of the full rig, his temper and the habits only the rig can do.</summary>
    public AliveSettings Alive { get; set; } = new();

    public int ValidSize(int requested)
    {
        if (SizeOptions != null && Array.IndexOf(SizeOptions, requested) >= 0) return requested;
        if (SizeOptions != null && Array.IndexOf(SizeOptions, Size) >= 0) return Size;
        return 150;
    }

    public static Settings Load() => JsonFile.Read<Settings>("res://content/settings.json") ?? new Settings();
}

public sealed class StartSettings
{
    public int FromLeftPx { get; set; } = 28;
    public int FromBottomPx { get; set; } = 3;
}

public sealed class BoredomSettings
{
    /// <summary>How long a recent choice stays less likely.</summary>
    public RangeValue MemoryMs { get; set; } = new(60000, 120000);
    /// <summary>Weight multiplier right after a choice; it fades back to 1 over the memory window.</summary>
    public double Factor { get; set; } = 0.35;
}

public sealed class BlinkSettings
{
    public RangeValue IntervalMs { get; set; } = new(2600, 6900);
    public RangeValue DurationMs { get; set; } = new(150, 210);
}

public sealed class IdleSettings
{
    public RangeValue FirstMs { get; set; } = new(5600, 7600);
    public RangeValue IntervalMs { get; set; } = new(10500, 19500);
    public RangeValue RestChangeIntervalMs { get; set; } = new(9500, 18500);
    /// <summary>What he does when he gets restless: changePose, groom, scratch (behind the ear), stretch, roll.</summary>
    public Dictionary<string, double> Weights { get; set; } = new()
    {
        ["changePose"] = 30, ["groom"] = 26, ["scratch"] = 14, ["stretch"] = 15, ["roll"] = 15,
    };
    public RangeValue AfterTypingMs { get; set; } = new(4600, 6500);
    public RangeValue AfterSwatMs { get; set; } = new(1300, 1700);
    public RangeValue AfterPetMs { get; set; } = new(1300, 1700);
}

public sealed class RestSettings
{
    /// <summary>When the first transition frame ends, and how much later the second one ends.</summary>
    public RangeValue TransitionMs { get; set; } = new(175, 215);
    public RangeValue SettleMs { get; set; } = new(260, 340);
    public RangeValue FidgetCycleMs { get; set; } = new(5700, 6900);
    public RangeValue FidgetStartMs { get; set; } = new(4600, 5600);
    public RangeValue FidgetLengthMs { get; set; } = new(700, 1050);
    public RangeValue FirstBlinkMs { get; set; } = new(2500, 4400);
    /// <summary>Rest poses by index: 0 upright, 1 loaf, 2 one paw out, 3 curious look.</summary>
    public Dictionary<string, double> PoseWeights { get; set; } = new()
    {
        ["0"] = 25, ["1"] = 25, ["2"] = 25, ["3"] = 25,
    };
}

public sealed class WalkSettings
{
    public RangeValue IntervalMs { get; set; } = new(18000, 34000);
    public double EdgeMargin { get; set; } = 0.8;
    public double Ramp { get; set; } = 0.23;
    /// <summary>Tidy-up walks pick a cycle by their speed (sizes per second): below TrotFromSpeed the walk, below GallopFromSpeed the trot, above it the gallop.</summary>
    public double TrotFromSpeed { get; set; } = 1.0;
    public double GallopFromSpeed { get; set; } = 3.0;
    /// <summary>Zoomies gallop while the speed ramp is at least this far (0-1); while he speeds up or slows down at the ends of a leg he trots.</summary>
    public double GallopMinRatio { get; set; } = 0.75;
    /// <summary>Every walk is this much faster or slower than the gait's own speed.</summary>
    public RangeValue SpeedMultiplier { get; set; } = new(0.88, 1.12);
    public Dictionary<string, double> GaitWeights { get; set; } = new()
    {
        ["walk"] = 34, ["sniff"] = 33, ["trot"] = 33,
    };
    public PauseSettings Pause { get; set; } = new();
    public GaitSet Gaits { get; set; } = new();

    /// <summary>The drawn cycle for a walking speed in sizes per second.</summary>
    public string CycleForSpeed(double sizesPerSecond) =>
        sizesPerSecond >= GallopFromSpeed ? "gallop" : sizesPerSecond >= TrotFromSpeed ? "trot" : "walk";

    public GaitSettings ForGait(Gait gait) => gait switch
    {
        Gait.Sniff => Gaits.Sniff,
        Gait.Trot => Gaits.Trot,
        _ => Gaits.Walk,
    };
}

public sealed class PauseSettings
{
    /// <summary>Chance per walk of a pause on the way.</summary>
    public double Chance { get; set; } = 0.3;
    /// <summary>Where on the route the pause happens (0-1).</summary>
    public RangeValue AtRoute { get; set; } = new(0.3, 0.7);
    public RangeValue DurationMs { get; set; } = new(1000, 3000);
    /// <summary>Chance, at the end of a pause, to walk a new route the other way.</summary>
    public double TurnBackChance { get; set; } = 0.12;
}

/// <summary>Small differences rolled once per walk and handed to the rig.</summary>
public sealed class RigStyleSettings
{
    /// <summary>Radians added to every tail segment angle.</summary>
    public RangeValue TailLift { get; set; } = new(-0.12, 0.12);
    /// <summary>Multiplier of the tail's sideways swing.</summary>
    public RangeValue TailSwing { get; set; } = new(0.85, 1.15);
    /// <summary>Radians added to the head's nod.</summary>
    public RangeValue HeadTilt { get; set; } = new(-0.05, 0.05);
    /// <summary>Multiplier of the stride length (feet and cycle length together).</summary>
    public RangeValue StrideScale { get; set; } = new(0.94, 1.06);
}

public sealed class GaitSet
{
    public GaitSettings Walk { get; set; } = new() { Speed = new(0.66, 0.74), Length = new(3.1, 4.1), PrintMs = new(300, 380) };
    public GaitSettings Sniff { get; set; } = new() { Speed = new(0.45, 0.53), Length = new(1.9, 2.5), PrintMs = new(370, 470) };
    public GaitSettings Trot { get; set; } = new() { Speed = new(1.70, 2.06), Length = new(3.8, 5.1), PrintMs = new(150, 190) };
}

public sealed class GaitSettings
{
    /// <summary>How many multiples of the size it covers per second.</summary>
    public RangeValue Speed { get; set; } = new(0.66, 0.74);
    /// <summary>Route length, as a multiple of the size.</summary>
    public RangeValue Length { get; set; } = new(3.1, 4.1);
    public RangeValue PrintMs { get; set; } = new(300, 380);
}

public sealed class PawPrintSettings
{
    public int LifeMs { get; set; } = 1650;
    public int FadeMs { get; set; } = 500;
    public int Opacity { get; set; } = 150;
    public int MinSize { get; set; } = 11;
}

public sealed class SleepSettings
{
    /// <summary>Without any interaction for this long, he falls asleep by himself.</summary>
    public RangeValue IdleMs { get; set; } = new(78000, 92000);
}

public sealed class MouseSwatSettings
{
    public double Horizontal { get; set; } = 0.93;
    public double VerticalCenter { get; set; } = 0.56;
    public double Vertical { get; set; } = 0.55;
    /// <summary>Length of the swat animation (its frames are timed inside the code).</summary>
    public int DurationMs { get; set; } = 530;
    public RangeValue IntervalMs { get; set; } = new(1250, 1550);
    public RangeValue AfterPetMs { get; set; } = new(850, 1050);
    /// <summary>What he does when the cursor comes close: swat, watch, ignore. hunt is only offered when the cursor rests farther away (see poses.hunt).</summary>
    public Dictionary<string, double> Weights { get; set; } = new()
    {
        ["swat"] = 0, ["watch"] = 50, ["ignore"] = 35, ["hunt"] = 15,
    };
    public RangeValue WatchMs { get; set; } = new(800, 2000);
    /// <summary>He decides again after the cursor left and came back, or after this long.</summary>
    public RangeValue RedecideMs { get; set; } = new(3000, 6000);
}

public sealed class PettingSettings
{
    public int HeartMs { get; set; } = 950;
    public RangeValue EyesClosedMs { get; set; } = new(520, 680);
    /// <summary>Chance that a click on sleeping Tobi is a sleepy pet (he stays asleep and purrs quietly) instead of waking him.</summary>
    public double SleepyPetChance { get; set; } = 0.6;
    /// <summary>Size of the heart of a sleepy pet (1 = normal).</summary>
    public double SleepyHeartScale { get; set; } = 0.6;
}

public sealed class SoundSettings
{
    public RangeValue MeowCooldownMs { get; set; } = new(1300, 1700);
    public RangeValue PurrCooldownMs { get; set; } = new(2700, 3300);
    public double TrillChance { get; set; } = 1 / 3.0;
    /// <summary>Linear volume of the user's own purr recording.</summary>
    public double CustomVolume { get; set; } = 0.62;
    public int CustomMaxMs { get; set; } = 5600;
    /// <summary>Pitch and volume of Tobi's own sounds, rolled per play. The user's recording keeps pitch 1.</summary>
    public RangeValue Pitch { get; set; } = new(0.94, 1.06);
    public RangeValue VolumeDb { get; set; } = new(-2.5, 0);
    /// <summary>The purr loop while petted: starting level, rise per extra pet, ceiling (dB), fade-in time, how long it holds after the last pet, fade-out time, pitch per session.</summary>
    public double PurrStartDb { get; set; } = -14;
    public double PurrStepDb { get; set; } = 3;
    public double PurrMaxDb { get; set; } = -2;
    public int PurrFadeInMs { get; set; } = 450;
    public RangeValue PurrHoldMs { get; set; } = new(2200, 3200);
    public RangeValue PurrFadeOutMs { get; set; } = new(1300, 1900);
    public RangeValue PurrPitch { get; set; } = new(0.97, 1.03);
    /// <summary>Chance of a curious chirp when he notices a window, and of a greeting when a click wakes him.</summary>
    public double NoticeChirpChance { get; set; } = 0.35;
    public double WakeGreetingChance { get; set; } = 0.4;
    /// <summary>Level change (dB) of the purr of a sleepy pet.</summary>
    public double SleepyPurrDb { get; set; } = -8;
}

public sealed class TypingSettings
{
    /// <summary>How long he stays at the keyboard after your last key.</summary>
    public RangeValue DurationMs { get; set; } = new(2600, 4200);
    /// <summary>After typing along this long he has had enough; he stays away from the keyboard for AwayMs, then he decides again.</summary>
    public RangeValue SessionMs { get; set; } = new(120000, 360000);
    public RangeValue AwayMs { get; set; } = new(40000, 120000);
    /// <summary>How he sits at the keyboard (weights): front = facing you, low = crouched behind it, side = side-on with one paw, lie = lying,
    /// one paw. He changes it after PlaceMs, in a pause of at least PlacePauseMs.</summary>
    public Dictionary<string, double> Places { get; set; } = new() { ["front"] = 46, ["low"] = 20, ["side"] = 18, ["lie"] = 16 };
    public RangeValue PlaceMs { get; set; } = new(50000, 140000);
    public int PlacePauseMs { get; set; } = 900;
    /// <summary>Typing by himself: how long, from key to key, and a pause to think after some words.</summary>
    public RangeValue SoloMs { get; set; } = new(6000, 14000);
    public RangeValue SoloKeyMs { get; set; } = new(105, 260);
    public RangeValue SoloThinkMs { get; set; } = new(500, 1500);
    /// <summary>Key presses are ignored for this long after petting.</summary>
    public RangeValue AfterPetMs { get; set; } = new(950, 1150);
    /// <summary>A new burst of typing starts after a pause this long. What he does for the burst: accompany, watch, ignore.</summary>
    public RangeValue PauseMs { get; set; } = new(3000, 6000);
    public Dictionary<string, double> Weights { get; set; } = new()
    {
        ["accompany"] = 82, ["watch"] = 12, ["ignore"] = 6,
    };
}

public sealed class PerchSettings
{
    /// <summary>Let go in mid-air.</summary>
    public FallSettings Fall { get; set; } = new();
    /// <summary>A window must stay the active one for this long before Tobi notices it.</summary>
    public RangeValue FocusDelayMs { get; set; } = new(1500, 2600);
    public int MinHeightPx { get; set; } = 64;
    /// <summary>Minimum window width, as a multiple of the size.</summary>
    public double MinWidth { get; set; } = 2.0;
    /// <summary>The top edge must be at least this many sizes below the top of the work area.</summary>
    public double TopMargin { get; set; } = 1.12;
    /// <summary>If the window moves further than max(FollowGapMinPx, FollowGap * size), Tobi jumps to catch up.</summary>
    public int FollowGapMinPx { get; set; } = 24;
    public double FollowGap { get; set; } = 0.20;
    public RangeValue FlightBaseMs { get; set; } = new(240, 300);
    public RangeValue FlightMsPerPx { get; set; } = new(0.50, 0.60);
    public int FlightMinMs { get; set; } = 320;
    public int FlightMaxMs { get; set; } = 1650;
    public int FlightStepCapMs { get; set; } = 32;
    public double MinFlightPx { get; set; } = 2;
    /// <summary>Arc height: min(ArcSize * size, ArcDistance * distance).</summary>
    public RangeValue ArcSize { get; set; } = new(0.58, 0.70);
    public RangeValue ArcDistance { get; set; } = new(0.21, 0.27);
    /// <summary>The jump pose frame changes at these points of the flight (0-1).</summary>
    public double[] FrameAt { get; set; } = { 0.14, 0.43, 0.82 };
    /// <summary>Random behavior resumes this long after landing.</summary>
    public RangeValue AfterLandingMs { get; set; } = new(5000, 7000);
    /// <summary>Dropped within max(DropSnapMinPx, size * DropSnap) of a window's top edge: Tobi settles on it.</summary>
    public int DropSnapMinPx { get; set; } = 30;
    public double DropSnap { get; set; } = 1 / 3.0;
    /// <summary>Distance above the bottom of the work area when Tobi jumps down to the taskbar.</summary>
    public int GroundGapPx { get; set; } = 3;
}

/// <summary>What he does after he noticed an active window.</summary>
public sealed class WindowDecisionSettings
{
    /// <summary>How long the curious look lasts before he decides.</summary>
    public RangeValue NoticeMs { get; set; } = new(300, 1200);
    /// <summary>jump, walkUnder, lookStay, ignore</summary>
    public Dictionary<string, double> Weights { get; set; } = new()
    {
        ["jump"] = 35, ["walkUnder"] = 25, ["lookStay"] = 25, ["ignore"] = 15,
    };
    public RangeValue WiggleMs { get; set; } = new(400, 1500);
    public int WiggleStepMs { get; set; } = 110;
    public int JigglePx { get; set; } = 2;
    public double BackOutChance { get; set; } = 0.05;
    public RangeValue LookStayMs { get; set; } = new(1500, 3500);
    /// <summary>After a decision, the same window is left alone for this long (or until another window becomes active).</summary>
    public RangeValue ReconsiderMs { get; set; } = new(20000, 40000);
    /// <summary>After walking under the window: jump, stay</summary>
    public Dictionary<string, double> AfterWalkWeights { get; set; } = new()
    {
        ["jump"] = 55, ["stay"] = 45,
    };
}

/// <summary>He walks away when you click twice next to him.</summary>
public sealed class StepAsideSettings
{
    public int Clicks { get; set; } = 2;
    public int WindowMs { get; set; } = 4000;
    /// <summary>A click counts within this many sizes to the left or right of him.</summary>
    public double Horizontal { get; set; } = 0.6;
    /// <summary>A click counts up to this many sizes above his ground line.</summary>
    public double Vertical { get; set; } = 1.2;
    /// <summary>How far he walks away, in sizes.</summary>
    public RangeValue Distance { get; set; } = new(1.2, 2.0);
}

public sealed class QuietSettings
{
    public int CheckMs { get; set; } = 1000;
}

/// <summary>What the choices in the control panel do (Main.Options.cs).</summary>
public sealed class OptionSettings
{
    /// <summary>Calm, normal, lively: the pauses between the things he does by himself, times this.</summary>
    public double[] LivelyPause { get; set; } = { 2.0, 1.0, 0.55 };
    /// <summary>Seldom, normal, often: the pauses between walks, times this.</summary>
    public double[] WalkPause { get; set; } = { 2.5, 1.0, 0.5 };
    /// <summary>Jumping onto windows "often": the weight of the jump, times this.</summary>
    public double OftenJump { get; set; } = 2.5;
    /// <summary>The choices of Do not disturb, in minutes.</summary>
    public int[] DndMinutes { get; set; } = { 30, 60, 180 };
    /// <summary>Quiet hours at first (minutes of the day).</summary>
    public int QuietFrom { get; set; } = 1320;
    public int QuietTo { get; set; } = 480;
    /// <summary>Hold to pet: how long until the first pet, and the time between two.</summary>
    public int HoldMs { get; set; } = 320;
    public int HoldAgainMs { get; set; } = 900;
    /// <summary>The volume (0-100) at which his sounds are as recorded.</summary>
    public int VolumeNormal { get; set; } = 70;
}

public sealed class PanelSettings
{
    public int RefreshMs { get; set; } = 120;
    public int RestNameMs { get; set; } = 4200;
    public int MessageMs { get; set; } = 8000;
    public int SignalCheckMs { get; set; } = 500;
}

/// <summary>Tobi's inner world: needs, personality, mood of the day and daily rhythm (see Brain.cs).</summary>
public sealed class BrainSettings
{
    /// <summary>Need values (0-1) at the very first start.</summary>
    public Dictionary<string, double> Start { get; set; } = new()
    {
        ["energy"] = 0.6, ["curiosity"] = 0.5, ["play"] = 0.5, ["attention"] = 0.5,
    };
    /// <summary>Change per minute while awake, rolled once per app start. Negative = falls.</summary>
    public Dictionary<string, RangeValue> DriftAwakePerMin { get; set; } = new()
    {
        ["energy"] = new RangeValue(-0.006, -0.004),
        ["curiosity"] = new RangeValue(0.005, 0.008),
        ["play"] = new RangeValue(0.005, 0.008),
        ["attention"] = new RangeValue(0.008, 0.012),
    };
    /// <summary>Change per minute while asleep (also used for the time the app was closed).</summary>
    public Dictionary<string, RangeValue> DriftAsleepPerMin { get; set; } = new()
    {
        ["energy"] = new RangeValue(0.025, 0.035),
        ["curiosity"] = new RangeValue(0.001, 0.002),
        ["play"] = new RangeValue(0.001, 0.002),
        ["attention"] = new RangeValue(0.002, 0.003),
    };
    /// <summary>Event name -> change per need. Events: walk, sniff, trot, pounce, paw, roll, swat, jump, notice, pet, typing, greet, zoomies, startle, hunt.</summary>
    public Dictionary<string, Dictionary<string, double>> Events { get; set; } = new()
    {
        ["walk"] = new() { ["energy"] = -0.004 },
        ["sniff"] = new() { ["curiosity"] = -0.02, ["energy"] = -0.002 },
        ["trot"] = new() { ["energy"] = -0.010 },
        ["pounce"] = new() { ["energy"] = -0.010, ["play"] = -0.12 },
        ["paw"] = new() { ["energy"] = -0.005, ["play"] = -0.05 },
        ["roll"] = new() { ["energy"] = -0.006, ["play"] = -0.08 },
        ["swat"] = new() { ["play"] = -0.03 },
        ["jump"] = new() { ["curiosity"] = -0.10, ["energy"] = -0.03 },
        ["notice"] = new() { ["curiosity"] = -0.02 },
        ["pet"] = new() { ["attention"] = -0.05 },
        ["typing"] = new() { ["attention"] = -0.004 },
        ["greet"] = new() { ["attention"] = -0.3 },
        ["zoomies"] = new() { ["energy"] = -0.08, ["play"] = -0.25 },
        ["startle"] = new() { ["curiosity"] = -0.05 },
        ["hunt"] = new() { ["play"] = -0.15, ["energy"] = -0.03 },
    };
    /// <summary>Personality (0-1) used until the user moves a slider.</summary>
    public PersonalitySettings Personality { get; set; } = new();
    /// <summary>After a slider moved, prefs are saved this long later.</summary>
    public int PersonalitySaveMs { get; set; } = 600;
    public MoodSettings Mood { get; set; } = new();
    /// <summary>Daily rhythm: [hour, alertness] points, linearly interpolated over 24 hours (local time).</summary>
    public double[][] Rhythm { get; set; } =
    {
        new[] { 0.0, 0.45 }, new[] { 6.0, 0.55 }, new[] { 8.0, 1.1 }, new[] { 11.0, 1.0 }, new[] { 13.0, 0.75 },
        new[] { 15.0, 0.7 }, new[] { 17.0, 1.1 }, new[] { 20.0, 0.95 }, new[] { 23.0, 0.6 },
    };
    /// <summary>Every final multiplier the brain produces stays inside this range.</summary>
    public double MinFactor { get; set; } = 0.15;
    public double MaxFactor { get; set; } = 3;
    /// <summary>The automatic sleep threshold (sleep.idleMs after the brain) stays inside this range.</summary>
    public double SleepIdleMinMs { get; set; } = 30000;
    public double SleepIdleMaxMs { get; set; } = 240000;
    public int SaveEveryMs { get; set; } = 60000;
    /// <summary>At most this much time while the app was closed is applied to the needs at the next start.</summary>
    public double CatchUpMaxMs { get; set; } = 28800000;
    /// <summary>How many decisions the "Why did he do that?" window remembers, and how often it refreshes.</summary>
    public int LogSize { get; set; } = 40;
    public int WhyRefreshMs { get; set; } = 500;
}

public sealed class PersonalitySettings
{
    /// <summary>0 = lazy, 1 = energetic.</summary>
    public double Energetic { get; set; } = 0.5;
    /// <summary>0 = shy, 1 = brave.</summary>
    public double Brave { get; set; } = 0.5;
    /// <summary>0 = independent, 1 = clingy.</summary>
    public double Clingy { get; set; } = 0.5;
}

public sealed class MoodSettings
{
    /// <summary>Chance weights of the mood of the day (rolled once per local calendar day).</summary>
    public Dictionary<string, double> Weights { get; set; } = new()
    {
        ["playful"] = 18, ["sleepy"] = 14, ["curious"] = 18, ["cuddly"] = 16, ["independent"] = 12, ["calm"] = 22,
    };
    /// <summary>Mood -> factor name -> multiplier. Names: drift.NEED (rise speed), drain.NEED (fall speed), swat, jump, accompany, ignore, belly, walkInterval.</summary>
    public Dictionary<string, Dictionary<string, double>> Factors { get; set; } = new()
    {
        ["playful"] = new() { ["drift.play"] = 1.6, ["swat"] = 1.4 },
        ["sleepy"] = new() { ["drain.energy"] = 1.5, ["walkInterval"] = 1.3 },
        ["curious"] = new() { ["drift.curiosity"] = 1.6, ["jump"] = 1.3 },
        ["cuddly"] = new() { ["drift.attention"] = 1.6, ["accompany"] = 1.3 },
        ["independent"] = new() { ["drift.attention"] = 0.6, ["ignore"] = 1.4 },
        ["calm"] = new() { ["walkInterval"] = 1.15 },
    };
}

/// <summary>"Enough!" when he is petted too much.</summary>
public sealed class PetLimitSettings
{
    /// <summary>Pets are counted inside this sliding window.</summary>
    public RangeValue WindowMs { get; set; } = new(18000, 24000);
    /// <summary>Pets allowed inside the window; rolled once per session, then scaled by clingy and attention.</summary>
    public RangeValue Limit { get; set; } = new(6, 10);
    /// <summary>limit x (ClingyBase + ClingySpan * clingy) x (AttentionBase + AttentionSpan * attention)</summary>
    public double ClingyBase { get; set; } = 0.7;
    public double ClingySpan { get; set; } = 0.6;
    public double AttentionBase { get; set; } = 0.85;
    public double AttentionSpan { get; set; } = 0.3;
    /// <summary>How long pets are ignored afterwards.</summary>
    public RangeValue IgnoreMs { get; set; } = new(8000, 15000);
    /// <summary>Chance to walk away (only with Roam freely), and how long after the swat the walk starts.</summary>
    public double WalkAwayChance { get; set; } = 0.5;
    public int WalkAwayDelayMs { get; set; } = 600;
    /// <summary>The purr fades out this fast when he has had enough.</summary>
    public int PurrCutMs { get; set; } = 150;
}

/// <summary>Greeting after a break: he is happy when you come back.</summary>
public sealed class GreetingSettings
{
    /// <summary>The break (no input, or screen locked) must last at least this long.</summary>
    public RangeValue BreakMs { get; set; } = new(600000, 600000);
    /// <summary>At most one greeting per this long.</summary>
    public RangeValue CooldownMs { get; set; } = new(1200000, 1800000);
    public int CheckMs { get; set; } = 1000;
    public int StatusMs { get; set; } = 6000;
    /// <summary>A qualified break that could not be greeted yet (hidden, quiet time) is forgotten after this long.</summary>
    public int PendingMaxMs { get; set; } = 5400000;
}

/// <summary>Phase 5: breathing, squash, slow blink, sleep twitches and rare moments (see Main.Liveliness.cs).</summary>
public sealed class LivelinessSettings
{
    public BreathingSettings Breathing { get; set; } = new();
    public JumpFeelSettings Jump { get; set; } = new();
    public SlowBlinkSettings SlowBlink { get; set; } = new();
    public SleepTwitchSettings SleepTwitch { get; set; } = new();
    public RareSettings Rare { get; set; } = new();
    public RegionPadSettings Region { get; set; } = new();
}

public sealed class BreathingSettings
{
    /// <summary>Extra height of the sprite at the deepest breath, as a fraction (0.012 = 1.2%).</summary>
    public double AwakeAmplitude { get; set; } = 0.012;
    public RangeValue AwakePeriodMs { get; set; } = new(3200, 4200);
    public double SleepAmplitude { get; set; } = 0.018;
    public RangeValue SleepPeriodMs { get; set; } = new(4500, 5600);
    /// <summary>The breathing value is recomputed at most this often.</summary>
    public int StepMs { get; set; } = 50;
    /// <summary>Smallest scale change that causes a redraw.</summary>
    public double Quantum { get; set; } = 0.002;
}

public sealed class JumpFeelSettings
{
    public RangeValue CrouchMs { get; set; } = new(120, 200);
    public double CrouchScaleY { get; set; } = 0.93;
    /// <summary>The squash is reached after this share of the crouch time.</summary>
    public double CrouchRampShare { get; set; } = 0.7;
    public RangeValue LandMs { get; set; } = new(140, 220);
    public double LandScaleY { get; set; } = 0.9;
    public double LandScaleX { get; set; } = 1.06;
    /// <summary>Picked up by a drag: he stretches up to this height for pickUpMs, then settles.</summary>
    public double PickUpScaleY { get; set; } = 1.03;
    public int PickUpMs { get; set; } = 180;
}

public sealed class SlowBlinkSettings
{
    /// <summary>The cursor must rest this long near his head while he sits idle.</summary>
    public RangeValue StillMs { get; set; } = new(1500, 2500);
    /// <summary>After a pet, he may slow-blink this much later.</summary>
    public RangeValue AfterPetMs { get; set; } = new(2000, 6000);
    /// <summary>Base chance (the brain multiplies it by attention and clingy).</summary>
    public double Chance { get; set; } = 0.5;
    public RangeValue DurationMs { get; set; } = new(600, 900);
    /// <summary>At most one slow blink per this long.</summary>
    public RangeValue IntervalMs { get; set; } = new(20000, 40000);
    /// <summary>"Near his head" area, in sizes: half width, centre height above the feet, half height.</summary>
    public double NearHorizontal { get; set; } = 0.55;
    public double NearVerticalCenter { get; set; } = 0.6;
    public double NearVertical { get; set; } = 0.4;
    public double StillTolerancePx { get; set; } = 3;
}

public sealed class SleepTwitchSettings
{
    public RangeValue IntervalMs { get; set; } = new(6000, 15000);
    public RangeValue DurationMs { get; set; } = new(60, 100);
    public RangeValue ShakePx { get; set; } = new(1, 2);
    /// <summary>Chance of a horizontal shake; otherwise a short squash.</summary>
    public double ShakeChance { get; set; } = 0.5;
    public double SquashScaleY { get; set; } = 0.96;
    public double SquashScaleX { get; set; } = 1.02;
    public double DoubleChance { get; set; } = 0.3;
    public RangeValue GapMs { get; set; } = new(80, 160);
    public RangeValue DreamIntervalMs { get; set; } = new(40000, 90000);
    public RangeValue DreamMs { get; set; } = new(380, 420);
    public int DreamStepMs { get; set; } = 50;
}

/// <summary>Climbing up walls (Main.Climb.cs). Sizes are cat sizes; the movement itself is in rig.climb.</summary>
public sealed class ClimbSettings
{
    /// <summary>How far from the wall he jumps at it.</summary>
    public double StartSizes { get; set; } = 0.8;
    /// <summary>How high he climbs at the edge of the screen (middle of his body), and how much room stays above him.</summary>
    public RangeValue HeightSizes { get; set; } = new(1.7, 3.6);
    public double TopRoomSizes { get; set; } = 1.1;
    /// <summary>At a window he hangs this far below its top edge, his front paws over it.</summary>
    public double ReachSizes { get; set; } = 0.44;
    /// <summary>A window can be climbed when its side begins lower than this above the ground, and its top edge is higher than that; with room beside it.</summary>
    public double WindowLowSizes { get; set; } = 0.45;
    public double WindowLeastSizes { get; set; } = 1.6;
    public double RoomSizes { get; set; } = 1.65;
    public double FollowSizes { get; set; } = 0.4;
    public RangeValue HangMs { get; set; } = new(1200, 6000);
    public RangeValue MountPauseMs { get; set; } = new(250, 900);
    public double LookAfterMs { get; set; } = 800;
    public double HeadUpright { get; set; } = 0.88;
    public double HangMeowChance { get; set; } = 0.35;
    /// <summary>His claws slip this long before he falls, and he falls away from the wall this fast (sizes per second).</summary>
    public int SlipMs { get; set; } = 420;
    public double FallPush { get; set; } = 2.2;
    public RangeValue KickSizes { get; set; } = new(1.8, 2.6);
    public double UprightSec { get; set; } = 0.26;
    /// <summary>How fast he climbs: around 1.</summary>
    public RangeValue Pace { get; set; } = new(0.85, 1.15);
    /// <summary>He changes his mind before he is at the top, at this share of the height.</summary>
    public double BreakChance { get; set; } = 0.18;
    public RangeValue BreakShare { get; set; } = new(0.6, 0.95);
    /// <summary>Reckless: he runs at the wall from far away and goes up without a crouch (times 0.5 to 1.5 with energy and play).</summary>
    public double WildChance { get; set; } = 0.55;
    /// <summary>The least run-up.</summary>
    public double RunUpSizes { get; set; } = 3;
    public RangeValue WildPace { get; set; } = new(1.25, 1.75);
    public RangeValue WildHangMs { get; set; } = new(0, 260);
    public double WildBreakChance { get; set; } = 0.5;
    public RangeValue WildSlipMs { get; set; } = new(20, 220);
    public double RunAfterFallChance { get; set; } = 0.4;
    /// <summary>Up to this many more walls in a row.</summary>
    public int WildAgain { get; set; } = 2;
    /// <summary>After a leg of the zoomies he goes up the next wall instead.</summary>
    public double ZoomChance { get; set; } = 0.25;
    /// <summary>hang: for once he stays up there for a while.</summary>
    public Dictionary<string, double> WildEndings { get; set; } = new() { ["bounce"] = 42, ["fall"] = 32, ["slide"] = 12, ["hang"] = 14 };
    public Dictionary<string, double> WildWindowEndings { get; set; } = new() { ["mount"] = 56, ["bounce"] = 20, ["fall"] = 24 };
    public Dictionary<string, double> Endings { get; set; } = new() { ["slide"] = 50, ["bounce"] = 28, ["fall"] = 22 };
    public Dictionary<string, double> WindowEndings { get; set; } = new() { ["mount"] = 74, ["slide"] = 14, ["fall"] = 12 };
}

public sealed class RareSettings
{
    /// <summary>Awake, visible, roaming time between two rolls.</summary>
    public RangeValue IntervalMs { get; set; } = new(180000, 360000);
    /// <summary>zoomies, startle, jumpOff (only on a window), none.</summary>
    public Dictionary<string, double> Weights { get; set; } = new()
    {
        ["zoomies"] = 12, ["startle"] = 14, ["jumpOff"] = 14, ["none"] = 60,
    };
    public ZoomiesSettings Zoomies { get; set; } = new();
    public StartleSettings Startle { get; set; } = new();
    public JumpOffSettings JumpOff { get; set; } = new();
}

public sealed class ZoomiesSettings
{
    public RangeValue Legs { get; set; } = new(2, 3);
    /// <summary>Length of one leg as a share of the walk area width.</summary>
    public RangeValue LegShare { get; set; } = new(0.6, 0.9);
    public RangeValue SpeedMultiplier { get; set; } = new(1.5, 1.8);
    /// <summary>Paw print interval multiplier (below 1 = denser).</summary>
    public double PrintFactor { get; set; } = 0.5;
    /// <summary>How long he sits at the end before he grooms.</summary>
    public RangeValue SitMs { get; set; } = new(600, 1200);
}

public sealed class StartleSettings
{
    public RangeValue FreezeMs { get; set; } = new(200, 400);
    public RangeValue HopMs { get; set; } = new(260, 360);
    /// <summary>Hop height in sizes.</summary>
    public double HopHeight { get; set; } = 0.25;
    public RangeValue LookMs { get; set; } = new(1000, 2000);
    public double SoundChance { get; set; } = 0.5;
}

public sealed class JumpOffSettings
{
    public RangeValue LookDownMs { get; set; } = new(400, 900);
}

/// <summary>How much larger than the unscaled sprite the hit region is when the sprite is scaled or shaken.</summary>
public sealed class RegionPadSettings
{
    public double BreathScaleY { get; set; } = 1.03;
    public double SquashScaleX { get; set; } = 1.08;
    public double SquashScaleY { get; set; } = 1.03;
    public double ShakePx { get; set; } = 3;
}

/// <summary>Phase 4: new poses (see Main.Poses.cs). Durations in milliseconds, distances in multiples of the size.</summary>
public sealed class PoseSettings
{
    /// <summary>Front-facing sit to side-view sit (turnSide) and side-view sit to standing (standUp), played before a walk starts and backwards when it ends.</summary>
    public RangeValue TurnSideMs { get; set; } = new(380, 520);
    public RangeValue StandUpMs { get; set; } = new(520, 720);
    /// <summary>Turning around in place (right to left; mirrored for left to right).</summary>
    public RangeValue TurnAroundMs { get; set; } = new(450, 650);
    /// <summary>Ease in and out for pose sequences: how much longer the first and last frames are than the middle ones (0 = even).</summary>
    public double Ease { get; set; } = 1.2;
    /// <summary>Share of the mouse swat's duration for each frame of the swat arc (paw.png 6-11).</summary>
    public double[] SwatShares { get; set; } = { 0.12, 0.16, 0.1, 0.24, 0.18, 0.2 };
    /// <summary>Short pause between turning and rising, and after rising before the first step.</summary>
    public RangeValue SettleMs { get; set; } = new(90, 170);
    /// <summary>Phase 7 transitions: a short cross-fade when the drawn state changes and no transition frames exist.</summary>
    public RangeValue CrossFadeMs { get; set; } = new(120, 180);
    /// <summary>Length of each transition, by the name of its pose in tobi.json (wakeCurl, wakeBelly, wakeLoaf, sitToLoaf); "default" for any other.</summary>
    public Dictionary<string, RangeValue> TransitionMs { get; set; } = new()
    {
        ["wakeCurl"] = new(700, 1000), ["wakeBelly"] = new(700, 1000), ["wakeLoaf"] = new(700, 1000),
        ["sitToLoaf"] = new(500, 700), ["default"] = new(600, 900),
    };
    /// <summary>Activities drawn from the side: he turns and stands up first, and sits down again afterwards.</summary>
    public string[] SideActivities { get; set; } = { "stretch", "pounce" };
    public SleepyPoseSettings Sleepy { get; set; } = new();
    public BigStretchSettings BigStretch { get; set; } = new();
    public SleepStyleSettings Sleep { get; set; } = new();
    public LookSettings Look { get; set; } = new();
    public SitTwitchSettings Twitch { get; set; } = new();
    public HuntSettings Hunt { get; set; } = new();

    /// <summary>The length range of the transition that uses this pose.</summary>
    public RangeValue TransitionFor(string pose)
    {
        if (TransitionMs != null && pose != null && TransitionMs.TryGetValue(pose, out var own)) return own;
        if (TransitionMs != null && TransitionMs.TryGetValue("default", out var fallback)) return fallback;
        return new RangeValue(600, 900);
    }
}

public sealed class SleepyPoseSettings
{
    /// <summary>Chance that he yawns (sleepy sit frames 0-3) before lying down.</summary>
    public double FallAsleepYawnChance { get; set; } = 0.5;
    public RangeValue YawnMs { get; set; } = new(900, 1300);
    /// <summary>Chance that he is still sleepy after waking up (a blink or a yawn before the stretch), and the share of yawns among them.</summary>
    public double WakeSleepyChance { get; set; } = 0.6;
    public double WakeYawnShare { get; set; } = 0.5;
    public RangeValue BlinkMs { get; set; } = new(450, 700);
    /// <summary>Chance that a pet that wakes him is followed by the stretch before he is petted (otherwise he is petted at once).</summary>
    public double StretchAfterPetChance { get; set; } = 0.4;
}

public sealed class BigStretchSettings
{
    /// <summary>Chance that waking up plays the big stretch instead of the small one.</summary>
    public double WakeChance { get; set; } = 0.7;
    /// <summary>Frames 0-3 (reaching forward), the hold on frame 3, frames 4-5 (back to standing), frames 6-9 (back leg).</summary>
    public RangeValue ReachMs { get; set; } = new(900, 1300);
    public RangeValue HoldMs { get; set; } = new(500, 900);
    public RangeValue ReturnMs { get; set; } = new(300, 450);
    public RangeValue BackLegMs { get; set; } = new(700, 1000);
}

public sealed class SleepStyleSettings
{
    /// <summary>curl, belly, loaf, classic (the old sleeping pose). The brain shifts the weights (see Brain.cs).</summary>
    public Dictionary<string, double> Weights { get; set; } = new()
    {
        ["curl"] = 30, ["belly"] = 20, ["loaf"] = 30, ["classic"] = 20,
    };
    /// <summary>The new styles breathe with their own frames, so the procedural breathing is scaled by this.</summary>
    public double BreathAmplitudeFactor { get; set; } = 0.35;
    /// <summary>How long the twitch frame (ear or paw) stays visible.</summary>
    public RangeValue TwitchFrameMs { get; set; } = new(140, 220);
}

public sealed class LookSettings
{
    /// <summary>He follows the cursor with his head while it is within this distance of his head.</summary>
    public double Radius { get; set; } = 4;
    /// <summary>Height of his head above his feet.</summary>
    public double HeadHeight { get; set; } = 0.78;
    /// <summary>He keeps following for this long after the cursor last moved.</summary>
    public RangeValue MovedMs { get; set; } = new(3000, 6000);
    /// <summary>The head frame changes at most this often.</summary>
    public RangeValue ChangeMs { get; set; } = new(180, 260);
    /// <summary>Straight ahead when the cursor is closer than this sideways; far left or right beyond FarBand.</summary>
    public double CenterBand { get; set; } = 0.3;
    public double FarBand { get; set; } = 1.1;
    /// <summary>Looks up or down when the cursor is this far above or below his head and more vertical than horizontal.</summary>
    public double VerticalBand { get; set; } = 0.5;
    /// <summary>Hysteresis of all bands, so the head does not flicker at a border.</summary>
    public double Hysteresis { get; set; } = 0.08;
    /// <summary>Frame of look.png shown while tracking and the cursor is straight ahead or rests (2 = straight at the viewer).</summary>
    public int NeutralFrame { get; set; } = 2;
    /// <summary>Cursor movement smaller than this does not count as moving.</summary>
    public double StillPx { get; set; } = 3;
    /// <summary>Chance that a curious look (rest pose 3) uses the head tilt of look.png (frame 7).</summary>
    public double CuriousChance { get; set; } = 0.6;
}

public sealed class SitTwitchSettings
{
    /// <summary>Time between two twitches while he sits idle.</summary>
    public RangeValue IntervalMs { get; set; } = new(8000, 20000);
    public RangeValue EarFrameMs { get; set; } = new(120, 200);
    public RangeValue TailFrameMs { get; set; } = new(150, 250);
    /// <summary>earLeft, earRight, tail</summary>
    public Dictionary<string, double> Weights { get; set; } = new()
    {
        ["earLeft"] = 30, ["earRight"] = 30, ["tail"] = 40,
    };
}

public sealed class HuntSettings
{
    /// <summary>The cursor must rest this long (within StillPx) before he may decide to hunt it.</summary>
    public RangeValue RestMs { get; set; } = new(600, 1200);
    public double StillPx { get; set; } = 3;
    /// <summary>The cursor must be this far to the side (in sizes) ...</summary>
    public double MinDistance { get; set; } = 1.5;
    public double MaxDistance { get; set; } = 5;
    /// <summary>... and on his ground level: at most BelowFeet below and AboveFeet above his feet (in sizes).</summary>
    public double BelowFeet { get; set; } = 0.3;
    public double AboveFeet { get; set; } = 0.5;
    /// <summary>At most one hunt decision per this long.</summary>
    public RangeValue DecideGapMs { get; set; } = new(5000, 12000);
    /// <summary>He gives up when the cursor moves farther than this (in sizes) during the crouch and the wiggle.</summary>
    public double DriftSize { get; set; } = 0.4;
    public RangeValue CrouchMs { get; set; } = new(400, 600);
    public RangeValue WiggleMs { get; set; } = new(600, 1500);
    public RangeValue WiggleFrameMs { get; set; } = new(90, 130);
    public RangeValue ReadyMs { get; set; } = new(300, 500);
    /// <summary>The leap lasts LeapMs plus LeapMsPerSize for every size of distance; it ends this far (in sizes) short of the cursor.</summary>
    public RangeValue LeapMs { get; set; } = new(260, 340);
    public RangeValue LeapMsPerSize { get; set; } = new(30, 50);
    public double StopShort { get; set; } = 0.5;
    /// <summary>Height of the leap in sizes.</summary>
    public double LeapHeight { get; set; } = 0.4;
    /// <summary>The leap shows the coil frame until this share of its time, then the air frame until LeapLandShare, then the landing frame.</summary>
    public double LeapCoilShare { get; set; } = 0.12;
    public double LeapLandShare { get; set; } = 0.8;
    /// <summary>He stays on the landing frame this long before he sits down.</summary>
    public RangeValue LandHoldMs { get; set; } = new(120, 200);
    /// <summary>The Why window's Hunt button: target distance (in sizes) when the cursor is not a valid target.</summary>
    public double TestDistance { get; set; } = 2.5;
}

/// <summary>The user's changing data: user://prefs.json
/// (Windows: %APPDATA%\Tobi, macOS: ~/Library/Application Support/Tobi)</summary>
public sealed class UserPrefs
{
    const string FilePath = "user://prefs.json";

    public int? Size { get; set; }
    public SavedPosition Position { get; set; }
    public bool? Roam { get; set; }
    public bool? PawPrints { get; set; }
    public bool? Sounds { get; set; }
    public bool? Typing { get; set; }
    /// <summary>While typing with you he presses the same keys (off: any keys, and yours are not read).</summary>
    public bool? SameKeys { get; set; }
    /// <summary>The user's own purr recording (null = Tobi's own voice).</summary>
    public string PurrPath { get; set; }
    /// <summary>Personality sliders, 0-1 (null = settings default).</summary>
    public double? Energetic { get; set; }
    public double? Brave { get; set; }
    public double? Clingy { get; set; }
    /// <summary>Mood of the day and the local date (yyyy-MM-dd) it was rolled on.</summary>
    public string Mood { get; set; }
    public string MoodDate { get; set; }
    // The options of the control panel (Main.Options.cs says what they do). Null = never changed.
    public int? Lively { get; set; }
    public int? Walks { get; set; }
    public int? WindowJumps { get; set; }
    public bool? Climbs { get; set; }
    public bool? SoloTyping { get; set; }
    public bool? CursorGames { get; set; }
    public bool? Carry { get; set; }
    public bool? Stay { get; set; }
    public bool? PetByHolding { get; set; }
    public bool? QuietHours { get; set; }
    public int? QuietFrom { get; set; }
    public int? QuietTo { get; set; }
    public bool? OpenAtStart { get; set; }
    public bool? ShowWhy { get; set; }
    public int? MeowVolume { get; set; }
    public int? PurrVolume { get; set; }
    /// <summary>Order of the tidy-up: "kind" (default) or "name".</summary>
    public string TidySort { get; set; }

    public static UserPrefs Load() => JsonFile.Read<UserPrefs>(FilePath) ?? new UserPrefs();
    public void Save() => JsonFile.Write(FilePath, this);
}

/// <summary>Screen number and a 0-1 ratio within that screen's usable area.</summary>
public sealed class SavedPosition
{
    public int Screen { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
}

public static class JsonFile
{
    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Converters = { new RangeValueConverter() },
    };

    public static T Read<T>(string path) where T : class
    {
        if (!Godot.FileAccess.FileExists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(Godot.FileAccess.GetFileAsString(path), Options);
        }
        catch (Exception error)
        {
            GD.PushWarning($"{path} could not be read: {error.Message}");
            return null;
        }
    }

    public static void Write<T>(string path, T data)
    {
        try
        {
            using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Write);
            if (file == null)
            {
                GD.PushWarning($"{path} could not be written: {Godot.FileAccess.GetOpenError()}");
                return;
            }
            file.StoreString(JsonSerializer.Serialize(data, Options));
        }
        catch (Exception error)
        {
            GD.PushWarning($"{path} could not be written: {error.Message}");
        }
    }
}

/// <summary>Let go in mid-air he falls and lands on his feet.</summary>
public sealed class FallSettings
{
    /// <summary>How fast he gets faster, in sizes per second squared.</summary>
    public double GravitySizes { get; set; } = 22;
    /// <summary>How much of the speed of the hand he keeps, and the most (sizes per second).</summary>
    public double ThrowShare { get; set; } = 0.6;
    public double ThrowMost { get; set; } = 5;
    /// <summary>A shorter drop than this is just being set down.</summary>
    public double LeastSizes { get; set; } = 0.12;
    /// <summary>From higher than this it annoys him by that much.</summary>
    public double HighSizes { get; set; } = 4;
    public double HighAnnoys { get; set; } = 0.3;
}
