using System;
using Godot;

namespace Tobi;

/// <summary>
/// Application root: window, mouse, tray menu and position.
/// Tobi's behavior lives in Main.Behavior.cs.
/// </summary>
public partial class Main : Node2D
{
    Settings settings;
    UserPrefs prefs;
    Content content;
    IPlatform platform;
    TobiView view;
    Tray tray;
    Sounds sounds;
    PawPrints prints;
    Window window;

    int catSize;
    Vector2I windowSize;
    double groundX;            // point under the feet (screen pixels)
    int groundY;
    int hopOffsetY;             // upward window offset while hopping
    bool hidden;               // Tobi is not on screen (hidden by the user, or quiet time)
    bool userHidden;           // hidden by the user's choice
    bool disabled;             // another Tobi is already running: this one only quits
    int frameCounter;
    Vector2[] lastRegion;

    bool pressed, dragged;
    bool pressedWhileAsleep;   // pressed while he (manually) slept: a drag wakes him; a plain click is a sleepy pet or a gentle wake-up
    bool calmPress;            // pressed, not dragged yet: nothing is interrupted and his pose stays until it becomes a drag
    long pickUpAt = -1000000;  // when the current drag lifted him
    Vector2I pressMouse;
    double pressX;
    int pressY;
    long pressedAt;            // when the button went down on him

    static readonly bool StartedBySystem = Array.IndexOf(OS.GetCmdlineArgs(), "--autostart") >= 0 || Array.IndexOf(OS.GetCmdlineUserArgs(), "--autostart") >= 0;

    internal static long Now => (long)NowExact;

    public override void _Ready()
    {
        if (!AcquireInstanceLock())
        {
            // Another Tobi is running (it will open its panel). Create nothing and quit.
            disabled = true;
            SetProcess(false);
            SetProcessInput(false);
            GetTree().Quit();
            return;
        }

        window = GetWindow();
        window.TransparentBg = true;

        settings = Settings.Load();
        prefs = UserPrefs.Load();
        content = new Content();
        platform = Platforms.Create();

        catSize = settings.ValidSize(prefs.Size ?? settings.Size);
        roam = prefs.Roam ?? true;
        leavePrints = prefs.PawPrints ?? true;
        typing = prefs.Typing ?? true;
        sameKeys = prefs.SameKeys ?? true;
        LoadOptions();

        view = new TobiView();
        AddChild(view);
        CreateSideRig();

        sounds = new Sounds { Config = settings.Sounds, Enabled = prefs.Sounds ?? true };
        AddChild(sounds);
        ApplyVolumes();
        RestorePurr();

        prints = PawPrints.Create(this, settings.PawPrints);

        tray = new Tray { SizeOptions = settings.SizeOptions, LeftOpensPanel = OS.GetName() != "macOS" };
        tray.Chosen += OnTrayChoice;
        AddChild(tray);

        StartBrain();
        SetUpStage();
        ApplyWindowSize();
        var z = StartGround();
        groundX = z.X;
        groundY = Floor(Ground);      // no floating in mid-air, wherever he was last time
        MoveWindow();
        StartBehavior();
        platform.KeyActivity += OnKeyActivity;
        UpdateKeyboardWatch();
        UpdateTray();
        CreatePanel();
        CreateWhy();
        CreateDesigner();
        // Started together with the computer he comes alone, without the panel.
        if (!Stats && openAtStart && !StartedBySystem) OpenPanel();

        GD.Print($"Tobi started. Platform: {platform.Name}, size: {catSize} px, screens: {DisplayServer.GetScreenCount()}, position: {z}");
        // Developer capture (--capture folder): save frames and run a test walk and zoomies.
        DevCapture capture = DevCapture.Attach(this);
        if (capture != null)
        {
            capture.Around = CatRect;
            keysIgnored = true;     // whoever types meanwhile must not call him away from the plan
            capture.ReadScreen = platform.CaptureScreen;
            var plan = new System.Collections.Generic.Queue<(double At, string What)>(new[]
            {
                (1.5, "walk"), (10.5, "gallop"), (17.0, "turn"), (22.0, "angry"), (30.0, "scratch"), (41.0, "shake"), (43.5, "knead"), (53.5, "tailChase"), (62.0, "heads"), (70.0, "carry"), (91.5, "paw"), (96.0, "sleep"), (102.0, "sleepMove"), (106.0, "sleepSwap"), (111.0, "sleepPeek"), (116.0, "type:front"), (134.0, "type:low"), (145.0, "type:side"), (156.0, "type:lie"), (168.0, "climbWild"), (186.0, "climbCalm"), (214.0, "panels"),
            });
            if (DevCapture.PanelOnly) plan = new(new[] { (1.5, "panels") });
            capture.Script = seconds =>
            {
                if (plan.Count == 0 || seconds < plan.Peek().At) return;
                if (plan.Peek().What.StartsWith("climb") && (Airborne || crouching)) return;     // first he comes down
                string what = plan.Dequeue().What;
                if (what == "heads") headDemoAt = Now;
                else if (what.StartsWith("sleep") && what.Length > 5) ShiftSleep(what[5..].ToLowerInvariant(), Now);
                else if (what.StartsWith("type:"))
                {
                    placeDemo = what[5..];
                    soloDemo = true;
                    React("type");
                    soloUntil = Now + 8000;
                }
                else if (what == "panels") panelShotStep = 0;
                else if (what == "carry") carryDemoAt = Now;
                else if (what is "groom" or "scratch" or "sleep" or "paw" or "knead" or "type") React(what);
                else RunMomentTest(what);
            };
        }
    }

