using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// One layer as a skinned grid mesh. Every vertex follows up to two bones (linear blend skinning, done on the CPU every frame).
/// </summary>
public sealed class RigSkinnedLayer
{
    public string Name;
    public ImageTexture Texture;
    public Rid TextureRid;
    public int[] Indices = Array.Empty<int>();
    public Color[] Colors;
    public Vector2[] Uvs;
    /// <summary>Vertex positions in screen (node) pixels after Skin().</summary>
    public Vector2[] Screen;

    int[] boneA, boneB;
    float[] weightA, weightB;
    Vector2[] localA, localB;

    // The chain a layer is bound to, with the numbers the weights need.
    sealed class Chain
    {
        public int[] Bones;
        public Vector2[] Joints;
        public Vector2[] Axes;
        public float[] Radii;
        public int Parent;
        public bool Pinned;
        public Vector2 ParentAxis;
        public float ParentRadius;
    }

    public static RigSkinnedLayer Build(RigLayerImage image, RigSkinSpec spec, RigBone[] bones, RigProtoSettings cfg)
    {
        var layer = new RigSkinnedLayer { Name = image.Name };
        int cell = Math.Max(8, cfg.GridPx);
        int w = image.Width, h = image.Height;
        int cellsX = (w + cell - 1) / cell, cellsY = (h + cell - 1) / cell;
        var vertexAt = new int[(cellsX + 1) * (cellsY + 1)];
        Array.Fill(vertexAt, -1);
        var positions = new List<Vector2>();
        var uvs = new List<Vector2>();
        var indices = new List<int>();

        int GetVertex(int vx, int vy)
        {
            int key = vy * (cellsX + 1) + vx;
            if (vertexAt[key] >= 0) return vertexAt[key];
            float px = Math.Min(vx * cell, w), py = Math.Min(vy * cell, h);
            positions.Add(new Vector2(image.Offset.X + px, image.Offset.Y + py));
            uvs.Add(new Vector2(px / w, py / h));
            vertexAt[key] = positions.Count - 1;
            return vertexAt[key];
        }

        for (int cy = 0; cy < cellsY; cy++)
        {
            for (int cx = 0; cx < cellsX; cx++)
            {
                int xs = cx * cell, xe = Math.Min(w, xs + cell), ys = cy * cell, ye = Math.Min(h, ys + cell);
                bool visible = false;
                for (int y = ys; y < ye && !visible; y++)
                {
                    int row = y * w * 4;
                    for (int x = xs; x < xe; x++)
                    {
                        if (image.Rgba[row + x * 4 + 3] <= cfg.MinAlpha) continue;
                        visible = true;
                        break;
                    }
                }
                if (!visible) continue;
                int a = GetVertex(cx, cy), b = GetVertex(cx + 1, cy), c = GetVertex(cx + 1, cy + 1), d = GetVertex(cx, cy + 1);
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
                indices.Add(a);
                indices.Add(c);
                indices.Add(d);
            }
        }

        int count = positions.Count;
        layer.Indices = indices.ToArray();
        layer.Uvs = uvs.ToArray();
        layer.Screen = new Vector2[count];
        layer.Colors = new Color[count];
        Array.Fill(layer.Colors, new Color(1f, 1f, 1f, 1f));

        // Texture, premultiplied like the sprites of TobiView, with mipmaps (the rig is drawn much smaller than the art).
        var pixels = new byte[image.Rgba.Length];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            int alpha = image.Rgba[i + 3];
            pixels[i] = (byte)(image.Rgba[i] * alpha / 255);
            pixels[i + 1] = (byte)(image.Rgba[i + 1] * alpha / 255);
            pixels[i + 2] = (byte)(image.Rgba[i + 2] * alpha / 255);
            pixels[i + 3] = (byte)alpha;
        }
        Image texImage = Image.CreateFromData(w, h, false, Image.Format.Rgba8, pixels);
        texImage.GenerateMipmaps();
        layer.Texture = ImageTexture.CreateFromImage(texImage);
        layer.TextureRid = layer.Texture.GetRid();

