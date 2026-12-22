Rig viewer: draws the side rig (app/scripts/Rig) without the Godot engine, so his moves can be judged as pictures.
Not part of the app. Needs the .NET 10 SDK, Python with numpy and Pillow, and (for films) ffmpeg.

1. python3 tools/rigview/layers.py                 the layer PNGs as raw pixels (run again after rig_prepare.py)
2. dotnet build -c Release tools/rigview/RigView.csproj
3. dotnet tools/rigview/bin/Release/net10.0/RigView.dll <command>

walk <out.rgb> <width> <height> <fps> <cat size> <bones 0/1> <"second:speed,second:speed"> <seconds> <camera follows 0/1>
pose <out.rgb> <width> <height> <fps> <cat size> <"Kind:from:to:seconds[:speed[:jump height]],...">
     Kind: Stand Look Crouch Air Land Bite SlapRaise SlapHit Sniff    (MARK=1 in the environment marks the mouth)
posture <out.rgb> <width> <height> <fps> <cat size> <settings, or a json file with postures> <"name:seconds[:blend seconds[:speed]],...">
     The postures of settings.json rig.postures, one after the other; "stand" is none (with a speed he walks). BONES=1 shows the bones.
     "turn" = he turns around in the posture he is in. After the speed: ":head" (turn/gazeX/gazeY/lids/mouth/tilt/tongue/pitch/pupil/
     ear/ear, see Runner.cs) and ":life", a movement of RigLife.cs: shake, angry, happy, knead, nuzzle, dream, asleep, tap, paw, puffed,
     scared, strike2@0.6@-0.7 (two slaps at a point, sizes from the ground point).
check <"second:speed,..."> <seconds> [leg 0-3]
     60 steps per second at size 200: how much planted paws slide and the largest jerks, in screen pixels.

DARK=1 in the environment gives a dark background.

Contact sheet: python3 tools/rigview/sheet.py <in.rgb> <width> <height> <columns> <every nth frame> <first> <count> <out.jpg> <scale>
Film: ffmpeg -f rawvideo -pix_fmt rgb24 -s <width>x<height> -r <fps> -i <in.rgb> out.mp4

Speeds are cat sizes per second: walk 0.7, trot 1.9, gallop 3.5.
