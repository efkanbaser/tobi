using System;
using Godot;

namespace Tobi;

/// <summary>
/// Everything around the control panel: single instance, panel actions and status line,
/// quiet time and Do not disturb, the typing companion's keyboard listening and the user's own purr sound.
/// </summary>
public partial class Main
{
    ControlPanel panel;
    System.IO.FileStream lockStream;
    string signalPath;
    long nextSignalCheck, nextQuietCheck, messageUntil, dndUntil;
    string message;
    bool typing = true, watching, quiet;
    readonly PanelInfo panelInfo = new();

    // ---------------------------------------------------------------- single instance

    // The first Tobi keeps user://instance.lock open. A second Tobi cannot open it, leaves a signal file
    // for the first one and quits; the first one then opens its panel.
    bool AcquireInstanceLock()
    {
        string path = null;
        try
        {
            path = ProjectSettings.GlobalizePath("user://instance.lock");
            signalPath = ProjectSettings.GlobalizePath("user://show-panel.signal");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            lockStream = new System.IO.FileStream(path, System.IO.FileMode.OpenOrCreate,
                System.IO.FileAccess.ReadWrite, System.IO.FileShare.None);
            return true;
        }
        catch (System.IO.IOException)
        {
            // Another Tobi is running (unless the lock file does not even exist: then something else is wrong, run anyway).
            if (path == null || !System.IO.File.Exists(path)) return true;
            try
            {
                System.IO.File.WriteAllText(signalPath, "show");
            }
            catch (Exception error)
            {
                GD.PushWarning($"Could not signal the running Tobi: {error.Message}");
            }
            return false;
        }
        catch (Exception error)
        {
            GD.PushWarning($"Single-instance lock is not available: {error.Message}");
            return true;
        }
    }

    void CheckSignal(long t)
    {
        if (t < nextSignalCheck || signalPath == null) return;
        nextSignalCheck = t + settings.Panel.SignalCheckMs;
        try
        {
            if (!System.IO.File.Exists(signalPath)) return;
            System.IO.File.Delete(signalPath);
        }
        catch (Exception)
        {
            // Try again at the next check.
        }
        OpenPanel();
    }

    // ---------------------------------------------------------------- panel

    void CreatePanel()
    {
        panel = new ControlPanel
        {
            Provider = BuildPanelInfo,
            Portrait = size => content.GetFrame("swat", 1, size),
            RefreshMs = settings.Panel.RefreshMs,
            PortraitSize = settings.Panel.PortraitSize,
        };
        panel.Acted += OnPanelAction;
        panel.PurrPicked += OnPurrPicked;
        panel.PersonalityChanged += OnPersonalityChanged;
        AddChild(panel);
    }

    // Developer capture: pictures of the panel in both languages at three scales (panel_en_125.png ...).
    static readonly (string Language, float Scale)[] PanelShots = { ("en", 1f), ("en", 1.25f), ("en", 1.5f), ("tr", 1f), ("tr", 1.25f), ("tr", 1.5f) };
    int panelShotStep = -1, panelShotFrames;
    ControlPanel shotPanel;
    string shotLanguage;

    void StepPanelShots()
    {
        if (panelShotStep < 0) return;
        if (shotPanel == null)
        {
            shotLanguage ??= Strings.Language;
            if (panelShotStep >= PanelShots.Length)
            {
                panelShotStep = -1;
                Strings.Use(shotLanguage);
                return;
            }
            panel?.Hide();
            Strings.Use(PanelShots[panelShotStep].Language);
            shotPanel = new ControlPanel
            {
                Provider = BuildPanelInfo,
                Portrait = size => content.GetFrame("swat", 1, size),
                RefreshMs = settings.Panel.RefreshMs,
                PortraitSize = settings.Panel.PortraitSize,
                TestScale = PanelShots[panelShotStep].Scale,
            };
            AddChild(shotPanel);
            shotPanel.Open(DisplayServer.MouseGetPosition());
            panelShotFrames = 0;
            return;
        }
        if (++panelShotFrames < 30) return;
        var (language, scale) = PanelShots[panelShotStep];
        Image picture = shotPanel.GetTexture().GetImage();
        string name = $"panel_{language}_{(int)Math.Round(scale * 100)}.png";
        picture?.SavePng(System.IO.Path.Combine(DevCapture.RequestedFolder(), name));
        Vector2 needs = shotPanel.GetContentsMinimumSize();
        GD.Print($"Capture: {name}, window {shotPanel.Size.X} x {shotPanel.Size.Y}, content needs {needs.X:0} x {needs.Y:0} at scale {shotPanel.ContentScaleFactor:0.00}");
        shotPanel.QueueFree();
        shotPanel = null;
        panelShotStep++;
    }

