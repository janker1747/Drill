# Player animation and camera verification

Run `./Tests/AnimationCamera/Verify.ps1` from the project root with Unity 6000.0.58f2
installed. The script copies the relevant source, actual controllers/clips and original
sheet to `Temp/AnimationCameraVerification`, resolves UGUI from the local package
cache, and runs a separate batch editor. It never writes the main project's PlayerPrefs.

Verified 2026-10-16: **32/32 checks passed**. See `PlayMode-results.txt`.

Coverage includes original sprite references, looping clips, static idle, actual sprite
changes, drilling a surviving rock, brief coasting after short steps, dash playback,
death, scene bindings, camera speed limits, 30/60/120 FPS consistency, upward holds,
preserved Z and zero-delta-time handling.

Production setup:

- `PlayerAnimation` on Player controls the existing LeftWheel, RightWheel and Drill
  Animators using their `isMove` parameter. Tracks use four original frames; the drill
  uses six. Clips run at 24 FPS, with immediate state changes and a 0.14-second coast.
- `PlayerMovement.StepStarted` reports whether the step hit a rock. This captures even
  steps too brief to be observed by the animation component's LateUpdate.
- `CameraFollow` uses `smoothTime = 0.38` and `maxFollowSpeed = 30` world units/second.
  The inspector retains the downward-only option and the unsmoothed `smoothTime = 0`
  mode. Camera following pauses before the run, on death and when delta time is zero.

`Tools/ConfigurePlayerAnimations.py` rebuilds clip curves and controller transitions
using existing sprite IDs. `Tools/PreviewPlayerAnimations.py` creates the GIF preview
by compositing those frames at the sprite positions from DrillGame. The GIF illustrates
the source sprite cycles; it is not a recording of gameplay. Neither tool edits the
original DigAssets sheet.
