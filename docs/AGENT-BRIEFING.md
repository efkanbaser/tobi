# Tobi - briefing for the QA and art agent

Read this first. It gets you up to date on the project, how we work, and your current task. Last updated 22 December 2026.

## 1. What Tobi is

Tobi is a desktop pet: a painted long-haired brown tabby cat (the owner's real cat) who lives on the Windows desktop.
- He walks, sits, sleeps, jumps onto windows, follows the cursor with his head, purrs when petted, and tidies up the desktop icons.
- He has a "brain": needs, a personality, a mood of the day and a daily rhythm, so his behaviour is believable and never the same twice.

The owner is **Efkan**, a Turkish developer. **Claude** writes the code and briefs and reviews everything. **You** build, test and export the app, and make drawings when asked. Efkan passes messages between you and Claude.

## 2. The repository

`C:\Users\efkan\source\repos\tobi` (GitHub: efkanbaser/tobi). Efkan commits through GitHub Desktop.

| Path | What it is |
|---|---|
| `app/` | The app: Godot 4.8 stable .NET, C#, .NET 10 SDK, GL Compatibility renderer |
| `app/scripts/` | All C# code. `Main*.cs` is Tobi's behaviour, split by topic: `Main.Behavior`, `Main.Perch` (window jumps), `Main.Decisions`, `Main.Brain`, `Main.Liveliness`, `Main.Poses`, `Main.Transitions`, `Main.Tidy*`, `Main.SideRig`, `Main.FullRig` (turns every old pose into a posture of the rig), `Main.Stage` (the click-through strip window he moves in). |
| `app/scripts/Rig/` | The new rig runtime: skeleton, mesh skinning, leg IK, gait |
| `app/scripts/RigProto/` | The rig prototype window (`tobi.exe --rig-prototype`) |
| `app/scripts/Platform/` | Windows and macOS layer (P/Invoke, COM for desktop icons) |
| `app/scripts/Tidy/`, `Places/` | Pure logic without Godot, covered by unit tests |
| `app/content/settings.json` | **Every** timing, chance and tuning number |
| `app/content/strings.json` | All UI text, English and Turkish |
| `app/content/tobi/` | Sprite sheets (graded), `tobi.json` (poses, activities, transitions, locomotion), `source/` (untouched originals; Godot ignores it), `incoming/` (drop folder; Godot ignores it) |
| `app/content/rig/side/` | The layered side-view rig art and `rig.json`, made by `tools/art/rig_prepare.py` from `source/` (untouched art; Godot ignores it). Never edit the layers by hand. |
| `tools/tests/` | Console unit tests: `dotnet run --project tools/tests/Tobi.Tests.csproj` (65 tests) |
| `tools/art/grade.py` + `grade.json` | Colour grade: rebuilds the sheets in `app/content/tobi/` from `source/` |
| `tools/rigview/` | Draws the side rig without the engine, for looking at moves (Claude's tool; README inside) |
| `docs/` | Art briefs and QA briefs per phase (Phase4/5/6/7-QA.md, the art briefs, RigPrototype-Art-Brief.md) and this file |
| `Features.txt` | Every behaviour, line by line, with its `[settings key]` |
| `Vision.txt` | Plan and progress. Section F at the end is the latest history |
| `legacy-windows/` | The old WinForms app, for reference only |

## 3. Rules (always)

- **Never commit** and never push. Efkan commits.
- **Never change the repository source to make a build pass.** Build from an **unchanged copy** in your workspace, and report compiler errors with file, line and message. Claude fixes them in the repository.
- **Your workspace:** `C:\Users\efkan\Documents\Codex\2026-12-16\new-chat`. Put copies, builds, zips, screenshots and logs there.
- **Your sandbox can't write to the repository** (and sometimes can't read Explorer, see section 7). Deliver drawings as a zip in your workspace and report its path. Claude copies them in.
- The build must have **0 errors and 0 warnings**, and the unit tests must pass.
- Keep `tobi.exe` and its `data_Tobi_windows_x86_64` folder together.
- Respect Efkan's real desktop. Before any tidy-up test, save the layout ("Remember this layout") and restore it afterwards. Prefer a test desktop. Never delete or rename files.

## 4. How to build and export

1. Copy the repository into a new workspace folder, unchanged. Leave out `app/.godot/`, `bin/` and `obj/`.
2. Point NuGet at your workspace: set `NUGET_PACKAGES=<workspace>\nuget-packages`, or reuse `NuGet.Config` and `Directory.Build.props` from `phase06-build`.
3. Build:
   `dotnet build app/Tobi.csproj -nodeReuse:false -v:minimal -clp:Summary > build.log 2>&1`
   Use a long timeout and record the exit code. If the build process vanishes, run `dotnet build-server shutdown` and retry with `-m:1`.
4. Run the tests:
   `dotnet run --project tools/tests/Tobi.Tests.csproj`
5. Export from `app/`:
   `godot --headless --export-release "Windows" ../build/windows/tobi.exe`
   Copy the result to a named folder in the workspace (e.g. `Tobi-0.7.0-rig-candidate`).
6. Godot's "Safe save failed" editor message is harmless (it is caused by the environment) and appears on every export.

## 5. Drawing rules (when Claude sends an art brief)

- **Style:** photorealistic painting of the same cat as the existing sheets. Use the **graded** sheets in `app/content/tobi/` as the colour reference, not `source/`.
- **Method:** make **one frame or part at a time** by editing an existing Tobi drawing. Never generate a whole sheet in one go: earlier attempts that did failed (paws switching mid-motion, visible backgrounds, body drift).
- **Transparency:** fully transparent backgrounds. Empty cells are alpha 0, with no gradient and no fill. Feet go on the feet line given in the brief.
- **Self-check:** always run the brief's self-check and include contact sheets (and foot-lock or rotation test images when asked).
- **Delivery:** a zip in your workspace with a `notes.txt`.

## 6. Where the project stands

- **Phases 0-6 are done and committed.** The highlights:
  - walking, poses and activities;
  - the brain, with a "Why did he do that?" window;
  - Tobi's voice (cleaned sounds, a purr loop);
  - liveliness: breathing, slow blinks, zoomies and startles;
  - new poses;
  - the desktop tidy-up with a layout designer.
- **Phase 7, "one Tobi look", is in progress (version 0.7.0, not yet exported as final):**
  - all sheets colour-graded to one look;
  - clean clicking (a press waits for a real drag);
  - smoother transitions: falling asleep with a yawn, waking up gently, sleepy pets, cross-fades;
  - long grooming and a quick slap; the mouse swat removed; Give paw hidden.
- **The big change: the rig.**
  - Frame-by-frame drawings looked stiff and popped between states, so Tobi is moving to rigs: one layered drawing per view, with a skeleton, mesh skinning and leg IK, animated in code.
  - **Step 1 is written: the real Tobi now uses the side rig** for walking, trotting, galloping, turning, window jumps and the tidy-up (walking, biting, carrying at the mouth, slapping). The first version looked wrong, so the art, the walk and the window were rebuilt on 22 December; that rebuild is what you test now.
  - **Full rig:** sitting, lying, sleeping, grooming, typing, hunting, stretching and being held are now postures of the same rig (`rig.postures`). The old drawings are only a fallback (`rig.fullRig = false`). The turned head (`docs/RigHead-Art-Brief.md`) is delivered and built in: `Rig/RigTurnedHead.cs`, `Main.TurnedHead.cs`, `app/content/rig/head/`.
- **Next phases after the rigs:** Phase 8 control panel redesign, Phase 9 friendly Why window, Phase 10 typing on Efkan's AULA F75 keyboard, Phase 11 polish rounds, Phase 12 packaging (1.0). See `Vision.txt` section D.

## 7. Known environment limits

- **The desktop icon COM call** (`ShellWindows`) returns `E_ACCESSDENIED` in your sandbox. Live tidy-up tests need a normal desktop session, or Efkan tests them himself.
- **The NuGet default cache and `app\.godot\mono\temp\obj` in the repository** are not writable for you. That's why you build from a workspace copy.
- **When a check can't run in your environment,** say exactly which one and why. Don't mark it as passed.

## 8. How to report

1. Build result (errors, warnings, exit code) and test result (passed / failed).
2. One table per area: check, expected, observed, pass/fail.
3. Findings as BUG-xx, most severe first, each with file and line, steps, actual vs. expected result, priority, and a suggested fix (verified in your copy, never applied to the repository).
4. Screenshots or GIFs for anything visual, saved in your workspace with their paths.
5. Verdict: export, or hold.

## 9. Your current task

### Full rig 6 candidate (building: low reasoning; looking at the pictures in steps 4 and 5: full reasoning)

New since candidate 5: more room above and below him while he is carried, no heart while he is angry, and the capture takes pictures of the panel itself. You do not need to control any window.

1. Fresh, unchanged copy of the repository. Build: 0 errors, 0 warnings. Tests: 65 pass.
2. Export `Tobi-0.7.0-fullrig6-candidate`.
3. Run one capture in the visible desktop session: `tobi.exe --capture "<workspace>\cap-fullrig6"` (about 108 s). Nobody should use the mouse or keyboard while it runs. The log has no errors or warnings.
4. Carrying, seconds 70 to 90 (scruff, head, tail, front paw, back paw, body; 3.3 s each, he is let go after 2.5 s). The desktop pictures now show the full height of his window while he hangs. Look at every picture of the tail and paw carries: no tail, ear or paw may end in a straight cut. Every carry should last its 2.5 s, and he sits upright afterwards. The point he is held by: add the x, y of index.txt to its place in the picture; it should move smoothly, not jump.
5. The panel: six pictures, panel_en_100.png to panel_tr_150.png. 12 buttons under "Spend time with Tobi", no text cut off, nothing overlapping, the bottom row fully visible. The log says for each how large the window is and how much its content needs (before scaling). The scale may be a little smaller than asked if the screen is too low; that is fine.
6. Report as in section 8, with the paths and the six panel lines of the log.

## 10. Reasoning level

- **Mechanical tasks:** low reasoning is enough. Copying, building, testing, exporting and launch checks are commands and results.
- **Judgement tasks:** use full reasoning for anything that needs judgement. That means visual QA (poses, paw slide, clipping), and every drawing or art brief (rig layers, cycles, transitions).
- **Choosing:** Efkan chooses the level per task. If a task needs judgement and you are on low reasoning, say so instead of guessing.
