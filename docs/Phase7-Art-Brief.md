# Tobi - Phase 7 art brief (paw moves)

This brief is for the image agent that made the Phase 4 sheets. Use the same rules as `docs/Phase4-Art-Brief.md`: style, sheet format, feet lines, margins, delivery and self-check. Everything below adds to that brief.

## Why

Efkan's review found three moves that "just throw the paw": the paw jumps between two drawings with nothing in between.
- **Give paw** and **Swat** use only two frames today (`tobi.png` cells 2 and 3).
- **Paw strike** (side view, `sheet4.png` cells 8-15) keeps the paw too low. It should be a clear slap from above.

The new sheets need **in-between frames** so each paw travels smoothly along an arc.

## References (attach them)

- `app/content/tobi/tobi.png`: cell 0 is the sitting body. Cells 2 and 3 are today's swat frames.
- `app/content/tobi/look.png`: the same sitting body, made by you in Phase 4.
- `app/content/tobi/sheet4.png`: cells 8-15 are today's side-view strike.
- `app/content/tobi/gait.png`: the side-view standing body.
- `docs/reference/tobi-photo.jpg`: Tobi's face.

**Use the graded sheets in `app/content/tobi/` as the colour reference, not the ones in `source/`.** All sheets now share one look. Match it: medium-warm brown tabby, lightness similar to `look.png` after grading. Don't make him brighter, yellower or more saturated than the reference sheets.

## Sheet H - `paw.png` (front view, 4 columns x 3 rows, cells 384 x 341, feet line 330)

The sitting body is exactly like `look.png` cell 2 / `tobi.png` cell 0. Only the right front paw (viewer's left), the shoulder and a little head tilt change.

- **Give paw: cells 0-5,** a gentle, friendly offer:
  - 0: sitting, weight shifting slightly to one side;
  - 1: paw lifting off the ground;
  - 2: paw at chest height, bent at the wrist;
  - 3: paw reaching forward toward the viewer, toes spread a little;
  - 4: paw fully offered and held (the frame that is held longest);
  - 5: paw coming back down, halfway.
  
  The app plays 0-4, holds 4, then plays 5 back to the sit.
- **Swat: cells 6-11,** a quick playful swipe at something in front of him:
  - 6: anticipation, ears forward, paw lifted to chin height;
  - 7: paw drawn back and up, above head level;
  - 8: fast swipe start, paw moving forward and down, slightly motion-stretched;
  - 9: paw at full reach to the side (viewer's left), claws barely visible;
  - 10: follow-through, paw past the target and lower;
  - 11: paw returning, halfway down.

Each step must be a small, even change, so the paw follows a smooth arc with no jumps.

## Sheet I - `slap.png` (side view, facing right, 4 columns x 4 rows, cells 384 x 256, feet line 240)

The body matches the side-view standing body of `gait.png` / `stand-sit.png` cell 7.

- **Paw slap from above: cells 0-7:**
  - 0: standing, weight shifting back onto the hind legs;
  - 1: front paw lifting;
  - 2: paw raised high, above head level, wrist bent;
  - 3: top of the arc, paw at its highest, body slightly reared;
  - 4: slapping down fast, paw in front of the face;
  - 5: impact, paw pressed flat on the ground in front of him, head low;
  - 6: paw still pressing, a tiny bounce of the shoulders;
  - 7: paw lifting off, back to standing.
- **Double tap: cells 8-11 (optional):** two quick small taps with the same paw. Played after 5-6 sometimes.
- Cells 12-15: empty.

## Delivery

- Put `paw.png` and `slap.png` in `app/content/tobi/incoming/` (Godot ignores this folder), with a short `notes.txt`.
- Run the self-check from the Phase 4 brief, section 7, for each sheet.
- Also check that the paw path looks like one smooth arc when you flip through the frames in order.

## Sheet J - `sleep.png` rows 1 and 3, redrawn (optional, after H and I)

Efkan found the fur of the **curled-up** and **loaf nap** poses off. The grade now sharpens their fur, but the drawings themselves differ from the rest:
- the curl is a very round, puffy ball with airbrushed fur;
- the loaf's fur is swirly and fluffy;
- both have weaker tabby stripes than `tobi.png` and `look.png`.

If you redraw them, deliver a complete new `sleep.png` in the same layout (front view, 4 x 3, feet line 330). Keep row 2 (belly up) as it is now: copy those cells from the current sheet.
- **Row 1 (cells 0-3), curled up:** the same pose as now (nose tucked into the tail, eyes closed), with frames 0-1 breathing, 2 ear twitch, 3 paw twitch. Change:
  - fur length and texture like the classic sleep pose (`tobi.png` cell 7);
  - crisp strands and clear dark tabby stripes;
  - a less perfectly round silhouette: a real cat's curl, slightly oval, with the hind leg and tail outline readable.
- **Row 3 (cells 8-11), loaf nap:** the loaf from `rest.png` with eyes closed. The fur must look like `rest.png` itself (same strand direction, same stripe pattern), not fluffier. Frames 8-9 breathing, 10 head nodding, 11 ear twitch.
