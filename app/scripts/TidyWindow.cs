using Godot;

namespace Tobi;

/// <summary>Draws one picture inside a Window (see TidyWindow).</summary>
public partial class TidyPicture : Node2D
{
    public ImageTexture Texture;
    public Vector2 Box;

    public override void _Draw()
    {
        if (Texture != null) DrawTextureRect(Texture, new Rect2(Vector2.Zero, Box), false);
        else DrawRect(new Rect2(Vector2.Zero, Box), new Color(0.93f, 0.92f, 0.86f, 0.85f));
    }
}

/// <summary>
/// A small borderless, transparent, always-on-top window that shows one picture: an icon being moved, or a patch of
/// desktop background over the spot an icon left. Like the paw print strip, the click region covers the whole picture,
/// which is what makes it drawn on Windows.
/// </summary>
public sealed class TidyWindow : ITidyPicture
{
    readonly Window window;

    public TidyWindow(Node parent, IPlatform platform, Image image, Vector2I position, Vector2I size)
    {
        window = new Window
        {
            Borderless = true,
            Transparent = true,
            TransparentBg = true,
            AlwaysOnTop = true,
            Unfocusable = true,
            Unresizable = true,
            Size = size,
            Position = position,
        };
        var picture = new TidyPicture
        {
            Box = new Vector2(size.X, size.Y),
            Texture = image == null ? null : ImageTexture.CreateFromImage(image),
        };
        window.AddChild(picture);
        parent.AddChild(window);
        window.MousePassthroughPolygon = new[]
        {
            new Vector2(0, 0), new Vector2(size.X, 0), new Vector2(size.X, size.Y), new Vector2(0, size.Y),
        };
        platform?.PrepareWindow(window);
        // Only Tobi's own window waits for the screen refresh.
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled, window.GetWindowId());
    }

    public void MoveTo(Vector2 position) => window.Position = new Vector2I(Mathf.RoundToInt(position.X), Mathf.RoundToInt(position.Y));

    public void Close() => window.QueueFree();
}
