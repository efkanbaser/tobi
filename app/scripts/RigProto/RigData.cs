using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Tobi;

/// <summary>One layer of the art, cropped to its visible part (+ 4 px). Straight (not premultiplied) alpha.</summary>
public sealed class RigLayerImage
{
    public string Name;
    public int Width, Height;
    /// <summary>Position of the top-left pixel on the 2048 x 1024 canvas.</summary>
    public Vector2I Offset;
    public byte[] Rgba;
}

/// <summary>
/// The art of the rig: layer images and joint positions. Loaded from content/rig/side/ (rig.json and the layer PNGs of
/// docs/RigPrototype-Art-Brief.md); when that folder is missing or incomplete a placeholder is built in code.
/// </summary>
public sealed class RigData
{
    public const int CanvasWidth = 2048, CanvasHeight = 1024;
    public const string Folder = "res://content/rig/side/";

    /// <summary>Back to front. The far ear is drawn behind the head (it is only separate so that it can twitch).</summary>
    public static readonly string[] DrawOrder =
    {
        "far_hind_thigh", "far_hind_foot", "far_front_upper", "far_front_lower", "tail", "body",
        "near_hind_thigh", "near_hind_foot", "near_front_upper", "near_front_lower", "far_ear", "head", "eye_closed",
    };

    public static readonly string[] JointNames =
    {
        "neck", "headPivot", "tailRoot", "tailTip",
        "nearShoulder", "nearElbow", "nearWrist", "nearFrontToe",
        "farShoulder", "farElbow", "farWrist", "farFrontToe",
        "nearHip", "nearKnee", "nearHock", "nearHindToe",
        "farHip", "farKnee", "farHock", "farHindToe",
        "earBase", "eye",
    };

    public bool Placeholder;
    /// <summary>Back-to-front draw order: layerOrder of rig.json when it is complete, else the order of the brief.</summary>
    public string[] Order = DrawOrder;
    public float FeetLine = 900f;
    public readonly Dictionary<string, Vector2> Joints = new();
    public readonly Dictionary<string, RigLayerImage> Layers = new();

    public Vector2 J(string name) => Joints[name];

    public static RigData Load()
    {
        RigData data = TryLoadFiles();
        if (data != null) return data;
        return RigPlaceholder.Build();
    }

    static RigData TryLoadFiles()
    {
        string jsonPath = Folder + "rig.json";
        if (!Godot.FileAccess.FileExists(jsonPath)) return null;
        foreach (string name in DrawOrder)
        {
            if (ResourceLoader.Exists(Folder + name + ".png")) continue;
            GD.PushWarning($"Rig art is incomplete ({name}.png is missing): using the placeholder rig.");
            return null;
        }

        try
        {
            var data = new RigData();
            using JsonDocument doc = JsonDocument.Parse(Godot.FileAccess.GetFileAsString(jsonPath));
            JsonElement root = doc.RootElement;
            if (root.TryGetProperty("feetLine", out JsonElement feet)) data.FeetLine = feet.GetSingle();
            JsonElement joints = root.GetProperty("joints");
            foreach (string name in JointNames)
            {
                if (!joints.TryGetProperty(name, out JsonElement e) || e.GetArrayLength() < 2)
                {
                    GD.PushWarning($"rig.json has no joint '{name}': using the placeholder rig.");
                    return null;
                }
                data.Joints[name] = new Vector2(e[0].GetSingle(), e[1].GetSingle());
            }

            if (root.TryGetProperty("layerOrder", out JsonElement order) && order.ValueKind == JsonValueKind.Array)
            {
                var names = new List<string>();
                foreach (JsonElement item in order.EnumerateArray())
                {
                    string entry = item.GetString() ?? "";
                    names.Add(entry.EndsWith(".png") ? entry.Substring(0, entry.Length - 4) : entry);
                }
                bool complete = names.Count == DrawOrder.Length;
                foreach (string required in DrawOrder) complete &= names.Contains(required);
                if (complete) data.Order = names.ToArray();
            }

            foreach (string name in DrawOrder)
            {
                var texture = GD.Load<Texture2D>(Folder + name + ".png");
                RigLayerImage layer = texture == null ? null : FromTexture(name, texture);
                if (layer == null)
                {
                    GD.PushWarning($"{name}.png is empty or unreadable: using the placeholder rig.");
                    return null;
                }
                data.Layers[name] = layer;
            }
            return data;
        }
        catch (Exception error)
        {
            GD.PushWarning($"Rig art could not be read ({error.Message}): using the placeholder rig.");
            return null;
        }
    }

    static RigLayerImage FromTexture(string name, Texture2D texture)
    {
        Image image = texture.GetImage();
        if (image.IsCompressed()) image.Decompress();
        image.Convert(Image.Format.Rgba8);
        return Crop(name, image.GetData(), image.GetWidth(), image.GetHeight());
    }

