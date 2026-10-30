# Rock destruction verification

Run `./Tests/RockDestruction/Verify.ps1` from the project root. It reuses the isolated
Unity project prepared by the animation/camera test harness; run these suites
sequentially. Source scripts, original sheet, and current terrain assets are copied
into that project. The main scene and PlayerPrefs are not modified by verification.

Verified 2026-10-17 on Unity 6000.0.58f2: **76/76 checks passed**.
See `PlayMode-results.txt`. Coverage includes all three native color families, original
sprite references, nonlethal/lethal damage, immediate cell clearing, exactly-once XP
and statistics, motion/rotation/fade/shrink, centered fragments, pooled reuse, zero-delta
time, disable/enable, absent configuration, unchanged gameplay Random state and panels.

For each color family, 1000 warmed bursts created **0 managed bytes** and no extra
objects. The initial creation and sprite geometry cache are outside this measurement.
This is a focused allocation test, not an FPS measurement or a mobile build test.

`Frames/frame-00.png` through `frame-10.png` are actual renders from the Unity effect:
the intact normal rock, its burst at 24 Hz, and the cleared cell after expiry.
`Rock-destruction.gif` assembles those captures for review.

Production settings live on **Grid → Rock Destruction Effects**:

- Max Bursts: 16 simultaneous bursts; at the limit the oldest slot is reused.
- Fragments Per Burst: 6 original-sheet sprites, shared by all instances.
- Duration: 0.32 seconds; scaled game time pauses the animation.

Each Rock Type asset holds its own `Destruction Fragments` array. Normal rocks use
the gray fragments, XP rocks use the gold row, red rocks use the red row. The effect
copies the destroyed renderer's tint, material, sorting and scale. It never modifies
the source sheet or instantiates materials/textures during a destruction.