    public override void _Process(double delta)
    {
        if (disabled) return;
        TickClock();
        long t = Now;
        platform.Poll();
        CheckStage(t);
        CheckSignal(t);
        CheckQuiet(t);
        BrainStep(t);
        // Once, after the windows are on screen: hide from the taskbar and do not steal focus.
        if (frameCounter < 3 && ++frameCounter == 2)
        {
            platform.PrepareWindow(window);
            prints.PrepareWindow(platform);
        }
        StepStage();

        StepCarryDemo(t);
        StepPanelShots();
        if (pressed)
        {
            if (demoHand == null && platform.IsLeftButtonDown() == false) DragEnd();
            else DragUpdate();
        }
        PollOutsideClicks(t);

        prints.Tick(t);
        if (hidden)
        {
            SetPace(false);
            return;
        }
        BehaviorStep(t);
        SetPace(pressed || Airborne || SideFull);
    }

    public override void _Input(InputEvent inputEvent)
    {
        if (hidden) return;
        // The cursor may have left him since the last frame.
        if (staged && inputEvent is InputEventMouseButton { Pressed: true } && !CursorOnTobi()) return;
        // Right click on Tobi opens his panel. A double left click is just two pets, so he can be petted as fast as you like.
        if (inputEvent is InputEventMouseButton menu && menu.ButtonIndex == MouseButton.Right && menu.Pressed)
        {
            OpenPanel();
            return;
        }
        if (demoHand != null) return;     // developer capture: the real mouse must not take him out of the test hand
        if (inputEvent is InputEventMouseButton button && button.ButtonIndex == MouseButton.Left)
        {
            if (button.Pressed)
            {
                ownPressFrame = (long)Engine.GetProcessFrames();
                OnPressed();
            }
            else if (pressed) DragEnd();
        }
        else if (inputEvent is InputEventMouseMotion && pressed)
        {
            DragUpdate();
        }
    }

    public override void _ExitTree()
    {
        SavePosition();
        brain?.Save();
        if (watching) platform?.WatchKeyboard(false);
        lockStream?.Dispose();
        lockStream = null;
    }

    // ---------------------------------------------------------------- window and hit region

    void ApplyWindowSize()
    {
        // Room for a stretched out cat (gallop, jump), for paws below the ground line and for hanging by the tail.
        var cfg = settings.Rig;
        bottomMargin = (int)Math.Ceiling(catSize * cfg.BottomMarginSizes);
        windowSize = new Vector2I((int)Math.Ceiling(catSize * cfg.WindowWidthSizes), (int)Math.Ceiling(catSize * cfg.TopMarginSizes) + bottomMargin);
        if (staged)
        {
            stageSpan = ScreenSpan();
            stageLeft = stageSpan.X;
            windowSize.X = stageSpan.Y - stageSpan.X;
        }
        window.Size = windowSize;
        view.Position = new Vector2(windowSize.X / 2, windowSize.Y - bottomMargin);
        if (rigView != null) rigView.Position = view.Position;
        ResetSide();
        lastRegion = null;
        lastKey = "";
    }

