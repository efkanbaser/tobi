using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>Draws a RigCat: every layer as a skinned triangle mesh, plus a shadow and an optional bone / mesh overlay.</summary>
public partial class RigCatView : Node2D
{
    static readonly Color ShadowColor = ColorUtil.Premultiplied(28, 17, 16, 9 / 255f);
    static readonly Color BoneColor = new(0.10f, 0.35f, 0.95f);
    static readonly Color JointColor = new(0.95f, 0.15f, 0.15f);
    static readonly Color MeshColor = new(0.1f, 0.1f, 0.1f, 0.35f);
    static readonly Color PlantedColor = new(1f, 0.55f, 0f);
    static readonly Color SwingColor = new(0.45f, 0.45f, 0.45f);

    readonly RigProtoSettings cfg;
    readonly RigData data;
    readonly RigCat cat;
    readonly List<RigSkinnedLayer> layers = new();
    RigSkinnedLayer eyeClosed;
    Vector2[] edges = Array.Empty<Vector2>();
    Vector2[][] shadows = Array.Empty<Vector2[]>();
    int size = 150;
    bool mirrored;

    /// <summary>Draws the bones, the joints, the mesh and the planted feet over the cat.</summary>
    public bool ShowDebug;

    public bool Placeholder => data.Placeholder;
    public RigCat Cat => cat;

    public RigCatView(RigData rigData, RigProtoSettings settings)
    {
        data = rigData;
        cfg = settings;
        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.PremultAlpha };
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;

        RigSkeleton skeleton = RigSkeleton.Build(data, cfg);
        cat = new RigCat(skeleton, cfg);
        Dictionary<string, RigSkinSpec> specs = skeleton.BuildSpecs(data, cfg);
        foreach (string name in data.Order)
        {
            RigSkinnedLayer layer = RigSkinnedLayer.Build(data.Layers[name], specs[name], skeleton.Bones, cfg);
            if (name == "eye_closed") eyeClosed = layer;
            else layers.Add(layer);
        }
        SetLook(size, false);
    }

    /// <summary>Size of the cat in screen pixels (the same number as the drawn Tobi) and the direction he faces.</summary>
    public void SetLook(int newSize, bool newMirrored)
    {
        if (newSize != size || shadows.Length == 0) shadows = BuildShadows(newSize);
        size = newSize;
        mirrored = newMirrored;
    }

    static Vector2[][] BuildShadows(int catSize)
    {
        float u = catSize / 160f;
        var result = new Vector2[6][];
        for (int i = 1; i <= 6; i++)
        {
            float rx = (110f / 2f + i) * u;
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

    public override void _Draw()
    {
        foreach (Vector2[] shadow in shadows) DrawColoredPolygon(shadow, ShadowColor);

        RigSkeleton skeleton = cat.Skeleton;
        float k = (float)(size * cfg.CanvasToSize);
        float sx = mirrored ? -k : k;
        var scale = new Vector2(sx, k);
        var offset = new Vector2(-sx * skeleton.Anchor.X, -k * skeleton.GroundY);
        Rid item = GetCanvasItem();

        foreach (RigSkinnedLayer layer in layers) DrawLayer(item, layer, skeleton, offset, scale);
        if (cat.Blinking) DrawLayer(item, eyeClosed, skeleton, offset, scale);

        if (ShowDebug) DrawDebug(skeleton, offset, scale);
    }

    static void DrawLayer(Rid item, RigSkinnedLayer layer, RigSkeleton skeleton, Vector2 offset, Vector2 scale)
    {
        if (layer.Indices.Length == 0) return;
        layer.CreateTexture();
        layer.Skin(skeleton, offset, scale);
        RenderingServer.CanvasItemAddTriangleArray(item, layer.Indices, layer.Screen, layer.Colors, layer.Uvs, null, null, layer.TextureRid);
    }

    void DrawDebug(RigSkeleton skeleton, Vector2 offset, Vector2 scale)
    {
        // Mesh edges.
        int total = 0;
        foreach (RigSkinnedLayer layer in layers) total += layer.Indices.Length * 2;
        if (edges.Length != total) edges = new Vector2[total];
        int n = 0;
        foreach (RigSkinnedLayer layer in layers)
        {
            int[] ix = layer.Indices;
            for (int t = 0; t + 2 < ix.Length; t += 3)
            {
                Vector2 a = layer.Screen[ix[t]], b = layer.Screen[ix[t + 1]], c = layer.Screen[ix[t + 2]];
                edges[n++] = a;
                edges[n++] = b;
                edges[n++] = b;
                edges[n++] = c;
                edges[n++] = c;
                edges[n++] = a;
            }
        }
        if (n >= 2) DrawMultiline(edges, MeshColor, 1f);

        // Bones and joints.
        foreach (RigBone bone in skeleton.Bones)
        {
            Vector2 from = offset + scale * bone.Pos, to = offset + scale * bone.End;
            DrawLine(from, to, BoneColor, 2f);
            DrawCircle(from, 3.5f, JointColor);
        }

        // Feet: planted ones are highlighted.
        foreach (RigLegState leg in cat.Legs)
        {
            Vector2 toe = offset + scale * leg.Toe;
            if (leg.Planted) DrawCircle(toe, 7f, PlantedColor);
            else DrawCircle(toe, 4f, SwingColor);
        }
    }
}
