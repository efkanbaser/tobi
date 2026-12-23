using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Tobi;

/// <summary>
/// Phase 6, "Let Tobi tidy up": start, stop, skip, layout records and the small helpers.
/// The steps of one job (walk, bite or swat, set down, wait) are in Main.TidySteps.cs.
/// </summary>
public partial class Main
{
    /// <summary>The tidy in progress, or null.</summary>
    TidyRun tidy;
    Boredom tidyBoredom;

    enum TidyStep { Pick, Walk, Hesitate, Bend, Lift, SetDown, Release, Wait, Windup, Swat, Fly, Bounce, Watch, Return }

    /// <summary>Everything one tidy needs. Icon positions are screen points (top-left corners of the icon images).</summary>
    sealed class TidyRun
    {
        public IDesktopIcons Desk;
        public List<TidyItem> Items = new();
        public IntPoint[] Targets;
        public IntPoint[] Originals;
        public IntRect Area;
        /// <summary>Screens, the primary screen's size, work area and DPI when the tidy started (see DisplaySignature).</summary>
        public string Display = "";
        public int IconSize;
        public IntPoint Pitch;
        public uint OldFlags;
        public List<int> Queue = new();
        public HashSet<int> Skipped = new();
        public int Total, Jobs, Index = -1;
        public string Method = "";
        public bool UsedCarry, UsedSwat;
        public TidyStep Step, Next;
        public long StepStart, StepEnd, NextCheck, NextTip, BendMs;
        /// <summary>When the windows of a placed icon close (0 = none pending). They stay a moment after the real move,
        /// because Explorer repaints the desktop a little later; closing at once flashed the icon at its old spot.</summary>
        public long CloseIconAt;
        /// <summary>Item position -> top-left of the icon image, as Explorer draws it (measured, see IconCalibration).</summary>
        public Vector2I ImageOffset;
        /// <summary>True once the offset is measured; the first job waits for it (CalibrateAt).</summary>
        public bool Calibrated;
        public long CalibrateAt;
        public Vector2 WalkFrom, WalkTo, IconFrom, IconTo, GoalCenter;
        public double WalkDist, Walked, ArcHeight;
        /// <summary>The way he faces when the walk has ended (the rig looks where it walks meanwhile).</summary>
        public int ArriveFace;
        public bool Carrying;
        public ITidyPicture Icon, Patch;
        /// <summary>The patch is ready but waits off the screen; at this time it goes over the spot the icon left (0: no patch waiting).</summary>
        public long PatchAt;
        public Vector2I PatchSpot;
        public long HomeWindow;
        public Vector2 HomeFeet;
        public string Result = "";
        public bool Success;
    }

    bool TidySupported => platform != null && platform.Name == "Windows";

    bool HasLayout(string name) => Layouts().Exists(name);

    static LayoutStore Layouts() => new(ProjectSettings.GlobalizePath("user://layouts"));

    /// <summary>Feet position on screen, as a float point.</summary>
    Vector2 FeetF => new((float)groundX, groundY);

    // ---------------------------------------------------------------- start

