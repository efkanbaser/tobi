using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Tobi;

/// <summary>One option of a decision: its base weight, what the brain and boredom did to it, and the weight the dice really used.</summary>
public sealed class DecisionOption
{
    public string Name = "";
    public double Base, Factor = 1, BoredomFactor = 1, Final;
    /// <summary>The main factors, e.g. "energy x1.20, brave x0.90".</summary>
    public string Why = "";
    /// <summary>The same factors for the diary: "energy.high" (it counts because there is much of it), "brave.low", "mood.curious".</summary>
    public List<(string Name, double Factor)> Reasons = new();
}

/// <summary>One line of the "Why did he do that?" log: a decision with its options, or a notable event.</summary>
public sealed class LogEntry
{
    public DateTime Time;
    public bool IsEvent;
    public string Title = "";
    public string Note = "";
    public string Picked = "";
    public List<DecisionOption> Options = new();
}

/// <summary>What is saved in user://brain.json.</summary>
public sealed class BrainSave
{
    public Dictionary<string, double> Needs { get; set; } = new();
    /// <summary>UTC time of the save (round-trip format).</summary>
    public string SavedUtc { get; set; } = "";
}

/// <summary>
/// Tobi's inner world. Plain C#, no Godot nodes.
///
/// Needs (0-1): energy, curiosity, play, attention. They drift over time (settings brain.driftAwakePerMin / driftAsleepPerMin,
/// rolled once per app start) and change on events (brain.events). More needs (hunger, thirst) can be added to NeedNames later.
/// Personality (0-1, set by the user): energetic, brave, clingy. Mood of the day: rolled once per local calendar day.
/// Alertness: a factor from the local time (brain.rhythm).
///
/// Everything turns into multipliers in one place (OptionFactor, ChanceFactor, WalkIntervalMs, SleepIdleMs).
/// Each final multiplier is limited to brain.minFactor..maxFactor. Every decision is written to the log with its reasons.
/// </summary>
public sealed class Brain
{
    /// <summary>The needs, in display order.</summary>
    public static readonly string[] NeedNames = { "energy", "curiosity", "play", "attention" };

    const string SavePath = "user://brain.json";
    const long MaxTickMs = 5000;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    readonly BrainSettings cfg;
    readonly UserPrefs prefs;
    readonly Dictionary<string, double> needs = new();
    readonly Dictionary<string, double> driftAwake = new();
    readonly Dictionary<string, double> driftAsleep = new();
    readonly List<LogEntry> log = new();
    long lastTick = -1, nextSlow, nextSave;
    double alertness = 1;
    string mood = "";
    string moodDate = "";
    string nextNote = "";

    /// <summary>What he did and why, in words (the Why window).</summary>
    public Diary Diary { get; } = new();

    /// <summary>Grows with every log entry; the Why window redraws when it changes.</summary>
    public int Version { get; private set; }
    public string Mood => mood;
    public double Alertness => alertness;
    public double Energetic => Clamp01(prefs.Energetic ?? (cfg.Personality?.Energetic ?? 0.5));
    public double Brave => Clamp01(prefs.Brave ?? (cfg.Personality?.Brave ?? 0.5));
    public double Clingy => Clamp01(prefs.Clingy ?? (cfg.Personality?.Clingy ?? 0.5));

    public Brain(BrainSettings config, UserPrefs userPrefs)
    {
        cfg = config ?? new BrainSettings();
        prefs = userPrefs ?? new UserPrefs();
        foreach (string name in NeedNames)
        {
            needs[name] = Clamp01(Lookup(cfg.Start, name, 0.5));
            driftAwake[name] = RollRate(cfg.DriftAwakePerMin, name);
            driftAsleep[name] = RollRate(cfg.DriftAsleepPerMin, name);
        }
        Restore();
        EnsureMood(true);
        alertness = ComputeAlertness();
    }

    // ---------------------------------------------------------------- small helpers

    static double Clamp01(double v) => double.IsNaN(v) ? 0.5 : Math.Max(0.0, Math.Min(1.0, v));

    static double Lookup(Dictionary<string, double> table, string key, double fallback) =>
        table != null && table.TryGetValue(key, out double v) ? v : fallback;

    static double RollRate(Dictionary<string, RangeValue> table, string key) =>
        table != null && table.TryGetValue(key, out RangeValue r) ? Dice.Roll(r) : 0;

