using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Tobi;

/// <summary>
/// Scenes: clips of whole pictures that take the place of the rig for a while (content/scenes/*/scene.json). So far one: he puts on his
/// suit, stands there in it, and takes it off again. He first stands up and holds his head as in the first picture, then it is a hard cut.
/// </summary>
public partial class Main
{
    const string SceneFolder = "res://content/scenes/";

    int scenePhase;                 // 1 getting ready, 2 playing
    SceneArt scene;
    SceneView sceneView;
    JetView jets, farJet;
    MuzzleView muzzle;
    bool sceneLanded;               // he has flown already: next the suit comes off
    string sceneClip = "";
    double sceneClipAt;
    long sceneSince, sceneIdleMs, sceneCalmAt;

    bool ScenePlaying => scenePhase == 2;

    bool StartScene(long t, string name, string reason)
    {
        if (actor == null || InHand || Airborne || crouching) return false;
        scene = SceneArt.Read(SceneFolder + name + "/");
        if (scene == null)
        {
            brain.LogEvent("Scene", $"{name}: not there");
            return false;
        }
        scene.Request();
        CancelMoments();
        StopWalk();
        watchUntil = 0;
        activity = null;
        prints.Clear();
        scenePhase = 1;
        sceneSince = sceneCalmAt = lastInteraction = t;
        sceneIdleMs = Dice.RollMs(scene.IdleMs);
        stoodUp = true;
        lastKey = "";
        brain.LogEvent("Scene", $"{name}; {reason}");
        brain.Diary.Tell("rare." + name);
        return true;
    }

    /// <summary>Every frame while one is on.</summary>
    void StepScene(long t)
    {
        if (scenePhase == 0) return;
        if (hidden || quiet || snooze || InHand || flightTotal > 0 || OnWall || crouching || walking || tidy != null || activity != null || decPhase != DecNone)
        {
            EndScene();
            return;
        }
        lastInteraction = t;
        stoodUp = true;
        if (scenePhase == 1)
        {
            bool ready = scene.Ready() && OnFeet && !PostureMoving && sideFlipAt < 0 && actor.Head is not { Swinging: true } && t - sceneSince > 500;
            // His tail comes to rest a moment after the rest of him.
            if (!ready) sceneCalmAt = t;
            ready = ready && t - sceneCalmAt > 1100;
            if (t - sceneSince > 9000 && !ready) EndScene();
            if (!ready || scenePhase == 0) return;
            if (sceneView == null)
            {
                rigView.AddChild(farJet = new JetView { Visible = false, Engine = 1 });
                rigView.AddChild(sceneView = new SceneView());
                rigView.AddChild(jets = new JetView { Visible = false });
                rigView.AddChild(muzzle = new MuzzleView { Visible = false });
            }
            sceneLanded = false;
            scenePhase = 2;
            PlayClip("up");
            return;
        }
        if (Flying)
        {
            StepFlight(t);
            if (scene != null && scene.Sound("jet", out SceneSoundDef jet, out AudioStream hum)) sounds.Hum(hum, jet.VolumeDb, Flying ? JetPower() : 0f);
            return;
        }
        double ms = NowExact - sceneClipAt;
        if (sceneClip == "up" && ms >= scene.Clips["up"].Ms) PlayClip("idle");
        else if (sceneClip == "idle" && ms >= sceneIdleMs)
        {
            if (!sceneLanded && scene.Flies) BeginFlight(t);
            else PlayClip("off");
        }
        else if (sceneClip == "off" && ms >= scene.Clips["off"].Ms)
        {
            EndScene();
            BeginSitDown(() => SetRest(Now, 0));
        }
    }

    void PlayClip(string clip)
    {
        sceneClip = clip;
        sceneClipAt = NowExact;
        SceneSound(clip);
    }

    /// <summary>The sound of a clip or of "shot", "hit" and "jet", if the scene has one.</summary>
    void SceneSound(string name)
    {
        if (scene != null && scene.Sound(name, out SceneSoundDef def, out AudioStream stream)) sounds.PlayEffect(stream, def.VolumeDb, def.PitchSpread);
    }

