using Godot;

namespace Tobi;

/// <summary>Starts the rig prototype instead of the normal app when the command line contains --rig-prototype.</summary>
public static class RigProtoLauncher
{
    public const string Flag = "--rig-prototype";

    public static bool Requested()
    {
        foreach (string argument in OS.GetCmdlineUserArgs())
            if (argument == Flag) return true;
        foreach (string argument in OS.GetCmdlineArgs())
            if (argument == Flag) return true;
        return false;
    }

    /// <summary>Turns the (borderless, transparent) main window into a normal window and builds the prototype in it.</summary>
    public static void Start(Node root)
    {
        RigProtoSettings cfg = Settings.Load().RigProto ?? new RigProtoSettings();
        Window window = root.GetWindow();
        window.TransparentBg = false;
        window.Transparent = false;
        window.Borderless = false;
        window.AlwaysOnTop = false;
        window.Unresizable = false;
        window.Title = "Tobi rig prototype";
        window.MinSize = new Vector2I(900, 520);
        window.Size = new Vector2I(cfg.WindowWidth, cfg.WindowHeight);
        Rect2I usable = DisplayServer.ScreenGetUsableRect();
        window.Position = usable.Position + (usable.Size - window.Size) / 2;
        OS.LowProcessorUsageMode = false;

        var scene = new RigProtoScene(cfg);
        root.AddChild(scene);
        scene.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        DevCapture capture = DevCapture.Attach(root);
        if (capture != null) capture.Script = scene.CaptureScript;
        GD.Print("Tobi rig prototype started.");
    }
}
