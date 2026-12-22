using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Tobi;

/// <summary>
/// User-facing text from res://content/strings.json. The language follows the OS locale
/// ("tr" for Turkish, English for everything else); missing keys fall back to English, then to the key itself.
/// </summary>
public static class Strings
{
    const string FilePath = "res://content/strings.json";

    static Dictionary<string, Dictionary<string, string>> languages;
    static string language = "en";

    /// <summary>Looks up a string by key and fills in {0}, {1}, ... with the given arguments.</summary>
    public static string T(string key, params object[] args)
    {
        Load();
        string text = Find(language, key) ?? Find("en", key) ?? key;
        if (args == null || args.Length == 0) return text;
        try
        {
            return string.Format(text, args);
        }
        catch (FormatException)
        {
            return text;
        }
    }

    public static string Language
    {
        get
        {
            Load();
            return language;
        }
    }

    /// <summary>Developer capture only: texts made from now on are in this language.</summary>
    public static void Use(string lang)
    {
        Load();
        language = lang;
    }

    static string Find(string lang, string key) =>
        languages.TryGetValue(lang, out var table) && table.TryGetValue(key, out var text) ? text : null;

    static void Load()
    {
        if (languages != null) return;
        languages = new Dictionary<string, Dictionary<string, string>>();
        language = OS.GetLocaleLanguage() == "tr" ? "tr" : "en";

        var root = JsonFile.Read<Dictionary<string, JsonElement>>(FilePath);
        if (root == null) return;
        foreach (var (lang, block) in root)
        {
            if (block.ValueKind != JsonValueKind.Object) continue;
            var table = new Dictionary<string, string>();
            foreach (var entry in block.EnumerateObject())
            {
                if (entry.Value.ValueKind == JsonValueKind.String) table[entry.Name] = entry.Value.GetString();
            }
            languages[lang] = table;
        }
    }
}
