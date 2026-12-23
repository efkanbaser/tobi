using System;
using Godot;

namespace Tobi;

/// <summary>Notification-area icon on Windows, menu bar icon and menu on macOS.
/// Left click opens the control panel (not on macOS), right click shows the menu.</summary>
public partial class Tray : Node
{
    public const int ToggleHide = 1, ResetPosition = 2, Quit = 3, OpenPanel = 4, SleepWake = 5, Why = 6;
    public const int Pet = 10, Paw = 11, Stretch = 12, Groom = 13, Roll = 14, Pounce = 15, Walk = 16, ChangeRest = 17, Scratch = 18;
    public const int Roam = 20, PawPrints = 21, Sounds = 22, SameKeys = 23;
    public const int Tidy = 40, DesignLayout = 46, TidyUndo = 42, TidyFirst = 43, TidyRemember = 44, TidyRestore = 45;
    public const int FirstSize = 30;

    public event Action<int> Chosen;
    public int[] SizeOptions { get; set; } = { 100, 125, 150, 190, 235 };
    /// <summary>On macOS a click on the menu bar icon should show the menu, so left click is not used for the panel there.</summary>
    public bool LeftOpensPanel { get; set; } = true;

    StatusIndicator indicator;
    PopupMenu menu;

    public override void _Ready()
    {
        menu = new PopupMenu();
        menu.AddItem(Strings.T("menu.openPanel"), OpenPanel);
        menu.AddSeparator();
        menu.AddItem(Strings.T("menu.pet"), Pet);
        // Give paw is out for now (Phase 7 review).
        menu.AddItem(Strings.T("menu.paw"), Paw);
        menu.AddItem(Strings.T("menu.stretch"), Stretch);
        menu.AddItem(Strings.T("menu.groom"), Groom);
        menu.AddItem(Strings.T("menu.scratch"), Scratch);
        menu.AddItem(Strings.T("menu.roll"), Roll);
        menu.AddItem(Strings.T("menu.pounce"), Pounce);
        menu.AddItem(Strings.T("menu.walk"), Walk);
        menu.AddItem(Strings.T("menu.changeRest"), ChangeRest);
        menu.AddItem(Strings.T("menu.sleep"), SleepWake);
        menu.AddSeparator();
        menu.AddCheckItem(Strings.T("menu.roam"), Roam);
        menu.AddCheckItem(Strings.T("menu.pawPrints"), PawPrints);
        menu.AddCheckItem(Strings.T("menu.sounds"), Sounds);
        menu.AddCheckItem(Strings.T("menu.sameKeys"), SameKeys);
        menu.AddSeparator();
        for (int i = 0; i < SizeOptions.Length; i++)
            menu.AddRadioCheckItem(Strings.T("menu.size", SizeOptions[i]), FirstSize + i);
        menu.AddSeparator();
        menu.AddItem(Strings.T("menu.designLayout"), DesignLayout);
        menu.AddItem(Strings.T("menu.tidy"), Tidy);
        menu.AddItem(Strings.T("menu.tidyUndo"), TidyUndo);
        menu.AddItem(Strings.T("menu.tidyFirst"), TidyFirst);
        menu.AddItem(Strings.T("menu.tidyRemember"), TidyRemember);
        menu.AddItem(Strings.T("menu.tidyRestore"), TidyRestore);
        menu.AddSeparator();
        menu.AddItem(Strings.T("menu.why"), Why);
        menu.AddItem(Strings.T("menu.hide"), ToggleHide);
        menu.AddItem(Strings.T("menu.resetPosition"), ResetPosition);
        menu.AddItem(Strings.T("menu.quit"), Quit);
        menu.IdPressed += id => Chosen?.Invoke((int)id);
        AddChild(menu);

        indicator = new StatusIndicator();
        indicator.Tooltip = Strings.T("tray.tooltip");
        indicator.Icon = GD.Load<Texture2D>("res://icon.png");
        indicator.Pressed += (button, pos) =>
        {
            if (button == 1 && LeftOpensPanel) Chosen?.Invoke(OpenPanel);
            else OpenMenu(pos);
        };
        AddChild(indicator);
    }

    public void Refresh(bool hidden, bool roam, bool prints, bool sounds, bool sameKeys, int size, bool asleep)
    {
        if (menu == null) return;
        menu.SetItemText(menu.GetItemIndex(ToggleHide), Strings.T(hidden ? "menu.show" : "menu.hide"));
        menu.SetItemText(menu.GetItemIndex(SleepWake), Strings.T(asleep ? "menu.wake" : "menu.sleep"));
        menu.SetItemChecked(menu.GetItemIndex(Roam), roam);
        menu.SetItemChecked(menu.GetItemIndex(PawPrints), prints);
        menu.SetItemChecked(menu.GetItemIndex(Sounds), sounds);
        menu.SetItemChecked(menu.GetItemIndex(SameKeys), sameKeys);
        for (int i = 0; i < SizeOptions.Length; i++)
            menu.SetItemChecked(menu.GetItemIndex(FirstSize + i), SizeOptions[i] == size);
    }

    /// <summary>Tidy-up items: the label follows whether a tidy runs, and the items are off when they do nothing.</summary>
    public void RefreshTidy(bool supported, bool running, bool canUndo, bool canFirst, bool canRestore)
    {
        if (menu == null) return;
        int tidyIndex = menu.GetItemIndex(Tidy);
        menu.SetItemText(tidyIndex, Strings.T(running ? "menu.tidyStop" : "menu.tidy"));
        menu.SetItemDisabled(tidyIndex, !supported);
        menu.SetItemDisabled(menu.GetItemIndex(DesignLayout), !supported || running);
        menu.SetItemDisabled(menu.GetItemIndex(TidyUndo), !supported || running || !canUndo);
        menu.SetItemDisabled(menu.GetItemIndex(TidyFirst), !supported || running || !canFirst);
        menu.SetItemDisabled(menu.GetItemIndex(TidyRemember), !supported || running);
        menu.SetItemDisabled(menu.GetItemIndex(TidyRestore), !supported || running || !canRestore);
    }

    /// <summary>The progress line shown when the mouse rests on the tray icon.</summary>
    public void SetTip(string text)
    {
        if (indicator != null) indicator.Tooltip = text;
    }

    void OpenMenu(Vector2I pos)
    {
        menu.ResetSize();
        Vector2I menuSize = menu.Size;
        int screen = DisplayServer.GetScreenFromRect(new Rect2(pos.X, pos.Y, 1, 1));
        if (screen < 0) screen = DisplayServer.GetPrimaryScreen();
        Rect2I r = DisplayServer.ScreenGetUsableRect(screen);
        int x = Math.Max(r.Position.X, Math.Min(pos.X, r.End.X - menuSize.X));
        int y = Math.Max(r.Position.Y, Math.Min(pos.Y - menuSize.Y, r.End.Y - menuSize.Y));
        menu.Position = new Vector2I(x, y);
        menu.Popup();
    }
}
