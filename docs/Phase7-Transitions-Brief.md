# Tobi - Phase 7 art brief: transitions between states

This brief is for the image agent. The rules from `docs/Phase4-Art-Brief.md` and `docs/Phase7-Art-Brief.md` apply:
- one frame at a time, from the same base drawing;
- graded colours;
- transparent cut-outs;
- delivery as a zip in your workspace.

## Why

Tobi pops from one state to the next. Asleep, then a click, then he is instantly sitting and being petted, then instantly stretching. A real cat moves between states: it lifts its head, opens its eyes, uncurls, sits up. The app gets a **transition system** that plays these in-between frames whenever his state changes. In the other direction (lying down, falling asleep) it plays the same frames reversed. These sheets are what it plays.

## References

- `app/content/tobi/sleep.png` (graded): curled up in cells 0-3, belly up in 4-7, loaf nap in 8-11.
- `app/content/tobi/look.png` cell 2: the front-facing sit that every wake-up ends in.
- `app/content/tobi/rest.png`: front-facing loaf and lying poses.
- `app/content/tobi/moves.png` cells 8-11: lying on the side and rolling.

## Sheet N - `wake.png` (front view, 4 columns × 3 rows, cells 384 × 341, feet line 330)

Each row goes from a sleep pose (first cell) to the sit (last cell) in even steps. The first frame is exactly like the sleep pose it starts from, and the last frame exactly like `look.png` cell 2, so the app can switch without a jump. Played backwards, each row is how he lies down and falls asleep.

- **Row 1 (cells 0-3), curled up → sit:**
  - 0: still curled, ears up, eyes half open;
  - 1: head lifted out of the tail, eyes open;
  - 2: front legs pushing up, body uncurling;
  - 3: almost sitting, tail sliding round to the front paws.
- **Row 2 (cells 4-7), belly up → sit:**
  - 4: on his back, head turning, eyes opening;
  - 5: rolling onto his side;
  - 6: chest up, front legs pushing;
  - 7: almost sitting.
- **Row 3 (cells 8-11), loaf nap → sit:**
  - 8: loaf, eyes half open (a sleepy blink);
  - 9: eyes open, head up;
  - 10: front paws coming out from under the chest;
  - 11: almost sitting.

## Sheet O - `sleepy.png` (front view, 4 × 3, cells 384 × 341, feet line 330), small but important

- **Cells 0-3, sleepy sit:** sitting like `look.png` cell 2, with:
  - 0: eyes half closed;
  - 1: eyes nearly closed, head drooping a little;
  - 2: a big yawn, mouth open;
  - 3: the end of the yawn, eyes squeezed.
  
  These are used right after waking, before the stretch, and when he is getting sleepy.
- **Cells 4-7, sitting down into a loaf:** going from `look.png` cell 2 to the loaf of `rest.png` (the loaf he naps in), in 4 steps.
- Cells 8-11: empty.

## Self-check

The self-check from the Phase 4 brief applies, plus:
- **the first and last cell of each row** each match their pose (sleep, loaf or sit) closely enough that the switch is invisible: same size, same place, same feet line;
- flipping each row forwards and backwards looks like one smooth motion.

## Delivery

Put `wake.png`, `sleepy.png`, `notes.txt` and the contact sheets in your workspace as `Tobi-Phase7-Transitions.zip`, and report the path.
