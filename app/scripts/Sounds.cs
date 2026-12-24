using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>One sound of the voice library (content/sounds.json): a kind, meanings and several variant files.</summary>
public sealed class SoundDef
{
    /// <summary>The key in sounds.json; filled in after loading.</summary>
    public string Id { get; set; } = "";
    /// <summary>meow, trill or purr.</summary>
    public string Kind { get; set; } = "";
    public List<string> Meanings { get; set; } = new();
    public List<string> Files { get; set; } = new();
    public double Weight { get; set; } = 1;
    public bool Loop { get; set; }
}

public sealed class SoundLibrary
{
    public Dictionary<string, SoundDef> Sounds { get; set; } = new();
}

/// <summary>Tobi's voice: meows and trills with meanings, a purr that loops while he is petted, and the user's own purr recording.</summary>
public partial class Sounds : Node
{
    const string Folder = "res://content/sounds/";
    /// <summary>Volume (dB) at which the purr counts as silent.</summary>
    const float SilentDb = -60f;

    public SoundSettings Config { get; set; } = new();

    bool enabled = true;
    bool quiet;

    public bool Enabled
    {
        get => enabled;
        set
        {
            enabled = value;
            if (!value) Silence();
        }
    }

    /// <summary>True during quiet time and Do not disturb: nothing plays.</summary>
    public bool Quiet
    {
        get => quiet;
        set
        {
            quiet = value;
            if (value) Silence();
        }
    }

    /// <summary>Louder or quieter by the user's choice (dB): what he says, and his purr.</summary>
    public float VoiceGainDb { get; set; }
    public float PurrGainDb { get; set; }

    /// <summary>Path of the user's own purr recording; null when Tobi's own voice is used.</summary>
    public string CustomPurrPath { get; private set; }

    // The voice player (meows, trills, own recording) and the purr player are separate: neither cuts the other.
    AudioStreamPlayer voice;
    AudioStreamPlayer purrPlayer;
    readonly List<SoundDef> library = new();
    readonly Dictionary<string, AudioStream> cache = new();
    AudioStream customStream;
    AudioStream purrStream;
    // Meows and purrs have separate cooldowns, so one cannot swallow the other.
    long meowReadyAt, purrReadyAt, customStopAt;
    string lastVoiceId = "";

    // Purr session: pets raise the level, silence lets it fade out.
    bool purrActive;
    long purrHoldUntil;
    float purrTargetDb, purrCurrentDb = SilentDb, purrRiseDbPerSec = 60f, purrFallDbPerSec = 60f;

    static long Now => (long)Time.GetTicksMsec();

    public override void _Ready()
    {
        voice = new AudioStreamPlayer();
        AddChild(voice);
        purrPlayer = new AudioStreamPlayer();
        AddChild(purrPlayer);
        for (int i = 0; i < effectPlayers.Length; i++) AddChild(effectPlayers[i] = new AudioStreamPlayer());
        AddChild(humPlayer = new AudioStreamPlayer());
        LoadLibrary();
    }

    void LoadLibrary()
    {
        library.Clear();
        SoundLibrary data = JsonFile.Read<SoundLibrary>("res://content/sounds.json");
        if (data == null || data.Sounds == null)
        {
            GD.PushWarning("content/sounds.json could not be used; Tobi stays silent.");
            return;
        }
        foreach (var pair in data.Sounds)
        {
            SoundDef def = pair.Value;
            if (def == null || def.Files == null || def.Files.Count == 0) continue;
            def.Id = pair.Key;
            def.Kind ??= "";
            def.Meanings ??= new List<string>();
            library.Add(def);
        }
    }

    AudioStream LoadStream(string file)
    {
        if (!cache.TryGetValue(file, out var stream))
        {
            stream = GD.Load<AudioStream>(Folder + file);
            cache[file] = stream;
        }
        return stream;
    }

    public override void _Process(double delta)
    {
        if (customStopAt > 0 && Now >= customStopAt)
        {
            customStopAt = 0;
            voice?.Stop();
        }
        ProcessPurr((float)delta);
        ProcessEffects((float)delta);
    }