    void StartTidy()
    {
        if (tidy != null || quiet) return;
        if (!HasLayout("designed"))
        {
            ShowMessage(Strings.T("designer.needDesign"));
            OpenDesigner(Strings.T("designer.needDesign"));
            return;
        }
        string openError = null;
        IDesktopIcons desk = platform.OpenDesktopIcons(out openError);
        if (desk == null)
        {
            ShowMessage(openError ?? Strings.T("tidy.unsupported"));
            return;
        }
        if (Airborne || crouching)
        {
            desk.Dispose();
            ShowMessage(Strings.T("tidy.wait"));
            return;
        }

        uint oldFlags = desk.LayoutFlags;
        try
        {
            List<TidyItem> items = ReadDesktop(desk);
            IntRect area = ToIntRect(desk.IconArea);
            IntPoint pitch = new(desk.Pitch.X, desk.Pitch.Y);
            // The target is the layout the user designed. Icons it does not know keep their place.
            SavedLayout designed = Layouts().Load("designed") ?? throw new InvalidOperationException(Strings.T("designer.needDesign"));
            IntPoint[] targets = LayoutStore.Apply(designed, items);
            TidyDebug.Write("tidy started", desk, items, targets);
            List<int> pending = TidyLayout.Pending(items, targets);
            if (pending.Count == 0)
            {
                desk.Dispose();
                ShowMessage(Strings.T("tidy.nothing"));
                React("stretch");
                return;
            }

            // The layout before this tidy is kept (Undo last tidy); the very first one is kept for good.
            SavedLayout before = LayoutStore.Capture(items, oldFlags, DateTime.UtcNow);
            LayoutStore store = Layouts();
            store.Save("last", before);
            if (!store.Exists("first")) store.Save("first", before);

            var run = new TidyRun
            {
                Desk = desk,
                Items = items,
                Targets = targets,
                Originals = items.Select(item => item.Position).ToArray(),
                Area = area,
                IconSize = desk.IconSize,
                Pitch = pitch,
                OldFlags = oldFlags,
                Total = pending.Count,
                HomeWindow = perchId,
                HomeFeet = FeetF,
                NextCheck = Now + settings.Tidy.StateCheckMs,
                NextTip = Now,
                Display = DisplaySignature(),
                ImageOffset = IconCalibration.Fallback(desk.IconSize, desk.Pitch),
                // One frame later the panel is hidden, so it cannot cover an icon in the screenshots.
                CalibrateAt = Now + Math.Max(0, settings.Tidy.CalibrateDelayMs),
            };
            run.Queue.AddRange(pending);

            desk.SetLayoutFlags(0);
            Detach();
            StopWalk();
            CancelMoments();
            EndDecision(true);
            watchUntil = 0;
            activity = null;
            prints.Clear();
            Wake();
            if (userHidden) ToggleHidden();
            panel?.Hide();
            tidyBoredom = new Boredom(settings.Boredom);
            tidy = run;
            if (!OnFeet)
            {
                // He turns and stands up before the first walk.
                NewSeq();
                AddRise();
                BeginSeq(SeqKind.ActivityRise, null);
            }
            brain.LogEvent(Strings.T("tidy.why.start"), pending.Count + " icons to move");
            brain.Diary.Tell("tidy.start");
            ShowMessage(Strings.T("tidy.starting"));
        }
        catch (Exception error)
        {
            try
            {
                desk.SetLayoutFlags(oldFlags);
            }
            catch (Exception)
            {
                // Windows refused; nothing else can be done here.
            }
            desk.Dispose();
            ShowMessage(Strings.T("tidy.failed", error.Message));
        }
        UpdateTray();
    }

    void ToggleTidy()
    {
        if (tidy != null) EndTidy(Strings.T("tidy.stopped"));
        else StartTidy();
    }

    // ---------------------------------------------------------------- stop, skip, finish

    /// <summary>Stops the tidy and puts every icon back where it was when the tidy started.</summary>
    void EndTidy(string message)
    {
        TidyRun r = tidy;
        if (r == null) return;
        tidy = null;
        StopSeq();
        CloseMovingIcon(r);
        string result = message;
        try
        {
            r.Desk.MoveAll(ToScreen(r.Originals));
        }
        catch (Exception error)
        {
            result = Strings.T("tidy.restoreFailed", error.Message);
        }
        try
        {
            r.Desk.SetLayoutFlags(r.OldFlags);
        }
        catch (Exception)
        {
            // The icons are back, but Windows refused the old auto-arrange / align-to-grid settings: say so.
            result = Strings.T("tidy.flagsFailed");
        }
        r.Desk.Dispose();
        tray.SetTip(Strings.T("tray.tooltip"));
        ShowMessage(result);
        brain.LogEvent(Strings.T("tidy.why.stopped"), result);
        brain.Diary.Tell("tidy.stopped");
        UpdateTray();
    }

    /// <summary>Skip animation: the remaining icons jump to their spots at once, then Tobi steps aside and goes home.</summary>
    void SkipTidy()
    {
        TidyRun r = tidy;
        if (r == null) return;
        StopSeq();
        CloseMovingIcon(r);
        try
        {
            RefreshPositions(r);
            var positions = new Vector2I[r.Items.Count];
            for (int i = 0; i < r.Items.Count; i++)
            {
                IntPoint spot = r.Skipped.Contains(i) ? r.Items[i].Position : r.Targets[i];
                positions[i] = new Vector2I(spot.X, spot.Y);
            }
            r.Desk.MoveAll(positions);
            r.Queue.Clear();
            r.Index = -1;
            RefreshPositions(r);
            StartFinish(Now);
        }
        catch (Exception error)
        {
            EndTidy(Strings.T("tidy.failed", error.Message));
        }
    }

