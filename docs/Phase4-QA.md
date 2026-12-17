# Tobi - Phase 4 QA (new poses), version 0.5.5

Test brief for the QA agent. Test it **together with `docs/Phase5-QA.md`** (Phase 5 was built first, as 0.5.0). Run both briefs in one round and export **0.5.5** only if both pass.

## Context

- Repo: `C:\Users\efkan\source\repos\tobi`. App: `app/` (Godot 4.8 stable .NET, C#, .NET 10 SDK).
- Phase 4 adds seven new image sheets and the behaviours that use them:
  - standing up and sitting down around walks
  - turning around
  - a big stretch on waking
  - four sleep styles
  - head tracking
  - hunting the cursor
  - ear and tail twitches
- New file: `app/scripts/Main.Poses.cs`, the sequencer and all Phase 4 behaviour.
- New sheets in `app/content/tobi/`: `stand-sit.png`, `turn.png`, `stretch.png`, `sleep.png`, `look.png`, `hunt.png`, `twitch.png`. Their frame data is in `tobi.json`: 7 new sheets and the poses `standUp`, `turnSide`, `turnAround`, `bigStretch`, `sleepCurl`, `sleepBelly`, `sleepLoaf`, `look`, `twitch` and `hunt`. The cell contents are described in `docs/Phase4-Art-Brief.md`.
- New settings: the `poses` section, `hunt` in `mouseSwat.weights`, `brain.events.hunt`, and the mood factor `belly`. Features.txt section 18 describes the behaviour.
- Edited: `Settings.cs`, `Content.cs` (per-frame shadows), `Brain.cs`, `Main.Behavior.cs`, `Main.Decisions.cs`, `Main.Liveliness.cs`, `Main.Brain.cs`, `Main.Panel.cs`, `WhyWindow.cs`, `strings.json`, `project.godot`, `export_presets.cfg`.
- Measurement tools: `tools/poses/measure.py`, `align.py`, `make_poses.py`. `tools/poses/preview*.png` are scratch files; ignore them.
- Every number below comes from `settings.json` (section `poses` unless noted). If the file and this brief disagree, the file wins: report the difference.

## Rules

The rules are the same as in `docs/Phase5-QA.md`:
- Use isolated copies for anything that changes files.
- Do not change the repository and do not commit.
- Report every finding with file and line, steps, actual vs. expected result, and priority.
- The build must have 0 errors and 0 warnings.

**Screenshots or short GIFs are important in this round**, because most findings will be visual.

## Tests

### 1. Build and assets
- 0 errors, 0 warnings. This code was syntax-checked but never compiled, so watch for wrong API names and unused-field warnings.
- No warnings at startup. All 7 new sheets import, and the `incoming/` folder (which has a `.gdignore`) is not part of the export.
- Every new pose frame shows the intended cell (compare with the cell list in `docs/Phase4-Art-Brief.md`) with clean edges and no white or dark fringe.

### 2. Size and alignment
Screenshot each new pose next to the old one it follows:

| New pose | Compare with |
|---|---|
| `look` / `twitch` | `sit` |
| `turnSide` frame 8 | `sit` |
| `standUp` frame 7 | first walk-rig frame |
| `hunt` 8-11 | `pounce` leap |
| `sleepCurl` / `sleepBelly` / `sleepLoaf` | classic `sleep` |

- Report any visible jump in size, position or brightness at each hand-off.
- Known risks to check specifically:
  - The `hunt` scale is 0.67 against `pounce` at 0.61, which may show a size step at the leap.
  - `turnSide` frame 8 is scaled about 8% larger than the side-view frames.
  - The sleep-style scales were set by eye.
- **Feet sliding:** the hind paws may shift up to about 14 px within the stretch, stand-up and rig hand-off sequences, because the cells are centred on their bounding box. Measure the ground-paw x positions over these sequences at size 150 and report the largest slide per sequence.
- All new frames stay inside Tobi's window at all 5 sizes, stay clickable, and keep click-through around him. Stretch and belly-up are the widest frames.

### 3. Standing up and sitting down
- When a walk starts from sitting (free walk, step aside, zoomies, walking under a window, jumping off a window), he turns side-on (`turnSide`, 380-520 ms) and stands up (`standUp`, 520-720 ms) before walking. Mirrored when he walks left.
- When a walk ends, he sits down and turns back to face you (the same frames in reverse).
- No paw prints and no movement during the transition. The walk starts smoothly from the last frame.
- A pause in the middle of a walk now sits down and stands up again. This was not in the original spec, so report whether it looks natural or too slow.
- **Interruptions stay instant:** a press, drag, typing, window decision, hide, quiet time or "Enough!" during a transition cancels it at once, with no stuck pose.
- He doesn't fall asleep during a transition.

### 4. Turning around
- When a standing Tobi reverses direction (between zoomies legs, or a turn back after a pause if he is still standing), he plays `turnAround` in place (450-650 ms). Going right to left it plays as drawn; going left to right it plays mirrored.
- The end frame matches the walk-rig direction, with no flip-flash.

### 5. Big stretch
- On waking (Sleep / Wake up toggle, greeting after a break, a key press during automatic sleep), he uses `bigStretch` with chance 0.7 (shifted by the brain, logged in Why). Otherwise he does the old stretch.
- Timing: reach frames 0-3, hold frame 3, return 4-5, back leg 6-9 (`poses.bigStretch.reachMs`, `holdMs`, `returnMs`, `backLegMs`).
- The old stretch is still in idle choices and on the Stretch button.

### 6. Sleep styles
- Each time he falls asleep (automatic or manual), a style is rolled: curl, belly, loaf or classic (`poses.sleep.weights`). The brain shifts it:
  - curl × (1.3 − 0.6 × energy)
  - belly × (0.5 + attention) × mood
  - loaf × (0.7 + 0.6 × brave)
  
  Check this in the Why log. Run at least 100 accelerated sleeps and report the frequencies.
- While asleep, frames 0 and 1 alternate in time with the breathing. The procedural breathing is reduced (`breathAmplitudeFactor` 0.35) for the new styles and unchanged for classic.
- Sleep twitches show the style's twitch frame (curl 2/3, belly 6/7, loaf 10/11) for `twitchFrameMs`.
- Waking from every style works the same way as before (click, keyboard, greeting).

### 7. Head tracking
- While he sits upright and idle, and the cursor is within 4 sizes and moved recently, his head follows the cursor:
  - frames 0-4 for left to right
  - frame 5 for above
  - frame 6 for below
- The frame changes one step at a time, at most every 180-260 ms, without flickering at band edges (hysteresis).
- When the cursor goes still or far away, he returns to the neutral frame, then to the normal sit.
- **Visual:** the switch between the normal sit and the look body happens only when tracking starts and ends. Report how noticeable it is.
- He doesn't blink while tracking, by design. A pet or slow blink ends tracking first.
- When he notices a window while facing you, he uses the curious tilt (look frame 7) about 60% of the time.

### 8. Hunting the cursor
- **Trigger:** the cursor rests (still for 600-1200 ms) on his ground level, 1.5-5 sizes to his side, while he is awake and idle. The mouse decision can then pick `hunt`: base weight 15, × (0.3 + play) × (0.6 + 0.8 × energy). It is logged in Why. Near-cursor decisions never pick `hunt`.
- **Sequence:**
  - he stands up and turns to face the cursor;
  - crouch (`hunt` 0-3);
  - hip wiggle (4-7, looping);
  - ready (8-11);
  - leap toward the cursor with the pounce frames, stopping `stopShort` before it and staying inside the walk area;
  - landing squash;
  - he sits down.
  Status "Tobi is hunting your cursor." in English and Turkish.
- If the cursor moves more than `driftSize` during the crouch or wiggle, he gives up (stands, sits). Logged as "Gave up hunting".
- After the leap, play drops by about 0.15 and energy by about 0.03.
- **Window jumps:** the hip wiggle before a window jump now uses `hunt` frames 4-7 (the ±2 px window jiggle stays). The crouch before every jump uses `hunt` frame 11.
- Report whether the wiggle reads as movement at desktop size. The art for it is subtle.

### 9. Sitting twitches
- While sitting upright and idle and not tracking, every 8-20 s: an ear flick (twitch 0-1 or 2-3) or a tail-tip curl (4-7), with the weights from settings.
- They are not logged in Why.

### 10. Why window test buttons
- New buttons: "Stand up", "Turn", "Big stretch", "Sleep style" (cycles curl, belly, loaf, classic) and "Hunt". Hunt uses the cursor if it is 1.5-5 sizes to his side, otherwise an imaginary mouse 2.5 sizes toward the screen centre.
- Each one works from the normal sitting state and fails gracefully, with a reason in the log, when it can't start.

### 11. CPU
- Idle sitting, head tracking and sleeping with frame breathing: report CPU. The target is under about 1%.

### 12. Regression
Covered by `docs/Phase5-QA.md` section 9. In addition:
- walks with paw prints and all three gaits
- window decisions, jumps and following a moved window
- typing company, petting with the heart and purr, "Enough!", the greeting, step aside, dragging
- English and Turkish, all 5 sizes

## Report format

As in `docs/Phase5-QA.md`. Add screenshots or GIFs for sections 2, 3, 4, 6, 7 and 8, and the largest feet-slide per sequence. Give the verdict for both phases together: export 0.5.5 or hold.