    static string Num(double v) => v.ToString("0.00", Inv);

    /// <summary>Limits a final multiplier to brain.minFactor..maxFactor.</summary>
    double Limit(double v)
    {
        double lo = Math.Min(cfg.MinFactor, cfg.MaxFactor), hi = Math.Max(cfg.MinFactor, cfg.MaxFactor);
        return Math.Max(lo, Math.Min(hi, v));
    }

    /// <summary>A product of named terms that remembers the terms that matter (not close to 1).</summary>
    sealed class FactorList
    {
        public double Value = 1;
        readonly StringBuilder text = new();
        public readonly List<(string Name, double Factor)> Reasons = new();

        /// <summary>low: this counts when there is little of it (the formula falls).</summary>
        public void Add(string name, double f, bool low = false)
        {
            Value *= f;
            Reasons.Add((name + (low ? ".low" : ".high"), f));
            if (Math.Abs(f - 1) <= 0.02) return;
            if (text.Length > 0) text.Append(", ");
            text.Append(name).Append(" x").Append(Num(f));
        }

        public override string ToString() => text.ToString();
    }

    double Finish(FactorList f, out string why)
    {
        double raw = f.Value, v = Limit(raw);
        why = f.ToString();
        if (Math.Abs(v - raw) > 0.0001) why += (why.Length > 0 ? " " : "") + "[limited to x" + Num(v) + "]";
        return v;
    }

    // ---------------------------------------------------------------- needs

    public double Need(string name) => needs.TryGetValue(name, out double v) ? v : 0.5;

    public void SetNeed(string name, double value)
    {
        if (needs.ContainsKey(name)) needs[name] = Clamp01(value);
    }

    /// <summary>A fresh start: needs as on the very first day, a new mood, and a character in the middle.</summary>
    public void Reset()
    {
        foreach (string name in NeedNames) needs[name] = Clamp01(Lookup(cfg.Start, name, 0.5));
        prefs.Energetic = prefs.Brave = prefs.Clingy = null;
        mood = "";
        LogEvent("Fresh start", "");
        Diary.Tell("fresh");
        EnsureMood(false);
        Save();
    }

    /// <summary>Applies the need changes of an event (settings brain.events). Unknown events do nothing.</summary>
    public void Event(string name)
    {
        if (cfg.Events == null || !cfg.Events.TryGetValue(name, out var deltas) || deltas == null) return;
        foreach (var pair in deltas)
        {
            if (needs.ContainsKey(pair.Key)) needs[pair.Key] = Clamp01(needs[pair.Key] + pair.Value);
        }
    }

    double MoodFactor(string key)
    {
        if (mood.Length == 0 || cfg.Mood == null || cfg.Mood.Factors == null) return 1;
        if (cfg.Mood.Factors.TryGetValue(mood, out var table) && table != null && table.TryGetValue(key, out double v)) return v;
        return 1;
    }

    void Drift(double minutes, bool asleep)
    {
        foreach (string name in NeedNames)
        {
            double rate = asleep ? driftAsleep[name] : driftAwake[name];
            double mul = MoodFactor((rate >= 0 ? "drift." : "drain.") + name);
            needs[name] = Clamp01(needs[name] + rate * mul * minutes);
        }
    }

    /// <summary>Called every frame. Moves the needs, checks the date and the time of day once a second, saves now and then.</summary>
    public void Tick(long now, bool asleep)
    {
        if (lastTick < 0)
        {
            lastTick = now;
            nextSlow = now + 1000;
            nextSave = now + Math.Max(5000, cfg.SaveEveryMs);
            return;
        }
        long dt = Math.Max(0, Math.Min(MaxTickMs, now - lastTick));
        lastTick = now;
        if (dt > 0) Drift(dt / 60000.0, asleep);
        if (now >= nextSlow)
        {
            nextSlow = now + 1000;
            EnsureMood(false);
            alertness = ComputeAlertness();
        }
        if (now >= nextSave)
        {
            nextSave = now + Math.Max(5000, cfg.SaveEveryMs);
            Save();
        }
    }

    // ---------------------------------------------------------------- saving

    public void Save()
    {
        var data = new BrainSave { SavedUtc = DateTime.UtcNow.ToString("o", Inv) };
        foreach (string name in NeedNames) data.Needs[name] = needs[name];
        JsonFile.Write(SavePath, data);
    }

