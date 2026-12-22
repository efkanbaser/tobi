using Godot;

namespace Tobi;

/// <summary>The two lanes of the prototype window: a light floor line each, with a title.</summary>
public partial class RigProtoLanes : Control
{
    static readonly Color Paper = new(255 / 255f, 253 / 255f, 248 / 255f);
    static readonly Color Line = new(214 / 255f, 220 / 255f, 207 / 255f);
    static readonly Color Muted = new(79 / 255f, 94 / 255f, 83 / 255f);
    static readonly Color Floor = new(190 / 255f, 198 / 255f, 183 / 255f);

    public const float FloorMargin = 36f;

    public string TopTitle = "";
    public string BottomTitle = "";

    public float LaneHeight => Size.Y * 0.5f;

    /// <summary>y of the floor line (the ground point of the cats) of lane 0 (top) or 1 (bottom).</summary>
    public float FloorY(int lane) => lane * LaneHeight + LaneHeight - FloorMargin;

    public RigProtoLanes()
    {
        ClipContents = true;
        CustomMinimumSize = new Vector2(600, 400);
    }

    public override void _Draw()
    {
        Font font = ThemeDB.FallbackFont;
        for (int lane = 0; lane < 2; lane++)
        {
            float top = lane * LaneHeight;
            DrawRect(new Rect2(0, top + 2, Size.X, LaneHeight - 4), Paper);
            DrawRect(new Rect2(0, top + 2, Size.X, LaneHeight - 4), Line, false, 1f);
            float y = FloorY(lane);
            DrawLine(new Vector2(10, y), new Vector2(Size.X - 10, y), Floor, 2f);
            DrawString(font, new Vector2(14, top + 26), lane == 0 ? TopTitle : BottomTitle, HorizontalAlignment.Left, -1, 18, Muted);
        }
    }
}
