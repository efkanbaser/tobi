using System;
using System.Runtime.InteropServices;
using Godot;

namespace Tobi;

/// <summary>
/// macOS: the Dock icon is hidden via LSUIElement in Info.plist (an export setting).
/// This file has not been tried on a Mac yet; testing is planned for Phase 9.
/// </summary>
public sealed class MacPlatform : IPlatform
{
    [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
    [return: MarshalAs(UnmanagedType.I1)]
    static extern bool CGEventSourceButtonState(int state, uint button);

    [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
    static extern double CGEventSourceSecondsSinceLastEventType(int state, int eventType);

    const int HidSystemState = 1, KeyDownEvent = 10;

    bool buttonUnreadable;
    bool watching;
    double lastKeyAge = double.MaxValue;

    public string Name => "macOS";

    public event Action<int, bool> KeyActivity;

    /// <summary>Not yet: which key it was needs the Input Monitoring permission (Phase 12).</summary>
    public bool ReadKeys { get; set; }

    public void PrepareWindow(Window window) { }

    public bool SetClickThrough(Window window, bool through) => false;

    public bool BringToTop(Window window) => false;

    public Image CaptureScreen(Rect2I area) => null;

    public bool? IsLeftButtonDown()
    {
        if (buttonUnreadable) return null;
        try
        {
            return CGEventSourceButtonState(0, 0); // combined session state, left button
        }
        catch (Exception)
        {
            buttonUnreadable = true;
            return null;
        }
    }

    public void Poll()
    {
        if (!watching) return;
        try
        {
            double age = CGEventSourceSecondsSinceLastEventType(HidSystemState, KeyDownEvent);
            // A smaller value than last time means a new key event happened in between.
            if (age < lastKeyAge) KeyActivity?.Invoke(-1, true);
            lastKeyAge = age;
        }
        catch (Exception)
        {
            watching = false;
        }
    }

    public bool WatchKeyboard(bool on)
    {
        if (!on)
        {
            watching = false;
            return false;
        }
        try
        {
            lastKeyAge = CGEventSourceSecondsSinceLastEventType(HidSystemState, KeyDownEvent);
            watching = true;
            return true;
        }
        catch (DllNotFoundException)
        {
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    public bool? StartsWithSystem => null; // Phase 12

    public bool SetStartsWithSystem(bool on) => false;

    public IDesktopIcons OpenDesktopIcons(out string error)
    {
        error = "Tidying up is not available on macOS yet.";
        return null;
    }

    public OsWindow? ForegroundWindow() => null; // Implemented and tested in Phase 9

    public Rect2I? PerchFrame(long id) => null; // Implemented and tested in Phase 9

    public bool IsQuietTime() => false; // Implemented and tested in Phase 9

    public double? SystemIdleSeconds() => null; // Implemented and tested in Phase 9
}
