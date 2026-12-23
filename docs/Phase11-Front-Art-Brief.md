# Art brief: Tobi from the front (typing, turning around)

> **On hold since 0.10.2. Do not draw anything from this brief.** The app now puts his present head on the old bodies (`tools/art/rig_front.py`), and the lying pose uses the body of the delivered `lie.png` with the head much lower. Kept for later, in case the bodies are drawn anew too.

Full-reasoning job. From the side Tobi is one well-drawn layered cat. When he turns to the viewer, the app shows whole drawings instead, and those are old: a different coat (plain fur instead of dark stripes), a head that is 25% too big, and soft edges. The worst one is Tobi lying behind his keyboard: Efkan says he looks like a loaf of bread, in an ugly way. This brief replaces all of them.

**The goal in one sentence:** when the app cuts from the side view to one of these drawings, nobody notices a different cat.

## References (all in `docs/reference/`)

| File | Use |
|---|---|
| `tobi-photo.jpg` | The real Tobi. His face, his proportions. |
| `front/ref_coat_sitting.png`, `front/ref_coat_sitting_face.png`, `front/ref_coat_standing.png` | **The master.** Tobi as he looks in the app now, at exactly the scale of this job. Take the coat from here: colours, dark stripes, length and sharpness of the fur, the face, the size of the head, the light. |
| `front/guide_lying.png`, `front/guide_sitting.png` | Where everything has to be: ground, middle, size of the head, how wide he may be, the keyboard. |
| `front/old_sit.png`, `old_down.png`, `old_turn1.png`, `old_turn2.png` | The old drawings. Use the **poses and angles** only, not the coat and not the size of the head. |
| `front/old_stand1.png` to `old_stand3.png` | The old turn while standing. These poses are good. |
| `front/old_lying_ugly.png` | **How it must not look**: a round ball without shoulders, twice as wide as his head, a double chin of fur. |

## The canvas (the same for every file)

- PNG with transparency, **1120 x 940** pixels.
- Ground (underside of the paws or belly) at **y = 760**. Middle of the body at **x = 560**.
- Head from the front: ear tips to chin **216 px**, across the ears **216 px**, the middles of the eyes **82 px** apart.
- Light from above, as in the master. No shadow on the ground, no background, no glow or dark rim, no text.
- Every drawing in the same light and the same coat. Loose single hairs at the outline, as in the master.

## Part 1: lying behind the keyboard (most important, do this first)

He lies on his belly like a sphinx, facing the viewer, awake and interested in the keyboard in front of him.

- **A cat, not a ball.** One must see the neck, two shoulders, and behind them, lower and smaller because they are farther away, the back and the two haunches. The outline goes in at the neck and out at the shoulders.
- The whole cat without the tail is at most **420 px wide** (x 350 to 770), ears at y = 300, chin at about y = 516. The old one was 580 wide.
- The head is up and free: the chin does not rest on the chest, and stays clear above the keyboard (its upper edge is at y = 586).
- Chest fur falls down flat in front. No collar of fur, no rolls.
- The dark stripes of the shoulders and the back can be seen.
- The tail lies around him on the left of the picture, thinner than the body, its end on the ground.
- Everything below y = 586 is mostly behind the keyboard, but draw it anyway.

| File | Content |
|---|---|
| `lie.png` | Looks at the viewer. **Without front legs**: the app draws the two arms itself, from the shoulders over the keyboard. Where the legs would begin there is simply chest and shoulder fur. |
| `lie_down.png` | Exactly the same body, pixel for pixel; only the head bends down and looks at the keys. |
| `lie_mid.png` | Halfway between sitting and lying, **with** front legs: he is just lowering his chest. |

## Part 2: sitting, facing the viewer

| File | Content |
|---|---|
| `sit.png` | Sits upright, front legs together, looks at the viewer. Ears at y = 112. At most 350 px wide without the tail (x 385 to 735). |
| `sit_up.png` | The same drawing without front legs: clean chest fur down to the belly. |
| `sit_down.png` | As `sit_up.png`, the head bent down to the keyboard, seen a little from above. |
| `sit_left.png`, `sit_right.png` | As `sit_up.png`, the head turned about 40 degrees to the left and to the right of the picture. |
| `sit_turn1.png` | He turns from the side view (facing right) to the viewer, one third of the way: body still mostly from the side. |
| `sit_turn2.png` | Two thirds of the way: three-quarter view. |

`sit_up`, `sit_down`, `sit_left` and `sit_right` share the same body, pixel for pixel. Only head, neck and ruff differ.

## Part 3: small parts

| File | Content |
|---|---|
| `lids_half.png`, `lids_closed.png` | Only the eyelids, over the eyes of `sit_up.png`, everything else transparent: half shut, and shut. |
| `arm.png` | One front leg from the front, straight down, stripes as in the master: top of the shoulder at (560, 300), underside of the paw at (560, 760). The upper 120 px fade out softly into nothing, tuft by tuft. About 85 px wide at the elbow, paw 95 px. The app bends it and uses it for both arms, so keep it symmetrical and without a strong light from one side. |

## Part 4: turning around while standing (only when 1 to 3 are good)

`stand1.png`, `stand2.png`, `stand3.png`: the poses of `old_stand1.png` to `old_stand3.png` (nearly from the side, three-quarter, from the front), redrawn sharp and in the coat of the master, with the tail as thick and as long as in `ref_coat_standing.png`.

## How to work

1. Draw `lie.png` first and stop. Put it on `guide_lying.png` with the keyboard over it, next to `ref_coat_sitting_face.png`. Go on only when it is clearly the same cat and clearly a lying cat.
2. Then `sit.png`. Everything else is made **from these two** by changing only what the table says. Never generate a file from scratch when an existing one can be edited.
3. Check every file at the size people see it: 150 pixels high for a sitting cat.

## Self-check (send these pictures along)

1. `check_lying.png`: `lie.png` with the keyboard in front, next to `ref_coat_sitting_face.png` and `old_lying_ugly.png`, on light grey and on dark grey.
2. `check_same_cat.png`: `ref_coat_sitting`, `sit_turn1`, `sit_turn2`, `sit`, `sit_down` in a row, once large and once 150 px high. The size of the head must not jump.
3. `check_bodies.png`: the difference between `sit_up` and `sit_down` / `sit_left` / `sit_right`, and between `lie` and `lie_down`: black everywhere below the ruff.
4. `check_edges.png`: every file on white and on black: no rim, no leftover background, nothing cut off at the canvas.
5. `check_numbers.txt`: for every file the real values: lowest pixel of the paws or belly, ear tips, chin, width without tail, distance of the eyes. More than 8 px off: correct it first.

## Delivery

A folder `Tobi-Front-Art` in the workspace with the files, the check pictures and one sentence for everything you are not happy with. Do not copy anything into the repository; Claude fits the drawings in.
