using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>Meow and purr sounds, and the user's own purr recording. Phase 2: variety in pitch and volume.</summary>
public partial class Sounds : Node
{
    static readonly string[] Meows = { "answer", "meow", "chirp", "soft", "little", "call" };

    public SoundSettings Config { get; set; } = new();
    public bool Enabled { get; set; } = true;
    /// <summary>True during quiet time and Do not disturb: nothing plays.</summary>
    public bool Quiet { get; set; }
    /// <summary>Path of the user's own purr recording; null when Tobi's own voice is used.</summary>
    public string CustomPurrPath { get; private set; }

    AudioStreamPlayer player;
    readonly Dictionary<string, AudioStream> cache = new();
    AudioStream customStream;
    // Meows and purrs have separate cooldowns, so one cannot swallow the other.
    long meowReadyAt, purrReadyAt, customStopAt;
    int meowIndex = -1;

    static long Now => (long)Time.GetTicksMsec();

    public override void _Ready()
    {
        player = new AudioStreamPlayer();
        AddChild(player);
    }

    public override void _Process(double delta)
    {
        if (customStopAt > 0 && Now >= customStopAt)
        {
            customStopAt = 0;
            player?.Stop();
        }
    }

    /// <summary>One of six meows; the same one never plays twice in a row.
    /// Blocked only by the meow cooldown. With force it ignores the cooldown and interrupts whatever is playing.</summary>
    public void Meow(bool force = false)
    {
        long t = Now;
        if (!Enabled || Quiet) return;
        if (!force && t < meowReadyAt) return;
        meowReadyAt = t + Dice.RollMs(Config.MeowCooldownMs);
        meowIndex = (meowIndex + 1 + Dice.Int(Meows.Length - 1)) % Meows.Length;
        Play(Meows[meowIndex]);
    }

    /// <summary>The "answer" meow, always forced (when Tobi is called to a screen).</summary>
    public void Answer()
    {
        if (!Enabled || Quiet) return;
        meowReadyAt = Now + Dice.RollMs(Config.MeowCooldownMs);
        meowIndex = 0;
        Play(Meows[0]);
    }

    /// <summary>When petted: the user's own recording if there is one, otherwise mostly a purr and sometimes a trill.
    /// Blocked only by the purr cooldown (unless forced).</summary>
    public void Purr(bool force = false)
    {
        long t = Now;
        if (!Enabled || Quiet) return;
        if (!force && t < purrReadyAt) return;
        purrReadyAt = t + Dice.RollMs(Config.PurrCooldownMs);
        if (customStream != null)
        {
            player.Stream = customStream;
            player.PitchScale = 1f;
            player.VolumeDb = Mathf.LinearToDb((float)Config.CustomVolume);
            player.Play();
            customStopAt = Now + Config.CustomMaxMs;
            return;
        }
        Play(Dice.Chance(Config.TrillChance) ? "trill" : "purr");
    }

    public void Silence()
    {
        customStopAt = 0;
        player?.Stop();
    }

    /// <summary>Loads the user's own purr recording (wav, mp3 or ogg). Returns false if it cannot be used.</summary>
    public bool SetCustomPurr(string path)
    {
        AudioStream stream = LoadRecording(path);
        if (stream == null)
        {
            ClearCustomPurr();
            return false;
        }
        customStream = stream;
        CustomPurrPath = path;
        return true;
    }

    public void ClearCustomPurr()
    {
        customStream = null;
        CustomPurrPath = null;
        purrReadyAt = 0;   // the built-in purr may play right away
        Silence();
    }

    static AudioStream LoadRecording(string path)
    {
        try
        {
            if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return null;
            string extension = System.IO.Path.GetExtension(path).ToLowerInvariant();
            if (extension == ".wav") return AudioStreamWav.LoadFromFile(path);
            if (extension == ".mp3") return AudioStreamMP3.LoadFromFile(path);
            if (extension == ".ogg") return AudioStreamOggVorbis.LoadFromFile(path);
        }
        catch (Exception error)
        {
            GD.PushWarning($"Recording could not be loaded: {error.Message}");
        }
        return null;
    }

    void Play(string id)
    {
        if (!cache.TryGetValue(id, out var stream))
        {
            stream = GD.Load<AudioStream>($"res://content/sounds/{id}.wav");
            cache[id] = stream;
        }
        if (stream == null || player == null) return;
        customStopAt = 0;
        player.VolumeDb = (float)Dice.Roll(Config.VolumeDb);
        player.PitchScale = (float)Math.Max(0.1, Dice.Roll(Config.Pitch));
        player.Stream = stream;
        player.Play();
    }
}
