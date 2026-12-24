using System;
using Godot;

namespace Tobi;

/// <summary>Draws the rig cat of a RigActor and his shadow in Tobi's window. Its position is the ground point.</summary>
public partial class RigView : Node2D
{
    static readonly Color ShadowColor = ColorUtil.Premultiplied(28, 17, 16, 9 / 255f);

    readonly RigActor actor;
    Vector2[][] shadows = Array.Empty<Vector2[]>();
    float shadowWidth, shadowX;
    int shadowSize;
    bool shadowShown;
    /// <summary>Only his shadow is drawn: a scene shows him instead.</summary>
    public bool CatHidden;

    public RigView(RigActor rigActor)
    {
        actor = rigActor;
        actor.CreateTextures();
        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.PremultAlpha };
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    /// <summary>Call after RigActor.Place: redraws with the shadow (width in 160-unit space) centred at x.</summary>
    public void Present(float width, int size, float x, bool withShadow)
    {
        if (width != shadowWidth || size != shadowSize)
        {
            shadows = TobiView.BuildShadows(width, size);
            shadowWidth = width;
            shadowSize = size;
        }
        shadowX = x;
        shadowShown = withShadow;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (shadowShown)
        {
            DrawSetTransform(new Vector2(shadowX, 0));
            foreach (Vector2[] shadow in shadows) DrawColoredPolygon(shadow, ShadowColor);
            DrawSetTransform(Vector2.Zero);
        }
        if (!CatHidden) actor.Draw(GetCanvasItem());
    }
}