    void EndScene()
    {
        bool high = Flying;
        flight = Flight.None;
        scenePhase = 0;
        sceneClip = "";
        if (rigView != null) rigView.CatHidden = false;
        if (sceneView != null) sceneView.Visible = jets.Visible = farJet.Visible = muzzle.Visible = false;
        effects?.Stop();
        sounds.EndEffects();
        sceneView?.Forget();
        scene = null;
        if (!high) return;
        sideMirrored = flySide < 0f;
        // In your hand he stays where he is; otherwise (hidden, quiet time, called) he is simply down again.
        if (!pressed)
        {
            groundY = flyFloor;
            groundX = Math.Clamp(groundX, flyArea.Position.X + catSize / 2.0, flyArea.End.X - catSize / 2.0);
            MoveWindow();
        }
    }

    /// <summary>Puts the picture of now over his ground point; false: the rig is to be seen.</summary>
    bool PresentScene()
    {
        if (!ScenePlaying) return false;
        rigView.CatHidden = true;
        SceneClip clip = scene.Clips[sceneClip];
        float pixels = catSize / scene.Size;
        if (Flying && clip.Middle.Length == 2)
        {
            Transform2D pose = FlightTransform(clip);
            pose.Origin = flyPos + flyKick - new Vector2((float)Math.Round(groundX), groundY);
            sceneView.Show(scene, clip, NowExact - sceneClipAt, pixels, clip.Middle, pose);
            jets.Transform = farJet.Transform = pose;
            jets.Show(clip, pixels, JetPower());
            farJet.Show(clip, pixels, JetPower());
            double now = Time.GetTicksMsec();
            bool ray = now - effects.Ray.Seen < 60;
            muzzle.Position = Muzzle() - new Vector2((float)Math.Round(groundX), groundY);
            muzzle.Show(catSize, now - effects.Gathering.Seen < 60 ? effects.Gathering.Full : 0f, ray ? effects.Ray.To - effects.Ray.From : Vector2.Zero);
            return true;
        }
        float side = Flying ? flySide : sideMirrored ? -1f : 1f;
        sceneView.Show(scene, clip, NowExact - sceneClipAt, pixels, scene.Ground, new Transform2D(new Vector2(side, 0), new Vector2(0, 1), Vector2.Zero));
        jets.Visible = farJet.Visible = muzzle.Visible = false;
        return true;
    }

    void SceneHead(RigTurnedHead head)
    {
        head.GazeGoal = Vector2.Zero;
        head.LidsGoal = 0f;
        head.TiltGoal = 0f;
        head.Mouth = RigMouth.Closed;
        head.TurnGoal = 0.5f;
        headZone = Ahead;
    }
}

/// <summary>One clip on a sheet.</summary>
public sealed class SceneClip
{
    public string File { get; set; } = "";
    public int Count { get; set; } = 1;
    public double Fps { get; set; } = 24;
    public bool Loop { get; set; }
    public bool Backwards { get; set; }
    /// <summary>Of a flying clip, in pixels of a cell.</summary>
    public float[] Middle { get; set; } = Array.Empty<float>();
    public float[][] Engines { get; set; } = Array.Empty<float[]>();
    public double EngineDeg { get; set; } = 180;
    public float[] Gun { get; set; } = { 0f, 0f };

    public double Ms => Count * 1000.0 / Math.Max(1.0, Fps);

    public int At(double ms)
    {
        int i = (int)Math.Floor(Math.Max(0.0, ms) * Fps / 1000.0);
        i = Loop ? i % Count : Math.Min(i, Count - 1);
        return Backwards ? Count - 1 - i : i;
    }
}

/// <summary>One sound of a scene: a file in its folder "sounds", without the ending.</summary>
public sealed class SceneSoundDef
{
    public string File { get; set; } = "";
    public double VolumeDb { get; set; }
    /// <summary>Every time a little higher or lower, by up to this share.</summary>
    public double PitchSpread { get; set; }
}

/// <summary>The clips of a scene. The sheets are large: they are read in the background when it begins, and let go when it is over.</summary>
public sealed class SceneArt
{
    public int Cell { get; set; } = 400;
    public float Size { get; set; } = 300f;
    public float[] Ground { get; set; } = { 200f, 360f };
    public RangeValue IdleMs { get; set; } = new(6000, 9000);
    public Dictionary<string, SceneClip> Clips { get; set; } = new();
    public FlightSettings Flight { get; set; } = new();
    /// <summary>By the name of a clip, or "shot", "hit" and "jet" (goes round while he flies).</summary>
    public Dictionary<string, SceneSoundDef> Sounds { get; set; } = new();

