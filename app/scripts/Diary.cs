using System;
using System.Collections.Generic;

namespace Tobi;

/// <summary>One thing that happened to him, in the words of strings.json: diary.ID is the sentence, diary.ID.why what is said when there is no special reason.</summary>
public sealed class DiaryEntry
{
    public string Id = "";
    /// <summary>When it happened (last), and the first time when it happened several times in a row.</summary>
    public DateTime Time, First;
    public int Count = 1;
    /// <summary>What goes into the {0} of the sentence.</summary>
    public string Word = "";
    /// <summary>Why, the strongest reason first: names of diary.because.NAME.</summary>
    public List<string> Reasons = new();
    /// <summary>What else he had in mind: the kind of decision, and its options with their share (0-1).</summary>
    public string Decision = "", Picked = "";
    public List<(string Name, double Share)> Options = new();
}

/// <summary>
/// Tobi's diary (the "Why did he do that?" window): what he did, and why. The brain hands over every decision with its real reasons;
/// what is only a plan (he wants to jump, but may change his mind) waits until it happens (Tell). It lives in memory only: it is not
/// saved, and it never knows which keys were pressed.
/// </summary>
public sealed class Diary
{
    /// <summary>A plan that did not happen within this time is forgotten.</summary>
    const double PlanSeconds = 30;
    /// <summary>The same thing again within this time, with not much else in between, is one entry.</summary>
    const double AgainMinutes = 20;
    const int AgainWithin = 7, Most = 150;
    /// <summary>Weaker influences are not worth mentioning.</summary>
    const double Worth = 1.07;

    readonly List<DiaryEntry> entries = new();
    readonly Dictionary<string, DiaryEntry> plans = new();
    string askedFor = "";
    DateTime askedAt;

    /// <summary>Grows with every change.</summary>
    public int Version { get; private set; }

    /// <summary>Newest last.</summary>
    public IReadOnlyList<DiaryEntry> Entries => entries;

    // Told as soon as they are decided; everything else waits for Tell, or is too small to be told.
    static readonly HashSet<string> AtOnce = new()
    {
        "window.walkUnder", "window.lookStay", "window.ignore", "window.stay", "typing.accompany", "typing.watch", "typing.ignore", "mouse.watch",
        "idle.groom", "idle.scratch", "idle.stretch", "idle.roll", "idle.knead", "idle.fly",
    };

    /// <summary>He decided something. reasons: the influences that made the choice more likely (name and factor).</summary>
    public void Decided(string decision, string picked, IEnumerable<(string Name, double Factor)> reasons, List<(string, double)> options, bool tiredOfOthers)
    {
        if (string.IsNullOrEmpty(picked)) return;
        string kind = decision == "windowAfterWalk" ? "window" : decision;
        var entry = new DiaryEntry { Id = kind + "." + picked, Decision = kind, Picked = picked, Options = options };
        var strong = new List<(string Name, double Factor)>();
        foreach (var r in reasons)
        {
            if (r.Factor >= Worth) strong.Add(r);
        }
        strong.Sort((a, b) => b.Factor.CompareTo(a.Factor));
        foreach (var r in strong) entry.Reasons.Add(r.Name);
        if (entry.Reasons.Count == 0 && tiredOfOthers) entry.Reasons.Add("change");
        if (AtOnce.Contains(entry.Id)) Add(entry);
        else
        {
            entry.Time = DateTime.Now;
            plans[entry.Id] = entry;
        }
    }

    /// <summary>Something happened. If he had planned it, his reasons are known; otherwise reason can say why.</summary>
    public void Tell(string id, string reason = null, string word = "")
    {
        DateTime now = DateTime.Now;
        // You asked him for it: that is in the diary already.
        if (id == askedFor && (now - askedAt).TotalSeconds < 5)
        {
            askedFor = "";
            return;
        }
        if (!plans.Remove(id, out DiaryEntry entry) || (now - entry.Time).TotalSeconds > PlanSeconds) entry = new DiaryEntry { Id = id };
        if (reason != null) entry.Reasons.Insert(0, reason);
        entry.Word = word ?? "";
        Add(entry);
    }

    /// <summary>You pressed one of his buttons. happens: what he would tell about it himself.</summary>
    public void Asked(string what, string happens)
    {
        Add(new DiaryEntry { Id = "asked", Word = what });
        askedFor = happens ?? "";
        askedAt = DateTime.Now;
    }

    void Add(DiaryEntry entry)
    {
        entry.Time = entry.First = DateTime.Now;
        for (int i = entries.Count - 1; i >= 0 && i >= entries.Count - AgainWithin; i--)
        {
            DiaryEntry old = entries[i];
            if (old.Id != entry.Id || old.Word != entry.Word || (entry.Time - old.Time).TotalMinutes > AgainMinutes) continue;
            entry.First = old.First;
            entry.Count = old.Count + 1;
            entries.RemoveAt(i);
            break;
        }
        entries.Add(entry);
        if (entries.Count > Most) entries.RemoveAt(0);
        Version++;
    }
}