        // Weights.
        Chain chain = MakeChain(spec, bones);
        layer.boneA = new int[count];
        layer.boneB = new int[count];
        layer.weightA = new float[count];
        layer.weightB = new float[count];
        layer.localA = new Vector2[count];
        layer.localB = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            Influence(positions[i], chain, out int boneOne, out float weightOne, out int boneTwo, out float weightTwo);
            layer.boneA[i] = boneOne;
            layer.boneB[i] = boneTwo;
            layer.weightA[i] = weightOne;
            layer.weightB[i] = weightTwo;
            layer.localA[i] = RigMath.Rotate(positions[i] - bones[boneOne].RestPos, -bones[boneOne].RestAngle);
            layer.localB[i] = RigMath.Rotate(positions[i] - bones[boneTwo].RestPos, -bones[boneTwo].RestAngle);
        }
        return layer;
    }

    static Chain MakeChain(RigSkinSpec spec, RigBone[] bones)
    {
        int k = spec.Bones.Length;
        var chain = new Chain
        {
            Bones = spec.Bones,
            Joints = spec.Joints,
            Axes = new Vector2[k + 1],
            Radii = new float[k + 1],
            Parent = spec.Parent,
            Pinned = spec.Pinned,
        };
        for (int j = 1; j < k; j++)
        {
            Vector2 before = (spec.Joints[j] - spec.Joints[j - 1]), after = (spec.Joints[j + 1] - spec.Joints[j]);
            Vector2 axis = before.Normalized() + after.Normalized();
            chain.Axes[j] = axis.LengthSquared() < 0.0001f ? after.Normalized() : axis.Normalized();
            chain.Radii[j] = Math.Max(2f, Math.Min(spec.Radius, 0.45f * Math.Min(before.Length(), after.Length())));
        }
        if (spec.Parent >= 0)
        {
            Vector2 first = (spec.Joints[1] - spec.Joints[0]);
            Vector2 firstDir = first.Normalized();
            Vector2 parentDir = RigMath.Dir(bones[spec.Parent].RestAngle);
            Vector2 axis = spec.Pinned ? firstDir : firstDir + parentDir;
            chain.ParentAxis = axis.LengthSquared() < 0.0001f ? firstDir : axis.Normalized();
            chain.ParentRadius = Math.Max(2f, Math.Min(spec.Radius, 0.9f * first.Length()));
        }
        return chain;
    }

    // Up to two bones for a vertex: the bone of the chain (blended with the next one near a joint) and the parent near the root.
    static void Influence(Vector2 v, Chain c, out int boneOne, out float weightOne, out int boneTwo, out float weightTwo)
    {
        int k = c.Bones.Length;
        int index = 0;
        for (int j = 1; j < k; j++)
        {
            if ((v - c.Joints[j]).Dot(c.Axes[j]) >= c.Radii[j]) index = j;
        }
        boneOne = c.Bones[index];
        weightOne = 1f;
        boneTwo = boneOne;
        weightTwo = 0f;

        int next = index + 1;
        if (next < k)
        {
            float s = (v - c.Joints[next]).Dot(c.Axes[next]);
            float r = c.Radii[next];
            if (s > -r)
            {
                float t = RigMath.Smooth01((s + r) / (2f * r));
                weightOne = 1f - t;
                boneTwo = c.Bones[next];
                weightTwo = t;
            }
        }

        if (c.Parent >= 0)
        {
            float s0 = (v - c.Joints[0]).Dot(c.ParentAxis);
            float parentWeight = c.Pinned
                ? 1f - RigMath.Smooth01(s0 / c.ParentRadius)
                : 1f - RigMath.Smooth01((s0 + c.ParentRadius) / (2f * c.ParentRadius));
            if (parentWeight > 0.001f)
            {
                weightOne *= 1f - parentWeight;
                weightTwo *= 1f - parentWeight;
                if (weightTwo <= 0.0001f)
                {
                    boneTwo = c.Parent;
                    weightTwo = parentWeight;
                }
                else if (parentWeight >= Math.Min(weightOne, weightTwo))
                {
                    if (weightOne < weightTwo)
                    {
                        boneOne = c.Parent;
                        weightOne = parentWeight;
                    }
                    else
                    {
                        boneTwo = c.Parent;
                        weightTwo = parentWeight;
                    }
                }
                float sum = weightOne + weightTwo;
                weightOne /= sum;
                weightTwo /= sum;
            }
        }
    }

    /// <summary>Linear blend skinning with the current bone poses; the result is mapped to screen pixels: offset + scale * canvas.</summary>
    public void Skin(RigBone[] bones, Vector2 offset, Vector2 scale)
    {
        for (int i = 0; i < Screen.Length; i++)
        {
            RigBone a = bones[boneA[i]];
            Vector2 la = localA[i];
            float x = (a.Pos.X + a.Cos * la.X - a.Sin * la.Y) * weightA[i];
            float y = (a.Pos.Y + a.Sin * la.X + a.Cos * la.Y) * weightA[i];
            if (weightB[i] > 0f)
            {
                RigBone b = bones[boneB[i]];
                Vector2 lb = localB[i];
                x += (b.Pos.X + b.Cos * lb.X - b.Sin * lb.Y) * weightB[i];
                y += (b.Pos.Y + b.Sin * lb.X + b.Cos * lb.Y) * weightB[i];
            }
            Screen[i] = new Vector2(offset.X + scale.X * x, offset.Y + scale.Y * y);
        }
    }
}