    /// <summary>All the clips for a flight are there.</summary>
    public bool Flies => Clips.ContainsKey("takeoff") && Clips.ContainsKey("land") && Clips.TryGetValue("hover", out SceneClip h) && h.Middle.Length == 2 && Clips.TryGetValue("fly", out SceneClip f) && f.Middle.Length == 2;

    readonly Dictionary<string, Texture2D> sheets = new();
    readonly Dictionary<string, AudioStream> streams = new();
    string folder = "";

    public static SceneArt Read(string folder)
    {
        string json = folder + "scene.json";
        if (!Godot.FileAccess.FileExists(json)) return null;
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip, Converters = { new RangeValueConverter() } };
        SceneArt art;
        try
        {
            art = JsonSerializer.Deserialize<SceneArt>(Godot.FileAccess.GetFileAsString(json), options);
        }
        catch (JsonException e)
        {
            GD.PushWarning($"{json}: {e.Message}");
            return null;
        }
        art.folder = folder;
        foreach (string clip in new[] { "up", "idle", "off" })
        {
            if (!art.Clips.TryGetValue(clip, out SceneClip c) || !ResourceLoader.Exists(folder + c.File)) return null;
        }
        return art;
    }

    public void Request()
    {
        foreach (SceneClip clip in Clips.Values)
        {
            if (sheets.TryAdd(clip.File, null)) ResourceLoader.LoadThreadedRequest(folder + clip.File);
        }
        foreach (var pair in Sounds)
        {
            // The name has no ending: an mp3 or ogg put next to the wav is used instead of it. No file: silent.
            foreach (string ending in new[] { ".mp3", ".ogg", ".wav" })
            {
                string path = folder + "sounds/" + pair.Value.File + ending;
                if (!ResourceLoader.Exists(path)) continue;
                streams[pair.Key] = ResourceLoader.Load<AudioStream>(path);
                break;
            }
        }
    }

    public bool Sound(string name, out SceneSoundDef def, out AudioStream stream)
    {
        stream = null;
        return Sounds.TryGetValue(name, out def) && streams.TryGetValue(name, out stream) && stream != null;
    }

    public bool Ready()
    {
        bool all = true;
        foreach (string file in new List<string>(sheets.Keys))
        {
            if (sheets[file] != null) continue;
            if (ResourceLoader.LoadThreadedGetStatus(folder + file) == ResourceLoader.ThreadLoadStatus.Loaded) sheets[file] = ResourceLoader.LoadThreadedGet(folder + file) as Texture2D;
            if (sheets[file] == null) all = false;
        }
        return all;
    }

    public Texture2D Sheet(SceneClip clip) => sheets[clip.File];
}

/// <summary>Draws one picture of a clip. Its position is the ground point of its parent.</summary>
public partial class SceneView : Node2D
{
    const string Code = "shader_type canvas_item; render_mode blend_premul_alpha; void fragment() { vec4 c = texture(TEXTURE, UV); COLOR = vec4(c.rgb * c.a, c.a); }";

    Texture2D sheet;
    Rect2 from, to;

    public SceneView()
    {
        Material = new ShaderMaterial { Shader = new Shader { Code = Code } };
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    /// <summary>The corners of roughly the cat in the picture (its edges are empty), around the ground point.</summary>
    public IEnumerable<Vector2> Corners()
    {
        Rect2 box = to.GrowIndividual(-to.Size.X * 0.06f, -to.Size.Y * 0.12f, -to.Size.X * 0.06f, -to.Size.Y * 0.1f);
        yield return Transform * box.Position;
        yield return Transform * new Vector2(box.End.X, box.Position.Y);
        yield return Transform * box.End;
        yield return Transform * new Vector2(box.Position.X, box.End.Y);
    }

    /// <summary>pivot: the point of the cell that sits on the origin of pose.</summary>
    public void Show(SceneArt art, SceneClip clip, double ms, float pixels, float[] pivot, Transform2D pose)
    {
        sheet = art.Sheet(clip);
        int i = clip.At(ms), columns = Math.Max(1, sheet.GetWidth() / art.Cell);
        from = new Rect2(i % columns * art.Cell, i / columns * art.Cell, art.Cell, art.Cell);
        to = new Rect2(-pivot[0] * pixels, -pivot[1] * pixels, art.Cell * pixels, art.Cell * pixels);
        Transform = pose;
        Visible = true;
        QueueRedraw();
    }

    public void Forget() => sheet = null;

    public override void _Draw()
    {
        if (sheet != null) DrawTextureRectRegion(sheet, to, from);
    }
}
