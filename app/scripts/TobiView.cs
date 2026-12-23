using System;
using Godot;

namespace Tobi;

/// <summary>
/// What belongs to Tobi but is not him: the heart (Heart.cs) and the keyboard he types on. He himself is drawn by Rig/RigView.cs.
/// Its position is the ground point (under the feet).
/// </summary>
public partial class TobiView : Node2D
{
    // The keyboard Tobi pretends to type on (160-unit space). All colors are opaque, so they need no premultiplying.
    static readonly Color KeyboardEdge = new(85 / 255f, 88 / 255f, 102 / 255f);
    static readonly Color KeyboardTop = new(245 / 255f, 245 / 255f, 245 / 255f);
    static readonly Color KeyboardBottom = new(183 / 255f, 188 / 255f, 198 / 255f);
    static readonly Color KeyInk = new(33 / 255f, 36 / 255f, 44 / 255f);
    static readonly Color KeyAccent = new(253 / 255f, 161 / 255f, 127 / 255f);
    static readonly Vector2[] KeyboardEdgeShape = RoundedRect(-67, -39, 134, 38, 6, 5);
    static readonly Vector2[] KeyboardBody = RoundedRect(-67, -41, 134, 38, 6, 5);
    static readonly Color[] KeyboardBodyColors = BuildBodyColors();
    static readonly Vector2[][] KeyShapes = BuildKeys();

    int catSize, keyboardStep = -1;
    float keyboardX;
    readonly Heart heart = new();

    public TobiView()
    {
        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.PremultAlpha };
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        AddChild(heart);
    }

    /// <summary>Size of the heart relative to normal.</summary>
    public float HeartScale
    {
        set => heart.HeartScale = value;
    }

    /// <summary>The heart, moved by offset.</summary>
    public void ShowHeartOnly(int heartFrame, int newSize, Vector2 offset)
    {
        heart.Position = offset;
        heart.SetFrame(heartFrame, newSize);
    }

    /// <summary>The keyboard he types on, x pixels beside the ground point (the rig draws him); step -1: none.</summary>
    public void ShowKeyboard(int newStep, float x, int newSize)
    {
        if (newStep == keyboardStep && x == keyboardX && newSize == catSize) return;
        keyboardStep = newStep;
        keyboardX = x;
        catSize = newSize;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (keyboardStep >= 0) DrawKeyboard();
    }

    // In front of the shadow and behind the cat, not mirrored, in 160-unit space around the ground point.
    void DrawKeyboard()
    {
        float u = catSize / 160f;
        DrawSetTransform(new Vector2(keyboardX, 0), 0, new Vector2(u, u));
        DrawColoredPolygon(KeyboardEdgeShape, KeyboardEdge);
        DrawPolygon(KeyboardBody, KeyboardBodyColors);
        for (int i = 0; i < KeyShapes.Length; i++)
        {
            // key index = row * 14 + column
            int row = i / 14, column = i % 14;
            bool active = row == 2 && ((keyboardStep == 0 && column == 7) || (keyboardStep == 1 && column == 11));
            if (KeyShapes[i] != null) DrawColoredPolygon(KeyShapes[i], active ? KeyAccent : KeyInk);
        }
        DrawSetTransform(Vector2.Zero);
    }

    static Color[] BuildBodyColors()
    {
        var colors = new Color[KeyboardBody.Length];
        for (int i = 0; i < colors.Length; i++)
        {
            float k = Mathf.Clamp((KeyboardBody[i].Y + 46f) / 46f, 0f, 1f);
            colors[i] = KeyboardTop.Lerp(KeyboardBottom, k);
        }
        return colors;
    }

    static Vector2[][] BuildKeys()
    {
        var keys = new Vector2[4 * 14][];
        for (int r = 0; r < 4; r++)
        {
            for (int c = 0; c < 14; c++)
            {
                if (r == 3 && c > 4 && c < 10) continue;
                float width = (r == 3 && c == 4) ? 52 : 7;
                keys[r * 14 + c] = RoundedRect(-63 + 9 * c, -38 + 8.5f * r, width, 6, 2, 3);
            }
        }
        return keys;
    }

    static Vector2[] RoundedRect(float x, float y, float w, float h, float radius, int segments)
    {
        var points = new Vector2[(segments + 1) * 4];
        var centers = new[]
        {
            new Vector2(x + w - radius, y + radius),
            new Vector2(x + w - radius, y + h - radius),
            new Vector2(x + radius, y + h - radius),
            new Vector2(x + radius, y + radius),
        };
        int n = 0;
        for (int corner = 0; corner < 4; corner++)
        {
            for (int s = 0; s <= segments; s++)
            {
                float angle = Mathf.Pi * 0.5f * (corner + s / (float)segments) - Mathf.Pi * 0.5f;
                points[n++] = centers[corner] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
        }
        return points;
    }

    // Six faint ellipses stacked, as in the old version.
    internal static Vector2[][] BuildShadows(float width, int catSize)
    {
        float u = catSize / 160f;
        var result = new Vector2[6][];
        for (int i = 1; i <= 6; i++)
        {
            float rx = (width / 2f + i) * u;
            float ry = (6 + i) / 2f * u;
            float cy = (-7 - i) * u + ry;
            var points = new Vector2[32];
            for (int j = 0; j < points.Length; j++)
            {
                float angle = Mathf.Tau * j / points.Length;
                points[j] = new Vector2(Mathf.Cos(angle) * rx, cy + Mathf.Sin(angle) * ry);
            }
            result[i - 1] = points;
        }
        return result;
    }
}
