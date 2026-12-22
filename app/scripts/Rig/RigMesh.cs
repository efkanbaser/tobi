using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// One layer as a skinned grid mesh. Every vertex follows up to four bones (linear blend skinning, done on the CPU every frame).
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

    RigLayerImage source;
    const int PerVertex = 4;
    // PerVertex entries for every vertex, heaviest first; unused ones weigh 0.
    int[] boneOf;
    float[] weightOf;
    Vector2[] localOf;
    /// <summary>For a curling chain: how far along it every vertex is, in bones.</summary>
    float[] along;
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

        layer.source = image;

        if (spec.Along != null)
        {
            layer.BindChain(positions, spec, bones);
            return layer;
        }

        // Weights.
        layer.boneOf = new int[count * PerVertex];
        layer.weightOf = new float[count * PerVertex];
        layer.localOf = new Vector2[count * PerVertex];
        var all = new List<(int Bone, float Weight)>();
        for (int i = 0; i < count; i++)
        {
            Weigh(positions[i], spec, all);
            all.Sort((p, q) => q.Weight.CompareTo(p.Weight));
            int used = Math.Min(PerVertex, all.Count);
            float sum = 0f;
            for (int k = 0; k < used; k++) sum += all[k].Weight;
            for (int k = 0; k < used; k++)
            {
                RigBone bone = bones[all[k].Bone];
                layer.boneOf[i * PerVertex + k] = all[k].Bone;
                layer.weightOf[i * PerVertex + k] = all[k].Weight / sum;
                layer.localOf[i * PerVertex + k] = RigMath.Rotate(positions[i] - bone.RestPos, -bone.RestAngle);
            }
        }
        return layer;
    }

    /// <summary>A layer that is moved as a whole: one rectangle.</summary>
    public static RigSkinnedLayer Flat(RigLayerImage image)
    {
        return new RigSkinnedLayer
        {
            Name = image.Name,
            source = image,
            flat = new Rect2(image.Offset, new Vector2(image.Width, image.Height)),
            Indices = new[] { 0, 1, 2, 0, 2, 3 },
            Uvs = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) },
            Screen = new Vector2[4],
            Colors = new[] { Godot.Colors.White, Godot.Colors.White, Godot.Colors.White, Godot.Colors.White },
        };
    }

    /// <summary>Both pupils in one picture: two rectangles, split at x, so that each can grow around its own middle.</summary>
    public static RigSkinnedLayer Pair(RigLayerImage image, float splitX)
    {
        RigSkinnedLayer layer = Flat(image);
        float u = Mathf.Clamp((splitX - image.Offset.X) / image.Width, 0f, 1f);
        layer.Uvs = new[]
        {
            new Vector2(0, 0), new Vector2(u, 0), new Vector2(u, 1), new Vector2(0, 1),
            new Vector2(u, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(u, 1),
        };
        layer.Indices = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
        layer.Screen = new Vector2[8];
        layer.Colors = new Color[8];
        Array.Fill(layer.Colors, Godot.Colors.White);
        layer.pair = true;
        return layer;
    }

    bool pair;
    Vector2 pairA, pairB, pairSize = Vector2.One;

    public void SetPair(Vector2 first, Vector2 second, float wide, float high)
    {
        pairA = first;
        pairB = second;
        pairSize = new Vector2(wide, high);
    }

    Rect2 flat;

    /// <summary>Puts the picture point "pivot" at "to"; x and y: where one pixel to the right and one down go.</summary>
    public void PlaceFlat(Vector2 pivot, Vector2 to, Vector2 x, Vector2 y)
    {
        for (int i = 0; i < Screen.Length; i++)
        {
            Vector2 p = flat.Position + flat.Size * Uvs[i];
            if (pair)
            {
                Vector2 middle = i < 4 ? pairA : pairB;
                p = middle + (p - middle) * pairSize;
            }
            p -= pivot;
            Screen[i] = to + x * p.X + y * p.Y;
        }
    }

    // A curling chain (the tail) follows a smooth line through its joints: every vertex keeps its place along the line and its
    // distance to it. The turn from bone to bone goes over the angle, so however tightly it curls it stays as thick as it is.
    int[] chain;
    int chainParent;
    Vector2[] lineLocal, heldLocal;
    float[] held;
    Vector2[] linePoints;
    float[] lineTurns, lineSizes, lineLengths, restTurns;
    /// <summary>1 = as painted; less where the fringe is squeezed together on the inner side of a tight bend.</summary>
    float[] thin;

    void BindChain(List<Vector2> positions, RigSkinSpec spec, RigBone[] bones)
    {
        int count = positions.Count, n = spec.Bones.Length;
        chain = spec.Bones;
        chainParent = spec.Parent;
        along = new float[count];
        held = new float[count];
        lineLocal = new Vector2[count];
        heldLocal = new Vector2[count];
        linePoints = new Vector2[n + 1];
        lineTurns = new float[n];
        lineSizes = new float[n];
        lineLengths = new float[n];
        thin = new float[count];
        for (int i = 0; i < n; i++)
        {
            lineLengths[i] = Math.Max(1f, bones[chain[i]].Length);
            linePoints[i] = bones[chain[i]].RestPos;
            lineTurns[i] = RigSkeleton.Through(bones[chain[i]].RestAngle);
            lineSizes[i] = 1f;
        }
        RigBone last = bones[chain[n - 1]], parent = bones[chainParent];
        linePoints[n] = last.RestPos + RigMath.Dir(last.RestAngle) * last.Length;
        for (int i = 0; i < count; i++)
        {
            float at = along[i] = spec.Along(positions[i]);
            LineAt(at, out Vector2 middle, out float turn, out _);
            Vector2 local = RigMath.Rotate(positions[i] - middle, -turn);
            // The root is painted as wide as the body it grows from; it is drawn slimmer.
            local.Y *= Mathf.Lerp(spec.RootWidth, 1f, RigMath.Smooth01(at / Math.Max(0.1f, spec.RootReach)));
            lineLocal[i] = local;
            held[i] = 1f - RigMath.Smooth01(at / 0.9f);
            heldLocal[i] = RigMath.Rotate(middle + RigMath.Rotate(local, turn) - parent.RestPos, -parent.RestAngle);
        }
        restTurns = (float[])lineTurns.Clone();
        SortAlong();
    }

    // The middle line at a place (in bones), its direction and how long it looks there.
    void LineAt(float at, out Vector2 middle, out float turn, out float size)
    {
        int n = lineTurns.Length;
        at = Mathf.Clamp(at, 0f, n);
        int i = Math.Min((int)at, n - 1);
        float t = at - i;
        Vector2 b = linePoints[i], c = linePoints[i + 1];
        Vector2 a = i > 0 ? linePoints[i - 1] : b * 2f - c, d = i < n - 1 ? linePoints[i + 2] : c * 2f - b;
        middle = 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
        float place = Mathf.Clamp(at - 0.5f, 0f, n - 1f);
        int first = Math.Min((int)place, n - 1), second = Math.Min(first + 1, n - 1);
        turn = Mathf.Lerp(lineTurns[first], lineTurns[second], place - first);
        size = Mathf.Lerp(lineSizes[first], lineSizes[second], place - first);
    }

    void SkinChain(RigBone[] bones, Vector2 end, float thick, Vector2 offset, Vector2 scale)
    {
        int n = chain.Length;
        for (int i = 0; i < n; i++)
        {
            RigBone bone = bones[chain[i]];
            linePoints[i] = bone.Pos;
            lineTurns[i] = bone.Angle;
            lineSizes[i] = bone.Size;
        }
        linePoints[n] = end;
        RigBone parent = bones[chainParent];
        for (int i = 0; i < Screen.Length; i++)
        {
            LineAt(along[i], out Vector2 at, out float turn, out float size);
            Vector2 local = lineLocal[i];
            float cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
            at += new Vector2(cos, sin) * (local.X * size) + new Vector2(-sin, cos) * (local.Y * thick);
            // How much closer together the fur lies here than painted.
            int first = Math.Clamp((int)(along[i] - 0.5f), 0, n - 2);
            float side = local.Y / lineLengths[first];
            float painted = Math.Max(0.35f, 1f - side * (restTurns[first + 1] - restTurns[first]));
            float close = (size - side * (lineTurns[first + 1] - lineTurns[first])) / painted;
            thin[i] = 1f - RigMath.Smooth01((0.95f - close) / 0.5f) * RigMath.Smooth01((Math.Abs(local.Y) - 8f) / 44f);
            Colors[i] = new Color(thin[i], thin[i], thin[i], thin[i]);
            if (held[i] > 0.002f) at = at.Lerp(parent.Pos + RigMath.Rotate(heldLocal[i], parent.Angle), held[i]);
            Screen[i] = new Vector2(offset.X + scale.X * at.X, offset.Y + scale.Y * at.Y);
        }
    }

    // Where a curling chain lies over itself, its end is in front.
    void SortAlong()
    {
        int count = Indices.Length / 3;
        var order = new int[count];
        var place = new float[count];
        for (int i = 0; i < count; i++)
        {
            order[i] = i;
            place[i] = along[Indices[i * 3]] + along[Indices[i * 3 + 1]] + along[Indices[i * 3 + 2]];
        }
        Array.Sort(place, order);
        var sorted = new int[Indices.Length];
        for (int i = 0; i < count; i++) Array.Copy(Indices, order[i] * 3, sorted, i * 3, 3);
        Indices = sorted;
    }

    // Which bones carry a point of the layer, and how much.
    static void Weigh(Vector2 v, RigSkinSpec spec, List<(int Bone, float Weight)> result)
    {
        result.Clear();
        void Give(int bone, float weight)
        {
            if (weight > 0.002f) result.Add((bone, weight));
        }

        int k = spec.Bones.Length;
        float rest = 1f;
        if (spec.Soft >= 0)
        {
            float side = Mathf.Clamp(Math.Abs(v.X - spec.Joints[1].X) / spec.SoftHalf, 0f, 1f);
            float low = Mathf.Clamp((v.Y - spec.Joints[1].Y) / 150f, -1f, 1f);
            float soft = (1f - RigMath.Smooth01(side)) * (0.62f + 0.3f * low);
            Give(spec.Soft, soft);
            rest -= soft;
        }
        if (spec.Parent >= 0)
        {
            float held;
            if (spec.ByHeight)
            {
                held = 1f - RigMath.Smooth01((v.Y - spec.FixedFrom) / Math.Max(1f, spec.FixedTo - spec.FixedFrom));
            }
            else
            {
                float along = (v - spec.Joints[0]).Dot((spec.Joints[1] - spec.Joints[0]).Normalized());
                held = 1f - RigMath.Smooth01(along / Math.Max(1f, spec.ParentBend));
            }
            Give(spec.Parent, held);
            rest -= held;
        }
        // Along the chain: at every joint a share goes on to the next bones.
        for (int j = 0; j < k; j++)
        {
            float onward = 0f;
            if (j < k - 1)
            {
                Vector2 before = spec.Joints[j + 1] - spec.Joints[j], after = spec.Joints[j + 2] - spec.Joints[j + 1];
                Vector2 axis = (before.Normalized() + after.Normalized()).Normalized();
                float bend = Math.Max(2f, Math.Min(spec.Bends[j], 0.95f * Math.Min(before.Length(), after.Length())));
                onward = RigMath.Smooth01(((v - spec.Joints[j + 1]).Dot(axis) + bend) / (2f * bend));
            }
            Give(spec.Bones[j], rest * (1f - onward));
            rest *= onward;
            if (rest <= 0.002f) break;
        }
        if (result.Count == 0) result.Add((spec.Bones[0], 1f));
        foreach (RigPull pull in spec.Pulls)
        {
            Vector2 away = (v - pull.At) / pull.Reach;
            float share = pull.Share * (1f - RigMath.Smooth01(away.Length()));
            if (share < 0.01f) continue;
            float moved = 0f;
            for (int i = 0; i < result.Count; i++)
            {
                if (result[i].Bone != pull.From) continue;
                moved += result[i].Weight * share;
                result[i] = (pull.From, result[i].Weight * (1f - share));
            }
            Give(pull.To, moved);
        }
    }

    /// <summary>
    /// A second picture of a chain that shares the mesh: only the part beyond a place, fading in from "from" to "to" (in bones).
    /// The tail goes behind him with it and comes back in front of him.
    /// </summary>
    public RigSkinnedLayer FrontPart(float from, float to)
    {
        var part = new RigSkinnedLayer { Name = Name, Indices = Indices, Uvs = Uvs, Screen = Screen, whole = this, ramp = new float[Uvs.Length], Colors = new Color[Uvs.Length] };
        for (int i = 0; i < part.ramp.Length; i++) part.ramp[i] = RigMath.Smooth01((along[i] - from) / Math.Max(0.1f, to - from));
        part.SetAlpha(0f);
        return part;
    }

    RigSkinnedLayer whole;
    float[] ramp;

    /// <summary>1 = as painted, 0 = invisible (a leg that is tucked under him).</summary>
    public float Alpha { get; private set; } = 1f;

    /// <summary>A folded paw: the leg is drawn over the paw (true) or the paw over the leg, as the picture has it.</summary>
    public void PawUnder(bool under)
    {
        if (under == pawUnder) return;
        pawUnder = under;
        for (int a = 0, b = Indices.Length - 3; a < b; a += 3, b -= 3)
        {
            for (int k = 0; k < 3; k++) (Indices[a + k], Indices[b + k]) = (Indices[b + k], Indices[a + k]);
        }
    }

    bool pawUnder;

    public void SetAlpha(float alpha)
    {
        if (Math.Abs(alpha - Alpha) < 0.004f && (whole == null || alpha < 0.004f)) return;
        Alpha = alpha;
        // The textures are premultiplied.
        for (int i = 0; i < Colors.Length; i++)
        {
            float a = whole == null ? alpha : alpha * ramp[i] * whole.thin[i];
            Colors[i] = new Color(a, a, a, a);
        }
    }

    /// <summary>Uploads the texture (needs a running engine; the mesh and the skinning do not): premultiplied like the
    /// sprites of TobiView, with mipmaps, because the rig is drawn much smaller than the art.</summary>
    public void CreateTexture()
    {
        if (whole != null)
        {
            whole.CreateTexture();
            Texture = whole.Texture;
            TextureRid = whole.TextureRid;
            return;
        }
        if (Texture != null || source == null) return;
        var pixels = new byte[source.Rgba.Length];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            int alpha = source.Rgba[i + 3];
            pixels[i] = (byte)(source.Rgba[i] * alpha / 255);
            pixels[i + 1] = (byte)(source.Rgba[i + 1] * alpha / 255);
            pixels[i + 2] = (byte)(source.Rgba[i + 2] * alpha / 255);
            pixels[i + 3] = (byte)alpha;
        }
        Image texImage = Image.CreateFromData(source.Width, source.Height, false, Image.Format.Rgba8, pixels);
        texImage.GenerateMipmaps();
        Texture = ImageTexture.CreateFromImage(texImage);
        TextureRid = Texture.GetRid();
        source = null;
    }

    /// <summary>Linear blend skinning with the current bone poses; the result is mapped to screen pixels: offset + scale * canvas.</summary>
    public void Skin(RigSkeleton skeleton, Vector2 offset, Vector2 scale)
    {
        RigBone[] bones = skeleton.Bones;
        if (chain != null)
        {
            SkinChain(bones, skeleton.TailEnd, skeleton.TailThick, offset, scale);
            return;
        }
        for (int i = 0; i < Screen.Length; i++)
        {
            float x = 0f, y = 0f;
            for (int k = i * PerVertex, end = k + PerVertex; k < end; k++)
            {
                float w = weightOf[k];
                if (w <= 0f) break;
                RigBone bone = bones[boneOf[k]];
                Vector2 at = localOf[k];
                at.X *= bone.Size;
                x += (bone.Pos.X + bone.Cos * at.X - bone.Sin * at.Y) * w;
                y += (bone.Pos.Y + bone.Sin * at.X + bone.Cos * at.Y) * w;
            }
            Screen[i] = new Vector2(offset.X + scale.X * x, offset.Y + scale.Y * y);
        }
    }
}