    // Restores the needs of the last run. The time the app was closed counts as sleep (energy recovers), at most brain.catchUpMaxMs.
    void Restore()
    {
        BrainSave saved = JsonFile.Read<BrainSave>(SavePath);
        if (saved == null || saved.Needs == null) return;
        foreach (string name in NeedNames)
        {
            if (saved.Needs.TryGetValue(name, out double v) && !double.IsNaN(v) && !double.IsInfinity(v)) needs[name] = Clamp01(v);
        }
        if (!DateTime.TryParse(saved.SavedUtc, Inv, DateTimeStyles.RoundtripKind, out DateTime then)) return;
        double ms = (DateTime.UtcNow - then.ToUniversalTime()).TotalMilliseconds;
        ms = Math.Max(0.0, Math.Min(cfg.CatchUpMaxMs, ms));
        Drift(ms / 60000.0, true);
    }

    // ---------------------------------------------------------------- mood of the day and daily rhythm

    void EnsureMood(bool initial)
    {
        string today = DateTime.Now.ToString("yyyy-MM-dd", Inv);
        if (mood.Length > 0 && moodDate == today) return;
        var weights = cfg.Mood?.Weights;
        if (initial && prefs.MoodDate == today && !string.IsNullOrEmpty(prefs.Mood)
            && weights != null && weights.ContainsKey(prefs.Mood))
        {
            mood = prefs.Mood;
            moodDate = today;
            return;
        }
        mood = RollMood();
        moodDate = today;
        prefs.Mood = mood;
        prefs.MoodDate = today;
        prefs.Save();
        var note = new StringBuilder("weights: ");
        if (weights != null)
        {
            bool first = true;
            foreach (var pair in weights)
            {
                if (!first) note.Append(", ");
                note.Append(pair.Key).Append(' ').Append(pair.Value.ToString("0.#", Inv));
                first = false;
            }
        }
        LogEvent("Mood of the day: " + mood, note.ToString());
        Diary.Tell("mood", null, mood);
    }

    string RollMood()
    {
        var weights = cfg.Mood?.Weights;
        if (weights == null || weights.Count == 0) return "calm";
        var keys = new List<string>(weights.Keys);
        var values = new List<double>();
        foreach (string key in keys) values.Add(weights[key]);
        return keys[Dice.Pick(values)];
    }

    double ComputeAlertness()
    {
        var points = cfg.Rhythm;
        if (points == null || points.Length == 0) return 1;
        var list = new List<(double H, double F)>();
        foreach (double[] p in points)
        {
            if (p != null && p.Length >= 2) list.Add((p[0], p[1]));
        }
        if (list.Count == 0) return 1;
        if (list.Count == 1) return list[0].F;
        list.Sort((a, b) => a.H.CompareTo(b.H));
        double hour = DateTime.Now.TimeOfDay.TotalHours;
        var first = list[0];
        var last = list[list.Count - 1];
        if (hour < first.H) hour += 24;
        list.Add((first.H + 24, first.F));   // wraps around midnight
        for (int i = 0; i + 1 < list.Count; i++)
        {
            var a = list[i];
            var b = list[i + 1];
            if (hour < a.H || hour > b.H) continue;
            double span = b.H - a.H;
            return span <= 0 ? b.F : a.F + (b.F - a.F) * (hour - a.H) / span;
        }
        return last.F;
    }

    // ---------------------------------------------------------------- the multipliers

