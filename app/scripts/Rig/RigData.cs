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

    /// <summary>Where the toes bend; placed a little behind the tip of the toes when rig.json does not have them.</summary>
    public static readonly string[] BallNames = { "nearFrontBall", "farFrontBall", "nearHindBall", "farHindBall" };

    public bool Placeholder;
    /// <summary>Back-to-front draw order: layerOrder of rig.json when it is complete, else the order of the brief.</summary>
    public string[] Order = DrawOrder;
    public float FeetLine = 900f;
    /// <summary>The mouth (lowest front point of the muzzle) on the canvas: "mouth" of rig.json.</summary>
    public Vector2 Mouth = new(1662, 336);
    public readonly Dictionary<string, Vector2> Joints = new();
    public readonly Dictionary<string, RigLayerImage> Layers = new();

    /// <summary>The turned heads (content/rig/head/): there when all their pictures and head.json are. Else he is only seen from the side.</summary>
    public const string HeadFolder = "res://content/rig/head/";
    public const int HeadPixels = 512;
    public RigHeadView Quarter, Front;
    public Vector2 HeadCentre;
    public bool HasTurnedHeads => Quarter != null && Front != null && Layers.ContainsKey("neck") && Layers.ContainsKey("neck_back");
    /// <summary>Layers of the side view that are only shown sometimes.</summary>
    public static readonly string[] Extras = { "neck", "neck_back", "tongue" };

    /// <summary>The keyboard he types on (content/keyboard/, made by tools/art/keyboard.py): there when both pictures and the json are.</summary>
    public const string KeyboardFolder = "res://content/keyboard/", Board = "board", BoardDown = "board_down";
    public string KeyboardJson;

    void LoadKeyboard()
    {
        string json = KeyboardFolder + "keyboard.json";
        if (Godot.FileAccess.FileExists(json) && ResourceLoader.Exists(KeyboardFolder + Board + ".png") && ResourceLoader.Exists(KeyboardFolder + BoardDown + ".png"))
        {
            Layers[Board] = FromTexture(Board, GD.Load<Texture2D>(KeyboardFolder + Board + ".png"));
            Layers[BoardDown] = FromTexture(BoardDown, GD.Load<Texture2D>(KeyboardFolder + BoardDown + ".png"));
            KeyboardJson = Godot.FileAccess.GetFileAsString(json);
        }
        else GD.PushWarning("The keyboard is incomplete (content/keyboard): Tobi types without one.");
    }

    /// <summary>Tobi from the front, for the keyboard (content/rig/front/, made by tools/art/rig_front.py).</summary>
    public const string FrontFolder = "res://content/rig/front/";
    public string FrontJson;

    void LoadFront()
    {
        string path = FrontFolder + "front.json";
        if (!Godot.FileAccess.FileExists(path)) return;
        string json = Godot.FileAccess.GetFileAsString(path);
        foreach (string part in RigFront.Files(json))
        {
            if (!ResourceLoader.Exists(FrontFolder + part + ".png"))
            {
                GD.PushWarning($"The front view is incomplete ({part}.png): Tobi types side-on only.");
                return;
            }
            Layers[part] = FromTexture(part, GD.Load<Texture2D>(FrontFolder + part + ".png"));
        }
        FrontJson = json;
    }

    /// <summary>The head for looking back over his shoulder.</summary>
    public const string BackHead = "back_head";

    public static string HeadLayer(int view, string part) => (view == 0 ? "quarter_" : "front_") + part;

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
            if (root.TryGetProperty("mouth", out JsonElement mouth) && mouth.GetArrayLength() >= 2)
                data.Mouth = new Vector2(mouth[0].GetSingle(), mouth[1].GetSingle());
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

            foreach (string name in BallNames)
            {
                if (joints.TryGetProperty(name, out JsonElement e) && e.GetArrayLength() >= 2)
                    data.Joints[name] = new Vector2(e[0].GetSingle(), e[1].GetSingle());
            }
            data.AddMissingBalls();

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
            data.LoadExtras();
            data.LoadKeyboard();
            data.LoadFront();
            return data;
        }
        catch (Exception error)
        {
            GD.PushWarning($"Rig art could not be read ({error.Message}): using the placeholder rig.");
            return null;
        }
    }

    void LoadExtras()
    {
        foreach (string name in Extras)
        {
            if (!ResourceLoader.Exists(Folder + name + ".png")) continue;
            RigLayerImage layer = FromTexture(name, GD.Load<Texture2D>(Folder + name + ".png"));
            if (layer != null) Layers[name] = layer;
        }
        string path = HeadFolder + "head.json";
        if (!Layers.ContainsKey("neck") || !Godot.FileAccess.FileExists(path)) return;
        if (!ResourceLoader.Exists(HeadFolder + BackHead + ".png"))
        {
            GD.PushWarning($"The turned head is incomplete ({BackHead}.png): Tobi is only seen from the side.");
            return;
        }
        Layers[BackHead] = FromTexture(BackHead, GD.Load<Texture2D>(HeadFolder + BackHead + ".png"));
        for (int view = 0; view < 2; view++)
        {
            foreach (string part in RigTurnedHead.Parts)
            {
                string name = HeadLayer(view, part), file = HeadFolder + name + ".png";
                RigLayerImage layer = ResourceLoader.Exists(file) ? FromTexture(name, GD.Load<Texture2D>(file)) : null;
                if (layer == null)
                {
                    GD.PushWarning($"The turned head is incomplete ({name}.png): Tobi is only seen from the side.");
                    return;
                }
                Layers[name] = layer;
            }
        }
        ReadHeads(Godot.FileAccess.GetFileAsString(path));
    }

    public void ReadHeads(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        Vector2 Point(JsonElement from, string name)
        {
            JsonElement e = from.GetProperty(name);
            return new Vector2(e[0].GetSingle(), e[1].GetSingle());
        }
        RigHeadView View(string name)
        {
            JsonElement e = doc.RootElement.GetProperty(name);
            return new RigHeadView { At = Point(e, "at"), EarNear = Point(e, "earNear"), EarFar = Point(e, "earFar"), EyeNear = Point(e, "eyeNear"), EyeFar = Point(e, "eyeFar") };
        }
        HeadCentre = Point(doc.RootElement, "centre");
        Quarter = View("quarter");
        Front = View("front");
    }

    public void AddMissingBalls()
    {
        foreach (string name in BallNames)
        {
            if (!Joints.ContainsKey(name)) Joints[name] = Joints[name.Replace("Ball", "Toe")] + new Vector2(-30, -28);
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

    // The tail as a coarse grid: how far each cell is from the root, measured inside the tail (it curls over itself).
    const int TailStep = 4;
    int tailW, tailH;
    bool[] tailMask;
    float[] tailDistance;
    float tailTotal;
    Vector2 tailOrigin;

    bool MeasureTail()
    {
        if (tailDistance != null) return tailTotal > 0f;
        tailDistance = Array.Empty<float>();
        if (!Layers.TryGetValue("tail", out RigLayerImage image)) return false;
        tailW = (image.Width + TailStep - 1) / TailStep;
        tailH = (image.Height + TailStep - 1) / TailStep;
        tailOrigin = new Vector2(image.Offset.X, image.Offset.Y);
        tailMask = new bool[tailW * tailH];
        for (int gy = 0; gy < tailH; gy++)
        {
            for (int gx = 0; gx < tailW; gx++)
            {
                int px = Math.Min(image.Width - 1, gx * TailStep + TailStep / 2), py = Math.Min(image.Height - 1, gy * TailStep + TailStep / 2);
                tailMask[gy * tailW + gx] = image.Rgba[(py * image.Width + px) * 4 + 3] > 128;
            }
        }
        int seed = NearestCell(tailMask, tailW, tailH, (J("tailRoot") - tailOrigin) / TailStep);
        int tipCell = NearestCell(tailMask, tailW, tailH, (J("tailTip") - tailOrigin) / TailStep);
        if (seed < 0 || tipCell < 0) return false;
        float[] dist = GeodesicDistance(tailMask, tailW, tailH, seed);
        if (float.IsInfinity(dist[tipCell]) || dist[tipCell] < 3f) return false;
        tailDistance = dist;
        tailTotal = dist[tipCell];
        return true;
    }

    /// <summary>
    /// Points along the medial line of the tail, from tailRoot to tailTip (bones + 1 points, about equally spaced).
    /// Cross sections of the tail are found by the distance from the root; falls back to a straight line.
    /// </summary>
    public Vector2[] TailPoints(int bones)
    {
        Vector2 root = J("tailRoot"), tip = J("tailTip");
        var result = new Vector2[bones + 1];
        for (int i = 0; i <= bones; i++) result[i] = root.Lerp(tip, i / (float)bones);
        if (!MeasureTail()) return result;

        for (int i = 1; i < bones; i++)
        {
            float d = tailTotal * i / bones;
            Vector2 sum = Vector2.Zero;
            int count = 0;
            for (int c = 0; c < tailDistance.Length; c++)
            {
                if (!tailMask[c] || Math.Abs(tailDistance[c] - d) > 1.5f) continue;
                sum += new Vector2(c % tailW + 0.5f, c / tailW + 0.5f);
                count++;
            }
            if (count > 0) result[i] = tailOrigin + sum / count * TailStep;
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

    /// <summary>For the skin of the tail: how far along the tail a canvas point is, in bones (0 = root). Null when the tail cannot be measured.</summary>
    public Func<Vector2, float> TailAlong(int bones)
    {
        if (!MeasureTail()) return null;
        // Cells just outside the fur get the value of their neighbours, then everything is smoothed.
        var field = (float[])tailDistance.Clone();
        for (int pass = 0; pass < 24; pass++)
        {
            var next = (float[])field.Clone();
            for (int c = 0; c < field.Length; c++)
            {
                if (!float.IsInfinity(field[c])) continue;
                float mean = Around(field, c, out int found);
                if (found > 0) next[c] = mean;
            }
            field = next;
        }
        for (int pass = 0; pass < 4; pass++)
        {
            var next = (float[])field.Clone();
            for (int c = 0; c < field.Length; c++)
            {
                float mean = Around(field, c, out int found);
                if (found > 0 && !float.IsInfinity(field[c])) next[c] = mean;
            }
            field = next;
        }
        return point =>
        {
            Vector2 cell = (point - tailOrigin) / TailStep;
            int x = Math.Clamp((int)cell.X, 0, tailW - 1), y = Math.Clamp((int)cell.Y, 0, tailH - 1);
            float d = field[y * tailW + x];
            return float.IsInfinity(d) ? 0f : d / tailTotal * bones;
        };
    }

    // Mean of the known cells in the 3 x 3 square around a cell of the tail grid.
    float Around(float[] field, int cell, out int found)
    {
        int cx = cell % tailW, cy = cell / tailW;
        float sum = 0f;
        found = 0;
        for (int y = Math.Max(0, cy - 1); y <= Math.Min(tailH - 1, cy + 1); y++)
        {
            for (int x = Math.Max(0, cx - 1); x <= Math.Min(tailW - 1, cx + 1); x++)
            {
                float d = field[y * tailW + x];
                if (float.IsInfinity(d)) continue;
                sum += d;
                found++;
            }
        }
        return found > 0 ? sum / found : 0f;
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
