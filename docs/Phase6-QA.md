# Tobi - Phase 6 QA (Tobi tidies up your desktop), version 0.6.0

This is the test brief for the QA agent. It is self-contained.

## Context

- Repo: `C:\Users\efkan\source\repos\tobi`. App: `app/` (Godot 4.8 stable .NET, C#, .NET 10 SDK).
- Phase 6 brings back the legacy "Let Tobi tidy up". The legacy spec is the old Turkish feature list, sections 14 and 15: `git show 9ce3592:Ozellikler.txt`. The legacy code is `legacy-windows/Kaynak/Carry.cs`, `Paw.cs`, `DragImage.cs` and `Shell.cs`.
- Tobi moves the desktop icons one by one into a neat grid (no shelves):
  - each time he takes the icon nearest to him;
  - about 2 in 3 he carries in his mouth;
  - about 1 in 3 he paw-swats into a low arc.
  Only icon positions change; files are never touched.
- New files:
  - `app/scripts/Platform/IDesktopIcons.cs`: the contract.
  - `app/scripts/Platform/WindowsDesktopIcons.cs`: COM access to the desktop folder view, real icon images and the wallpaper backdrop.
  - `app/scripts/Tidy/` (`TidyGeometry.cs`, `TidyLayout.cs`, `LayoutStore.cs`) and `app/scripts/Places/PlaceModel.cs`: pure logic, no Godot.
  - `app/scripts/Main.Tidy.cs`, `Main.TidySteps.cs`, `TidyWindow.cs`, `TidySettings.cs` and `ControlPanel.Desktop.cs`.
  - `tools/tests/` holds a console test project.
- Changed files: `IPlatform.cs` (`OpenDesktopIcons`), `WindowsPlatform.cs`, `MacPlatform.cs`, `Main.cs`, `Main.Behavior.cs`, `Main.Panel.cs`, `Main.Liveliness.cs`, `WhyWindow.cs`, `Brain.cs`, `Settings.cs`, `ControlPanel.cs` (panel height 790), `Tray.cs` (items 40-45), `settings.json` (`tidy` section, `brain.events.tidy`), `strings.json`, `Features.txt` (section 19), version 0.6.0.
- Every number below comes from `settings.json`, section `tidy`. If the file and this brief disagree, the file wins: report the difference.

## Rules

- **Before any tidy test, save the real desktop layout** (screenshot plus the layout "Remember this layout" writes), and **restore it at the end**.
  - Prefer a test user account or a desktop filled with test shortcuts.
  - Never delete or rename files.
- Use isolated copies for code changes. Do not change the repository and do not commit. Report each finding with file and line, steps, actual vs. expected result, and priority.
- The build must have 0 errors and 0 warnings. Screenshots or GIFs of the carrying and swatting are important.

## Tests

### 1. Build and unit tests
- `app/` builds with 0 errors and 0 warnings. Check these first, because they were never compiled:
  - the COM interface declarations in `WindowsDesktopIcons.cs` (vtable order copied from the legacy `Shell.cs`);
  - `Vector2I` used as the Win32 POINT/SIZE in COM and P/Invoke signatures;
  - `Image` APIs.
- `dotnet run --project tools/tests/Tobi.Tests.csproj`: all 19 checks pass. Report any failures.

### 2. Desktop access (Windows)
- Opening the desktop reads every icon with the right name. This PC and the Recycle Bin are recognised.
- Icon positions converted to screen coordinates match where the icons really are, on one screen and on two screens (also with a monitor left of or above the primary).
- Test at 100%, 125% and 150% scaling.
- `IconImage` returns the real icon, the same as Explorer shows it. Cloud-only files are not downloaded.
- `Backdrop` matches the wallpaper under an icon:
  - picture wallpaper with Fill;
  - solid colour;
  - also with Fit / Stretch / Span: report how well the patch matches. Only Fill is projected exactly.
- Auto-arrange and align-to-grid are read and set correctly, and restored after Stop and after layout restores.

### 3. Tidy up: flow
- **Start:** panel "Let Tobi tidy up", or the tray item. The panel hides, Tobi wakes, and everything else stops.
- **Order:** he takes the nearest icon each time.
- **Method mix:**
  - Over at least 10 runs (or 100+ accelerated icons), carry vs. swat is about 67/33. The brain multiplies swat by (0.5 + play), so check play at 0 and 1.
  - The last icon uses the method that hasn't appeared yet.
- **Carry:**
  - walk to the icon (ease in and out);
  - sometimes a short hesitation (about 30%);
  - bend and bite (700-800 ms);
  - lift (480-580 ms);
  - carry walk (slower);
  - set down (480-580 ms);
  - release (560-680 ms): the real icon moves exactly at release;
  - wait 350-500 ms.
- **Swat:**
  - walk next to the icon;
  - windup with the strike frames (550-670 ms);
  - swat;
  - the icon flies in a low arc: 0.36-1.35 s by distance, height 16% of the distance, at most 0.88 × his size;
  - bounce once;
  - the real icon moves;
  - he watches it land.
- **Looks:**
  - The carried or flying icon is the real icon image.
  - While it is off its spot, the old spot looks empty (wallpaper patch).
  - The icon sits at his mouth while carried, and Tobi is drawn in front of it.
  - Mouth and paw points come from `tidy.walkMouth`, `biteMouth` and `pawPoint`, which were measured from the sprites. Report if the bite or the paw visibly misses the icon. The values can be tuned in settings.
- **Progress:** the panel status and the tray tooltip show "3 / 12 - carrying - name" (and "swatting"), in English and Turkish.
- **Finish:**
  - The positions match the targets within 2 px.
  - "All tidy. N icons moved.", a heart and a meow.
  - He steps aside, then jumps back to where he was before (window or ground; the ground if the window is gone).
  - Auto-arrange stays off after a successful tidy (as in the legacy).
- **Nothing to do:** "Everything is in its place." and a stretch.

### 4. Target layout
- A neat column-by-column grid on the primary screen's work area:
  - This PC in the top-left cell;
  - the Recycle Bin in the top-right cell;
  - the others in grid order.
- "Sort by kind" groups folders, then shortcuts, then other kinds, then special items; within a group, by name. "Sort by name" sorts by name only. The setting is saved in prefs.
- A desktop too full to fit shows "The desktop is too full to tidy up." and changes nothing.

### 5. Stop, skip and safety
- **Stop tidying** (panel or tray, or dragging Tobi, hiding him, quiet time, quitting the app): every icon goes back to where it was before the tidy, the layout flags are restored, and the windows close. The status says the previous layout is back.
- **Skip animation:** the remaining icons jump to their targets at once, then the normal finish.
- If you move an icon yourself before he bites it, he skips it and logs it in Why. Nothing breaks.
- Changing the resolution or scaling during a tidy stops it and restores the layout, with a reason in the status.
- An Explorer restart during a tidy fails gracefully: it restores what it can and the status says to use Undo.
- No moving-icon or patch window is left behind in any of these cases.

### 6. Layout records
- "Undo last tidy" restores the layout from before the last tidy.
- "Back to the first layout" restores the layout from before Tobi's first tidy.
- "Remember this layout" and "Restore remembered layout" work.
- Each restore puts back the saved auto-arrange/align flags.
- Buttons are disabled when the record doesn't exist and while tidying.
- Files are in `%APPDATA%\Tobi\layouts\`. They survive a restart and are written atomically.
- Icons added since a layout was saved stay where they are when it is restored.

### 7. Panel, tray and Why window
- The "Desktop" group in the panel looks tidy at 100/125/150% in English and Turkish. The panel is now 790 px tall: check it fits on a 1080p screen with the taskbar.
- The tray items (40-45) work.
- The Why window logs each icon's method decision (with its factors), skipped icons, Stop/Skip/finish and failures. The "Tidy up" test button starts a tidy.
- The new Turkish texts are understandable. List any that read oddly.

### 8. Clicks during a tidy
- A plain click on Tobi does nothing. A real drag stops the tidy, with Stop behaviour.
- The moving-icon and patch windows catch clicks only on their own area, and click-through elsewhere is unchanged.

### 9. CPU and smoothness
- CPU while tidying (walking with an icon): report it. Smooth movement at 60 fps, with no stutter when the icon window moves.

### 10. Regression
- Everything from `docs/Phase4-QA.md` and `docs/Phase5-QA.md` section 9: poses, liveliness, brain, petting and purr, window jumps, sleep and wake, panel, quiet time, sizes, English and Turkish.

## Report format

1. Build and unit test results.
2. A table per section: check, expected, observed, pass/fail.
3. Findings (BUG-xx), most severe first.
4. Screenshots or GIFs of carrying, swatting, the patch and the finish.
5. Verdict: export 0.6.0 or hold. Confirm the real desktop layout was restored.

## Addendum (round 3): layout designer and "my layout"

The automatic grid is no longer the target. The user designs the target layout in a new window, and the tidy-up goes back to exactly that design.

**New and changed files:**
- `app/scripts/LayoutDesigner.cs` (LayoutDesigner window plus DesignCanvas) and `app/scripts/TidyDebug.cs`;
- `LayoutStore` accepts "designed";
- the panel's sort control is replaced by "Design my layout";
- tray item 46;
- `tidy.designer*` settings.

Tests:
1. **Build and unit tests:** 0 errors and 0 warnings, plus the new `LayoutStoreDesigned` test. Check the Godot APIs listed as uncertain: `DrawString`/`DrawTextureRect` overloads, `ThemeDB.FallbackFont`, `ConfirmationDialog`, `MenuButton.GetPopup`, `PopupMenu.IdPressed`, `_UnhandledKeyInput`.
2. **Mockup:** the designer opens from the panel and from the tray. It shows a mockup of the primary screen with:
   - the real wallpaper;
   - the taskbar strip;
   - every icon with its real image and its name (2 lines, ellipsis).
   
   **Compare the mockup with a screenshot of the real desktop**: every icon must be in the same relative spot. Report any offset (this checks the coordinate conversion). Test with two screens, and with the primary screen not at (0,0).
3. **Editing:**
   - Drag a single icon, Ctrl+click several, box-select, drag a group.
   - Snap to grid on: icons snap to cells, a taken cell swaps, and nothing leaves the icon area.
   - Snap off: free placement.
   - Arrow keys nudge. Ctrl+Z undoes, up to 100 steps.
   - "Start from my desktop now", "Start from my saved layout" and "Auto arrange" (by kind / by name).
   - The status line shows the icon count, how many differ from the desktop, and unsaved changes.
   - Closing with unsaved changes asks for confirmation.
   - The "new" badge shows on icons that aren't in the saved design.
4. **Saving and tidying:**
   - "Save as my layout" writes `layouts/layout-designed.json`.
   - "Save and let Tobi tidy" closes the designer and tidies to the design: positions within 2 px, and icons outside the design untouched.
   - With no design saved, "Let Tobi tidy up" opens the designer with "Design your layout first, then save it."
5. **Diagnostics:** `%APPDATA%\Tobi\tidy-debug.json` is written each time the designer opens and each time a tidy starts. It holds the screens, icon size, pitch, icon area and every icon, plus the targets for a tidy. Attach it to the report.
6. **Errors:** when the desktop can't be opened (as in the sandbox), the designer shows the error and only Close works. While a tidy runs, the designer button is disabled.

**Live part:** this still needs a normal desktop session. Efkan tests carrying, swatting and the designer on his real desktop with the candidate build.