    // ---------------------------------------------------------------- effects of a scene (his suit)

    // His voice is not touched by them. Several, so that a shot does not cut off the one before.
    readonly AudioStreamPlayer[] effectPlayers = new AudioStreamPlayer[8];
    AudioStreamPlayer humPlayer;
    int nextEffect;
    bool effectsEnding;
    float humPower, humGoal, humDb;

    /// <summary>One sound of a scene, as loud as his voice is set.</summary>
    public void PlayEffect(AudioStream stream, double volumeDb, double pitchSpread)
    {
        if (!Enabled || Quiet || stream == null) return;
        if (effectsEnding) StopEffects();
        AudioStreamPlayer player = effectPlayers[nextEffect];
        nextEffect = (nextEffect + 1) % effectPlayers.Length;
        player.Stream = stream;
        player.VolumeDb = (float)volumeDb + VoiceGainDb;
        player.PitchScale = (float)Math.Max(0.1, 1.0 + Dice.Range(-pitchSpread, pitchSpread));
        player.Play();
    }

    /// <summary>His jets: goes round, louder and higher with their power (0 = off). Every frame.</summary>
    public void Hum(AudioStream stream, double volumeDb, float power)
    {
        humGoal = Enabled && !Quiet ? power : 0f;
        humDb = (float)volumeDb + VoiceGainDb;
        if (humGoal <= 0f || humPlayer.Playing) return;
        if (stream is AudioStreamWav wav && wav.LoopMode == AudioStreamWav.LoopModeEnum.Disabled)
        {
            wav.LoopBegin = 0;
            wav.LoopEnd = (int)Math.Round(wav.GetLength() * wav.MixRate);
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        }
        else if (stream is AudioStreamMP3 mp3) mp3.Loop = true;
        else if (stream is AudioStreamOggVorbis ogg) ogg.Loop = true;
        humPower = 0f;
        humPlayer.Stream = stream;
        humPlayer.VolumeDb = SilentDb;
        humPlayer.Play();
    }

    /// <summary>The scene is over or was interrupted: they fade away quickly.</summary>
    public void EndEffects()
    {
        effectsEnding = true;
        humGoal = 0f;
    }

    void StopEffects()
    {
        effectsEnding = false;
        foreach (AudioStreamPlayer player in effectPlayers) player?.Stop();
        humPlayer?.Stop();
        humGoal = humPower = 0f;
    }

    void ProcessEffects(float delta)
    {
        if (effectsEnding)
        {
            bool any = false;
            foreach (AudioStreamPlayer player in effectPlayers)
            {
                if (!player.Playing) continue;
                player.VolumeDb -= 160f * delta;
                if (player.VolumeDb > SilentDb) any = true;
                else player.Stop();
            }
            if (!any) effectsEnding = false;
        }
        if (!humPlayer.Playing) return;
        humPower = Mathf.MoveToward(humPower, humGoal, delta * 3f);
        if (humPower <= 0f && humGoal <= 0f)
        {
            humPlayer.Stop();
            return;
        }
        humPlayer.VolumeDb = humDb + Mathf.LinearToDb(Math.Max(0.001f, humPower));
        humPlayer.PitchScale = 0.85f + 0.2f * humPower;
    }

    void ProcessPurr(float delta)
    {
        if (purrPlayer == null || !purrPlayer.Playing) return;
        if (purrActive && Now >= purrHoldUntil)
        {
            purrActive = false;
            float seconds = Math.Max(0.05f, Dice.RollMs(Config.PurrFadeOutMs) / 1000f);
            purrFallDbPerSec = Math.Max(1f, (purrCurrentDb - SilentDb) / seconds);
        }
        float target = purrActive ? purrTargetDb : SilentDb;
        if (purrCurrentDb < target) purrCurrentDb = Math.Min(target, purrCurrentDb + purrRiseDbPerSec * delta);
        else if (purrCurrentDb > target) purrCurrentDb = Math.Max(target, purrCurrentDb - (purrActive ? purrRiseDbPerSec : purrFallDbPerSec) * delta);
        purrPlayer.VolumeDb = purrCurrentDb + PurrGainDb;
        if (!purrActive && purrCurrentDb <= SilentDb) purrPlayer.Stop();
    }