    void MoveWindow()
    {
        int x = (int)Math.Round(groundX) + jiggleX, top = groundY - windowSize.Y + bottomMargin + hopOffsetY;
        if (!staged)
        {
            window.Position = new Vector2I(x - windowSize.X / 2, top);
            return;
        }
        // The strip only follows him up and down; sideways he moves inside it.
        var at = new Vector2I(stageLeft, top);
        if (window.Position != at) window.Position = at;
        view.Position = new Vector2(x - stageLeft, windowSize.Y - bottomMargin);
        if (rigView != null) rigView.Position = view.Position;
        stageIcon?.Place();
    }

    // Clicks are captured only on the visible part of Tobi; the rest passes through to the window below.
    // On the stage the region is only remembered (StepStage asks whether the cursor is in it). Without it the system keeps the
    // region; on Windows nothing outside it is drawn, so regions cover everything, including shadow and heart.
    static readonly Vector2[] EmptyRegion = { Vector2.Zero, new(1, 0), new(0, 1) };

    void SetHitRegion(Vector2[] region)
    {
        if (hidden || region == null) region = EmptyRegion;
        if (ReferenceEquals(region, lastRegion)) return;
        lastRegion = region;
        if (staged) return;
        if (ReferenceEquals(region, EmptyRegion))
        {
            window.MousePassthroughPolygon = EmptyRegion;
            return;
        }
        var shifted = new Vector2[region.Length];
        for (int i = 0; i < region.Length; i++) shifted[i] = region[i] + view.Position;
        window.MousePassthroughPolygon = shifted;
    }

    // ---------------------------------------------------------------- dragging and petting

    void OnPressed()
    {
        pressedAt = Now;
        if (tidy != null)
        {
            // While he tidies up, a press does nothing: only a real drag stops him (DragUpdate).
            pressed = true;
            dragged = false;
            pressMouse = Hand;
            pressX = groundX;
            pressY = groundY;
            return;
        }
        pressedOnSleeper = IsSleeping(Now);
        NoteGrip();
        pressed = true;
        dragged = false;
        pressMouse = Hand;
        pressX = groundX;
        pressY = groundY;
        // A press alone changes nothing on screen: it may become a pet (a click) or a drag. Only a real drag stops
        // what he is doing and picks him up (DragUpdate). Before, every press switched him to the held pose at once,
        // so clicking quickly to pet him flashed that pose (Phase 7, clean clicking).
        pressedWhileAsleep = snooze;
        calmPress = true;
    }

    /// <summary>Stops whatever Tobi is doing because he is being pressed or dragged.</summary>
    void InterruptPress()
    {
        GrabFromWall();
        InterruptFlight();
        activity = null;
        StopWalk();
        CancelMoments();
        EndDecision(true);
        watchUntil = 0;
        if (!snooze) Wake();
    }

    void DragUpdate()
    {
        Vector2I delta = Hand - pressMouse;
        PetWhileHeld();
        // Not to be carried: the button can only pet him.
        if (!dragged && demoHand == null && (!mayBeCarried || stays)) return;
        if (!dragged && Math.Abs(delta.X) + Math.Abs(delta.Y) > 4)
        {
            dragged = true;
            if (tidy != null) EndTidy(Strings.T("tidy.stopped"));
            if (calmPress)
            {
                calmPress = false;
                InterruptPress();
                NoteLift(Now, pressedOnSleeper);
                BeginGrip(Now);
                pickUpAt = Now;   // a short stretch as he is lifted (ApplyLiveliness)
            }
        }
        if (!dragged) return;
        NoteCarry(Now);
        Detach();
        if (InHand)
        {
            CarryAlong(pressMouse + delta, Now);
        }
        else
        {
            groundX = pressX + delta.X;
            groundY = pressY + delta.Y;
        }
        MoveWindow();
    }

