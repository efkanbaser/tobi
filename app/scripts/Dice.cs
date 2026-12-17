using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tobi;

/// <summary>
/// A number that is a range. In settings.json it can be written as a plain number (fixed value),
/// as [min, max], or as {"min": ..., "max": ...}.
/// </summary>
public readonly struct RangeValue
{
    public double Min { get; }
    public double Max { get; }

    public RangeValue(double min, double max)
    {
        if (min > max) (min, max) = (max, min);
        Min = min;
        Max = max;
    }

    public double Mid => (Min + Max) / 2;

    public static implicit operator RangeValue(double value) => new(value, value);
}

public sealed class RangeValueConverter : JsonConverter<RangeValue>
{
    public override RangeValue Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
                return Checked(reader.GetDouble(), reader.GetDouble());
            case JsonTokenType.StartArray:
            {
                var list = new List<double>();
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    if (reader.TokenType != JsonTokenType.Number) throw new JsonException("A range array may only contain numbers.");
                    list.Add(reader.GetDouble());
                }
                if (list.Count != 2) throw new JsonException($"A range array needs exactly two numbers [min, max], got {list.Count}.");
                return Checked(list[0], list[1]);
            }
            case JsonTokenType.StartObject:
            {
                double min = 0, max = 0;
                bool hasMin = false, hasMax = false;
                while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                {
                    if (reader.TokenType != JsonTokenType.PropertyName) throw new JsonException("Unexpected token in a range object.");
                    string name = reader.GetString() ?? "";
                    reader.Read();
                    if (string.Equals(name, "min", StringComparison.OrdinalIgnoreCase)) { min = Number(ref reader, name); hasMin = true; }
                    else if (string.Equals(name, "max", StringComparison.OrdinalIgnoreCase)) { max = Number(ref reader, name); hasMax = true; }
                    else throw new JsonException($"Unknown property \"{name}\" in a range object; only \"min\" and \"max\" are allowed.");
                }
                if (!hasMin || !hasMax) throw new JsonException("A range object needs both \"min\" and \"max\".");
                return Checked(min, max);
            }
            default:
                throw new JsonException("A range must be a number, [min, max] or {\"min\":..., \"max\":...}.");
        }
    }

    static double Number(ref Utf8JsonReader reader, string name)
    {
        if (reader.TokenType != JsonTokenType.Number) throw new JsonException($"\"{name}\" in a range must be a number.");
        return reader.GetDouble();
    }

    static RangeValue Checked(double min, double max)
    {
        if (double.IsNaN(min) || double.IsNaN(max) || double.IsInfinity(min) || double.IsInfinity(max))
            throw new JsonException("A range must use finite numbers.");
        if (min > max) throw new JsonException($"A range minimum ({min}) is larger than its maximum ({max}).");
        return new RangeValue(min, max);
    }

    public override void Write(Utf8JsonWriter writer, RangeValue value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.Min);
        writer.WriteNumberValue(value.Max);
        writer.WriteEndArray();
    }
}

/// <summary>All randomness goes through here: ranges with a bell curve, weighted choice and boredom memory.</summary>
public static class Dice
{
    static readonly Random Rng = new();

    public static double Range(double min, double max) => min + Rng.NextDouble() * (max - min);

    /// <summary>Bell-shaped value inside [min, max] (mean of two uniform draws): mostly in the middle, rarely at the edges.</summary>
    public static double Roll(RangeValue r) => r.Min + (Rng.NextDouble() + Rng.NextDouble()) * 0.5 * (r.Max - r.Min);

    /// <summary>Evenly distributed value inside [min, max].</summary>
    public static double Uniform(RangeValue r) => r.Min + Rng.NextDouble() * (r.Max - r.Min);

    /// <summary>Bell-shaped whole number (milliseconds).</summary>
    public static long RollMs(RangeValue r) => (long)Math.Round(Roll(r));