    /// <summary>The brain's multiplier for one option of a decision (already limited). why lists the main factors.</summary>
    double OptionFactor(string decision, string option, out string why, out List<(string Name, double Factor)> reasons)
    {
        var f = new FactorList();
        double e = Need("energy"), c = Need("curiosity"), p = Need("play"), a = Need("attention");
        switch (decision)
        {
            case "window":
            case "windowAfterWalk":
                // jump x (0.4+energy) x (0.6+0.8*brave) x (0.6+0.8*curiosity) x alertness x mood
                if (option == "jump")
                {
                    f.Add("energy", 0.4 + e);
                    f.Add("brave", 0.6 + 0.8 * Brave);
                    f.Add("curiosity", 0.6 + 0.8 * c);
                    f.Add("rhythm", alertness);
                    f.Add("mood", MoodFactor("jump"));
                }
                else if (option == "climb")                                                        // climb x (0.4+energy) x (0.6+0.8*brave) x (0.5+play)
                {
                    f.Add("energy", 0.4 + e);
                    f.Add("brave", 0.6 + 0.8 * Brave);
                    f.Add("play", 0.5 + p);
                }
                else if (option == "walkUnder") f.Add("curiosity", 0.6 + 0.8 * c);                 // walkUnder x (0.6+0.8*curiosity)
                else if (option == "lookStay") f.Add("brave", 1.3 - 0.6 * Brave, true);                  // lookStay x (1.3-0.6*brave)
                else if (option == "ignore")                                                       // ignore x (1.6-curiosity) x (1.5-energy) x mood
                {
                    f.Add("curiosity", 1.6 - c, true);
                    f.Add("energy", 1.5 - e, true);
                    f.Add("mood", MoodFactor("ignore"));
                }
                break;
            case "tidyMethod":
                // swat x (0.5+play): the playful Tobi swats icons more often (carry is the base weight).
                if (option == "swat") f.Add("play", 0.5 + p);
                break;
            case "mouse":
                if (option == "swat")                                                              // swat x (0.4+1.2*play) x mood
                {
                    f.Add("play", 0.4 + 1.2 * p);
                    f.Add("mood", MoodFactor("swat"));
                }
                else if (option == "watch") f.Add("curiosity", 0.6 + 0.8 * c);                     // watch x (0.6+0.8*curiosity)
                else if (option == "hunt")                                                         // hunt x (0.3+play) x (0.6+0.8*energy)
                {
                    f.Add("play", 0.3 + p);
                    f.Add("energy", 0.6 + 0.8 * e);
                }
                else if (option == "ignore")                                                       // ignore x (1.5-play) x mood
                {
                    f.Add("play", 1.5 - p, true);
                    f.Add("mood", MoodFactor("ignore"));
                }
                break;
            case "sleepStyle":
                if (option == "curl") f.Add("energy", 1.3 - 0.6 * e, true);                              // curl x (1.3-0.6*energy)
                else if (option == "belly")                                                        // belly x (0.5+attention) x mood
                {
                    f.Add("attention", 0.5 + a);
                    f.Add("mood", MoodFactor("belly"));
                }
                else if (option == "loaf") f.Add("brave", 0.7 + 0.6 * Brave);                      // loaf x (0.7+0.6*brave)
                break;
            case "typing":
                if (option == "accompany")                                                         // accompany x (0.5+0.5*attention+0.5*clingy) x mood
                {
                    f.Add("attention+clingy", 0.5 + 0.5 * a + 0.5 * Clingy);
                    f.Add("mood", MoodFactor("accompany"));
                }
                else if (option == "ignore")                                                       // ignore x (1.5-clingy) x mood
                {
                    f.Add("clingy", 1.5 - Clingy, true);
                    f.Add("mood", MoodFactor("ignore"));
                }
                break;
            case "idle":
                if (option == "stretch") f.Add("energy", 1.4 - e, true);                                 // stretch x (1.4-energy)
                else if (option == "roll") f.Add("play", 0.5 + p);                                 // roll x (0.5+play)
                else if (option == "knead") f.Add("clingy", 0.6 + 0.8 * Clingy);                   // knead x (0.6+0.8*clingy)
                break;
            case "rare":
                // zoomies x (0.3+energy) x (0.4+play) x alertness x (0.6+0.8*energetic)
                if (option == "zoomies")
                {
                    f.Add("energy", 0.3 + e);
                    f.Add("play", 0.4 + p);
                    f.Add("rhythm", alertness);
                    f.Add("energetic", 0.6 + 0.8 * Energetic);
                }
                else if (option == "startle")                                                      // startle x (0.5+curiosity) x (1.3-0.6*brave)
                {
                    f.Add("curiosity", 0.5 + c);
                    f.Add("brave", 1.3 - 0.6 * Brave, true);
                }
                else if (option == "tailChase")                                                    // tailChase x (0.3+play) x (0.4+energy)
                {
                    f.Add("play", 0.3 + p);
                    f.Add("energy", 0.4 + e);
                }
                else if (option == "climb")                                                        // climb x (0.4+energy) x (0.4+play) x (0.6+0.8*energetic)
                {
                    f.Add("energy", 0.4 + e);
                    f.Add("play", 0.4 + p);
                    f.Add("energetic", 0.6 + 0.8 * Energetic);
                }
                else if (option == "jumpOff") f.Add("curiosity", 0.6 + c);                         // jumpOff x (0.6+curiosity); only offered when he sits on a window
                break;
            case "gait":
                if (option == "sniff") f.Add("curiosity", 0.6 + 0.8 * c);                          // sniff x (0.6+0.8*curiosity)
                else if (option == "trot")                                                         // trot x (0.3+1.2*energy) x alertness x (0.6+0.8*energetic)
                {
                    f.Add("energy", 0.3 + 1.2 * e);
                    f.Add("rhythm", alertness);
                    f.Add("energetic", 0.6 + 0.8 * Energetic);
                }
                break;
        }
        reasons = f.Reasons;
        return Finish(f, out why);
    }

