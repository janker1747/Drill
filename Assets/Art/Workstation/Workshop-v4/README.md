# Workshop V4 art

Approved concept and source generation: `image_gen.imagegen`, reference editing with independent RGBA outputs. The adult mechanic, jacket, drill/service stand, toolbox and lamp are separate textures; Room is opaque. Exact prompts and input reference are retained in `generation-prompts.json`. The approved reference and Unity screenshots are in `Docs/Previews/Workshop-v4/`.

Original PNGs are preserved. `WorkshopV4Setup` analyses alpha once in the Editor and trims transparent margins through `RawImage.uvRect`; it does not flatten sprites against the room or share an alpha mask between moving pieces. `alpha-analysis.json` records source measurements. Import limits: room 2048, mechanic and drill 1024, small props 512. No mipmaps or runtime-readable copies.

The assembled stage prefab is `Workshop-Stage.prefab`. The scene's stage uses the menu CanvasGroup as `WorkstationMotion.visibility`; bind the equivalent group when reusing the standalone stage. Runtime layouts live in `MetaUpgradeWindowLayout`; do not scale individual body parts to adapt the screen.

See `Docs/Workshop-v4.md` for implementation and verification.
