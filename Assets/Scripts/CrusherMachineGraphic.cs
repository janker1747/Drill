using UnityEngine;
using UnityEngine.UI;

// The opaque sprite occludes pooled stones and the coin emission point.
// One imported texture; no generated textures or materials in Play Mode.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class CrusherMachineGraphic : Image { }