    void DragEnd()
    {
        pressed = false;
        calmPress = false;
        bool wasAsleep = pressedWhileAsleep;
        pressedWhileAsleep = false;
        if (!dragged)
        {
            // With "hold to pet" a click is nothing; the petting happened while the button was down (PetWhileHeld).
            if (petByHolding && demoHand == null) return;
            // His paw was touched: he gives it.
            if (pressGrip == RigGrip.FrontPaw && Alive && !IsAngry(Now) && Now >= enoughUntil && posture is "sit" or "curious" && !wasAsleep)
            {
                React("paw");
                return;
            }
            React("pet");   // on a sleeper this is a sleepy pet, or a gentle wake-up and then the pet (Main.Transitions.cs)
            return;
        }
        dragged = false;
        if (wasAsleep) Wake();
        carried = false;
        if (Alive && !IsAngry(Now) && Dice.Chance(settings.Alive.Shake.AfterCarryChance)) PlanShake(Now + 900);
        Settle();
        PlanWalk();
        DropPet();
        if (!Airborne && !crouching && !BeginFall(Now)) BeginLandingSquash(Now);   // set down softly
        SavePosition();
    }

    // ---------------------------------------------------------------- position

    static int ClampInt(int value, int min, int max) => Math.Max(min, Math.Min(value, max));

    static int FindScreen(Vector2I point)
    {
        int screen = DisplayServer.GetScreenFromRect(new Rect2(point.X, point.Y - 1, 1, 1));
        return screen >= 0 && screen < DisplayServer.GetScreenCount() ? screen : DisplayServer.GetPrimaryScreen();
    }

    Vector2I Ground => new((int)Math.Round(groundX), groundY);

    /// <summary>Usable area of the screen Tobi is on (excluding the taskbar).</summary>
    Rect2I WorkArea => DisplayServer.ScreenGetUsableRect(FindScreen(Ground));

    // Keep the feet inside the screen's usable area.
    Vector2I FitToScreen(Vector2I z)
    {
        Rect2I r = DisplayServer.ScreenGetUsableRect(FindScreen(z));
        int x = ClampInt(z.X, r.Position.X + catSize / 2, r.End.X - catSize / 2);
        int y = ClampInt(z.Y, r.Position.Y + (int)(catSize * 1.12f), r.End.Y);
        return new Vector2I(x, y);
    }

    void Settle()
    {
        var z = FitToScreen(Ground);
        if (perchId != 0 && !Airborne && !IsEmpty(rail))
        {
            int pad = (int)(catSize * settings.Walk.EdgeMargin);
            z.X = ClampInt(z.X, rail.Position.X + pad, rail.End.X - pad);
        }
        groundX = z.X;
        groundY = z.Y;
        MoveWindow();
    }

    Vector2I HomePosition(int screen)
    {
        Rect2I r = DisplayServer.ScreenGetUsableRect(screen);
        var b = settings.Start;
        return FitToScreen(new Vector2I(r.Position.X + catSize / 2 + b.FromLeftPx, r.End.Y - b.FromBottomPx));
    }

    // The position is stored as a ratio of the screen's usable area, not as pixels.
    Vector2I StartGround()
    {
        var k = prefs.Position;
        if (k != null && k.Screen >= 0 && k.Screen < DisplayServer.GetScreenCount())
        {
            Rect2I r = DisplayServer.ScreenGetUsableRect(k.Screen);
            var z = new Vector2I(r.Position.X + (int)Math.Round(k.X * r.Size.X), r.Position.Y + (int)Math.Round(k.Y * r.Size.Y));
            return FitToScreen(z);
        }
        return HomePosition(DisplayServer.GetPrimaryScreen());
    }

    void SavePosition()
    {
        if (prefs == null) return;
        int screen = FindScreen(Ground);
        Rect2I r = DisplayServer.ScreenGetUsableRect(screen);
        if (r.Size.X <= 0 || r.Size.Y <= 0) return;
        // On a window or in flight, the window may be gone at the next start: save the spot on the ground below.
        int y = perchId != 0 || Airborne ? r.End.Y - settings.Perch.GroundGapPx : groundY;
        prefs.Position = new SavedPosition
        {
            Screen = screen,
            X = (groundX - r.Position.X) / r.Size.X,
            Y = (y - r.Position.Y) / (double)r.Size.Y,
        };
        prefs.Save();
    }

    void SavePrefs()
    {
        prefs.Size = catSize;
        prefs.Roam = roam;
        prefs.PawPrints = leavePrints;
        prefs.Sounds = sounds.Enabled;
        prefs.Typing = typing;
        prefs.SameKeys = sameKeys;
        prefs.PurrPath = sounds.CustomPurrPath;
        StoreOptions();
        prefs.Save();
    }

