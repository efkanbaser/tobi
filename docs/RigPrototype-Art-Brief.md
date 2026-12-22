# Tobi - rig prototype art brief: one layered side-view Tobi

This brief is for the image agent. Tobi is moving from frame-by-frame drawings to a **rig**: one painted Tobi, cut into parts. The app puts a skeleton inside the drawing and bends the parts with it, so every move is smooth and new moves need no new drawings. For the prototype we need **one side-view standing Tobi, delivered as separate layers**.

The colour and style rules of `docs/Phase4-Art-Brief.md` apply (the same cat and graded colours as `app/content/tobi/walk.png`). The sheet and cell rules **don't** apply: this is one big canvas.

## References

- `app/content/tobi/walk.png` cell 0 and `stand-sit.png` cell 7 (both graded): the side-view standing Tobi to match.
- `docs/reference/tobi-photo.jpg`: his face.

## The drawing

- One Tobi, side view, facing right, standing calmly:
  - all four legs visible and slightly apart: near front leg a bit forward, far front leg a bit back, the hind legs the same, so every leg can be seen on its own;
  - head level, tail raised in a soft curve, mouth closed, eyes open.
- **Canvas: 2048 × 1024 px, transparent.** The cat is about **1400 px long** from nose to the back of the tail, standing on a feet line at y = 900. That's bigger than the sprites on purpose: the rig is shrunk on screen, so the detail stays crisp.

## The layers

Every layer is a **full 2048 × 1024 PNG with the part in its exact place** on the canvas, transparent everywhere else. Stacked in the order below, they rebuild the whole cat exactly.

**Each part continues under the parts that cover it.** Paint about 40-80 px of extra fur where it disappears under another part (a leg top under the body, the neck under the head, the tail root under the body). When a leg swings, there must be fur under it, not a hole.

Back to front:

| # | File | Part | Notes |
|---|---|---|---|
| 1 | `far_hind_thigh.png` | far hind leg, hip to hock | slightly darker (in shadow), like the original |
| 2 | `far_hind_foot.png` | far hind leg, hock to toes | |
| 3 | `far_front_upper.png` | far front leg, shoulder to elbow | darker |
| 4 | `far_front_lower.png` | far front leg, elbow to toes | |
| 5 | `tail.png` | the whole tail, root to tip | paint it as one piece with **even width and fur along its whole length**; the rig bends it in many places |
| 6 | `body.png` | torso, from chest to rump, including the belly | extra fur at the shoulder, hip, neck and tail root |
| 7 | `near_hind_thigh.png` | near hind leg, hip to hock | top blends into the body with soft fur |
| 8 | `near_hind_foot.png` | near hind leg, hock to toes | |
| 9 | `near_front_upper.png` | near front leg, shoulder to elbow | |
| 10 | `near_front_lower.png` | near front leg, elbow to toes | |
| 11 | `head.png` | head with the near ear, including the neck ruff | neck extends about 80 px down and back under where the body was |
| 12 | `far_ear.png` | the far ear | behind the head in reality, but separate so it can twitch; the app puts it in the right order |
| 13 | `eye_closed.png` | only the eye area with the eye closed (lid down) | lies exactly over the open eye |

Also deliver `full.png`: the whole cat flattened (all layers stacked), for checking.

## Joints

Write `rig.json` with the pixel position on the canvas of every joint:

```json
{
  "canvas": [2048, 1024], "feetLine": 900,
  "joints": {
    "neck": [x, y], "headPivot": [x, y], "tailRoot": [x, y], "tailTip": [x, y],
    "nearShoulder": [x, y], "nearElbow": [x, y], "nearWrist": [x, y], "nearFrontToe": [x, y],
    "farShoulder": [x, y], "farElbow": [x, y], "farWrist": [x, y], "farFrontToe": [x, y],
    "nearHip": [x, y], "nearKnee": [x, y], "nearHock": [x, y], "nearHindToe": [x, y],
    "farHip": [x, y], "farKnee": [x, y], "farHock": [x, y], "farHindToe": [x, y],
    "earBase": [x, y], "eye": [x, y]
  }
}
```

- `headPivot` is where the skull turns on the neck.
- The cat's hind leg is jointed differently from ours: hip, knee (forward, hidden in the fur near the belly), hock (the backward-pointing "heel" halfway down), then the long foot.
- The thigh layer runs from hip to hock, and the foot layer from hock to toes.

## Self-check

1. Stacking the layers in order gives exactly `full.png`, with no gaps, seams or double fur.
2. Each part's hidden extension is there. Test it by rotating each leg layer 25° around its upper joint over `body.png`: no hole may appear.
3. Every layer is 2048 × 1024, transparent outside the part, with no background and no shadow on the ground.
4. The colours and fur match the graded `walk.png`.

## Delivery

Put all layers, `full.png` and `rig.json` in your workspace as `Tobi-Rig-Side.zip`, and report the path.
