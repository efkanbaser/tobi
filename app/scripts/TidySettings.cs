using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// Phase 6 "Let Tobi tidy up" (settings.json "tidy"). Speeds are sizes per second (one size = Tobi's height on screen),
/// durations are milliseconds. Ranges are rolled with Dice every time they are used.
/// </summary>
public sealed class TidySettings
{
    /// <summary>Base weights of the two ways to move an icon: carry in the mouth, or a paw swat.</summary>
    public Dictionary<string, double> Methods { get; set; } = new() { ["carry"] = 67, ["swat"] = 33 };
    /// <summary>Speed while carrying an icon, in sizes per second.</summary>
    public RangeValue CarrySpeed { get; set; } = new(1.2, 1.6);
    /// <summary>Speed on the way to an icon, in sizes per second.</summary>
    public RangeValue WalkSpeed { get; set; } = new(1.8, 2.4);
    /// <summary>The step he takes sideways at the end, in sizes.</summary>
    public double AsideSizes { get; set; } = 0.5;
    /// <summary>Chance that he stops to look at an icon before he bites it.</summary>
    public double HesitateChance { get; set; } = 0.3;
    public RangeValue HesitateMs { get; set; } = new(300, 800);
    /// <summary>The bend down part of the bite.</summary>
    public RangeValue BendMs { get; set; } = new(260, 320);
    /// <summary>Bend and bite together.</summary>
    public RangeValue BiteMs { get; set; } = new(700, 800);
    public RangeValue LiftMs { get; set; } = new(480, 580);
    public RangeValue SetDownMs { get; set; } = new(480, 580);
    public RangeValue ReleaseMs { get; set; } = new(560, 680);
    public RangeValue WaitMs { get; set; } = new(350, 500);
    /// <summary>How long a placed icon's picture and patch stay after the real move, while Explorer repaints.</summary>
    public RangeValue PlaceHoldMs { get; set; } = new(650, 850);
    /// <summary>The patch covers the old spot this long after the picture of the lifted icon appeared over it.</summary>
    public int PatchDelayMs { get; set; } = 60;
    /// <summary>Wait before measuring the icon image offset (the panel must be hidden first).</summary>
    public int CalibrateDelayMs { get; set; } = 150;
    /// <summary>How many icons are screenshotted to measure the offset.</summary>
    public int CalibrateIcons { get; set; } = 8;
    /// <summary>Largest mean colour difference (0-255) that still counts as the icon found.</summary>
    public double CalibrateMaxError { get; set; } = 28;
    public RangeValue WindupMs { get; set; } = new(220, 320);
    public RangeValue SwatMs { get; set; } = new(150, 210);
    /// <summary>Flight of a swatted icon; the duration grows with the distance it travels.</summary>
    public RangeValue FlyMs { get; set; } = new(360, 1350);
    /// <summary>Arc height of a swatted icon: min(ArcShare x distance, ArcMaxSizes x size).</summary>
    public double ArcShare { get; set; } = 0.16;
    public double ArcMaxSizes { get; set; } = 0.88;
    /// <summary>Bounce height after a swatted icon lands, in sizes (9 px at 150 px).</summary>
    public double BounceSizes { get; set; } = 0.06;
    public RangeValue BounceMs { get; set; } = new(140, 170);
    /// <summary>Tobi looks at the icon he has just moved.</summary>
    public RangeValue WatchMs { get; set; } = new(350, 500);
    /// <summary>Mouth points as [forward, up] in sizes, measured from his feet (forward = the way he faces).</summary>
    public double[] WalkMouth { get; set; } = { 0.42, 0.52 };
    public double[] BiteMouth { get; set; } = { 0.5, 0.18 };
    public double[] PawPoint { get; set; } = { 0.45, 0.28 };
    /// <summary>How far below the mouth a carried icon hangs, in sizes.</summary>
    public double HoldDrop { get; set; } = 0.1;
    /// <summary>An icon moved by you more than this many pixels before he bites it is left alone.</summary>
    public int MoveTolerancePx { get; set; } = 3;
    /// <summary>How often the screen size is checked during a tidy, in ms.</summary>
    public int StateCheckMs { get; set; } = 1000;
    /// <summary>How often the tray tooltip shows the progress, in ms.</summary>
    public int TipMs { get; set; } = 500;
    /// <summary>The shortest walk, in ms.</summary>
    public int MinWalkMs { get; set; } = 120;
    /// <summary>The layout designer window, in logical pixels at 100% scaling.</summary>
    public int DesignerWidth { get; set; } = 980;
    public int DesignerHeight { get; set; } = 700;
    /// <summary>Whether "Snap to grid" is on when the designer opens.</summary>
    public bool DesignerSnap { get; set; } = true;
    /// <summary>How often the designer re-reads the real icon positions, in ms.</summary>
    public int DesignerLiveMs { get; set; } = 2000;
    /// <summary>How far the mouse must move before a press becomes a drag, in pixels.</summary>
    public int DesignerDragPx { get; set; } = 3;
    /// <summary>How many moves the designer can undo.</summary>
    public int DesignerUndoSteps { get; set; } = 100;
    /// <summary>Positions this close (pixels) to the desktop count as the same spot.</summary>
    public int DesignerSamePx { get; set; } = 2;
}
