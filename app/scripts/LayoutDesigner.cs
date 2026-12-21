using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Tobi;

/// <summary>One desktop icon as the designer shows it. Index is its place in the desk's Icons list.</summary>
internal sealed class DesignIcon
{
    public string Id = "";
    public string Name = "";
    public string Kind = "";
    public bool IsThisPc;
    public bool IsRecycleBin;
    public Texture2D Texture;
    public bool TriedImage;
}

/// <summary>
/// "Design your desktop": a mockup of the primary screen with every desktop icon at its real image and name.
/// The layout drawn here is saved as "my layout" (LayoutStore name "designed"), and a tidy moves icons to it.
/// Built in code, like the control panel. Closing hides it; the desktop is open only while it is shown.
/// Positions are Godot screen points; the canvas (DesignCanvas, same file) maps them to the mockup.
/// </summary>
public partial class LayoutDesigner : Window
{
    static readonly Color Ivory = new(249 / 255f, 247 / 255f, 240 / 255f);
    static readonly Color Ink = new(37 / 255f, 51 / 255f, 44 / 255f);
    static readonly Color Muted = new(79 / 255f, 94 / 255f, 83 / 255f);

    readonly IPlatform platform;
    readonly LayoutStore store;
    readonly UserPrefs prefs;
    readonly TidySettings tuning;

    /// <summary>True while a tidy runs: the designer then only shows, and nothing can be changed.</summary>
    public Func<bool> IsTidying;
    /// <summary>Measures where Explorer draws icon images inside their items (see IconCalibration). Called before the
    /// designer window shows, so it cannot cover the icons. Null = use the usual place.</summary>
    public Func<IDesktopIcons, Vector2I> MeasureImageOffset;
    Vector2I imageOffset;
    /// <summary>The user saved and asked Tobi to tidy now.</summary>
    public event Action TidyRequested;

    IDesktopIcons desk;
    string openError = "";
    string notice = "";
    readonly List<DesignIcon> icons = new();
    /// <summary>Working positions (what the mockup shows and what "Save" stores).</summary>
    IntPoint[] pos = Array.Empty<IntPoint>();
    /// <summary>Positions Windows reported at the last read.</summary>
    IntPoint[] live = Array.Empty<IntPoint>();
    /// <summary>The positions that are saved (or were loaded); the difference to pos is "unsaved changes".</summary>
    IntPoint[] baseline = Array.Empty<IntPoint>();
    readonly List<IntPoint[]> undo = new();
    /// <summary>Ids in the saved design, or null when no saved design is loaded (then no "new" badges).</summary>
    HashSet<string> designedIds;
    readonly HashSet<int> selected = new();
    IntRect area;
    Vector2I pitch;
    int iconSize;
    Rect2I primary;
    Texture2D backdrop;
    bool snap;

    enum Drag { None, Pending, Moving, Boxing }
    Drag drag;
    Vector2 pressAt, boxEnd;
    IntPoint[] pressPos = Array.Empty<IntPoint>();
    int pressIndex = -1;
    bool moved;
    List<int> dragList = new();

    bool built, placed;
    float scale = 1f;
    long nextRefresh, nextLive;
    Label statusLabel, noticeLabel, errorLabel;
    Button startNow, startSaved, saveButton, saveTidyButton, closeButton;
    MenuButton arrange;
    CheckBox snapBox;
    DesignCanvas canvas;
    ConfirmationDialog discard;

    public LayoutDesigner(IPlatform platform, LayoutStore store, UserPrefs prefs, TidySettings tuning)
    {
        this.platform = platform;
        this.store = store;
        this.prefs = prefs;
        this.tuning = tuning;
        Title = Strings.T("designer.title");
        Visible = false;
        Unresizable = false;
        Borderless = false;
        Transparent = false;
        TransparentBg = false;
        CloseRequested += RequestClose;
    }

    // ---------------------------------------------------------------- opening and closing

    /// <summary>Shows the designer (centred on the screen under the mouse the first time) and opens the desktop.</summary>
    public void Open(Vector2I mouse, string message)
    {
        if (!Visible)
        {
            int screen = ControlPanel.ScreenAt(mouse);
            scale = ControlPanel.ScaleFor(screen);
            if (!built) Build();
            ContentScaleFactor = scale;
            Rect2I usable = DisplayServer.ScreenGetUsableRect(screen);
            Size = new Vector2I(
                Math.Min((int)Math.Round(tuning.DesignerWidth * scale), usable.Size.X),
                Math.Min((int)Math.Round(tuning.DesignerHeight * scale), usable.Size.Y));
            if (!placed)
            {
                Position = usable.Position + (usable.Size - Size) / 2;
                placed = true;
            }
            snap = tuning.DesignerSnap;
            snapBox.SetPressedNoSignal(snap);
            OpenDesk(message);
            nextRefresh = 0;
            nextLive = 0;
            Show();
        }
        else if (message != null)
        {
            notice = message;
        }
        if (Mode == ModeEnum.Minimized) Mode = ModeEnum.Windowed;
        GrabFocus();
        canvas.GrabFocus();
        Changed();
    }

