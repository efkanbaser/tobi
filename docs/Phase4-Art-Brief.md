# Tobi - Phase 4 art brief (new poses)

This brief is for whoever makes the new image sheets: an image-generation agent or a person.
Claude (the developer) cuts, aligns and wires the sheets into the app afterwards. You only deliver the PNG sheets described below.

## 1. Who Tobi is

Tobi is a real cat: a long-haired brown tabby with dense fluffy fur, a thick ruff around the neck, a big plume-like tail, green eyes, a pink nose, white whiskers, and a sturdy, round body.

The app already has 5 sheets of him. Every new frame must look like the same cat in the same style as those sheets, so they can play right after each other without a visible jump.

## 2. Reference files (attach all of them to the image tool)

All paths are relative to the repo root `C:\Users\efkan\source\repos\tobi`.

| File | What it shows | Use it for |
|---|---|---|
| `app/content/tobi/tobi.png` | Front-facing sitting poses (sit, blink, swat, looking down), a sleeping curl, and 4 side-view walking frames | Style, face, colours, the front-facing sitting body |
| `app/content/tobi/rest.png` | Front-facing loaf and lying poses | Front-facing body and fur |
| `app/content/tobi/moves.png` | Side view: stretch, groom, roll, pounce | Side-view body, proportions |
| `app/content/tobi/gait.png` | Side-view walking and jumping frames | Side-view standing and walking body |
| `docs/reference/tobi-photo.jpg` | Photo of the real Tobi's face | Face, eye colour, markings |
| Videos (ask Efkan if you want them): two phone clips of Tobi playing and rolling | Real movement | Pose ideas only, not style |

## 3. Style rules (all sheets)

- Photorealistic digital painting, exactly like the reference sheets: soft studio light from the front and above, fine fur detail, no outlines, no cartoon shapes.
- The same cat in every frame: same size, same markings, same fur length, same colours, same lighting. Do not redesign him.
- No floor, no shadow, no props, no text, no frame borders.
- **Background: transparent (PNG with alpha).** If the tool cannot do transparency, use flat pure white `#FFFFFF` with no gradient and no vignette.
- Side-view frames: Tobi faces **right**. The app mirrors him to make him face left.
- Front-view frames: Tobi faces the viewer, as in `tobi.png`.

## 4. Sheet format (fixed, measured from the existing sheets)

Every sheet is one **1536 x 1024 PNG**, cut into equal cells, numbered left to right, top to bottom.

| Kind | Grid | Cell size | Feet line (from the top of each cell) | Cat size in the cell |
|---|---|---|---|---|
| Side view | 4 columns x 4 rows | 384 x 256 | **240 px** | standing cat, nose to the back of the tail, 300-330 px wide and about 225 px tall (as in `gait.png`) |
| Front view | 4 columns x 3 rows | 384 x 341 | **330 px** | sitting cat 300-315 px tall, ears to paws (a little smaller than in `tobi.png`, whose cells are taller; the app evens this out) |

- The paws that touch the ground sit exactly on the feet line in **every** frame (for lying poses: the lowest point of the body sits on it).
- Keep the cat centred horizontally in its cell (the middle of the paws near x = 192 within the cell).
- Keep at least 8 px of empty space to every cell edge. Nothing may cross into the next cell.
- Unused cells stay empty (transparent or white).
- The cat is the same size in every frame of a sheet, and side-view sheets match the size in `gait.png`. Do not zoom in or out between frames.

## 5. The sheets

The frames of a sequence play in order, so each frame must be a small, even step from the one before it.

### Sheet A - `stand-sit.png` (side view, 4 x 4)
Standing up and sitting down, seen from the side, facing right.
- Cells 0-7 (rows 1-2): from sitting (side view, upright, tail wrapped around the paws) to standing on four legs, in 8 even steps. Cell 0 = fully sitting, cell 7 = standing exactly like the first walking frame in `gait.png`.
- Played backwards, the same frames are used for sitting down, so no extra frames are needed.
- Cells 8-11 (row 3): turning from the front-facing sit of `tobi.png` (cell 0) to the side-view sit of cell 0 of this sheet, in 4 steps (cell 8 = facing the viewer, cell 11 = side view facing right).
- Cells 12-15: empty.

### Sheet B - `turn.png` (side view, 4 x 4)
Turning around while standing.
- Cells 0-5 (row 1 and the first half of row 2): standing facing right (like the first walking frame in `gait.png`), turning towards the viewer, to standing facing left, in 6 even steps. Cell 0 = facing right, cell 2-3 = facing the viewer, cell 5 = facing left.
- All other cells: empty.

