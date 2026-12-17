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
    public WindowDecisionSettings WindowDecisions { get; set; } = new();
    public StepAsideSettings StepAside { get; set; } = new();
    public BoredomSettings Boredom { get; set; } = new();
    /// <summary>Every step of an activity lasts this many times its written duration (rolled per step, per run).</summary>
    public RangeValue FrameJitter { get; set; } = new(0.85, 1.15);
    public QuietSettings Quiet { get; set; } = new();
    public PanelSettings Panel { get; set; } = new();
    public BrainSettings Brain { get; set; } = new();
    public PetLimitSettings PetLimit { get; set; } = new();
    public GreetingSettings Greeting { get; set; } = new();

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
    /// <summary>What he does when he gets restless: changePose, groom, stretch, roll.</summary>
    public Dictionary<string, double> Weights { get; set; } = new()
    {
        ["changePose"] = 33, ["groom"] = 33, ["stretch"] = 17, ["roll"] = 17,
    };
    public RangeValue AfterTypingMs { get; set; } = new(2100, 2900);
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
    /// <summary>Every walk is this much faster or slower than the gait's own speed.</summary>
    public RangeValue SpeedMultiplier { get; set; } = new(0.88, 1.12);
    public Dictionary<string, double> GaitWeights { get; set; } = new()
    {
        ["walk"] = 34, ["sniff"] = 33, ["trot"] = 33,
    };
    public PauseSettings Pause { get; set; } = new();
    public RigStyleSettings RigStyle { get; set; } = new();
    public GaitSet Gaits { get; set; } = new();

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
    /// <summary>What he does when the cursor comes close: swat, watch, ignore.</summary>
    public Dictionary<string, double> Weights { get; set; } = new()
    {
        ["swat"] = 45, ["watch"] = 30, ["ignore"] = 25,
    };
    public RangeValue WatchMs { get; set; } = new(800, 2000);
    /// <summary>He decides again after the cursor left and came back, or after this long.</summary>
    public RangeValue RedecideMs { get; set; } = new(3000, 6000);
}

public sealed class PettingSettings
{
    public int HeartMs { get; set; } = 950;
    public RangeValue EyesClosedMs { get; set; } = new(520, 680);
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
}

public sealed class TypingSettings
{
    /// <summary>How long the typing pose lasts after a key press.</summary>
    public RangeValue DurationMs { get; set; } = new(750, 950);
    /// <summary>At the start, the paws tap the keys in turn; afterwards they rest on the keyboard.</summary>
    public RangeValue TapPhaseMs { get; set; } = new(280, 360);
    public int TapFrameMs { get; set; } = 105;
    /// <summary>Key presses are ignored for this long after petting.</summary>
    public RangeValue AfterPetMs { get; set; } = new(950, 1150);
    /// <summary>A new burst of typing starts after a pause this long. What he does for the burst: accompany, watch, ignore.</summary>
    public RangeValue PauseMs { get; set; } = new(3000, 6000);
    public Dictionary<string, double> Weights { get; set; } = new()
    {
        ["accompany"] = 70, ["watch"] = 20, ["ignore"] = 10,
    };
}

public sealed class PerchSettings
{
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
    public int DoNotDisturbMs { get; set; } = 3600000;
}

public sealed class PanelSettings
{
    public int RefreshMs { get; set; } = 120;
    public int RestNameMs { get; set; } = 4200;
    public int MessageMs { get; set; } = 8000;
    public int SignalCheckMs { get; set; } = 500;
    public int PortraitSize { get; set; } = 120;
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
    /// <summary>Event name -> change per need. Events: walk, sniff, trot, pounce, paw, roll, swat, jump, notice, pet, typing, greet.</summary>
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
    /// <summary>Mood -> factor name -> multiplier. Names: drift.NEED (rise speed), drain.NEED (fall speed), swat, jump, accompany, ignore, walkInterval.</summary>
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
    /// <summary>The user's own purr recording (null = Tobi's own voice).</summary>
    public string PurrPath { get; set; }
    /// <summary>Personality sliders, 0-1 (null = settings default).</summary>
    public double? Energetic { get; set; }
    public double? Brave { get; set; }
    public double? Clingy { get; set; }
    /// <summary>Mood of the day and the local date (yyyy-MM-dd) it was rolled on.</summary>
    public string Mood { get; set; }
    public string MoodDate { get; set; }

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
