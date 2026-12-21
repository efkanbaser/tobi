using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>One icon on the desktop. Position is the top-left corner of the icon's image in Godot screen coordinates.</summary>
public sealed class DesktopIcon
{
    /// <summary>Stable identity (the shell parsing name), unique on the desktop.</summary>
    public string Id { get; init; } = "";
    /// <summary>Display name as Explorer shows it.</summary>
    public string Name { get; init; } = "";
    /// <summary>File extension in lower case (".lnk", ".pdf"), "folder" for folders, or "special" for This PC, Recycle Bin and other shell items.</summary>
    public string Kind { get; init; } = "";
    /// <summary>True for This PC.</summary>
    public bool IsThisPc { get; init; }
    /// <summary>True for the Recycle Bin.</summary>
    public bool IsRecycleBin { get; init; }
    public Vector2I Position { get; set; }
}

/// <summary>
/// Reading and moving desktop icons (Phase 6, "Tobi tidies up"). Only icon POSITIONS change: files are never touched.
/// All points and rectangles use Godot screen coordinates (physical pixels, same space as DisplayServer.MouseGetPosition).
/// An instance is a snapshot of the desktop when it was opened; dispose it when done. Methods may throw
/// InvalidOperationException with a user-readable English message when Windows refuses something.
/// </summary>
public interface IDesktopIcons : IDisposable
{
    /// <summary>All icons, in a fixed order; indexes below refer to this list.</summary>
    IReadOnlyList<DesktopIcon> Icons { get; }
    /// <summary>Icon image size in pixels (e.g. 48 at 100% scaling, 72 at 150%).</summary>
    int IconSize { get; }
    /// <summary>Distance between grid cells (horizontal, vertical) in pixels, as Explorer spaces icons.</summary>
    Vector2I Pitch { get; }
    /// <summary>The usable area of the screen that shows the desktop icons (the primary screen's work area).</summary>
    Rect2I IconArea { get; }
    /// <summary>Reads the current position of one icon from Explorer.</summary>
    Vector2I PositionOf(int index);
    /// <summary>Moves one icon.</summary>
    void MoveOne(int index, Vector2I position);
    /// <summary>Moves all icons at once; positions has one entry per icon in Icons order.</summary>
    void MoveAll(Vector2I[] positions);
    /// <summary>Explorer's "auto arrange" (bit 1) and "align to grid" (bit 4) flags.</summary>
    uint LayoutFlags { get; }
    /// <summary>Sets the auto-arrange / align-to-grid bits (only bits 1 and 4 are used).</summary>
    void SetLayoutFlags(uint flags);
    /// <summary>The icon's real image as Explorer shows it, size x size RGBA8 (cached thumbnails or shell icon; never downloads cloud files). Null if unavailable.</summary>
    Image IconImage(int index, int size);
    /// <summary>The desktop background (wallpaper, or the background colour) for a screen rectangle, as it looks without icons. RGBA8, the rectangle's size. Null if unavailable.</summary>
    Image Backdrop(Rect2I screenRect);
    /// <summary>The pixels on the screen right now (what the user sees, all windows included), RGBA8, the rectangle's size.
    /// Used to find exactly where Explorer draws an icon's image inside its item. Null if unavailable.</summary>
    Image CaptureScreen(Rect2I screenRect);
}