    /// <summary>The brain's multiplier for the chance of an event.</summary>
    double ChanceFactor(string decision, out string why, out List<(string Name, double Factor)> reasons)
    {
        var f = new FactorList();
        if (decision == "backOut") f.Add("brave", 1.6 - 1.2 * Brave, true);               // back-out chance x (1.6-1.2*brave)
        else if (decision == "walkPause") f.Add("energy", 1.5 - Need("energy"), true);    // pause chance x (1.5-energy)
        else if (decision == "slowBlink")                                           // slow blink chance x (0.6+0.8*attention) x (0.6+0.8*clingy)
        {
            f.Add("attention", 0.6 + 0.8 * Need("attention"));
            f.Add("clingy", 0.6 + 0.8 * Clingy);
        }
        reasons = f.Reasons;
        return Finish(f, out why);
    }

    /// <summary>Weight of one option after the brain (base x factor), without logging.</summary>
    public double Weight(string decision, string option, double baseWeight)
    {
        if (baseWeight <= 0) return 0;
        return baseWeight * OptionFactor(decision, option, out _, out _);
    }

    /// <summary>
    /// Scalar multipliers by name: "walkInterval" (multiplies the walk interval: mood / (energy x rhythm x energetic)),
    /// "pauseChance", "backOut". Unknown names give 1.
    /// </summary>
    public double Factor(string key)
    {
        switch (key)
        {
            case "walkInterval": return WalkIntervalFactor(out _);
            case "pauseChance": return ChanceFactor("walkPause", out _, out _);
            case "backOut": return ChanceFactor("backOut", out _, out _);
            default: return 1;
        }
    }

    double WalkIntervalFactor(out string why)
    {
        // The interval gets shorter with energy, alertness and an energetic personality, and longer with the mood's walkInterval.
        var f = new FactorList();
        f.Add("energy", 0.5 + Need("energy"));
        f.Add("rhythm", alertness);
        f.Add("energetic", 0.6 + 0.8 * Energetic);
        double speedUp = Limit(f.Value);
        double moodLong = Limit(MoodFactor("walkInterval"));
        double total = Limit(moodLong / speedUp);   // the final ratio is clamped too, not only its parts
        why = "walks come x" + Num(speedUp) + " as often (" + f + ")" + (Math.Abs(moodLong - 1) > 0.02 ? ", mood makes it x" + Num(moodLong) + " longer" : "")
            + ", interval x" + Num(total);
        return total;
    }

    /// <summary>The time until the next free walk: the settings interval divided by (0.5+energy) x alertness x (0.6+0.8*energetic), times the mood's walkInterval.</summary>
    public long WalkIntervalMs(long baseMs)
    {
        double k = WalkIntervalFactor(out string why);
        long ms = (long)Math.Round(baseMs * k);
        nextNote = "walk interval " + (baseMs / 1000.0).ToString("0.0", Inv) + " s -> " + (ms / 1000.0).ToString("0.0", Inv) + " s: " + why;
        return ms;
    }

    /// <summary>The automatic sleep threshold: the rolled idle time x (0.5+energy) x alertness, kept inside brain.sleepIdleMinMs..sleepIdleMaxMs.</summary>
    public long SleepIdleMs(long baseMs)
    {
        double v = baseMs * (0.5 + Need("energy")) * alertness;
        double lo = Math.Min(cfg.SleepIdleMinMs, cfg.SleepIdleMaxMs), hi = Math.Max(cfg.SleepIdleMinMs, cfg.SleepIdleMaxMs);
        return (long)Math.Round(Math.Max(lo, Math.Min(hi, v)));
    }

    // ---------------------------------------------------------------- decisions (with the log)

