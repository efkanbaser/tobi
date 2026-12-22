# Tobi - Phase 7 art brief: drawn walk, trot and gallop

This brief is for the image agent. The rules from `docs/Phase4-Art-Brief.md` (style, format, self-check) and `docs/Phase7-Art-Brief.md` (one frame at a time, graded colours, transparent cut-outs, delivery as a zip in your workspace) all apply.

## Why

Tobi's walk is a puppet today: one body drawing with separate leg drawings that rotate. The joints look wrong. It will be replaced by **real drawn cycles**. The app will move Tobi forward by exactly the distance his planted paws slide back in the drawings, so his paws stick to the ground. That only works if the cycles follow the measurements below.

## References

- `app/content/tobi/gait.png` (graded): cells 0-7 are walking poses, cell 0 is standing. This sets the size and the side-view body.
- `app/content/tobi/stand-sit.png` cell 7: the standing pose that walking starts from and ends in.
- `app/content/tobi/moves.png` cells 12-15: side-view pounce, for a stretched body.
- `docs/reference/tobi-photo.jpg`: his face.
- Efkan's videos (ask him if you need them): real Tobi movement.

## Common rules for all three sheets

- Side view, facing right. Sheet 1536 × 1024, 4 columns × 4 rows, cells 384 × 256. Feet line at y = 240 in each cell. The cat is the same size as in `gait.png` (about 300-330 px from nose to the back of the tail, about 225 px tall when standing).
- **Drawn "on a treadmill":** the cat stays in place in the cell, and the paws that touch the ground slide **backwards by the same number of pixels every frame**, the number given per sheet below. Make every frame from the same base drawing, so the body, colours and fur don't drift.
- **Planted paws:** a paw on the ground sits exactly on y = 240.
- **Each cycle loops:** the frame after the last one is frame 0 again, with no jump.
- Head steady and level (cats keep their heads very still). The body bobs only a few pixels. The tail moves gently with the rhythm.
- Transparent background. Empty cells fully transparent (alpha 0).
- Write the per-frame data in `notes.txt`: for each frame, which paws are on the ground, and the x of each planted paw.

## Sheet K - `walk.png` (12 frames, cells 0-11)

- Calm cat walk, lateral sequence: hind left → fore left → hind right → fore right. One full stride over 12 frames.
- Planted paws move back **9 px per frame**, so one stride is 108 px in the cell.
- Frame 0 is the start of the cycle, as close as possible to the standing pose of `stand-sit.png` cell 7. The app switches between them.
- Tail relaxed, raised in a soft curve.

## Sheet L - `trot.png` (8 frames, cells 0-7)

- Brisk trot: diagonal pairs move together (hind left with fore right, then hind right with fore left). A short moment with only two paws on the ground. Tail higher.
- Planted paws move back **18 px per frame**.

## Sheet M - `gallop.png` (8 frames, cells 0-7)

- Real cat gallop (rotary): the spine bends and stretches strongly. The front paws land one after the other, then the hind paws reach far forward past the front paws. One or two frames with **all paws in the air** (flight). Ears slightly back, tail streaming behind.
- Planted paws move back **30 px per frame**. In flight frames, the body stays at the same height as its neighbouring frames, with the lowest point at most 25 px above the feet line.
- Used for zoomies and for hurrying.

## Self-check before delivering

1. Size, cells, feet line, margins and transparency are as in the Phase 4 brief.
2. Flip through each cycle in a loop on a coloured background. It must look like smooth, continuous motion, with no jump at the loop point.
3. **Foot-lock test:** make a strip where each frame is shifted right by the per-frame distance (9 / 18 / 30 px × frame number). In that strip, every planted paw must stay at the same x for as long as it is on the ground, within 3 px. Include this strip in the zip.
4. The same cat, size and graded colours as `gait.png`.

## Delivery

Put `walk.png`, `trot.png`, `gallop.png`, `notes.txt`, the contact sheets and the foot-lock strips in your workspace as `Tobi-Phase7-Walk.zip`, and report the path.