    void OpenPanel() => panel?.Open(DisplayServer.MouseGetPosition());

    void ShowMessage(string text)
    {
        message = text;
        messageUntil = Now + settings.Panel.MessageMs;
    }

    string StatusText(long t)
    {
        if (quiet)
        {
            if (dndUntil > t) return Strings.T("status.dnd", Math.Max(1, (int)Math.Ceiling((dndUntil - t) / 60000.0)));
            return Strings.T("status.quiet");
        }
        if (tidy != null) return TidyStatus();
        if (Alive && IsAngry(t)) return Strings.T("status.angry");
        if (t < enoughUntil) return Strings.T("status.enough");
        if (t < greetUntil && !snooze) return Strings.T("status.greeted");
        if (Airborne || crouching) return Strings.T("status.jumping");
        if (zoomPhase != 0) return Strings.T("status.zoomies");
        if (startlePhase != 0) return Strings.T("status.startle");
        if (jumpOffPhase != 0) return Strings.T("status.jumpOff");
        if (huntPhase != 0) return Strings.T("status.hunt");
        if (spinPhase != 0) return Strings.T(spinPhase == 3 ? "status.dizzy" : "status.tailChase");
        if (activity is "knead" or "fly" or "nuzzle") return Strings.T("status." + activity);
        if (walking)
        {
            if (pauseUntil > 0) return Strings.T("status.pause");
            if (walkKind == WalkKind.Aside) return Strings.T("status.stepAside");
            return Strings.T(gait == Gait.Sniff ? "status.sniff" : gait == Gait.Trot ? "status.trot" : "status.walk");
        }
        if (decPhase == DecWiggle) return Strings.T("status.hesitate");
        if (decPhase == DecNotice || decPhase == DecLook) return Strings.T("status.notice");
        if (!snooze && typeMode == "watch" && t - typedAt < typingHoldMs) return Strings.T("status.typeWatch");
        bool hasMessage = message != null && t < messageUntil;
        if (restStart > 0 && t - restStart < settings.Panel.RestNameMs && !hidden && !snooze && activity == null)
            return Strings.T("status.rest." + restPose);
        if (hasMessage) return message;
        if (snooze) return Strings.T("status.sleeping");
        return Strings.T("status.hint");
    }

    PanelInfo BuildPanelInfo()
    {
        var i = panelInfo;
        i.Status = StatusText(Now);
        i.Airborne = Airborne;
        i.Quiet = quiet;
        i.Snooze = snooze;
        i.Roam = roam;
        i.Prints = leavePrints;
        i.Typing = typing;
        i.Hidden = userHidden;
        i.SoundsOn = sounds.Enabled;
        i.CustomVoice = sounds.CustomPurrPath != null;
        i.VoiceName = sounds.CustomPurrPath == null ? "" : System.IO.Path.GetFileName(sounds.CustomPurrPath);
        i.DoNotDisturb = dndUntil > 0;
        i.Size = catSize;
        i.MoodText = Strings.T("panel.mood", Strings.T("mood." + brain.Mood));
        i.Energetic = brain.Energetic;
        i.Brave = brain.Brave;
        i.Clingy = brain.Clingy;
        int index = Array.IndexOf(settings.SizeOptions, catSize);
        i.CanSmaller = index > 0;
        i.CanBigger = index >= 0 && index < settings.SizeOptions.Length - 1;
        i.TidySupported = TidySupported;
        i.TidyRunning = tidy != null;
        i.HasLast = HasLayout("last");
        i.HasFirst = HasLayout("first");
        i.HasRemembered = HasLayout("remembered");
        return i;
    }

