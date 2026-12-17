# Tobi - Phase 5 QA (liveliness and rare moments), version 0.5.0

This is the test brief for the QA agent. It is self-contained.

## Context

- Repo: `C:\Users\efkan\source\repos\tobi`. App: `app/` (Godot 4.8 stable .NET, C#, .NET 10 SDK, GL Compatibility renderer).
- Phase 5 adds breathing, a crouch before jumps and a squash on landing, slow blinks, sleep twitches and three rare moments (zoomies, startle, jump off a window on purpose).
- New file: `app/scripts/Main.Liveliness.cs`. New `liveliness` section in `app/content/settings.json`. `brain.events` gets `zoomies` and `startle`. Features.txt section 17 describes the behaviour (section 15.5: the test buttons).
- Changed files: `Content.cs` (Frame, Region), `TobiView.cs`, `Brain.cs`, `Main.Behavior.cs`, `Main.Perch.cs`, `Main.Decisions.cs`, `Main.cs`, `Main.Brain.cs`, `Main.Panel.cs`, `WhyWindow.cs`, `Settings.cs`, `strings.json`, `project.godot`, `export_presets.cfg`.
- Every number tested below comes from `settings.json` (section `liveliness` unless noted). If the file and this brief disagree, the file wins: report the difference.

## Rules

- Work in an isolated copy for anything that changes files (accelerated clocks, simulated input, changed settings). Do not change the repository source and do not commit. If a fix is obvious, verify it in your copy and report the exact change.
- Report every finding with: file and line, reproduction steps, actual vs. expected result, priority.
- The build must have **0 errors and 0 warnings**.
- If everything passes, export the Windows build 0.5.0 the same way as 0.3.0 (`godot --headless --export-release "Windows" ../build/windows/tobi.exe` from `app/`; keep `tobi.exe` and `data_Tobi_windows_x86_64` together), smoke-test the executable and check the file version is 0.5.0.0.

## Tests

### 1. Build
- 0 errors, 0 warnings. Check these first, because they were never compiled: `HFlowContainer` with the `h_separation` / `v_separation` theme constants, `Math.Tau`, and the new `Geometry2D` path in `Region.Compute`.
- The log at startup has no "could not be read" warning for settings.json, strings.json, sounds.json or tobi.json.

### 2. Breathing
- Sitting and resting: a subtle rise and fall, about 1.2% of his height, period 3.2-4.2 s.
- Asleep: slower and deeper, about 1.8%, period 4.5-5.6 s.
- The feet line never moves (measure the lowest opaque pixel row over 20 s: no change).
- The sprite only grows, never shrinks below normal size.
- No breathing while walking, flying, being dragged or during an activity.
- **CPU:** idle sitting CPU stays under about 1% (Phase 1a measured 0.2%). Report the measured value awake and asleep, and the redraw rate while breathing.

### 3. Crouch before jumps, squash on landing
- Before every take-off (window decision jump, catch-up after a window moves, jumping down, "Call to this screen", dropping him near a window edge), he shows the bend pose with a slight vertical squash for 120-200 ms, then flies.
- On landing: squash to about 0.9 tall and 1.06 wide, anchored at the feet, easing back over 140-220 ms.
- A press, hiding Tobi or any interruption during the crouch cancels it cleanly (no stuck pose, no flight afterwards). Clicks during the crouch are ignored.
- Report whether the crouch before a catch-up jump looks laggy (he stays at the old spot for 0.12-0.2 s while the window is already moving).

### 4. Slow blink
- With the cursor resting still near his head for 1.5-2.5 s while he sits idle, or 2-6 s after a pet, he sometimes closes his eyes slowly for 0.6-0.9 s, once.
- At most once every 20-40 s.
- Base chance 0.5 x (0.6 + 0.8 x attention) x (0.6 + 0.8 x clingy): more often with the Clingy slider high and attention high. Check the direction with the sliders at 0 and 1.
- Every slow blink and every declined roll appears in the "Why did he do that?" window with its factors.

### 5. Sleep twitches
- While asleep: a tiny twitch every 6-15 s (a 1-2 px sideways shake or a 60-100 ms squash), sometimes two in a row.
- Occasionally a 400 ms "dream" jiggle.
- Twitches never wake him and never move him from his spot.

### 6. Rare moments
Use the Why window's test buttons ("Zoomies", "Startle", "Jump off", "Slow blink") first, then check natural rolls with an accelerated clock.

- **Scheduler:** a roll every 3-6 minutes of awake, visible, non-quiet, Roam-freely-on time, only when he is idle (not walking, not deciding, no activity, not pressed, not flying). Base weights: zoomies 12, startle 14, jump off 14, none 60; jump off is only an option while he sits on a window. Brain factors:
  - zoomies x (0.3 + energy) x (0.4 + play) x alertness x (0.6 + 0.8 x energetic)
  - startle x (0.5 + curiosity) x (1.3 - 0.6 x brave)
  - jump off x (0.6 + curiosity)
  Run at least 300 accelerated rolls with neutral needs (0.5) and report the frequencies; then push energy, play, curiosity and brave to the extremes and confirm the direction. Every roll is in the Why log.
- **Zoomies:** a fast trot (speed x 1.5-1.8) to one side and back, 2-3 legs across 0.6-0.9 of the walk area, no pauses, paw prints about twice as dense. Then he sits for 0.6-1.2 s and grooms. Status "Tobi has the zoomies!" (Turkish text present too). Energy drops by about 0.08 and play by about 0.25 (Why window). The normal walk/trot events do not also fire.
- **Startle:** he freezes, hops about 0.25 x his size using the jump frames while flinching away, then turns back and looks curious for 1-2 s. Status "got startled by... nothing". About half the time a curiosity sound plays (only if the meow cooldown allows). Curiosity drops by about 0.05.
- **Jump off:** only while sitting on a window. He walks to the nearer end of the window's top edge, looks down (bend pose) for 0.4-0.9 s, then jumps down to the bottom of the screen with the normal jump-down flight (crouch and landing squash included). Status "decided to jump down".
- When a moment cannot start (for example "Jump off" while on the ground, or while asleep/hidden), nothing breaks and the reason appears in the Why log.

### 7. Click-through and clipping
- With breathing, squash, sleep shake and the startle hop: no part of Tobi is clipped by his window, the visible cat is clickable everywhere, and clicks a few pixels outside him still pass through to the window below.
- Test all 5 sizes (100, 125, 150, 190, 235 px).

### 8. Visual check (screenshots please)
- The bend pose used for the crouch and the look-down at a window edge.
- The jump frames used for the startle hop.
- The landing squash at its strongest moment.
Report whether each looks natural or odd.

### 9. Regression
- Phase 3: brain decisions and the Why window, personality sliders, mood of the day, "Enough!" after too much petting, the greeting after a 10+ minute break, the panel in English and Turkish at 100/125/150%.
- Window decisions, jumping onto windows and following a moved window.
- Petting with the heart, the purr loop (fade in, louder per pet, fade out), the custom purr recording.
- Sleep and wake (click, keyboard, auto-sleep latch), hide/show, quiet time and Do not disturb, step aside, dragging, 5 sizes.

## Report format

1. Build result.
2. A table per section above: check, expected, observed, pass/fail.
3. Findings (BUG-xx), most severe first, each with file/line, steps, actual, expected, suggested fix if verified.
4. CPU numbers (awake, asleep, walking).
5. Screenshots from section 8.
6. Verdict: export 0.5.0 or hold.
