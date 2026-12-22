# Art brief: Tobi's turned head (front and three-quarter)

Full-reasoning job. Tobi is now one layered side-view cat, animated in code: he walks, sits, lies, sleeps and grooms from the same drawing. The one thing he can't do is look at you. For that he needs his head drawn twice more, on the same body: turned toward the viewer, and halfway there. The code swaps the heads while he turns.

## References

1. `docs/reference/tobi-photo.jpg`: the real Tobi, almost straight from the front. **His face must be this face**: broad round head, short muzzle, orange-brown nose with a dark rim, pale chin, green eyes with a dark outline, tan patches around the eyes, dark stripes on the forehead (the "M"), light ear edges with long pale hair inside.
2. `app/content/rig/side/`: the side-view layers he walks with. Use `head.png` for the fur colours, sharpness, light and ruff.
3. `app/content/tobi/look.png` (frames 0-4): the earlier drawings of his head turning. Good for the angles, not for sharpness.

## What to draw

Two heads. The body stays in side view facing **right**, only the head turns.

- **front**: he looks straight at the viewer, head level.
- **quarter**: halfway between the side view and `front` (about 45 degrees), still turned to the right.

Each head is a set of layers, all on a transparent canvas of **1024 x 1024**, all registered (stacked in this order they form the finished head):

| File (`front_...` and `quarter_...`) | Content |
|---|---|
| `ear_far.png` | The ear farther away (viewer's right), complete down to its base. Behind the head. |
| `head.png` | Head, cheeks and the upper ruff, **without ears and eyes**. Fur continues under the ears. The eye openings are filled with plain dark eye-rim colour. |
| `eyes.png` | Both eyeballs: green iris without pupil, with shading and a dark outline, a little larger than the opening |
| `pupils.png` | Both pupils with one small highlight each, medium wide (they move with the cursor, so keep them separate) |
| `lids_half.png` | Both upper eyelids half down, as fur (sleepy, slow blink) |
| `lids_closed.png` | Both eyes completely closed, as fur with the dark closed line |
| `mouth_open.png` | Lower face with the mouth open for a meow: small tongue, lower teeth just visible, covering the closed mouth |
| `mouth_yawn.png` | The same for a big yawn, with narrowed cheeks |
| `ear_near.png` | The nearer ear (viewer's left), complete down to its base. In front of the head. |

18 files in total.

## Rules

- **Scale:** twice the side view. From the tip of the ears to the chin the head is about **500 px** high; the centre of the head is at (512, 470).
- **Ruff:** the fur below the chin and on the cheeks ends in soft, loose, transparent strands (no straight cut), because it lies over the ruff of the body. Let it reach about 150 px below the chin, lying flat and hanging down: Efkan found a ruff that stands out in front of the chest too fluffy.
- **Light and colour:** as `app/content/rig/side/head.png`: soft light from above, no hard shadows, no background, no glow around the edge.
- **Fur:** loose but calm at the cheeks and the ruff, as in `app/content/rig/side/head.png`, short on the face. A few single hairs may stick out.
- **Method:** draw the finished head first, check the likeness against the photo, then separate it into layers one at a time and paint what was hidden. Never generate all layers in one go.
- **No text, no frame, no background.** Unused pixels are alpha 0.

## Self-check (include the images)

1. `check_front.png`, `check_quarter.png`: all layers stacked, on light grey and on dark grey, next to the photo.
2. `check_eyes.png`: pupils moved 12 px left, right, up and down: no gap at the edge of the eyes.
3. `check_lids.png`: half and closed lids over the stacked head: no eye visible outside them.
4. `check_ears.png`: both ears turned by 12 degrees around their base: no hole in the head.
5. `check_turn.png`: side head, quarter, front side by side at the same scale: the same cat, same size, same colours.

## Delivery

`Tobi-Rig-Head.zip` in your workspace: the 18 layers, the check images and a `notes.txt` with, for each head, the pixel positions of: both ear bases, both eye centres, the nose, the chin, and the point where the head sits on the neck.