### Sheet C - `stretch.png` (side view, 4 x 4)
A big, slow morning stretch, facing right.
- Cells 0-5: standing, then front legs reaching far forward with the chest low and the rear up (a "downward dog"), then holding it, then back to standing. Cell 0 and cell 5 = standing.
- Cells 6-9: back-leg stretch: one hind leg stretched far backwards, in 4 steps, back to standing at cell 9.
- Cells 10-15: empty.

### Sheet D - `sleep.png` (front view, 4 x 3)
Sleep poses, eyes closed in every frame.
- Row 1 (cells 0-3): curled up in a tight donut, nose tucked into the tail. Cells 0-1: breathing in and out (body slightly bigger in cell 1). Cell 2: one ear twitching. Cell 3: a paw twitching.
- Row 2 (cells 4-7): lying on his back, belly up, front paws folded in the air. Cells 4-5: breathing. Cell 6: a paw stretched out. Cell 7: head turned to one side.
- Row 3 (cells 8-11): loaf nap: the loaf from `rest.png` with eyes closed. Cells 8-9: breathing. Cell 10: head nodding slightly down. Cell 11: ear twitch.

### Sheet E - `look.png` (front view, 4 x 3)
Head tracking. The body is **identical in every frame**: exactly the sitting body of `tobi.png` cell 0. Only the head moves.
- Cell 0: head turned far to the viewer's left (about 60 degrees). Cell 1: slightly left (about 30 degrees). Cell 2: straight at the viewer. Cell 3: slightly right. Cell 4: far right.
- Cell 5: head tilted up (looking above himself). Cell 6: head tilted down (looking at the floor in front of him).
- Cell 7: curious head tilt (head leaned to one side, ears forward).
- Cells 8-11: empty.

### Sheet F - `hunt.png` (side view, 4 x 4)
Hunting, facing right.
- Cells 0-3: going from standing into a low crouch: belly near the ground, ears forward, eyes fixed ahead, tail low.
- Cells 4-7: the hip wiggle: in the low crouch, rear end shifting left, centre, right, centre, back paws treading.
- Cells 8-11: ready to pounce: rear up, weight on the hind legs, tail tip flicking (cells 8-11 = 4 tail positions).
- Cells 12-15: empty (the app already has the leap itself).

### Sheet G - `twitch.png` (front view, 4 x 3)
Small sitting details. The body is exactly the sitting body of `tobi.png` cell 0.
- Cells 0-1: left ear flicking back, then forward.
- Cells 2-3: right ear flicking back, then forward.
- Cells 4-7: tail tip (the part next to the paws) curling up and back, in 4 steps.
- Cells 8-11: empty.

### Optional (only if the required sheets went well)
- `tailchase.png` (side view, 4 x 4): chasing his own tail in a circle, 8 frames.
- `cling.png` (side view, 4 x 4): hanging from a window edge with the front paws, back legs scrabbling, then pulling himself up, 6 frames.
- `rub.png` (side view, 4 x 4): rubbing his cheek and side against something on his right, 6 frames.

## 6. Delivery

- Put the finished PNGs in `app/content/tobi/incoming/` in the repo (create the folder). Claude moves them into place.
- Use exactly the file names above.
- 1536 x 1024, PNG, RGBA (or RGB with a pure white background).
- If a sheet needs several attempts, deliver only the best one. If a frame came out clearly off-model, leave that cell empty and mention it.
- Add a short `incoming/notes.txt`: which sheets are done, which cells are empty or weak, and whether the background is transparent or white.

## 7. Self-check before delivering (for each sheet)

1. The size is exactly 1536 x 1024.
2. Each cell has one cat, nothing touches a cell edge, and nothing crosses into the next cell.
3. Ground paws are on the feet line (240 px side view / 330 px front view) in every frame, within about 3 px.
4. The cat is the same size in every frame (side view: the same size as in `gait.png`).
5. Side view faces right. Front view faces the viewer.
6. The same cat, colours, markings and lighting as `tobi.png`.
7. Flipping through the frames in order looks like smooth motion, with no jump in size, position or colour.
8. The background is transparent or pure white, with no shadow and no floor.

## 8. What happens next

When the sheets are in `incoming/`, tell Claude "Phase 4 sheets are ready". Claude measures each frame, fixes small alignment errors, cleans the edges and the white background, writes the frame data into `tobi.json`, and builds the new behaviours: standing up, sitting down, turning around, stretching, sleep poses, following the cursor with his head, hunting the cursor, and ear and tail twitches. QA then gets a Phase 4 test list.