    /// <summary>Crops full-canvas straight-alpha pixels to the visible part plus 4 px; null when nothing is visible.</summary>
    public static RigLayerImage Crop(string name, byte[] pixels, int width, int height)
    {
        int minX = width, minY = height, maxX = -1, maxY = -1;
        for (int y = 0; y < height; y++)
        {
            int row = y * width * 4;
            for (int x = 0; x < width; x++)
            {
                if (pixels[row + x * 4 + 3] <= 2) continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
        if (maxX < 0) return null;
        minX = Math.Max(0, minX - 4);
        minY = Math.Max(0, minY - 4);
        maxX = Math.Min(width - 1, maxX + 4);
        maxY = Math.Min(height - 1, maxY + 4);
        int w = maxX - minX + 1, h = maxY - minY + 1;
        var cropped = new byte[w * h * 4];
        for (int y = 0; y < h; y++) Buffer.BlockCopy(pixels, ((minY + y) * width + minX) * 4, cropped, y * w * 4, w * 4);
        return new RigLayerImage { Name = name, Width = w, Height = h, Offset = new Vector2I(minX, minY), Rgba = cropped };
    }

    /// <summary>
    /// Points along the medial line of the tail, from tailRoot to tailTip (bones + 1 points, about equally spaced).
    /// Cross sections of the tail mask are found by the geodesic distance from the root; falls back to a straight line.
    /// </summary>
    public Vector2[] TailPoints(int bones)
    {
        Vector2 root = J("tailRoot"), tip = J("tailTip");
        var straight = new Vector2[bones + 1];
        for (int i = 0; i <= bones; i++) straight[i] = root.Lerp(tip, i / (float)bones);
        if (!Layers.TryGetValue("tail", out RigLayerImage image)) return straight;

        const int Step = 4;
        int gw = (image.Width + Step - 1) / Step, gh = (image.Height + Step - 1) / Step;
        var mask = new bool[gw * gh];
        for (int gy = 0; gy < gh; gy++)
        {
            for (int gx = 0; gx < gw; gx++)
            {
                int px = Math.Min(image.Width - 1, gx * Step + Step / 2), py = Math.Min(image.Height - 1, gy * Step + Step / 2);
                mask[gy * gw + gx] = image.Rgba[(py * image.Width + px) * 4 + 3] > 128;
            }
        }

        int seed = NearestCell(mask, gw, gh, (root - new Vector2(image.Offset.X, image.Offset.Y)) / Step);
        int tipCell = NearestCell(mask, gw, gh, (tip - new Vector2(image.Offset.X, image.Offset.Y)) / Step);
        if (seed < 0 || tipCell < 0) return straight;

        float[] dist = GeodesicDistance(mask, gw, gh, seed);
        float total = dist[tipCell];
        if (float.IsInfinity(total) || total < 3f) return straight;

        var result = (Vector2[])straight.Clone();
        var origin = new Vector2(image.Offset.X, image.Offset.Y);
        for (int i = 1; i < bones; i++)
        {
            float d = total * i / bones;
            Vector2 sum = Vector2.Zero;
            int count = 0;
            for (int c = 0; c < dist.Length; c++)
            {
                if (!mask[c] || Math.Abs(dist[c] - d) > 1.5f) continue;
                sum += new Vector2(c % gw + 0.5f, c / gw + 0.5f);
                count++;
            }
            if (count > 0) result[i] = origin + sum / count * Step;
        }

        for (int pass = 0; pass < 2; pass++)
        {
            var copy = (Vector2[])result.Clone();
            for (int i = 1; i < bones; i++) result[i] = copy[i - 1] * 0.25f + copy[i] * 0.5f + copy[i + 1] * 0.25f;
        }
        result[0] = root;
        result[bones] = tip;
        return result;
    }

    // The masked cell closest to a point (in cells), or -1.
    static int NearestCell(bool[] mask, int gw, int gh, Vector2 point)
    {
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int c = 0; c < mask.Length; c++)
        {
            if (!mask[c]) continue;
            float d = new Vector2(c % gw + 0.5f, c / gw + 0.5f).DistanceSquaredTo(point);
            if (d >= bestDistance) continue;
            bestDistance = d;
            best = c;
        }
        return best;
    }

    // Dijkstra over the masked cells, 8 neighbours.
    static float[] GeodesicDistance(bool[] mask, int gw, int gh, int seed)
    {
        var dist = new float[mask.Length];
        Array.Fill(dist, float.PositiveInfinity);
        dist[seed] = 0f;
        var queue = new PriorityQueue<int, float>();
        queue.Enqueue(seed, 0f);
        while (queue.TryDequeue(out int current, out float known))
        {
            if (known > dist[current]) continue;
            int cx = current % gw, cy = current / gw;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = cx + dx, ny = cy + dy;
                    if (nx < 0 || ny < 0 || nx >= gw || ny >= gh || !mask[ny * gw + nx]) continue;
                    float candidate = known + (dx != 0 && dy != 0 ? 1.4142f : 1f);
                    int n = ny * gw + nx;
                    if (candidate >= dist[n]) continue;
                    dist[n] = candidate;
                    queue.Enqueue(n, candidate);
                }
            }
        }
        return dist;
    }
}
