namespace Tobi;

/// <summary>A whole-pixel point on the desktop.</summary>
public readonly record struct IntPoint(int X, int Y);

/// <summary>A whole-pixel rectangle. Right and Bottom are exclusive.</summary>
public readonly record struct IntRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public bool Contains(IntPoint p) => p.X >= X && p.X < Right && p.Y >= Y && p.Y < Bottom;
}
