Tobi rig prototype
==================

One layered side-view Tobi, animated with a 2D skeleton, mesh skinning and leg IK (procedural gaits with true foot
planting), shown next to the current frame-by-frame walk so that the two can be compared. It is a developer window:
the normal app does not change (Main only branches early when the flag below is present).

How to run
----------
  tobi.exe --rig-prototype
  godot --path app -- --rig-prototype
  From the editor: Project > Project Settings > Application > Run > Main Run Args (or "Customize Run Instances"):
  add  --rig-prototype  (user args come after "--").

A normal window "Tobi rig prototype" opens. Top lane: the drawn walk/trot/gallop cycles of the app (frame = distance
walked / step, paws locked). Bottom lane: the rig. Both cats walk left and right at the same speed; they brake, pause
and turn at the ends of their lane.

Controls
--------
  Speed             0 .. 4 sizes per second (0 = stand). Walk below 1.2, trot below 2.6, gallop above; the gait numbers
                    blend across a small band.
  Cat size          100 .. 235 px (applies when the slider is released: the drawn frames are scaled per size).
  Slow motion       x0.25.
  Pause             freezes both cats.
  Show bones / mesh bones (blue), joints (red), mesh edges, planted feet (orange dots).
  The label shows fps, the gait of both cats, and "placeholder art" when the placeholder is used.

Art
---
The art is read from  app/content/rig/side/  (rig.json + the 13 layer PNGs of docs/RigPrototype-Art-Brief.md).
Those files are made by  tools/art/rig_prepare.py  from the untouched art in  app/content/rig/side/source/  (tail tip put
back on the tail, leftovers of other limbs cut, body shortened to Tobi's proportions, one colour grade). Never edit the
layers or rig.json by hand: change source/ or the script and run it again.
When the folder is missing or incomplete, a placeholder rig (shaded capsules, same joints) is built in code. The layers
are drawn back to front: far_hind_thigh, far_hind_foot, far_front_upper, far_front_lower, tail, body, near_hind_thigh,
near_hind_foot, near_front_upper, near_front_lower, far_ear (behind the head), head, eye_closed (only while blinking).

Tuning
------
All numbers are in content/settings.json, section "rigProto" (class RigProtoSettings): gait tables (stride, share of the
cycle on the ground, landing order, step height, roll and curl of the paw, glide of shoulder and hip, rocking, arching of
the back, how the tail is carried), standing places of the paws, IK and body factors, tail springs, ear twitch, blink,
mesh grid and soft bends. To see a change without the engine: tools/rigview.

Files
-----
  The rig itself (RigCat, RigSkeleton, RigMesh, RigData, RigPlaceholder, RigMath) is in scripts/Rig/ and is shared with
  the app, which draws Tobi with it when he is side-on (settings.json "rig").

  RigProtoLauncher  command line check, window set-up
  RigProtoScene     UI, lanes, walkers, drawn-frame lane
  RigProtoLanes     the two lanes (drawing)
  RigCatView        draws a rig (skinned triangle arrays, shadow, debug overlay)
  RigProtoSettings  numbers of the gaits and meshes (also used by the app)
  ../Rig/RigCat          gait, foot planting, paw roll, IK, body, head, tail, ears, blink
  ../Rig/RigPoses        crouch, jump, landing, bite, slap, look, sniff
  ../Rig/RigSkeleton     bones, legs, how each layer is bound to the bones
  ../Rig/RigMesh         grid meshes, weights, CPU skinning
  ../Rig/RigData         loads art + joints, tail medial line
  ../Rig/RigPlaceholder  placeholder art
  ../Rig/RigMath