    public override void _Process(double delta)
    {
        if (!built || !Visible) return;
        if (Mode == ModeEnum.Minimized)
        {
            Mode = ModeEnum.Windowed;
            RequestClose();
            return;
        }
        long t = (long)Time.GetTicksMsec();
        if (t < nextRefresh) return;
        nextRefresh = t + 200;
        if (desk != null && drag == Drag.None && t >= nextLive)
        {
            nextLive = t + Math.Max(500, tuning.DesignerLiveMs);
            ReadLive();
            canvas.QueueRedraw();
        }
        Refresh();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!Visible || @event is not InputEventKey key || !key.Pressed) return;
        if (OnKey(key)) GetViewport().SetInputAsHandled();
    }

    void RequestClose()
    {
        if (desk != null && Dirty())
        {
            discard.PopupCentered();
            return;
        }
        CloseNow();
    }

    void CloseNow()
    {
        desk?.Dispose();
        desk = null;
        drag = Drag.None;
        selected.Clear();
        undo.Clear();
        icons.Clear();
        pos = Array.Empty<IntPoint>();
        live = Array.Empty<IntPoint>();
        baseline = Array.Empty<IntPoint>();
        backdrop = null;
        designedIds = null;
        Hide();
    }

    /// <summary>Opens the desktop icons and reads them. Shows the saved design if there is one, else the desktop as it is.</summary>
    void OpenDesk(string message)
    {
        icons.Clear();
        selected.Clear();
        undo.Clear();
        drag = Drag.None;
        designedIds = null;
        notice = message ?? "";
        openError = "";
        string error = null;
        try
        {
            desk = platform.OpenDesktopIcons(out error);
        }
        catch (Exception e)
        {
            desk = null;
            error = e.Message;
        }
        if (desk == null)
        {
            openError = error ?? Strings.T("tidy.unsupported");
            return;
        }
        try
        {
            List<TidyItem> items = Main.ReadDesktop(desk);
            for (int i = 0; i < items.Count; i++)
            {
                icons.Add(new DesignIcon
                {
                    Id = items[i].Id,
                    Name = items[i].Name,
                    Kind = items[i].Kind,
                    IsThisPc = items[i].IsThisPc,
                    IsRecycleBin = items[i].IsRecycleBin,
                });
            }
            iconSize = desk.IconSize;
            pitch = desk.Pitch;
            imageOffset = MeasureImageOffset != null ? MeasureImageOffset(desk) : IconCalibration.Fallback(iconSize, pitch);
            Rect2I work = desk.IconArea;
            area = new IntRect(work.Position.X, work.Position.Y, work.Size.X, work.Size.Y);
            int primaryIndex = DisplayServer.GetPrimaryScreen();
            primary = new Rect2I(DisplayServer.ScreenGetPosition(primaryIndex), DisplayServer.ScreenGetSize(primaryIndex));
            Image background = desk.Backdrop(primary);
            backdrop = background != null ? ImageTexture.CreateFromImage(background) : null;

            live = items.Select(item => item.Position).ToArray();
            SavedLayout saved = store.Load("designed");
            if (saved != null)
            {
                pos = LayoutStore.Apply(saved, items);
                designedIds = new HashSet<string>(saved.Icons.Select(s => s.Id ?? ""));
            }
            else
            {
                pos = (IntPoint[])live.Clone();
            }
            baseline = (IntPoint[])pos.Clone();
            TidyDebug.Write("designer opened", desk, items, null);
        }
        catch (Exception e)
        {
            desk.Dispose();
            desk = null;
            icons.Clear();
            openError = Strings.T("designer.error", e.Message);
        }
    }

    // ---------------------------------------------------------------- state helpers

    bool CanEdit()
    {
        if (desk == null) return false;
        if (IsTidying != null && IsTidying())
        {
            notice = Strings.T("designer.busy");
            Changed();
            return false;
        }
        return true;
    }

    void ReadLive()
    {
        if (desk == null) return;
        try
        {
            for (int i = 0; i < icons.Count; i++)
            {
                Vector2I p = desk.PositionOf(i);
                live[i] = new IntPoint(p.X, p.Y);
            }
        }
        catch (Exception e)
        {
            notice = e.Message;
        }
    }

    List<TidyItem> ItemsAt(IntPoint[] at)
    {
        var items = new List<TidyItem>(icons.Count);
        for (int i = 0; i < icons.Count; i++)
        {
            DesignIcon d = icons[i];
            items.Add(new TidyItem
            {
                Id = d.Id,
                Name = d.Name,
                Kind = d.Kind,
                IsThisPc = d.IsThisPc,
                IsRecycleBin = d.IsRecycleBin,
                Position = at[i],
            });
        }
        return items;
    }

    void PushUndo(IntPoint[] before)
    {
        undo.Add((IntPoint[])before.Clone());
        while (undo.Count > Math.Max(1, tuning.DesignerUndoSteps)) undo.RemoveAt(0);
    }

    static bool Same(IntPoint[] a, IntPoint[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i]) return false;
        }
        return true;
    }

    bool Dirty() => !Same(pos, baseline);

    int DiffersFromDesktop()
    {
        int count = 0;
        int tolerance = Math.Max(0, tuning.DesignerSamePx);
        for (int i = 0; i < pos.Length && i < live.Length; i++)
        {
            if (Math.Abs(pos[i].X - live[i].X) > tolerance || Math.Abs(pos[i].Y - live[i].Y) > tolerance) count++;
        }
        return count;
    }

    /// <summary>Redraws the canvas and refreshes the labels and buttons.</summary>
    void Changed()
    {
        Refresh();
        canvas?.QueueRedraw();
    }

    void Refresh()
    {
        if (!built) return;
        bool busy = IsTidying != null && IsTidying();
        bool hasDesk = desk != null;
        startNow.Disabled = busy || !hasDesk;
        startSaved.Disabled = busy || !hasDesk || !store.Exists("designed");
        arrange.Disabled = busy || !hasDesk;
        snapBox.Disabled = !hasDesk;
        saveButton.Disabled = busy || !hasDesk;
        saveTidyButton.Disabled = busy || !hasDesk;
        errorLabel.Visible = !hasDesk;
        Put(errorLabel, openError);
        Put(statusLabel, hasDesk
            ? Strings.T("designer.status", icons.Count, DiffersFromDesktop()) + " " + Strings.T(Dirty() ? "designer.unsaved" : "designer.saved")
            : "");
        Put(noticeLabel, notice);
    }

    static void Put(Label label, string text)
    {
        if (label.Text != text) label.Text = text;
    }

    // ---------------------------------------------------------------- toolbar actions

    void StartFromDesktop()
    {
        if (!CanEdit()) return;
        ReadLive();
        PushUndo(pos);
        pos = (IntPoint[])live.Clone();
        designedIds = null;
        notice = "";
        Changed();
    }

    void StartFromSaved()
    {
        if (!CanEdit()) return;
        SavedLayout saved = store.Load("designed");
        if (saved == null)
        {
            notice = Strings.T("designer.noSaved");
            Changed();
            return;
        }
        ReadLive();
        PushUndo(pos);
        pos = LayoutStore.Apply(saved, ItemsAt(live));
        designedIds = new HashSet<string>(saved.Icons.Select(s => s.Id ?? ""));
        notice = "";
        Changed();
    }

    void AutoArrange(TidySort sort)
    {
        if (!CanEdit()) return;
        try
        {
            IntPoint[] targets = TidyLayout.Compute(ItemsAt(pos), area, iconSize, new IntPoint(pitch.X, pitch.Y), sort);
            PushUndo(pos);
            pos = targets;
            selected.Clear();
            prefs.TidySort = sort == TidySort.Name ? "name" : "kind";
            prefs.Save();
            notice = Strings.T("designer.arranged");
        }
        catch (InvalidOperationException e)
        {
            notice = e.Message;
        }
        Changed();
    }

    void SaveDesign(bool tidyAfter)
    {
        if (!CanEdit()) return;
        try
        {
            store.Save("designed", LayoutStore.Capture(ItemsAt(pos), desk.LayoutFlags, DateTime.UtcNow));
        }
        catch (Exception e)
        {
            notice = Strings.T("designer.saveFailed", e.Message);
            Changed();
            return;
        }
        baseline = (IntPoint[])pos.Clone();
        designedIds = new HashSet<string>(icons.Select(d => d.Id));
        notice = Strings.T("designer.savedNow");
        if (tidyAfter)
        {
            CloseNow();
            TidyRequested?.Invoke();
            return;
        }
        Changed();
    }

    void Undo()
    {
        if (undo.Count == 0 || !CanEdit()) return;
        pos = undo[undo.Count - 1];
        undo.RemoveAt(undo.Count - 1);
        Changed();
    }

    // ---------------------------------------------------------------- geometry (screen points)

    internal Texture2D Backdrop => backdrop;
    internal Rect2I Primary => primary;
    internal Rect2 AreaRect => new(area.X, area.Y, area.Width, area.Height);
    internal int Count => icons.Count;
    internal int IconSize => iconSize;
    internal Vector2I Pitch => pitch;
    internal bool SnapOn => snap;
    internal bool Moving => drag == Drag.Moving;
    internal IEnumerable<int> SelectedIndices => selected;

    internal bool IsSelected(int i) => selected.Contains(i);

    internal (int Col, int Row) CellOfIcon(int i) => CellOf(pos[i]);

    internal bool IsNew(int i) => designedIds != null && !designedIds.Contains(icons[i].Id);

    internal string NameOf(int i) => icons[i].Name;

    internal Vector2 PosF(int i) => new(pos[i].X, pos[i].Y);

    /// <summary>Where the icon's image is drawn on screen (item position plus the measured image offset).</summary>
    internal Vector2 ImageF(int i) => new(pos[i].X + imageOffset.X, pos[i].Y + imageOffset.Y);

    /// <summary>The area an icon can be clicked in: its image and the label under it, on screen.</summary>
    internal Rect2 HitRectOf(int i)
    {
        float labelBlock = iconSize * 0.62f;
        float width = Math.Max(iconSize + 8, pitch.X - 6);
        float x = pos[i].X + imageOffset.X + iconSize / 2f - width / 2f;
        return new Rect2(x, pos[i].Y + imageOffset.Y - 4, width, iconSize + labelBlock + 4);
    }

    /// <summary>Screen rectangle of one grid cell.</summary>
    internal Rect2 CellRect(int col, int row) =>
        new(area.X + col * pitch.X, area.Y + row * pitch.Y, pitch.X, pitch.Y);

    /// <summary>Number of grid columns and rows that fit fully inside the icon area.</summary>
    internal (int Cols, int Rows) GridSize() =>
        (pitch.X > 0 ? area.Width / pitch.X : 0, pitch.Y > 0 ? area.Height / pitch.Y : 0);

    /// <summary>The grid cell an icon image at this point belongs to (nearest cell, kept inside the area).</summary>
    internal (int Col, int Row) CellOf(IntPoint p)
    {
        var (cols, rows) = GridSize();
        if (cols <= 0 || rows <= 0) return (0, 0);
        double col = (p.X + iconSize / 2.0 - pitch.X / 2.0 - area.X) / pitch.X;
        double row = (p.Y - TidyLayout.TopMarginPx - area.Y) / (double)pitch.Y;
        return (Math.Clamp((int)Math.Round(col), 0, cols - 1), Math.Clamp((int)Math.Round(row), 0, rows - 1));
    }

    /// <summary>Top-left of an icon image in a cell. Same spot Tidy uses, so a tidy lands exactly on the design.</summary>
    IntPoint PosOf(int col, int row) =>
        new(area.X + col * pitch.X + (pitch.X - iconSize) / 2, area.Y + row * pitch.Y + TidyLayout.TopMarginPx);

    static (int, int) FreeCell(int col, int row, int cols, int rows, HashSet<(int, int)> taken)
    {
        if (!taken.Contains((col, row))) return (col, row);
        int max = Math.Max(cols, rows);
        for (int ring = 1; ring <= max; ring++)
        {
            for (int dc = -ring; dc <= ring; dc++)
            {
                for (int dr = -ring; dr <= ring; dr++)
                {
                    if (Math.Max(Math.Abs(dc), Math.Abs(dr)) != ring) continue;
                    int c = col + dc;
                    int r = row + dr;
                    if (c < 0 || r < 0 || c >= cols || r >= rows) continue;
                    if (!taken.Contains((c, r))) return (c, r);
                }
            }
        }
        return (col, row);
    }

    /// <summary>The image of an icon, loaded once from the desk (null if Windows has none).</summary>
    internal Texture2D TextureOf(int i)
    {
        DesignIcon d = icons[i];
        if (!d.TriedImage)
        {
            d.TriedImage = true;
            try
            {
                Image image = desk?.IconImage(i, iconSize);
                if (image != null) d.Texture = ImageTexture.CreateFromImage(image);
            }
            catch (Exception)
            {
                d.Texture = null;
            }
        }
        return d.Texture;
    }

    /// <summary>The selection box while one is being drawn.</summary>
    internal bool TryBox(out Rect2 box)
    {
        box = default;
        if (drag != Drag.Boxing) return false;
        Vector2 a = new Vector2(Math.Min(pressAt.X, boxEnd.X), Math.Min(pressAt.Y, boxEnd.Y));
        Vector2 b = new Vector2(Math.Max(pressAt.X, boxEnd.X), Math.Max(pressAt.Y, boxEnd.Y));
        box = new Rect2(a, b - a);
        return true;
    }

    // ---------------------------------------------------------------- moving icons

    /// <summary>Moves the icons in moved to origins + shift, keeping the group inside the icon area.</summary>
    void PlaceGroup(List<int> group, IntPoint[] origins, Vector2I shift)
    {
        if (group.Count == 0) return;
        int minDx = int.MinValue, maxDx = int.MaxValue, minDy = int.MinValue, maxDy = int.MaxValue;
        foreach (int i in group)
        {
            minDx = Math.Max(minDx, area.X - origins[i].X);
            maxDx = Math.Min(maxDx, area.Right - iconSize - origins[i].X);
            minDy = Math.Max(minDy, area.Y - origins[i].Y);
            maxDy = Math.Min(maxDy, area.Bottom - iconSize - origins[i].Y);
        }
        int dx = minDx <= maxDx ? Math.Clamp(shift.X, minDx, maxDx) : 0;
        int dy = minDy <= maxDy ? Math.Clamp(shift.Y, minDy, maxDy) : 0;
        foreach (int i in group) pos[i] = new IntPoint(origins[i].X + dx, origins[i].Y + dy);
    }

    /// <summary>
    /// Snaps the moved icons to grid cells. Two moved icons never share a cell. An icon that sat on a cell a moved
    /// icon now takes is swapped: it goes to the cell the moved icon came from (or the nearest free one).
    /// </summary>
    void SnapGroup(List<int> group, IntPoint[] origins)
    {
        var (cols, rows) = GridSize();
        if (cols <= 0 || rows <= 0 || group.Count == 0) return;

        var taken = new HashSet<(int, int)>();
        var cellOfMoved = new Dictionary<int, (int, int)>();
        var movedAt = new Dictionary<(int, int), int>();
        foreach (int i in group)
        {
            var (c, r) = FreeCell(CellOf(pos[i]).Col, CellOf(pos[i]).Row, cols, rows, taken);
            taken.Add((c, r));
            cellOfMoved[i] = (c, r);
            movedAt[(c, r)] = i;
        }

        var displaced = new List<int>();
        var cellOfStill = new Dictionary<int, (int, int)>();
        for (int k = 0; k < icons.Count; k++)
        {
            if (cellOfMoved.ContainsKey(k)) continue;
            var (c, r) = CellOf(pos[k]);
            cellOfStill[k] = (c, r);
            if (movedAt.ContainsKey((c, r))) displaced.Add(k);
            else taken.Add((c, r));
        }

        foreach (int k in displaced)
        {
            int mover = movedAt[cellOfStill[k]];
            var (oc, orow) = CellOf(origins[mover]);
            var (c, r) = FreeCell(oc, orow, cols, rows, taken);
            taken.Add((c, r));
            pos[k] = PosOf(c, r);
        }
        foreach (var pair in cellOfMoved) pos[pair.Key] = PosOf(pair.Value.Item1, pair.Value.Item2);
    }

    /// <summary>The icon under a screen point (the one drawn on top), or -1.</summary>
    int HitIcon(Vector2 at)
    {
        for (int i = icons.Count - 1; i >= 0; i--)
        {
            if (HitRectOf(i).HasPoint(at)) return i;
        }
        return -1;
    }

    // ---------------------------------------------------------------- mouse and keyboard (screen points)

    internal void OnPress(Vector2 at, bool ctrl)
    {
        if (!CanEdit()) return;
        int hit = HitIcon(at);
        pressAt = at;
        boxEnd = at;
        pressPos = (IntPoint[])pos.Clone();
        pressIndex = hit;
        moved = false;
        if (hit >= 0)
        {
            if (ctrl)
            {
                if (!selected.Remove(hit)) selected.Add(hit);
                drag = Drag.None;
            }
            else
            {
                if (!selected.Contains(hit))
                {
                    selected.Clear();
                    selected.Add(hit);
                }
                drag = Drag.Pending;
            }
        }
        else
        {
            if (!ctrl) selected.Clear();
            drag = Drag.Boxing;
        }
        Changed();
    }

    internal void OnMotion(Vector2 at)
    {
        if (drag == Drag.None) return;
        if (drag == Drag.Boxing)
        {
            boxEnd = at;
            canvas.QueueRedraw();
            return;
        }
        if (!moved)
        {
            if (at.DistanceTo(pressAt) < tuning.DesignerDragPx) return;
            moved = true;
            drag = Drag.Moving;
            dragList = new List<int>(selected);
            PushUndo(pressPos);
        }
        if (drag == Drag.Moving)
        {
            Vector2 d = at - pressAt;
            PlaceGroup(dragList, pressPos, new Vector2I((int)Math.Round(d.X), (int)Math.Round(d.Y)));
            Changed();
        }
    }

    internal void OnRelease(Vector2 at)
    {
        Drag was = drag;
        drag = Drag.None;
        if (was == Drag.Boxing)
        {
            Vector2 a = new Vector2(Math.Min(pressAt.X, at.X), Math.Min(pressAt.Y, at.Y));
            Vector2 b = new Vector2(Math.Max(pressAt.X, at.X), Math.Max(pressAt.Y, at.Y));
            var box = new Rect2(a, b - a);
            for (int i = 0; i < icons.Count; i++)
            {
                if (HitRectOf(i).Intersects(box)) selected.Add(i);
            }
        }
        else if (was == Drag.Pending && !moved)
        {
            selected.Clear();
            if (pressIndex >= 0) selected.Add(pressIndex);
        }
        else if (was == Drag.Moving)
        {
            if (snap) SnapGroup(dragList, pressPos);
            dragList = new List<int>();
        }
        Changed();
    }

    /// <summary>Arrow keys nudge the selection (one grid cell with snap on, else 1 px); Ctrl+Z undoes.</summary>
    internal bool OnKey(InputEventKey key)
    {
        if (!Visible || desk == null) return false;
        if (key.CtrlPressed && key.Keycode == Key.Z)
        {
            Undo();
            return true;
        }
        int dx, dy;
        switch (key.Keycode)
        {
            case Key.Left: dx = -1; dy = 0; break;
            case Key.Right: dx = 1; dy = 0; break;
            case Key.Up: dx = 0; dy = -1; break;
            case Key.Down: dx = 0; dy = 1; break;
            default: return false;
        }
        if (selected.Count == 0) return false;
        if (!CanEdit()) return true;
        var group = new List<int>(selected);
        IntPoint[] origins = (IntPoint[])pos.Clone();
        int stepX = snap ? pitch.X : 1;
        int stepY = snap ? pitch.Y : 1;
        PlaceGroup(group, origins, new Vector2I(dx * stepX, dy * stepY));
        if (snap) SnapGroup(group, origins);
        if (!Same(pos, origins)) PushUndo(origins);
        Changed();
        return true;
    }

    // ---------------------------------------------------------------- building the window

    void Build()
    {
        built = true;

        var root = new PanelContainer { Theme = ControlPanel.MakeTheme() };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddThemeStyleboxOverride("panel", Flat(Ivory));
        AddChild(root);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 16);
        margin.AddThemeConstantOverride("margin_right", 16);
        margin.AddThemeConstantOverride("margin_top", 14);
        margin.AddThemeConstantOverride("margin_bottom", 14);
        root.AddChild(margin);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        margin.AddChild(column);

        var title = new Label { Text = Strings.T("designer.title") };
        title.AddThemeFontSizeOverride("font_size", 19);
        title.AddThemeColorOverride("font_color", Ink);
        column.AddChild(title);

        var hint = new Label { Text = Strings.T("designer.hint"), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        hint.AddThemeColorOverride("font_color", Muted);
        column.AddChild(hint);

        var toolbar = new HFlowContainer();
        toolbar.AddThemeConstantOverride("h_separation", 6);
        toolbar.AddThemeConstantOverride("v_separation", 6);
        startNow = Btn(Strings.T("designer.startNow"), Strings.T("designer.tip.startNow"));
        startNow.Pressed += StartFromDesktop;
        startSaved = Btn(Strings.T("designer.startSaved"), Strings.T("designer.tip.startSaved"));
        startSaved.Pressed += StartFromSaved;
        arrange = new MenuButton { Text = Strings.T("designer.autoArrange"), TooltipText = Strings.T("designer.tip.autoArrange"), Flat = false, CustomMinimumSize = new Vector2(0, 36), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        arrange.GetPopup().AddItem(Strings.T("designer.byKind"), 1);
        arrange.GetPopup().AddItem(Strings.T("designer.byName"), 2);
        arrange.GetPopup().IdPressed += id => AutoArrange(id == 2 ? TidySort.Name : TidySort.Kind);
        snapBox = new CheckBox { Text = Strings.T("designer.snap"), TooltipText = Strings.T("designer.tip.snap") };
        snapBox.Toggled += on =>
        {
            snap = on;
            Changed();
        };
        toolbar.AddChild(startNow);
        toolbar.AddChild(startSaved);
        toolbar.AddChild(arrange);
        toolbar.AddChild(snapBox);
        column.AddChild(toolbar);

        errorLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        errorLabel.AddThemeColorOverride("font_color", Muted);
        column.AddChild(errorLabel);

        canvas = new DesignCanvas
        {
            Designer = this,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(480, 300),
        };
        column.AddChild(canvas);

        noticeLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        noticeLabel.AddThemeColorOverride("font_color", Muted);
        column.AddChild(noticeLabel);

        var bottom = new HBoxContainer();
        bottom.AddThemeConstantOverride("separation", 8);
        statusLabel = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        statusLabel.AddThemeColorOverride("font_color", Muted);
        bottom.AddChild(statusLabel);
        saveButton = Btn(Strings.T("designer.save"), Strings.T("designer.tip.save"));
        saveButton.Pressed += () => SaveDesign(false);
        saveTidyButton = Btn(Strings.T("designer.saveTidy"), Strings.T("designer.tip.saveTidy"));
        saveTidyButton.Pressed += () => SaveDesign(true);
        closeButton = Btn(Strings.T("designer.close"), Strings.T("designer.tip.close"));
        closeButton.Pressed += RequestClose;
        bottom.AddChild(saveButton);
        bottom.AddChild(saveTidyButton);
        bottom.AddChild(closeButton);
        column.AddChild(bottom);

        discard = new ConfirmationDialog
        {
            Title = Strings.T("designer.discardTitle"),
            DialogText = Strings.T("designer.discardText"),
            OkButtonText = Strings.T("designer.discard"),
        };
        discard.GetCancelButton().Text = Strings.T("designer.keepEditing");
        discard.Confirmed += CloseNow;
        AddChild(discard);
    }

    // No ClipText: with it, a button that does not expand shrinks to almost nothing and its label disappears.
    // Without it the button is always at least as wide as its label.
    static Button Btn(string text, string tip) => new()
    {
        Text = text,
        TooltipText = tip,
        CustomMinimumSize = new Vector2(0, 36),
        MouseDefaultCursorShape = Control.CursorShape.PointingHand,
    };

    static StyleBoxFlat Flat(Color fill) => new() { BgColor = fill };
}