    /// <summary>Checks the result, then Tobi steps aside once.</summary>
    void StartFinish(long t)
    {
        TidyRun r = tidy;
        RefreshPositions(r);
        int moved = 0;
        for (int i = 0; i < r.Items.Count; i++)
        {
            if (!r.Skipped.Contains(i) && r.Items[i].Position != r.Originals[i]) moved++;
        }
        int missed = TidyLayout.Pending(r.Items, r.Targets).Count(i => !r.Skipped.Contains(i));
        r.Success = missed == 0;
        if (missed > 0) r.Result = Strings.T("tidy.notAll", missed);
        else if (r.Skipped.Count == 0) r.Result = Strings.T("tidy.done", moved);
        else r.Result = Strings.T("tidy.doneSkipped", moved, r.Skipped.Count);

        CloseMovingIcon(r);
        int dir = -facing;
        Vector2 aside = FeetF + new Vector2(dir * (float)(settings.Tidy.AsideSizes * catSize), 0);
        Vector2I fitted = FitToScreen(new Vector2I((int)Math.Round(aside.X), (int)Math.Round(aside.Y)));
        GoWalk(t, new Vector2(fitted.X, fitted.Y), settings.Tidy.WalkSpeed, TidyStep.Return, dir);
    }

    /// <summary>The last step: the desktop is closed and Tobi jumps back to where he was.</summary>
    void EndTidyHome(long t)
    {
        TidyRun r = tidy;
        tidy = null;
        CloseMovingIcon(r);
        r.Desk.Dispose();
        tray.SetTip(Strings.T("tray.tooltip"));
        if (r.Success)
        {
            pettedAt = t;
            sounds.Meow(force: true);
            brain.Event("tidy");
        }
        ShowMessage(r.Result);
        brain.LogEvent(Strings.T("tidy.why.done"), r.Result);
        brain.Diary.Tell("tidy.done");
        ReturnHome(t, r);
        UpdateTray();
    }

    void ReturnHome(long t, TidyRun r)
    {
        int x = (int)Math.Round(r.HomeFeet.X);
        Rect2I edge = r.HomeWindow != 0 ? UsableEdge(r.HomeWindow) : new Rect2I();
        if (!IsEmpty(edge))
        {
            Launch(OnRail(edge, x), r.HomeWindow, edge, t);
            return;
        }
        Launch(FitToScreen(new Vector2I(x, (int)Math.Round(r.HomeFeet.Y))), 0, new Rect2I(), t);
    }

    // ---------------------------------------------------------------- layout records

    void RememberLayout()
    {
        if (tidy != null) return;
        IDesktopIcons desk = OpenDesk();
        if (desk == null) return;
        try
        {
            List<TidyItem> items = ReadDesktop(desk);
            Layouts().Save("remembered", LayoutStore.Capture(items, desk.LayoutFlags, DateTime.UtcNow));
            ShowMessage(Strings.T("tidy.remembered"));
        }
        catch (Exception error)
        {
            ShowMessage(Strings.T("tidy.layoutFailed", error.Message));
        }
        finally
        {
            desk.Dispose();
        }
        UpdateTray();
    }

    /// <summary>Puts a saved layout back (last, first or remembered), with its auto-arrange flags.</summary>
    void RestoreLayout(string name, string doneKey)
    {
        if (tidy != null) return;
        SavedLayout layout = Layouts().Load(name);
        if (layout == null)
        {
            ShowMessage(Strings.T("tidy.noRecord"));
            return;
        }
        IDesktopIcons desk = OpenDesk();
        if (desk == null) return;
        try
        {
            List<TidyItem> items = ReadDesktop(desk);
            IntPoint[] targets = LayoutStore.Apply(layout, items);
            // Auto-arrange must be off while the icons move, or Explorer snaps them; the saved flags come back afterwards.
            desk.SetLayoutFlags(0);
            desk.MoveAll(ToScreen(targets));
            desk.SetLayoutFlags(layout.LayoutFlags);
            int missed = TidyLayout.Pending(ReadDesktop(desk), targets).Count;
            ShowMessage(missed == 0 ? Strings.T(doneKey) : Strings.T("tidy.restoreMissed", missed));
        }
        catch (Exception error)
        {
            ShowMessage(Strings.T("tidy.layoutFailed", error.Message));
        }
        finally
        {
            desk.Dispose();
        }
        UpdateTray();
    }

