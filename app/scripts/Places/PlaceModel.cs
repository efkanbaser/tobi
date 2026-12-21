using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Tobi;

/// <summary>A spot where Tobi can stand, sit or lie. X and Y are offsets from the place's anchor, in Tobi sizes.</summary>
public sealed class PlaceSpot
{
    /// <summary>"stand", "sit" or "lie".</summary>
    public string Kind { get; set; } = "stand";
    public double X { get; set; }
    public double Y { get; set; }
}

/// <summary>A kind of place, read from place.json. Width and Height are in Tobi sizes.</summary>
public sealed class PlaceDefinition
{
    public string Type { get; set; } = "";
    public string Image { get; set; } = "";
    public double Width { get; set; }
    public double Height { get; set; }
    public List<PlaceSpot> Spots { get; set; } = new();
    public List<string> States { get; set; } = new();
}

/// <summary>A placed copy of a place. RX and RY are 0-1 within that screen's usable area.</summary>
public sealed class PlaceInstance
{
    public string Id { get; set; } = "";
    public string Type { get; set; } = "";
    public int Screen { get; set; }
    public double RX { get; set; }
    public double RY { get; set; }
    public string State { get; set; } = "";
}

/// <summary>Loads place definitions and placed instances from JSON (camelCase, comments and trailing commas allowed). Pure logic, no Godot types.</summary>
public static class PlaceLibrary
{
    static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static Dictionary<string, PlaceDefinition> LoadDefinitions(string folder)
    {
        return LoadDefinitions(folder, out _);
    }

    /// <summary>Reads every &lt;folder&gt;/&lt;sub&gt;/place.json, keyed by Type. Invalid files are skipped and described in errors.</summary>
    public static Dictionary<string, PlaceDefinition> LoadDefinitions(string folder, out List<string> errors)
    {
        errors = new List<string>();
        var result = new Dictionary<string, PlaceDefinition>();
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return result;

        var directories = new List<string>(Directory.GetDirectories(folder));
        directories.Sort(StringComparer.OrdinalIgnoreCase);
        foreach (string directory in directories)
        {
            string file = Path.Combine(directory, "place.json");
            if (!File.Exists(file)) continue;

            PlaceDefinition definition;
            try
            {
                definition = JsonSerializer.Deserialize<PlaceDefinition>(File.ReadAllText(file), Options);
            }
            catch (Exception e)
            {
                errors.Add(file + ": " + e.Message);
                continue;
            }

            string problem = Validate(definition);
            if (problem != null)
            {
                errors.Add(file + ": " + problem);
                continue;
            }
            if (result.ContainsKey(definition.Type))
            {
                errors.Add(file + ": type \"" + definition.Type + "\" is already defined.");
                continue;
            }
            result[definition.Type] = definition;
        }
        return result;
    }

    /// <summary>Returns an empty list if the file is missing or cannot be read.</summary>
    public static List<PlaceInstance> LoadInstances(string file)
    {
        if (string.IsNullOrEmpty(file) || !File.Exists(file)) return new List<PlaceInstance>();
        try
        {
            var list = JsonSerializer.Deserialize<List<PlaceInstance>>(File.ReadAllText(file), Options);
            if (list == null) return new List<PlaceInstance>();
            list.RemoveAll(p => p == null);
            return list;
        }
        catch (Exception)
        {
            return new List<PlaceInstance>();
        }
    }

    public static void SaveInstances(string file, List<PlaceInstance> list)
    {
        if (string.IsNullOrEmpty(file)) throw new ArgumentException("A file is needed.", nameof(file));
        if (list == null) throw new ArgumentNullException(nameof(list));

        string directory = Path.GetDirectoryName(file);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        string tmp = file + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(list, Options), new UTF8Encoding(false));
        File.Move(tmp, file, true);
    }

    /// <summary>Maps the instance's 0-1 position onto the screen area (values outside 0-1 are clamped).</summary>
    public static IntPoint Anchor(PlaceInstance place, IntRect screenArea)
    {
        double rx = Math.Clamp(place.RX, 0.0, 1.0);
        double ry = Math.Clamp(place.RY, 0.0, 1.0);
        return new IntPoint(
            screenArea.X + (int)Math.Round(rx * screenArea.Width),
            screenArea.Y + (int)Math.Round(ry * screenArea.Height));
    }

    /// <summary>The instance of the given type whose anchor is nearest to <paramref name="from"/>, or null if there is none.</summary>
    public static PlaceInstance NearestOfType(IEnumerable<PlaceInstance> all, string type, Func<PlaceInstance, IntPoint> anchorOf, IntPoint from)
    {
        if (all == null) throw new ArgumentNullException(nameof(all));
        if (anchorOf == null) throw new ArgumentNullException(nameof(anchorOf));

        PlaceInstance best = null;
        long bestDistance = 0;
        foreach (PlaceInstance place in all)
        {
            if (place == null || place.Type != type) continue;
            IntPoint a = anchorOf(place);
            long dx = (long)a.X - from.X;
            long dy = (long)a.Y - from.Y;
            long distance = dx * dx + dy * dy;
            if (best == null || distance < bestDistance)
            {
                best = place;
                bestDistance = distance;
            }
        }
        return best;
    }

    static string Validate(PlaceDefinition definition)
    {
        if (definition == null) return "the file is empty";
        if (string.IsNullOrWhiteSpace(definition.Type)) return "type is missing";
        if (!(definition.Width > 0) || !(definition.Height > 0)) return "width and height must be positive";
        definition.Spots ??= new List<PlaceSpot>();
        definition.States ??= new List<string>();
        foreach (PlaceSpot spot in definition.Spots)
        {
            if (spot == null) return "a spot is empty";
            if (spot.Kind != "stand" && spot.Kind != "sit" && spot.Kind != "lie") return "spot kind must be stand, sit or lie";
        }
        return null;
    }
}