    void OnPanelAction(string id)
    {
        switch (id)
        {
            case "pet": case "paw": case "stretch": case "groom": case "scratch": case "roll": case "pounce": case "walk": case "sleep": case "rest":
            case "knead": case "fly": case "shake": case "tailChase":
                React(id);
                break;
            case "roam": ToggleRoam(); break;
            case "prints": TogglePrints(); break;
            case "typing": ToggleTyping(); break;
            case "hide": ToggleHidden(); break;
            case "recall": RecallHere(); break;
            case "smaller": StepSize(-1); break;
            case "bigger": StepSize(1); break;
            case "sounds": ToggleSounds(); break;
            case "meow": MeowOrOwnVoice(); break;
            case "dnd": ToggleDoNotDisturb(); break;
            case "why": OpenWhy(); break;
            case "tidy": ToggleTidy(); break;
            case "tidySkip": SkipTidy(); break;
            case "designLayout": OpenDesigner(null); break;
            case "tidyUndo": RestoreLayout("last", "tidy.undone"); break;
            case "tidyFirst": RestoreLayout("first", "tidy.firstBack"); break;
            case "tidyRemember": RememberLayout(); break;
            case "tidyRestore": RestoreLayout("remembered", "tidy.restored"); break;
            case "quit": QuitApp(); break;
        }
        UpdateTray();
    }

    void StepSize(int delta)
    {
        int index = Array.IndexOf(settings.SizeOptions, catSize);
        if (index < 0) return;
        ChangeSize(settings.SizeOptions[ClampInt(index + delta, 0, settings.SizeOptions.Length - 1)]);
    }

    void RecallHere()
    {
        if (quiet) return;
        int screen = panel != null ? panel.ScreenIndex() : DisplayServer.GetPrimaryScreen();
        if (userHidden) ToggleHidden();
        Wake();
        Recall(screen);
        sounds.Answer();
    }

    // ---------------------------------------------------------------- sleep and typing

    void ToggleTyping()
    {
        typing = !typing;
        typedAt = -5000;
        UpdateKeyboardWatch();
        SavePrefs();
    }

    // Tobi only listens for key presses while he is visible, awake, not in quiet time, and the preference is on.
    void UpdateKeyboardWatch()
    {
        if (platform == null) return;
        bool want = typing && !hidden && !snooze && !quiet;
        if (want == watching) return;
        watching = platform.WatchKeyboard(want);
    }

    void OnKeyActivity()
    {
        long t = Now;
        if (!typing || hidden || quiet || snooze || pressed || Airborne || tidy != null || activity == "pounce") return;
        if (t - pettedAt <= typeAfterPetMs) return;
        NoteKey(t);
        activity = null;
    }

    // ---------------------------------------------------------------- quiet time and Do not disturb

    void ToggleDoNotDisturb()
    {
        dndUntil = dndUntil > 0 ? 0 : Now + settings.Quiet.DoNotDisturbMs;
        CheckQuiet(Now, true);
    }

    void CheckQuiet(long t, bool force = false)
    {
        if (!force && t < nextQuietCheck) return;
        nextQuietCheck = t + settings.Quiet.CheckMs;
        if (dndUntil > 0 && t >= dndUntil) dndUntil = 0;
        bool should = dndUntil > 0 || platform.IsQuietTime();
        if (should == quiet) return;
        quiet = should;
        sounds.Quiet = should;
        if (should) sounds.Silence();
        ApplyHidden();
    }

    // ---------------------------------------------------------------- sounds

    void MeowOrOwnVoice()
    {
        if (sounds.CustomPurrPath != null)
        {
            sounds.ClearCustomPurr();
            SavePrefs();
            ShowMessage(Strings.T("msg.ownVoice"));
            sounds.Purr(force: true);
        }
        else
        {
            sounds.Meow(force: true);
        }
    }

    void OnPurrPicked(string path)
    {
        if (sounds.SetCustomPurr(path))
        {
            sounds.Enabled = true;
            SavePrefs();
            ShowMessage(Strings.T("msg.purrChosen"));
            sounds.Purr(force: true);
        }
        else
        {
            SavePrefs();   // the previous recording was dropped; remember that
            ShowMessage(Strings.T("msg.purrFailed"));
        }
        UpdateTray();
    }

    // Loads the saved recording at startup; if it is gone or unreadable, Tobi's own voice is used.
    void RestorePurr()
    {
        if (string.IsNullOrEmpty(prefs.PurrPath)) return;
        if (!sounds.SetCustomPurr(prefs.PurrPath))
        {
            prefs.PurrPath = null;
            ShowMessage(Strings.T("msg.purrFailed"));
        }
    }
}