/// <summary>
/// The mockup of the primary screen: the real desktop background, the taskbar as a dark strip, the grid, and every
/// icon with its real image and name. It maps screen points to the mockup (scaled to fit, centred) and passes the
/// mouse on to the designer, which works in screen points.
/// </summary>
public partial class DesignCanvas : Control
{
    /// <summary>The designer this canvas shows.</summary>
    public LayoutDesigner Designer;

    static readonly Color Outside = new(0.90f, 0.89f, 0.86f);
    static readonly Color Taskbar = new(0f, 0f, 0f, 0.45f);
    static readonly Color GridLine = new(1f, 1f, 1f, 0.28f);
    static readonly Color CellLine = new(0.20f, 0.45f, 0.85f, 0.90f);
    static readonly Color SelectFill = new(0.20f, 0.45f, 0.85f, 0.28f);
    static readonly Color SelectLine = new(0.20f, 0.45f, 0.85f, 0.95f);
    static readonly Color Fallback = new(1f, 1f, 1f, 0.55f);
    static readonly Color Shadow = new(0f, 0f, 0f, 0.07f);
    static readonly Color LabelShadow = new(0f, 0f, 0f, 0.85f);
    static readonly Color LabelInk = new(1f, 1f, 1f, 1f);
    static readonly Color BadgeFill = new(0.96f, 0.80f, 0.32f, 1f);
    static readonly Color BadgeInk = new(0.20f, 0.15f, 0f, 1f);

