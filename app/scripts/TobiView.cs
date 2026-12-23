using System;
using Godot;

namespace Tobi;

/// <summary>
/// What belongs to Tobi but is not him: the heart (Heart.cs). He himself and the keyboard he types on are drawn by Rig/RigView.cs.
/// Its position is the ground point (under the feet).
/// </summary>
public partial class TobiView : Node2D
{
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
