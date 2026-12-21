using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Tobi;

/// <summary>One icon in a saved layout.</summary>
public sealed class SavedIcon
{
    public string Id { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
}

/// <summary>A saved desktop layout: when it was taken, the flags it was taken with, and where each icon was.</summary>
public sealed class SavedLayout
{
    public string SavedAtUtc { get; set; } = "";
    public uint LayoutFlags { get; set; }
    public List<SavedIcon> Icons { get; set; } = new();
}

/// <summary>
/// Saves and restores icon layouts as layout-first.json, layout-last.json, layout-remembered.json and
/// layout-designed.json (the layout the user designed, "my layout", which a tidy aims for)
/// in one folder. Writes go to a .tmp file first and are then moved over the old file.
/// </summary>
public sealed class LayoutStore
{
    static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    readonly string folder;

    public LayoutStore(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) throw new ArgumentException("A folder is needed.", nameof(folder));
        this.folder = folder;
    }

    public bool Exists(string name) => File.Exists(PathFor(name));

    public void Save(string name, SavedLayout layout)
    {
        if (layout == null) throw new ArgumentNullException(nameof(layout));
        string path = PathFor(name);
        Directory.CreateDirectory(folder);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(layout, Options), new UTF8Encoding(false));
        File.Move(tmp, path, true);
    }

    /// <summary>Returns null if the file is missing or cannot be read.</summary>
    public SavedLayout Load(string name)
    {
        string path = PathFor(name);
        if (!File.Exists(path)) return null;
        try
        {
            SavedLayout layout = JsonSerializer.Deserialize<SavedLayout>(File.ReadAllText(path), Options);
            if (layout == null) return null;
            layout.Icons ??= new List<SavedIcon>();
            return layout;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Target positions for the current icons. An icon found by Id gets its saved position;
    /// icons that are not in the layout keep their current position.
    /// </summary>
    public static IntPoint[] Apply(SavedLayout layout, IReadOnlyList<TidyItem> current)
    {
        if (layout == null) throw new ArgumentNullException(nameof(layout));
        if (current == null) throw new ArgumentNullException(nameof(current));

        var saved = new Dictionary<string, SavedIcon>();
        if (layout.Icons != null)
        {
            foreach (SavedIcon icon in layout.Icons)
            {
                if (icon == null || icon.Id == null || saved.ContainsKey(icon.Id)) continue;
                saved[icon.Id] = icon;
            }
        }

        var targets = new IntPoint[current.Count];
        for (int i = 0; i < current.Count; i++)
        {
            TidyItem item = current[i];
            if (item.Id != null && saved.TryGetValue(item.Id, out SavedIcon found))
            {
                targets[i] = new IntPoint(found.X, found.Y);
            }
            else
            {
                targets[i] = item.Position;
            }
        }
        return targets;
    }

    public static SavedLayout Capture(IReadOnlyList<TidyItem> items, uint flags, DateTime utcNow)
    {
        if (items == null) throw new ArgumentNullException(nameof(items));

        var layout = new SavedLayout
        {
            SavedAtUtc = utcNow.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            LayoutFlags = flags,
        };
        foreach (TidyItem item in items)
        {
            layout.Icons.Add(new SavedIcon { Id = item.Id ?? "", X = item.Position.X, Y = item.Position.Y });
        }
        return layout;
    }

    string PathFor(string name)
    {
        if (name != "first" && name != "last" && name != "remembered" && name != "designed")
        {
            throw new ArgumentException("The layout name must be first, last, remembered or designed.", nameof(name));
        }
        return Path.Combine(folder, "layout-" + name + ".json");
    }
}