    public DesignCanvas()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.Click;
        ClipContents = true;
        Resized += QueueRedraw;
    }

    // ---------------------------------------------------------------- mapping

    /// <summary>Canvas pixels per screen point: the primary screen fits the canvas, aspect ratio kept.</summary>
    float Factor()
    {
        Rect2I p = Designer.Primary;
        if (p.Size.X <= 0 || p.Size.Y <= 0) return 1f;
        return Math.Min(Math.Max(1f, Size.X) / p.Size.X, Math.Max(1f, Size.Y) / p.Size.Y);
    }

    /// <summary>Canvas position of the primary screen's top-left corner (centres the mockup).</summary>
    Vector2 Origin(float k)
    {
        Rect2I p = Designer.Primary;
        return new Vector2((Size.X - p.Size.X * k) / 2f, (Size.Y - p.Size.Y * k) / 2f);
    }

    Vector2 PrimaryTopLeft => new(Designer.Primary.Position.X, Designer.Primary.Position.Y);

    internal Vector2 ToCanvas(Vector2 screen)
    {
        float k = Factor();
        return Origin(k) + (screen - PrimaryTopLeft) * k;
    }

    internal Vector2 ToScreen(Vector2 canvas)
    {
        float k = Factor();
        return (canvas - Origin(k)) / k + PrimaryTopLeft;
    }

    Rect2 CanvasRect(Rect2 screen) => new(ToCanvas(screen.Position), screen.Size * Factor());

    // ---------------------------------------------------------------- drawing

    public override void _Draw()
    {
        if (Designer == null || Designer.Primary.Size.X <= 0) return;
        DrawRect(new Rect2(Vector2.Zero, Size), Outside);

        Rect2 screen = new(PrimaryTopLeft, new Vector2(Designer.Primary.Size.X, Designer.Primary.Size.Y));
        Rect2 full = CanvasRect(screen);
        if (Designer.Backdrop != null) DrawTextureRect(Designer.Backdrop, full, false);
        else DrawRect(full, new Color(0.24f, 0.38f, 0.46f));
        DrawBands(screen, Designer.AreaRect);
        if (Designer.SnapOn) DrawGrid();
        DrawIcons();
        if (Designer.TryBox(out Rect2 box))
        {
            Rect2 c = CanvasRect(box);
            DrawRect(c, SelectFill);
            DrawRect(c, SelectLine, false, 1f);
        }
    }

    /// <summary>The part of the primary screen outside the icon area (the taskbar) as a dark translucent strip.</summary>
    void DrawBands(Rect2 s, Rect2 a)
    {
        if (a.Position.Y > s.Position.Y)
            DrawRect(CanvasRect(new Rect2(s.Position.X, s.Position.Y, s.Size.X, a.Position.Y - s.Position.Y)), Taskbar);
        if (s.End.Y > a.End.Y)
            DrawRect(CanvasRect(new Rect2(s.Position.X, a.End.Y, s.Size.X, s.End.Y - a.End.Y)), Taskbar);
        if (a.Position.X > s.Position.X)
            DrawRect(CanvasRect(new Rect2(s.Position.X, a.Position.Y, a.Position.X - s.Position.X, a.Size.Y)), Taskbar);
        if (s.End.X > a.End.X)
            DrawRect(CanvasRect(new Rect2(a.End.X, a.Position.Y, s.End.X - a.End.X, a.Size.Y)), Taskbar);
    }

    void DrawGrid()
    {
        var (cols, rows) = Designer.GridSize();
        Rect2 a = Designer.AreaRect;
        Vector2I pitch = Designer.Pitch;
        for (int c = 0; c <= cols; c++)
        {
            float x = a.Position.X + c * pitch.X;
            DrawLine(ToCanvas(new Vector2(x, a.Position.Y)), ToCanvas(new Vector2(x, a.Position.Y + rows * pitch.Y)), GridLine);
        }
        for (int r = 0; r <= rows; r++)
        {
            float y = a.Position.Y + r * pitch.Y;
            DrawLine(ToCanvas(new Vector2(a.Position.X, y)), ToCanvas(new Vector2(a.Position.X + cols * pitch.X, y)), GridLine);
        }
    }

    void DrawIcons()
    {
        float k = Factor();
        int fontSize = Math.Max(9, (int)Math.Round(12f * Designer.IconSize / 48f * k));
        Font font = ThemeDB.FallbackFont;
        // Plain icons first, then the selected ones on top.
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < Designer.Count; i++)
            {
                bool selected = Designer.IsSelected(i);
                if (selected != (pass == 1)) continue;
                DrawIcon(i, k, fontSize, font, selected);
            }
        }
        if (Designer.Moving && Designer.SnapOn)
        {
            foreach (int i in Designer.SelectedIndices)
            {
                var (col, row) = Designer.CellOfIcon(i);
                DrawRect(CanvasRect(Designer.CellRect(col, row)), CellLine, false, 1.5f);
            }
        }
    }

    void DrawIcon(int i, float k, int fontSize, Font font, bool selected)
    {
        float size = Designer.IconSize * k;
        var img = new Rect2(ToCanvas(Designer.ImageF(i)), new Vector2(size, size));
        if (selected)
        {
            Rect2 hit = CanvasRect(Designer.HitRectOf(i));
            DrawRect(hit, SelectFill);
            DrawRect(hit, SelectLine, false, 1f);
        }
        if (selected && Designer.Moving)
        {
            // A soft shadow under the icon that is being carried.
            for (int s = 4; s >= 1; s--)
            {
                float g = s * 2f;
                DrawRect(new Rect2(img.Position + new Vector2(-g, -g + 3f), img.Size + new Vector2(2 * g, 2 * g)), Shadow);
            }
        }

        Texture2D texture = Designer.TextureOf(i);
        if (texture != null) DrawTextureRect(texture, img, false);
        else DrawRect(img, Fallback);

        float cx = img.Position.X + size / 2f;
        float top = img.Position.Y + size + 2f;
        float labelWidth = Designer.Pitch.X * k - 2f;
        var lines = Wrap(font, fontSize, Designer.NameOf(i), labelWidth, 2);
        for (int n = 0; n < lines.Count; n++)
        {
            string line = lines[n];
            float w = font.GetStringSize(line, HorizontalAlignment.Left, -1, fontSize).X;
            var p = new Vector2(cx - w / 2f, top + fontSize + n * fontSize * 1.2f);
            DrawString(font, p + new Vector2(1f, 1f), line, HorizontalAlignment.Left, -1, fontSize, LabelShadow);
            DrawString(font, p, line, HorizontalAlignment.Left, -1, fontSize, LabelInk);
        }

        if (Designer.IsNew(i))
        {
            string text = Strings.T("designer.new");
            int badgeSize = Math.Max(8, fontSize - 1);
            float bw = font.GetStringSize(text, HorizontalAlignment.Left, -1, badgeSize).X + 6f;
            var badge = new Rect2(img.End.X - bw + 3f, img.Position.Y - 5f, bw, badgeSize + 5f);
            DrawRect(badge, BadgeFill);
            DrawString(font, new Vector2(badge.Position.X + 3f, badge.Position.Y + badgeSize), text, HorizontalAlignment.Left, -1, badgeSize, BadgeInk);
        }
    }

    // ---------------------------------------------------------------- labels

    static float Width(Font font, string text, int size) => font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    /// <summary>The name in at most maxLines lines, breaking at spaces where it can; the last line ends with an ellipsis.</summary>
    static List<string> Wrap(Font font, int size, string text, float maxWidth, int maxLines)
    {
        var lines = new List<string>();
        string rest = (text ?? "").Trim();
        while (rest.Length > 0 && lines.Count < maxLines)
        {
            if (lines.Count == maxLines - 1 || Width(font, rest, size) <= maxWidth)
            {
                lines.Add(Fit(font, size, rest, maxWidth));
                break;
            }
            int cut = 1;
            while (cut < rest.Length && Width(font, rest.Substring(0, cut + 1), size) <= maxWidth) cut++;
            int space = rest.LastIndexOf(' ', cut - 1);
            if (space > 0 && cut < rest.Length) cut = space;
            lines.Add(rest.Substring(0, cut).TrimEnd());
            rest = rest.Substring(cut).TrimStart();
        }
        return lines;
    }

    static string Fit(Font font, int size, string text, float maxWidth)
    {
        if (Width(font, text, size) <= maxWidth) return text;
        const string ellipsis = "\u2026";
        int n = text.Length;
        while (n > 0 && Width(font, text.Substring(0, n) + ellipsis, size) > maxWidth) n--;
        return text.Substring(0, n).TrimEnd() + ellipsis;
    }

    // ---------------------------------------------------------------- input

    public override void _GuiInput(InputEvent @event)
    {
        if (Designer == null) return;
        if (@event is InputEventMouseButton button && button.ButtonIndex == MouseButton.Left)
        {
            GrabFocus();
            if (button.Pressed) Designer.OnPress(ToScreen(button.Position), button.CtrlPressed);
            else Designer.OnRelease(ToScreen(button.Position));
            AcceptEvent();
        }
        else if (@event is InputEventMouseMotion motion)
        {
            Designer.OnMotion(ToScreen(motion.Position));
        }
    }
}
