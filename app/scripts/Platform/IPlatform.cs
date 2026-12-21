using System;
using Godot;

namespace Tobi;

/// <summary>A top-level window of some application. Id is the native handle.</summary>
public readonly record struct OsWindow(long Id, bool IsOwn);

/// <summary>
/// Everything OS-specific lives behind this interface.
/// If a feature is missing on a system, Tobi keeps working without it (methods return null/false).
/// All rectangles and points use Godot screen coordinates (physical pixels, same space as
/// DisplayServer.MouseGetPosition and Window.Position).
/// </summary>
public interface IPlatform
{
    string Name { get; }

    /// <summary>Hides one of Tobi's windows from the taskbar and Alt-Tab, and keeps it from stealing focus when clicked.</summary>
    void PrepareWindow(Window window);

    /// <summary>Actual state of the left mouse button. Null if unknown.</summary>
    bool? IsLeftButtonDown();

    /// <summary>Called once per frame from the main thread. Lets polling implementations do their work.</summary>
    void Poll();

    /// <summary>The window currently in the foreground, or null if there is none or it cannot be read.
    /// IsOwn is true for any window of this process (Tobi, the panel, menus).</summary>
    OsWindow? ForegroundWindow();

    /// <summary>The visible frame of a window if Tobi may sit on top of it: visible, not minimized,
    /// not maximized, not cloaked, has a title bar or sizing border, not a tool window. Otherwise null.</summary>
    Rect2I? PerchFrame(long id);

    /// <summary>Raised on the main thread whenever a key is pressed or released anywhere.
    /// Only the fact that a key was used is reported; the key itself is never read.</summary>
    event Action KeyActivity;

    /// <summary>Starts or stops listening for key activity. Returns true if listening is now active.</summary>
    bool WatchKeyboard(bool on);

    /// <summary>Seconds since the last keyboard or mouse input anywhere on the system, or null if it cannot be read.</summary>
    double? SystemIdleSeconds();

    /// <summary>True while a full-screen app, game or presentation is in front, or the session is locked.</summary>
    bool IsQuietTime();

    /// <summary>Opens the desktop icons for tidying up (Phase 6). Returns null, with the reason in error, when unsupported or failed.</summary>
    IDesktopIcons OpenDesktopIcons(out string error);
}

public static class Platforms
{
    public static IPlatform Create() => OS.GetName() switch
    {
        "Windows" => new WindowsPlatform(),
        "macOS" => new MacPlatform(),
        _ => new NullPlatform(),
    };
}

public sealed class NullPlatform : IPlatform
{
    public string Name => OS.GetName();
    public void PrepareWindow(Window window) { }
    public bool? IsLeftButtonDown() => null;
    public void Poll() { }
    public OsWindow? ForegroundWindow() => null;
    public Rect2I? PerchFrame(long id) => null;
#pragma warning disable CS0067 // never raised on unknown platforms
    public event Action KeyActivity;
#pragma warning restore CS0067
    public bool WatchKeyboard(bool on) => false;
    public bool IsQuietTime() => false;
    public double? SystemIdleSeconds() => null;
    public IDesktopIcons OpenDesktopIcons(out string error)
    {
        error = "Tidying up is not available on this system yet.";
        return null;
    }
}