    // ---------------------------------------------------------------- layout designer

    LayoutDesigner designer;

    void CreateDesigner()
    {
        designer = new LayoutDesigner(platform, Layouts(), prefs, settings.Tidy)
        {
            IsTidying = () => tidy != null,
            MeasureImageOffset = desk => MeasureImageOffset(desk, out _),
        };
        designer.TidyRequested += () => StartTidy();
        AddChild(designer);
    }

    void OpenDesigner(string message) => designer?.Open(DisplayServer.MouseGetPosition(), message);

    IDesktopIcons OpenDesk()
    {
        string openError = null;
        IDesktopIcons desk = platform.OpenDesktopIcons(out openError);
        if (desk == null) ShowMessage(openError ?? Strings.T("tidy.unsupported"));
        return desk;
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>One TidyItem per icon, in the order of desk.Icons, with the current position read from Windows.</summary>
    internal static List<TidyItem> ReadDesktop(IDesktopIcons desk)
    {
        var items = new List<TidyItem>(desk.Icons.Count);
        for (int i = 0; i < desk.Icons.Count; i++)
        {
            DesktopIcon icon = desk.Icons[i];
            Vector2I p = desk.PositionOf(i);
            items.Add(new TidyItem
            {
                Id = icon.Id,
                Name = icon.Name,
                Kind = icon.Kind,
                IsThisPc = icon.IsThisPc,
                IsRecycleBin = icon.IsRecycleBin,
                Position = new IntPoint(p.X, p.Y),
            });
        }
        return items;
    }

    static void RefreshPositions(TidyRun r)
    {
        for (int i = 0; i < r.Items.Count; i++)
        {
            Vector2I p = r.Desk.PositionOf(i);
            r.Items[i].Position = new IntPoint(p.X, p.Y);
        }
    }

    static IntRect ToIntRect(Rect2I r) => new(r.Position.X, r.Position.Y, r.Size.X, r.Size.Y);

    static Rect2I ToRect(IntRect r) => new(r.X, r.Y, r.Width, r.Height);

    static Vector2I[] ToScreen(IntPoint[] points) => points.Select(p => new Vector2I(p.X, p.Y)).ToArray();

    /// <summary>The centre of an icon's image on screen, from its item position (Explorer's) and the measured image offset.</summary>
    static Vector2 ImageCenter(TidyRun r, IntPoint item) =>
        new(item.X + r.ImageOffset.X + r.IconSize / 2f, item.Y + r.ImageOffset.Y + r.IconSize / 2f);

    /// <summary>The top-left of an icon's image on screen, from its item position.</summary>
    static Vector2I ImageTopLeft(TidyRun r, IntPoint item) => new(item.X + r.ImageOffset.X, item.Y + r.ImageOffset.Y);

    /// <summary>Last measured image offset, kept for the next tidy and the designer while the icon size and grid stay the same.</summary>
    Vector2I? knownImageOffset;
    int knownOffsetSize;
    Vector2I knownOffsetPitch;

    /// <summary>The image offset to use for this desktop: the remembered one if it still fits, otherwise the fallback.</summary>
    internal Vector2I ImageOffsetFor(IDesktopIcons desk) =>
        knownImageOffset != null && knownOffsetSize == desk.IconSize && knownOffsetPitch == desk.Pitch
            ? knownImageOffset.Value
            : IconCalibration.Fallback(desk.IconSize, desk.Pitch);

    /// <summary>Measures where Explorer draws icon images inside their items, on icons Tobi and the cursor do not cover.
    /// Keeps the previous measurement (or the fallback) if nothing could be matched, and logs the result.</summary>
    void Calibrate(TidyRun r)
    {
        r.Calibrated = true;
        r.ImageOffset = MeasureImageOffset(r.Desk, out bool measured);
        brain.LogEvent(Strings.T(measured ? "tidy.why.calibrated" : "tidy.why.calibrateFailed"), r.ImageOffset.ToString());
    }

    /// <summary>Measures the image offset now on icons that Tobi, the panel and the cursor do not cover, and remembers it.
    /// If nothing matched: the remembered offset (same icon size and grid) or the usual place; measured is then false.</summary>
    Vector2I MeasureImageOffset(IDesktopIcons desk, out bool measured)
    {
        var cfg = settings.Tidy;
        Rect2I cat = CatRect();
        bool panelShown = panel != null && panel.Visible;
        Rect2I panelRect = panelShown ? new Rect2I(panel.Position, panel.Size) : new Rect2I();
        Vector2I mouse = DisplayServer.MouseGetPosition();
        Vector2I? found = IconCalibration.Measure(desk,
            area => area.Intersects(cat) || (panelShown && area.Intersects(panelRect)) || area.Grow(4).HasPoint(mouse),
            Math.Max(1, cfg.CalibrateIcons), cfg.CalibrateMaxError);
        measured = found != null;
        if (found == null) return ImageOffsetFor(desk);
        knownImageOffset = found;
        knownOffsetSize = desk.IconSize;
        knownOffsetPitch = desk.Pitch;
        return found.Value;
    }

    static Vector2 TopLeftOf(Vector2 centre, int size) => centre - new Vector2(size / 2f, size / 2f);

    /// <summary>The square the moving icon's window covers: the spot it left, with a little room for its label.</summary>
    static IntRect PatchRect(TidyRun r, IntPoint at)
    {
        // Centred on the image, from just above it down over the label (up to the next row of icons).
        Vector2I image = ImageTopLeft(r, at);
        int width = Math.Max(r.IconSize + 12, r.Pitch.X);
        int height = Math.Max(r.IconSize + 14, r.Pitch.Y - Math.Max(0, r.ImageOffset.Y) + 2);
        return new IntRect(image.X + r.IconSize / 2 - width / 2, image.Y - 4, width, height);
    }

    /// <summary>The live display state: which screen is primary, and for every screen its position, size, work area and DPI.
    /// Read fresh from the system each time, so a resolution, scaling, work-area or monitor change on any screen is noticed.</summary>
    static string DisplaySignature()
    {
        var text = new System.Text.StringBuilder();
        text.Append(DisplayServer.GetPrimaryScreen());
        int count = DisplayServer.GetScreenCount();
        for (int i = 0; i < count; i++)
        {
            text.Append('|').Append(DisplayServer.ScreenGetPosition(i)).Append(DisplayServer.ScreenGetSize(i))
                .Append(DisplayServer.ScreenGetUsableRect(i)).Append(DisplayServer.ScreenGetDpi(i));
        }
        return text.ToString();
    }

    /// <summary>Shows the icon at its place and covers the spot it left with the desktop background.
    /// inMouth: he will carry it, so it is drawn in his own window; otherwise (a slap) it flies in a window of its own.</summary>
    void OpenMovingIcon(TidyRun r, int index, bool inMouth)
    {
        IntPoint at = r.Items[index].Position;
        Image icon = r.Desk.IconImage(index, r.IconSize);
        if (staged && inMouth)
        {
            // First the picture exactly over the real icon, a moment later the patch below it: no frame shows neither or two.
            r.Icon?.Close();
            stageIcon = new StageIcon(this, window, icon, ImageTopLeft(r, at), r.IconSize);
            r.Icon = stageIcon;
            if (r.Patch == null) PreparePatch(r, index);
            r.PatchAt = Now + settings.Tidy.PatchDelayMs;
            return;
        }
        CloseMovingIcon(r);
        IntRect spot = PatchRect(r, at);
        Image backdrop = r.Desk.Backdrop(ToRect(spot));
        if (backdrop != null)
        {
            r.Patch = new TidyWindow(this, platform, backdrop, new Vector2I(spot.X, spot.Y), new Vector2I(spot.Width, spot.Height));
        }
        r.Icon = new TidyWindow(this, platform, icon, ImageTopLeft(r, at), new Vector2I(r.IconSize, r.IconSize));
        RaiseTobi();
    }

    /// <summary>Makes the patch for the spot an icon will leave and keeps it off the screen until it is needed (PatchAt).</summary>
    void PreparePatch(TidyRun r, int index)
    {
        CloseMovingIcon(r);
        IntRect spot = PatchRect(r, r.Items[index].Position);
        Image backdrop = r.Desk.Backdrop(ToRect(spot));
        if (backdrop == null) return;
        r.PatchSpot = new Vector2I(spot.X, spot.Y);
        var away = new Vector2I(ScreenSpan().X - spot.Width - 200, spot.Y);
        r.Patch = new TidyWindow(this, platform, backdrop, away, new Vector2I(spot.Width, spot.Height));
        RaiseTobi();
    }

    static void StepPatch(TidyRun r, long t)
    {
        if (r.PatchAt == 0 || t < r.PatchAt) return;
        r.PatchAt = 0;
        r.Patch?.MoveTo(r.PatchSpot);
    }

    /// <summary>Puts Tobi's own window back on top of the topmost band, so the carried icon stays behind his mouth
    /// (called only when windows open, not every frame).</summary>
    void RaiseTobi()
    {
        if (window == null || platform.BringToTop(window)) return;
        window.AlwaysOnTop = false;
        window.AlwaysOnTop = true;
    }

    void CloseMovingIcon(TidyRun r)
    {
        r.CloseIconAt = 0;
        r.PatchAt = 0;
        stageIcon = null;
        r.Icon?.Close();
        r.Icon = null;
        r.Patch?.Close();
        r.Patch = null;
    }

    static void MoveIconTo(TidyRun r, Vector2 centre)
    {
        if (r.Icon != null) r.Icon.MoveTo(TopLeftOf(centre, r.IconSize));
    }

    /// <summary>Puts the icon on its spot. Its picture stays exactly on the target and the patch stays over the old spot
    /// for tidy.placeHoldMs, until Explorer has repainted the desktop; then both windows close (see RunTidyFrame).</summary>
    void PlaceIcon(TidyRun r)
    {
        IntPoint spot = r.Targets[r.Index];
        r.Desk.MoveOne(r.Index, new Vector2I(spot.X, spot.Y));
        r.Items[r.Index].Position = spot;
        // Exactly where Explorer will draw the real image, so the two coincide while Explorer repaints.
        r.Icon?.MoveTo(ImageTopLeft(r, spot));
        r.CloseIconAt = Now + Math.Max(1, Dice.RollMs(settings.Tidy.PlaceHoldMs));
    }

    /// <summary>Where a point of Tobi (forward and up, in sizes from the feet) is, given his feet.</summary>
    Vector2 PointOnCat(Vector2 feet, int face, double[] point) =>
        new(feet.X + face * (float)(point[0] * catSize), feet.Y - (float)(point[1] * catSize));

    /// <summary>The feet that put a point of Tobi on a screen point.</summary>
    Vector2 FeetFor(Vector2 target, int face, double[] point) =>
        new(target.X - face * (float)(point[0] * catSize), target.Y + (float)(point[1] * catSize));

    static bool IconMovedByYou(TidyRun r, Vector2I now, int tolerance)
    {
        IntPoint known = r.Items[r.Index].Position;
        return Math.Abs(now.X - known.X) > tolerance || Math.Abs(now.Y - known.Y) > tolerance;
    }

    /// <summary>The line in the panel and in the tray tooltip: "3 / 12 - carrying - icon name".</summary>
    string TidyStatus()
    {
        TidyRun r = tidy;
        if (r == null || r.Index < 0 || r.Index >= r.Items.Count) return Strings.T("tidy.starting");
        string how = Strings.T(r.Method == "swat" ? "tidy.swat" : "tidy.carry");
        return Strings.T("tidy.progress", r.Jobs, r.Total, how, r.Items[r.Index].Name);
    }

    static double TidyProgress(TidyRun r, long t) =>
        Math.Clamp((t - r.StepStart) / (double)Math.Max(1L, r.StepEnd - r.StepStart), 0.0, 1.0);

    // ---------------------------------------------------------------- hooks used by the panel and the tray

    void UpdateTidyTray()
    {
        bool running = tidy != null;
        tray.RefreshTidy(TidySupported, running, HasLayout("last"), HasLayout("first"), HasLayout("remembered"));
    }

    void OnTidyTrayChoice(int choice)
    {
        switch (choice)
        {
            case Tray.Tidy: ToggleTidy(); break;
            case Tray.DesignLayout: OpenDesigner(null); break;
            case Tray.TidyUndo: RestoreLayout("last", "tidy.undone"); break;
            case Tray.TidyFirst: RestoreLayout("first", "tidy.firstBack"); break;
            case Tray.TidyRemember: RememberLayout(); break;
            case Tray.TidyRestore: RestoreLayout("remembered", "tidy.restored"); break;
        }
    }
}