    /// <summary>
    /// Picks one key: base weight x brain factor, then the boredom memory (inside Boredom.Pick). Writes the reasons to the log.
    /// A key equal to avoid is only chosen if nothing else can be.
    /// </summary>
    public string Decide(string decision, IReadOnlyDictionary<string, double> baseWeights, Boredom boredom, long now, string avoid = null)
    {
        if (baseWeights == null || baseWeights.Count == 0 || boredom == null) return null;
        var entry = new LogEntry { Time = DateTime.Now, Title = decision, Note = decision == "gait" ? TakeNote() : "" };
        var weights = new Dictionary<string, double>();
        foreach (var pair in baseWeights)
        {
            var option = new DecisionOption { Name = pair.Key, Base = pair.Value };
            if (pair.Value > 0)
            {
                option.Factor = OptionFactor(decision, pair.Key, out string why, out option.Reasons);
                option.Why = why;
                option.BoredomFactor = boredom.Factor(pair.Key, now);
            }
            weights[pair.Key] = pair.Value * option.Factor;
            if (avoid != null && pair.Key == avoid)
            {
                option.Final = 0;
                option.Why += (option.Why.Length > 0 ? ", " : "") + "same as last time, skipped";
            }
            else
            {
                option.Final = pair.Value * option.Factor * option.BoredomFactor;
            }
            entry.Options.Add(option);
        }
        string picked = boredom.Pick(now, weights, avoid);
        entry.Picked = picked ?? "";
        AddLog(entry);
        TellDiary(entry);
        return picked;
    }

    /// <summary>Rolls a chance (base chance x brain factor, at most 1) and logs it. Decisions: backOut, walkPause, slowBlink, or any name without a factor.</summary>
    public bool Chance(string decision, double baseChance)
    {
        double k = ChanceFactor(decision, out string why, out var reasons);
        double p = Math.Max(0.0, Math.Min(1.0, baseChance * k));
        bool yes = Dice.Chance(p);
        var entry = new LogEntry { Time = DateTime.Now, Title = decision, Picked = yes ? "yes" : "no" };
        entry.Options.Add(new DecisionOption { Name = "yes", Base = baseChance, Factor = k, Final = p, Why = why });
        entry.Options.Add(new DecisionOption { Name = "no", Base = 1 - baseChance, Final = 1 - p });
        AddLog(entry);
        if (yes) Diary.Decided("chance", decision, Named(reasons), new List<(string, double)>(), false);
        return yes;
    }

    // The mood by its name: "mood.curious" says more than "mood".
    List<(string, double)> Named(List<(string Name, double Factor)> reasons)
    {
        var named = new List<(string, double)>();
        foreach (var (name, factor) in reasons) named.Add((name.StartsWith("mood") ? "mood." + mood : name, factor));
        return named;
    }

    void TellDiary(LogEntry entry)
    {
        DecisionOption picked = null;
        double total = 0, usual = 0;
        foreach (DecisionOption o in entry.Options)
        {
            total += o.Final;
            usual += o.Base;
            if (o.Name == entry.Picked) picked = o;
        }
        if (picked == null) return;
        var options = new List<(string, double)>();
        foreach (DecisionOption o in entry.Options)
        {
            if (o.Final > 0) options.Add((o.Name, o.Final / Math.Max(1e-9, total)));
        }
        options.Sort((a, b) => b.Item2.CompareTo(a.Item2));
        Diary.Decided(entry.Title, entry.Picked, Named(picked.Reasons), options, 
            // Much more likely than usual, only because he had just done the other things.
            picked.BoredomFactor > 0.95 && usual > 0 && picked.Final / Math.Max(1e-9, total) > 1.4 * picked.Base / usual);
    }

    string TakeNote()
    {
        string note = nextNote;
        nextNote = "";
        return note;
    }

    void AddLog(LogEntry entry)
    {
        log.Add(entry);
        int max = Math.Max(5, cfg.LogSize);
        while (log.Count > max) log.RemoveAt(0);
        Version++;
    }

    /// <summary>A notable event (mood roll, "enough!", greeting, falling asleep).</summary>
    public void LogEvent(string title, string note = "")
    {
        AddLog(new LogEntry { Time = DateTime.Now, IsEvent = true, Title = title, Note = note ?? "" });
    }

    /// <summary>The log, newest first.</summary>
    public List<LogEntry> Snapshot()
    {
        var copy = new List<LogEntry>(log);
        copy.Reverse();
        return copy;
    }
}
