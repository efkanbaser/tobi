# Tobi - Phase 7 QA (one Tobi look), version 0.7.0

This is the test brief for the QA agent. It is self-contained.

## Context

- Repo: `C:\Users\efkan\source\repos\tobi`. App: `app/` (Godot 4.8 stable .NET, C#, .NET 10 SDK).
- Phase 7 makes every animation look like the same cat:
  1. **Colour grade.**
     - All 12 sheets in `app/content/tobi/*.png` are now graded copies.
     - The untouched originals are in `app/content/tobi/source/` (with a `.gdignore`).
     - `tools/art/grade.py` and `tools/art/grade.json` make the graded sheets (Python with numpy and Pillow).
     - White-matte sheets (`gait.png`) are un-matted with the same formula as `Content.cs`, graded, and re-matted, so their edges stay the same.
  2. **Paw anchoring.** `tobi.json` gives `standUp` and `bigStretch` one center per frame, so the paws on the ground don't slide.
  3. **Clean clicking.**
     - A press no longer interrupts Tobi or switches to the held pose. Only a real drag (more than 4 px) does.
     - A click is still a pet.
     - On pick-up he stretches briefly (`liveliness.jump.pickUpScaleY` 1.03, `pickUpMs` 180). On set-down he squashes, reusing the landing squash.
     - Changed files: `Main.cs` (`OnPressed`, `InterruptPress`, `DragUpdate`, `DragEnd`), `Main.Behavior.cs` (held pose only while dragged), `Main.Liveliness.cs` (pick-up stretch) and `Settings.cs`.
- Version 0.7.0. `Features.txt` section 20 describes the changes.

## Rules

- Build from an **unchanged copy** of the repository in your workspace, with the NuGet cache in the workspace, as in Phase 6 round 3.
- Don't patch the copy: report compiler errors instead.
- Don't change the repository and don't commit.
- 0 errors and 0 warnings.
- Screenshots or GIFs are important in this round.

## Tests

### 1. Build, assets and grade script
- 0 errors, 0 warnings. Unit tests (`tools/tests`) still pass.
- The export doesn't include `app/content/tobi/source/`. Check the size of the `.pck`/data folder compared with 0.6.0.
- `python3 tools/art/grade.py --report` runs and prints the measurements. A full run of `python3 tools/art/grade.py` reproduces the committed sheets byte-identically, or with at most tiny PNG-encoder differences. Report any visible difference.

### 2. Colour consistency
- Screenshot these hand-offs at size 150 on a light and a dark wallpaper:
  - sit → head tracking (look) → twitch;
  - stand up → walking;
  - hunt crouch → pounce;
  - classic sleep vs curl / belly / loaf;
  - stretch;
  - walk rig vs `gait.png` frames (bend/jump before a window jump).
- No pose should look clearly lighter, darker, yellower or more saturated than the others.
- **Edges:** the graded sheets must keep clean edges, with no new white or dark fringes. Check especially the walk rig (`sheet4.png`) and the window-jump frames (`gait.png`).

### 3. Paw anchoring
- **Stand up and sit down** (start a walk from sitting): the front paws stay on the spot within about 2 px at size 150 through `standUp` frames 0-7, and on the way back down.
- **Big stretch** (wake up): the planted paws don't slide during the reach and return. The back-leg stretch moves one hind paw on purpose.
- Report the largest slide per sequence. Compare with the Phase 4/5 report: 10-13 px in the stretch before.

### 4. Clean clicking
- Click Tobi quickly 10 times while he sits, walks and does an activity:
  - no flash of the held pose;
  - each click pets him (heart, purr);
  - after "Enough!" the clicks are ignored as before.
- Press and hold without moving: nothing changes on screen until you move more than 4 px. Releasing pets him.
- Drag: he stops what he is doing, lifts with a short stretch (about 3% for 180 ms) and follows the mouse.
- **Release:**
  - on the ground: a small squash;
  - near a window edge: he jumps onto it and squashes on landing.
- Clicking a sleeping Tobi still wakes him with a stretch. Dragging a sleeping Tobi still works.
- Clicking during a flight or during a tidy-up does nothing, as before. Dragging during a tidy-up stops it.
- Hit regions: the pick-up stretch is never clipped.

### 5. Regression
- Phases 4-6:
  - poses and liveliness;
  - brain and Why window;
  - petting, purr and "Enough!";
  - window jumps;
  - sleep and wake;
  - tidy-up and designer;
  - panel;
  - English and Turkish;
  - 5 sizes.

## Report format

1. Build and test results.
2. A table per section: check, expected, observed, pass/fail.
3. Findings (BUG-xx), most severe first.
4. Screenshots of the hand-offs and a GIF of rapid clicking.
5. Verdict: export 0.7.0 or hold.
