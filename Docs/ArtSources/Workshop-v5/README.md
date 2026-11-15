# Workshop V5 artwork sources

Generated with the built-in ImageGen tool after approval of `Approved-concept.png`.
`Mechanic-reference.png` is the user's character reference. Source illustrations are
kept here outside `Assets`; only the packed atlas is imported into the game.

- `Room-source.png`: 992 × 1586, opaque room illustration.
- `Mechanic-source.png`: 1024 × 1536, RGBA character extraction.
- Production texture: `Assets/Art/Workstation/Workshop-v5/Workshop-Atlas.png`.
- Atlas manifest: `Assets/Art/Workstation/Workshop-v5/Workshop-Atlas.json`.
- Rebuild and apply: `WorkshopIllustratedSetup.Run()` in the Unity Editor.

The editor trims transparent margins, packs both images with 8-pixel separation
into one 2048 × 2048 atlas, preserves source alpha, disables mipmaps, and creates
one deferred Addressables entry. Pixel UI is native geometry and the existing font.

## Room prompt

Use case: precise-object-edit. Production game BACKGROUND asset derived from the approved workshop mockup. Create a full portrait 9:16 illustration of ONLY the workshop environment, with absolutely NO UI, NO text, NO woman or any person. Remove all interface panels completely and replace the upper 55% of the full canvas with a quiet continuous charcoal-lavender workshop wall, faint large rectangular steel panels and sparse seams. DO NOT enlarge the bottom room to fill the entire frame. Keep the bottom workshop illustration occupying the LOWER 45% of the total canvas, in the same composition and scale as the reference: orange tracked drill machine on a low service platform at lower left, olive-gray cabinets at far edges, olive work lamp over drill, a pegboard of hand tools on rear wall, orange pipework, warm muted gray floor. Reserve the lower right half for a separate standing full-body mechanic added later: keep that area unobstructed, only wall and floor behind her; put the small orange toolbox at far right edge, away from her planned feet. Entire drill and platform visible. Full canvas must have a continuous illustrated background, no transparency, no black void, no decorative border, no checkerboard. Palette exactly the approved reference: dusty gray-lavender walls, olive-gray metal cabinets, rusty orange pipes/drill and warm ivory amber lamp light. Cohesive simple hand-inked cartoon illustration with crisp irregular dark outlines and flat painterly shading, match reference. Not realistic or 3D. The upper empty wall is intentionally under the UI and needs quiet subdued contrast. Leave 5% floor below the bottom of the platform. The final image itself contains only the clean illustrated room as a game background texture, no UI remnants or characters.

## Mechanic prompt

Use case: background-extraction. Production character sprite cutout for a game. Remove ONLY the solid gray background from the provided image and produce genuine RGBA transparency. Preserve this exact adult woman mechanic, her distinctive drawing, face, proportions, short dark-purple bob hair, oversized dark lavender-purple cap with orange-rim goggles, cheek smudges, half-lidded gray-green eyes, friendly crooked smile, olive tank top and gloves, high-waisted baggy burnt-orange trousers, dark work boots with metal toe caps, exact standing pose with one hand on her hip and the other holding the large gray wrench. Preserve all existing line art, colors and painterly shading as faithfully as possible. Full body including complete cap and both boot soles, no cropping. Isolate the woman and her wrench only. Do not add props or clothing, do not change her expression, do not redesign or beautify her, do not change into realistic/anime art. No gray backdrop, no white matte, no checkerboard drawn into the image, no ground plane, no drop shadow, no text, no border. Center the intact character with a small transparent margin. Keep her silhouette and clothing exactly recognizable as the supplied illustration.