    // ---------------------------------------------------------------- voice

    /// <summary>Picks a sound of one of the given kinds for which the filter is true: weighted, and never the same sound twice in a row when there is another choice.</summary>
    SoundDef PickSound(Func<SoundDef, bool> filter)
    {
        var options = new List<SoundDef>();
        foreach (var def in library)
        {
            if (filter(def)) options.Add(def);
        }
        if (options.Count == 0) return null;
        if (options.Count > 1) options.RemoveAll(d => d.Id == lastVoiceId);
        var weights = new double[options.Count];
        for (int i = 0; i < weights.Length; i++) weights[i] = options[i].Weight;
        return options[Dice.Pick(weights)];
    }

    /// <summary>A meow or a trill is playing (not the purr and not the user's own recording).</summary>
    public bool Speaking => voice != null && voice.Playing && customStopAt == 0 && !mouthClosed;

    bool mouthClosed;      // the last sound was made with a closed mouth

    static bool IsVoiceKind(SoundDef def) => def.Kind == "meow" || def.Kind == "trill";

    static bool HasMeaning(SoundDef def, string meaning)
    {
        foreach (var m in def.Meanings)
        {
            if (string.Equals(m, meaning, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>Says something with the given meaning (greeting, request, curiosity, complaint, happiness): a meow or trill that has it.
    /// Blocked only by the meow cooldown; with force it ignores the cooldown and interrupts the voice. Returns true if something played.</summary>
    public bool Say(string meaning, bool force = false)
    {
        if (!Enabled || Quiet) return false;
        long t = Now;
        if (!force && t < meowReadyAt) return false;
        SoundDef def = PickSound(d => IsVoiceKind(d) && HasMeaning(d, meaning));
        if (def == null) return false;
        if (!PlayVoice(def)) return false;
        meowReadyAt = t + Dice.RollMs(Config.MeowCooldownMs);
        return true;
    }

    /// <summary>The grumble with a closed mouth while he shakes himself. It never interrupts something he is saying.</summary>
    public void Grumble()
    {
        if (!Enabled || Quiet || (voice != null && voice.Playing)) return;
        SoundDef def = PickSound(d => d.Kind == "shake");
        if (def != null) PlayVoice(def);
    }

    /// <summary>Any meow (all meanings); the same one never plays twice in a row.
    /// Blocked only by the meow cooldown. With force it ignores the cooldown and interrupts the voice.</summary>
    public void Meow(bool force = false)
    {
        if (!Enabled || Quiet) return;
        long t = Now;
        if (!force && t < meowReadyAt) return;
        SoundDef def = PickSound(d => d.Kind == "meow");
        if (def == null) return;
        if (PlayVoice(def)) meowReadyAt = t + Dice.RollMs(Config.MeowCooldownMs);
    }

    /// <summary>A greeting, always played (when Tobi is called to a screen).</summary>
    public void Answer() => Say("greeting", force: true);

    bool PlayVoice(SoundDef def)
    {
        if (voice == null || def.Files.Count == 0) return false;
        AudioStream stream = LoadStream(def.Files[Dice.Int(def.Files.Count)]);
        if (stream == null) return false;
        lastVoiceId = def.Id;
        mouthClosed = def.Kind == "shake";
        customStopAt = 0;
        voice.Stream = stream;
        voice.VolumeDb = (float)Dice.Roll(Config.VolumeDb) + VoiceGainDb;
        voice.PitchScale = (float)Math.Max(0.1, Dice.Roll(Config.Pitch));
        voice.Play();
        return true;
    }

    // ---------------------------------------------------------------- purr

    /// <summary>One pet. With the user's own recording: plays it (cooldown applies unless forced).
    /// Otherwise: the first pet of a session may start with a trill and starts the purr loop; each further pet makes it louder and keeps it going.
    /// quietDb (negative) makes it quieter, without a trill (a sleepy pet).</summary>
    public void Purr(bool force = false, double quietDb = 0)
    {
        if (!Enabled || Quiet) return;
        long t = Now;
        if (customStream != null)
        {
            if (!force && t < purrReadyAt) return;
            purrReadyAt = t + Dice.RollMs(Config.PurrCooldownMs);
            voice.Stream = customStream;
            voice.PitchScale = 1f;
            voice.VolumeDb = Mathf.LinearToDb((float)Config.CustomVolume) + (float)quietDb + PurrGainDb;
            voice.Play();
            customStopAt = Now + Config.CustomMaxMs;
            return;
        }
        if (purrPlayer == null) return;
        if (purrStream == null) purrStream = PreparePurrStream();
        if (purrStream == null) return;

        if (!purrActive)
        {
            // Start of a session (the purr may still be fading out from the last one: then it just picks up again).
            if (quietDb >= 0 && (force || t >= purrReadyAt) && Dice.Chance(Config.TrillChance))
            {
                purrReadyAt = t + Dice.RollMs(Config.PurrCooldownMs);
                SoundDef trill = PickSound(d => d.Kind == "trill");
                if (trill != null) PlayVoice(trill);
            }
            purrActive = true;
            purrTargetDb = (float)(Config.PurrStartDb + quietDb);
            float fadeSeconds = Math.Max(0.05f, (float)Config.PurrFadeInMs / 1000f);
            purrRiseDbPerSec = Math.Max(1f, (purrTargetDb - SilentDb) / fadeSeconds);
            if (!purrPlayer.Playing)
            {
                purrCurrentDb = SilentDb;
                purrPlayer.Stream = purrStream;
                purrPlayer.PitchScale = (float)Math.Max(0.1, Dice.Roll(Config.PurrPitch));
                purrPlayer.VolumeDb = purrCurrentDb + PurrGainDb;
                purrPlayer.Play();
            }
        }
        else
        {
            purrTargetDb = Math.Min((float)(Config.PurrMaxDb + quietDb), purrTargetDb + (float)Config.PurrStepDb);
        }
        purrHoldUntil = t + Dice.RollMs(Config.PurrHoldMs);
    }

    /// <summary>The looping purr: a copy of the loaded wav that loops over its whole length.</summary>
    AudioStream PreparePurrStream()
    {
        foreach (var def in library)
        {
            if (def.Kind != "purr") continue;
            AudioStream loaded = LoadStream(def.Files[0]);
            if (loaded is AudioStreamWav original && original.Duplicate() is AudioStreamWav wav)
            {
                // Sample count from length and rate: works whatever compression the importer chose (PCM, IMA ADPCM or QOA).
                int samples = (int)Math.Round(wav.GetLength() * wav.MixRate);
                wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                wav.LoopBegin = 0;
                wav.LoopEnd = samples;
                return wav;
            }
            if (loaded != null) GD.PushWarning($"{def.Files[0]} is not a wav; the purr cannot loop.");
            return null;
        }
        return null;
    }

    /// <summary>Ends the purr session and fades it out quickly (he has had enough petting).</summary>
    public void EndPurr(double fadeSeconds)
    {
        purrActive = false;
        if (purrPlayer == null || !purrPlayer.Playing) return;
        float seconds = Math.Max(0.05f, (float)fadeSeconds);
        purrFallDbPerSec = Math.Max(1f, (purrCurrentDb - SilentDb) / seconds);
    }

    void StopPurr()
    {
        purrActive = false;
        purrCurrentDb = SilentDb;
        purrPlayer?.Stop();
    }

    /// <summary>Stops everything at once (voice and purr).</summary>
    public void Silence()
    {
        customStopAt = 0;
        voice?.Stop();
        StopPurr();
        StopEffects();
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
        StopPurr();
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
}
