using System;
using System.Collections.Generic;
using Godot;

namespace Tobi;

/// <summary>
/// Developer capture: tobi.exe --capture "C:\some\folder" saves pictures of Tobi, so Claude can see the animation without
/// watching the screen, and then quits. In the normal app it walks, gallops, stretches, hunts, grooms and falls asleep; in the rig prototype
/// (--rig-prototype --capture dir) it drives the speed through stand, walk, trot and gallop (bone overlay at the end).
/// frame_*.png: what his window drew, every 100 ms. desk_*.png (normal app): what the screen really showed around him, every
/// 100 ms, and during the bursts every single frame. index.txt: time and screen rectangle of every desk picture.
/// Off unless the flag is given.
/// </summary>
public partial class DevCapture : Node
{
    const string Flag = "--capture";
    const int EveryMs = 100;
    static int Seconds => PanelOnly ? 40 : 186;
    /// <summary>--panel-only: just the pictures of the control panel.</summary>
    public static bool PanelOnly => Array.IndexOf(OS.GetCmdlineArgs(), "--panel-only") >= 0 || Array.IndexOf(OS.GetCmdlineUserArgs(), "--panel-only") >= 0;
    // During these seconds every frame of the desktop is kept.
    static readonly (double From, double To)[] Bursts = { (4.0, 4.6), (17.3, 19.3), (41.1, 42.1), (54.6, 56.0), (77.6, 78.8) };

    string folder = "";
    long start, nextShot;
    int index;
    int saved;
    readonly List<(string Name, Image Picture)> kept = new();
    readonly System.Text.StringBuilder log = new();

    /// <summary>Called with the elapsed seconds every frame, to drive the scene (speed changes, test moves).</summary>
    public Action<double> Script;
    /// <summary>The screen rectangle around Tobi and a way to read the screen; null: only his own window is captured.</summary>
    public Func<Rect2I> Around;
    public Func<Rect2I, Image> ReadScreen;

    public static string RequestedFolder()
    {
        var args = new List<string>(OS.GetCmdlineUserArgs());
        args.AddRange(OS.GetCmdlineArgs());
        for (int i = 0; i + 1 < args.Count; i++)
            if (args[i] == Flag) return args[i + 1];
        return null;
    }

    public static DevCapture Attach(Node parent)
    {
        string dir = RequestedFolder();
        if (string.IsNullOrEmpty(dir)) return null;
        var capture = new DevCapture { folder = dir };
        parent.AddChild(capture);
        return capture;
    }

    public override void _Ready()
    {
        System.IO.Directory.CreateDirectory(folder);
        start = (long)Time.GetTicksMsec();
        nextShot = start + 500;
        GD.Print($"Capture: saving frames to {folder}");
    }

    public override void _Process(double delta)
    {
        long now = (long)Time.GetTicksMsec();
        double seconds = (now - start) / 1000.0;
        Script?.Invoke(seconds);
        bool shot = now >= nextShot, burst = false;
        foreach (var (from, to) in Bursts) burst |= seconds >= from && seconds < to;
        if (shot)
        {
            nextShot += EveryMs;
            index++;
        }
        if (Around != null && (shot || burst))
        {
            Rect2I area = Around();
            Image desk = ReadScreen?.Invoke(area);
            if (desk != null)
            {
                string name = $"desk_{kept.Count + 1:0000}.png";
                kept.Add((name, desk));
                log.AppendLine($"{name} {seconds:0.000} {area.Position.X} {area.Position.Y} {area.Size.X} {area.Size.Y} {(burst ? "burst" : "")}");
            }
        }
        if (shot && !burst)
        {
            Image own = GetViewport().GetTexture().GetImage();
            if (own != null)
            {
                // His window is a wide strip: keep the part around him.
                if (Around != null)
                {
                    Rect2I area = Around();
                    area.Position -= GetWindow().Position;
                    area = area.Intersection(new Rect2I(Vector2I.Zero, own.GetSize()));
                    if (area.Size.X > 0 && area.Size.Y > 0) own = own.GetRegion(area);
                }
                own.SavePng(System.IO.Path.Combine(folder, $"frame_{index:0000}.png"));
                saved++;
            }
        }
        if (seconds < Seconds) return;
        foreach (var (name, picture) in kept) picture.SavePng(System.IO.Path.Combine(folder, name));
        if (kept.Count > 0) System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "index.txt"), log.ToString());
        GD.Print($"Capture: {saved} frames and {kept.Count} screen pictures saved.");
        SetProcess(false);
        GetTree().Quit();
    }
}
