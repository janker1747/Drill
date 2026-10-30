# Rock streaming verification

From the project root, run `./Tests/RockStreaming/Verify.ps1` in PowerShell. Unity 6000.0.58f2 is the default; pass `-UnityPath` to override it.

The script copies Assets and ProjectSettings into `Temp/RockStreamingVerification`, uses the project's cached packages, adds the test runner to the copy, and runs Play Mode checks. The active project and its platform setting remain independent of verification. Results are written to `Temp/RockStreaming-results.txt`.

Add `-BuildWebGL` to build a browser version of the same scenarios at `Temp/RockStreamingWebGL`. Serve the build over HTTP and define `window.rockStreamingVerificationComplete(report, passed)` in its index.html to display/capture the result. The browser runs all functional checks; managed allocations are measured separately in Play Mode, because the Mono API used by that measurement is not a reliable WebGL metric.

The runner covers bounded excavation history, duplicate requests, forgotten vs remembered revisits, loaded-hole lifetime, long traversal/reuse, different prefab pools, weighted/depth-based type selection, catalog-order stability, per-frame creation budgets and pool lifecycle resets.

It also runs `ChazerVerification`: activation after actual drilling, ordered turns/revisits, facing and cell dashes with pauses, frame-time carry, solid-cell blocking, one HP and a debug log per attack, 10-cell retreat and exact cooldown timing, replay after retreat, restoration of interrupted waypoints, the 50-step queue with backpressure, bounded retreat history, protection/release of terrain cells, and warmed chase allocations without attacks/logging. Reports are refreshed only after a successful Play Mode run.

All files here are outside Assets and are excluded from the production game.

Verified on 2026-10-02 with Unity 6000.0.58f2: Play Mode 63/63 passed after adding Chazer dashes/retreat/cooldown. The earlier terrain-only WebGL build succeeded and isolated headless Chrome passed 28/28; that browser report predates Chazer. Reports are saved as `PlayMode-results.txt` and `WebGL-results.txt`. Managed-allocation checks run only in the editor. These results do not measure full-game FPS or total browser memory.
