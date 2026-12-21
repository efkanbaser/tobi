using Godot;

namespace Tobi;

/// <summary>The "Desktop" group of the control panel (Phase 6): design the layout, tidy up, skip and the layout records.</summary>
public partial class ControlPanel
{
    Button tidyButton, tidySkipButton, designButton, tidyUndoButton, tidyFirstButton, tidyRememberButton, tidyRestoreButton;
    VBoxContainer desktopGroup;

    VBoxContainer BuildDesktop()
    {
        desktopGroup = new VBoxContainer();
        desktopGroup.AddThemeConstantOverride("separation", 0);
        desktopGroup.AddChild(Heading(Strings.T("panel.section.desktop")));
        desktopGroup.AddChild(Spacer(6));
        var grid = Grid(4);
        tidyButton = AddTo(grid, Strings.T("panel.tidy"), "tidy", false, Strings.T("tip.tidy"));
        tidySkipButton = AddTo(grid, Strings.T("panel.tidySkip"), "tidySkip", false, Strings.T("tip.tidySkip"));
        designButton = AddTo(grid, Strings.T("panel.designLayout"), "designLayout", false, Strings.T("tip.designLayout"));
        tidyUndoButton = AddTo(grid, Strings.T("panel.tidyUndo"), "tidyUndo", false, Strings.T("tip.tidyUndo"));
        tidyFirstButton = AddTo(grid, Strings.T("panel.tidyFirst"), "tidyFirst", false, Strings.T("tip.tidyFirst"));
        tidyRememberButton = AddTo(grid, Strings.T("panel.tidyRemember"), "tidyRemember", false, Strings.T("tip.tidyRemember"));
        tidyRestoreButton = AddTo(grid, Strings.T("panel.tidyRestore"), "tidyRestore", false, Strings.T("tip.tidyRestore"));
        desktopGroup.AddChild(grid);
        return desktopGroup;
    }

    void ApplyDesktop(PanelInfo i)
    {
        desktopGroup.Visible = i.TidySupported;
        if (!i.TidySupported) return;
        Put(tidyButton, Strings.T(i.TidyRunning ? "panel.tidyStop" : "panel.tidy"));
        tidyButton.Disabled = i.Quiet && !i.TidyRunning;
        tidySkipButton.Disabled = !i.TidyRunning;
        designButton.Disabled = i.TidyRunning;
        tidyUndoButton.Disabled = i.TidyRunning || !i.HasLast;
        tidyFirstButton.Disabled = i.TidyRunning || !i.HasFirst;
        tidyRememberButton.Disabled = i.TidyRunning;
        tidyRestoreButton.Disabled = i.TidyRunning || !i.HasRemembered;
    }
}