    // ---------------------------------------------------------------- size and hiding

    void ChangeSize(int newSize)
    {
        if (newSize == catSize) return;
        StopWalk();
        if (OnWall) InterruptFlight();
        prints.Clear();
        catSize = newSize;
        ApplyWindowSize();
        if (!Airborne) Settle();
        SavePrefs();
    }

    void ToggleHidden()
    {
        userHidden = !userHidden;
        brain.Diary.Tell(userHidden ? "hidden" : "shown");
        ApplyHidden();
    }

    // Tobi is out of sight when the user hid him, or during quiet time and Do not disturb (not saved as a preference).
    void ApplyHidden()
    {
        bool should = userHidden || quiet;
        if (should != hidden)
        {
            hidden = should;
            if (hidden && tidy != null) EndTidy(Strings.T("tidy.stopped"));
            pressed = false;
            sounds.Silence();
            prints.Clear();
            if (hidden)
            {
                EndDecision(true);
                watchUntil = 0;
                activity = null;
                CancelMoments();
                InterruptFlight();
                StopWalk();
            }
            else
            {
                Wake();
            }
            view.Visible = !hidden;
            ResetSide();
            lastKey = "";
            SetHitRegion(null);
        }
        UpdateKeyboardWatch();
        UpdateTray();
    }

    // ---------------------------------------------------------------- tray

    void UpdateTray()
    {
        tray.Refresh(userHidden, roam, leavePrints, sounds.Enabled, sameKeys, catSize, snooze);
        UpdateTidyTray();
    }

    void OnTrayChoice(int choice)
    {
        switch (choice)
        {
            case Tray.OpenPanel: OpenPanel(); break;
            case Tray.Why: OpenWhy(); break;
            case Tray.Pet: AskedFor("pet"); React("pet"); break;
            case Tray.Paw: AskedFor("paw"); React("paw"); break;
            case Tray.Stretch: AskedFor("stretch"); React("stretch"); break;
            case Tray.Groom: AskedFor("groom"); React("groom"); break;
            case Tray.Scratch: AskedFor("scratch"); React("scratch"); break;
            case Tray.Roll: AskedFor("roll"); React("roll"); break;
            case Tray.Pounce: AskedFor("pounce"); React("pounce"); break;
            case Tray.Walk: AskedFor("walk"); React("walk"); break;
            case Tray.ChangeRest: AskedFor("rest"); React("rest"); break;
            case Tray.SleepWake: AskedFor("sleep"); React("sleep"); break;

            case Tray.Roam: ToggleRoam(); break;
            case Tray.PawPrints: TogglePrints(); break;
            case Tray.Sounds: ToggleSounds(); break;
            case Tray.SameKeys: ToggleSameKeys(); break;

            case Tray.ToggleHide:
                ToggleHidden();
                break;
            case Tray.ResetPosition: GoHome(); break;
            case Tray.Quit:
                QuitApp();
                break;

            case Tray.Tidy:
            case Tray.TidyUndo:
            case Tray.TidyFirst:
            case Tray.TidyRemember:
            case Tray.TidyRestore:
                OnTidyTrayChoice(choice);
                break;
            default:
                int i = choice - Tray.FirstSize;
                if (i >= 0 && i < settings.SizeOptions.Length) ChangeSize(settings.SizeOptions[i]);
                break;
        }
        UpdateTray();
    }

    void GoHome()
    {
        InterruptFlight();
        StopWalk();
        Detach();
        var home = HomePosition(DisplayServer.GetPrimaryScreen());
        groundX = home.X;
        groundY = home.Y;
        MoveWindow();
        SavePosition();
    }

    void ToggleRoam()
    {
        roam = !roam;
        if (!roam)
        {
            EndDecision(true);
            StopWalk();
        }
        PlanWalk();
        SavePrefs();
    }

    void TogglePrints()
    {
        leavePrints = !leavePrints;
        if (!leavePrints) prints.Clear();
        SavePrefs();
    }

    void ToggleSounds()
    {
        sounds.Enabled = !sounds.Enabled;
        if (!sounds.Enabled) sounds.Silence();
        SavePrefs();
    }

    void QuitApp()
    {
        if (tidy != null) EndTidy(Strings.T("tidy.stopped"));
        SavePosition();
        SavePrefs();
        brain?.Save();
        GetTree().Quit();
    }
}
