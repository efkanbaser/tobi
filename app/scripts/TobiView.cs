using System;
using Godot;

namespace Tobi;

/// <summary>
/// Draws Tobi and his shadow; the heart is a child node (Heart.cs). Its position is the ground point (under the feet).
/// Images are kept with premultiplied alpha, so no dark halo forms at the edges.
/// </summary>
public partial class TobiView : Node2D
{
    static readonly Color ShadowColor = ColorUtil.Premultiplied(28, 17, 16, 9 / 255f);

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

    Frame frame;
    Rig rig;
    RigStyle rigStyle;
    Gait gait;
    int step, catSize, shadowSize, keyboardStep = -1;
    bool mirrored;
    float scaleX = 1f, scaleY = 1f, shakeX;
    float shadowWidth = -1, keyboardX;
    Vector2[][] shadows = Array.Empty<Vector2[]>();
    readonly Heart heart = new();

    // Cross-fade: the previous frame is drawn on top of the new one with falling opacity (BeginFade).
    Frame fadeFrame;
    bool fadeMirrored;
    float fadeScaleX = 1f, fadeScaleY = 1f, fadeShakeX;
    long fadeStart, fadeMs = 1;

    public TobiView()
    {
        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.PremultAlpha };
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        AddChild(heart);
        SetProcess(false);
    }

    /// <summary>Size of the heart relative to normal.</summary>
    public float HeartScale
    {
        set => heart.HeartScale = value;
    }

    /// <summary>
    /// Call just before ShowFrame with the new frame: the frame that is drawn now fades out over durationMs on top of the new one.
    /// Nothing happens if a puppet rig is drawn now.
    /// </summary>
    public void BeginFade(long durationMs)
    {
        if (frame == null || durationMs <= 0)
        {
            CancelFade();
            return;
        }
        fadeFrame = frame;
        fadeMirrored = mirrored;
        fadeScaleX = scaleX;
        fadeScaleY = scaleY;
        fadeShakeX = shakeX;
        fadeStart = (long)Time.GetTicksMsec();
        fadeMs = durationMs;
        SetProcess(true);
    }

    /// <summary>Ends a running cross-fade at once (a drag, hiding, a new size).</summary>
    public void CancelFade()
    {
        if (fadeFrame == null) return;
        fadeFrame = null;
        SetProcess(false);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (fadeFrame == null)
        {
            SetProcess(false);
            return;
        }
        if ((long)Time.GetTicksMsec() - fadeStart >= fadeMs)
        {
            fadeFrame = null;
            SetProcess(false);
        }
        QueueRedraw();
    }

    /// <summary>keyboardStep: -1 = no keyboard; 0 and 1 = a key lights up; 2 = keyboard without a lit key.</summary>
    /// <summary>
    /// newScaleX / newScaleY scale the sprite around the foot line (squash, breathing); newShakeX moves it sideways in pixels.
    /// The shadow and the heart are not affected.
    /// </summary>
    public void ShowFrame(Frame newFrame, bool newMirrored, int newSize, int heartFrame, int newKeyboardStep = -1,
        float newScaleX = 1f, float newScaleY = 1f, float newShakeX = 0f)
    {
        heart.Position = Vector2.Zero;
        frame = newFrame;
        rig = null;
        keyboardX = 0f;
        keyboardStep = newKeyboardStep;
        scaleX = newScaleX;
        scaleY = newScaleY;
        shakeX = newShakeX;
        ApplyCommon(newFrame.ShadowWidth, newMirrored, newSize, heartFrame);
    }

    /// <summary>Only the heart, moved by offset: Tobi himself is drawn by the side rig (the old frame stays for the cross-fade).</summary>
    public void ShowHeartOnly(int heartFrame, int newSize, Vector2 offset)
    {
        heart.Position = offset;
        heart.SetFrame(heartFrame, newSize);
    }

    /// <summary>The keyboard he types on, x pixels beside the ground point (the rig draws him); step -1: none.</summary>
    public void ShowKeyboard(int newStep, float x, int newSize)
    {
        if (newStep == keyboardStep && x == keyboardX && newSize == catSize && frame == null) return;
        frame = null;
        rig = null;
        shadows = Array.Empty<Vector2[]>();
        shadowWidth = -1;
        keyboardStep = newStep;
        keyboardX = x;
        catSize = newSize;
        QueueRedraw();
    }

    /// <summary>Adds the outline of the drawn frame to a region (while it cross-fades with the side rig).</summary>
    public void AddFramePoints(RigHull hull)
    {
        if (frame == null) return;
        foreach (Vector2 point in frame.Points) hull.Add(mirrored ? new Vector2(-point.X, point.Y) : point);
    }

    public void ShowRig(Rig newRig, Gait newGait, int newStep, bool newMirrored, int newSize, int heartFrame, RigStyle newStyle = null)
    {
        frame = null;
        rig = newRig;
        rigStyle = newStyle;
        keyboardStep = -1;
        heart.Position = Vector2.Zero;
        gait = newGait;
        step = newStep;
        ApplyCommon(Rig.ShadowWidth, newMirrored, newSize, heartFrame);
    }

    void ApplyCommon(float shadow, bool newMirrored, int newSize, int heartFrame)
    {
        if (shadow != shadowWidth || newSize != shadowSize)
        {
            shadows = shadow > 0 ? BuildShadows(shadow, newSize) : Array.Empty<Vector2[]>();
            shadowWidth = shadow;
            shadowSize = newSize;
        }
        mirrored = newMirrored;
        catSize = newSize;
        heart.SetFrame(heartFrame, newSize);
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var shadow in shadows) DrawColoredPolygon(shadow, ShadowColor);
        if (keyboardStep >= 0) DrawKeyboard();

        if (frame != null)
        {
            // Scaling is anchored at the foot line: its height stays fixed while the sprite squashes or breathes.
            DrawSetTransform(new Vector2(shakeX, frame.FootY * (1f - scaleY)), 0, new Vector2(mirrored ? -scaleX : scaleX, scaleY));
            DrawTexture(frame.Texture, frame.TopLeft);
            if (fadeFrame != null)
            {
                // The old frame on top, fading out (premultiplied alpha: all four channels scale together).
                float k = Mathf.Clamp(((long)Time.GetTicksMsec() - fadeStart) / (float)fadeMs, 0f, 1f);
                float a = 1f - k;
                DrawSetTransform(new Vector2(fadeShakeX, fadeFrame.FootY * (1f - fadeScaleY)), 0, new Vector2(fadeMirrored ? -fadeScaleX : fadeScaleX, fadeScaleY));
                DrawTexture(fadeFrame.Texture, fadeFrame.TopLeft, new Color(a, a, a, a));
            }
        }
        else if (rig != null)
        {
            rig.Draw(step, gait, Rig.GroundTransform(catSize, mirrored), (part, transform, color) =>
            {
                DrawSetTransformMatrix(transform);
                DrawTexture(part.Texture, part.Origin, color);
            }, rigStyle);
        }
        DrawSetTransform(Vector2.Zero);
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
