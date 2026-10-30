# Terrain interaction verification

`Verify.cs.txt` is a C# method body intended for Unity MCP `execute_code` in Play Mode.
It creates isolated player/spawner/chaser/camera fixtures, uses the project's actual
prefabs and catalog assets, and completes tweens deterministically. It does not write
PlayerPrefs or move the scene's player. Fixtures are removed in a finally block.

Execute the file's full contents with `execute_code(action="execute", code=...)`.
The runner returns passed/failed checks and writes `PlayMode-results.txt` beside it.
Stop Play Mode afterwards. It must run after scripts have compiled and terrain assets
have been configured with `TerrainAssetsSetup.Run()` outside Play Mode.

Coverage: cumulative HP, lethal/nonlethal hits, XP, crack stages, pool resets,
streamed damage, attack/rebound/grid alignment, camera/depth, three panel directions,
free dash cells, each chase waypoint, blocking rocks, bounded chains/memory and death.
This checks game logic in the editor; physical-device touch input and a new Android
or WebGL build are not part of this test.

`Tools/GenerateTerrainSprites.py` generates the panel on a 16x16 grid. Its eight
opaque colors match the source sheet exactly; only binary alpha is used.