    /// <summary>Integer from 0 to count-1.</summary>
    public static int Int(int count) => count <= 1 ? 0 : Rng.Next(count);

    /// <summary>Returns true with the given probability (0-1).</summary>
    public static bool Chance(double probability) => Rng.NextDouble() < probability;

    /// <summary>Weighted choice: returns the index of the chosen weight. Zero and negative weights never win.</summary>
    public static int Pick(IReadOnlyList<double> weights)
    {
        double total = 0;
        for (int i = 0; i < weights.Count; i++) if (weights[i] > 0) total += weights[i];
        if (total <= 0) return Int(weights.Count);
        double r = Rng.NextDouble() * total;
        int last = 0;
        for (int i = 0; i < weights.Count; i++)
        {
            if (weights[i] <= 0) continue;
            last = i;
            r -= weights[i];
            if (r < 0) return i;
        }
        return last;
    }

    /// <summary>Weighted choice over (option, weight) pairs.</summary>
    public static T Pick<T>((T Option, double Weight)[] options)
    {
        var weights = new double[options.Length];
        for (int i = 0; i < options.Length; i++) weights[i] = options[i].Weight;
        return options[Pick(weights)].Option;
    }
}

/// <summary>
/// Remembers what was chosen and when. A choice made recently has its weight multiplied by a factor
/// that fades back to 1 over a memory window, so the same thing does not come up back to back.
/// </summary>
public sealed class Boredom
{
    readonly BoredomSettings config;
    readonly Dictionary<string, long> chosenAt = new();
    readonly Dictionary<string, long> memory = new();

    public Boredom(BoredomSettings config)
    {
        this.config = config ?? new BoredomSettings();
    }

    /// <summary>1 = not bored of it at all; the factor from settings = just chosen.</summary>
    public double Factor(string key, long now)
    {
        if (!chosenAt.TryGetValue(key, out long at)) return 1;
        double span = Math.Max(1, memory[key]);
        double k = Math.Clamp((now - at) / span, 0.0, 1.0);
        double f = Math.Clamp(config.Factor, 0.0, 1.0);
        return f + (1 - f) * k;
    }

    public void Remember(string key, long now)
    {
        chosenAt[key] = now;
        memory[key] = Dice.RollMs(config.MemoryMs);
    }

    /// <summary>Picks a key by weight (reduced for recent choices) and remembers it. A key equal to "avoid" is only chosen if nothing else can be.</summary>
    public string Pick(long now, IReadOnlyDictionary<string, double> weights, string avoid = null)
    {
        if (weights == null || weights.Count == 0) return null;
        var keys = new List<string>();
        var adjusted = new List<double>();
        foreach (var pair in weights)
        {
            if (pair.Value <= 0 || pair.Key == avoid) continue;
            keys.Add(pair.Key);
            adjusted.Add(pair.Value * Factor(pair.Key, now));
        }
        string chosen;
        if (keys.Count == 0)
        {
            chosen = null;
            foreach (var pair in weights)
            {
                if (pair.Value > 0) { chosen = pair.Key; break; }
            }
            if (chosen == null) return null;
        }
        else
        {
            chosen = keys[Dice.Pick(adjusted)];
        }
        Remember(chosen, now);
        return chosen;
    }
}

/// <summary>
/// Shuffle bag: no option repeats until each has come up once. No longer used by the behavior (weighted choice with boredom replaced it).
/// </summary>
public sealed class ShuffleBag
{
    readonly int[] order;
    int remaining, last = -1;

    public ShuffleBag(int count)
    {
        order = new int[Math.Max(1, count)];
        for (int i = 0; i < order.Length; i++) order[i] = i;
    }

    public int Pick()
    {
        if (remaining == 0) remaining = order.Length;
        int i = Dice.Int(remaining);
        if (order[i] == last && remaining > 1) i = (i + 1 + Dice.Int(remaining - 1)) % remaining;
        last = order[i];
        order[i] = order[--remaining];
        order[remaining] = last;
        return last;
    }
}
