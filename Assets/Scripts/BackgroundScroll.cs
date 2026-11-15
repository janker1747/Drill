using UnityEngine;
using UnityEngine.U2D;

/// <summary>One viewport-sized sprite, with bounded UV scrolling instead of growing terrain.</summary>
[ExecuteAlways, DefaultExecutionOrder(200), RequireComponent(typeof(SpriteRenderer))]
public sealed class BackgroundScroll : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private Vector2 followOffset;
    [SerializeField] private Vector2 cellSize = new(3f, 3f);
    [SerializeField, Min(1)] private int cellsPerTexture = 8;
    [SerializeField, Min(0f)] private float viewportPadding = 3f;
    [SerializeField] private Color gridColor = new(0.72f, 0.48f, 0.28f, 0.55f);
    [SerializeField, Min(0.001f)] private float gridWidth = 0.09f;
    [System.Serializable]
    private sealed class DepthLayer
    {
        [Min(0f)] public float depth;
        public Texture2D soil;
        public Color grid;
    }
    [SerializeField] private DepthLayer[] depthLayers = System.Array.Empty<DepthLayer>();
    [SerializeField, HideInInspector] private SpriteAtlas depthAtlas;

    private static readonly int AnchorId = Shader.PropertyToID("_BackAnchor");
    private static readonly int ScrollId = Shader.PropertyToID("_BackScroll");
    private static readonly int TileSizeId = Shader.PropertyToID("_BackTileSize");
    private static readonly int CellSizeId = Shader.PropertyToID("_BackCellSize");
    private static readonly int GridColorId = Shader.PropertyToID("_BackGridColor");
    private static readonly int GridWidthId = Shader.PropertyToID("_BackGridWidth");
    private static readonly int StratumTintId = Shader.PropertyToID("_BackStratumTint");
    private static readonly int FromTextureId = Shader.PropertyToID("_BackLayerFrom");
    private static readonly int ToTextureId = Shader.PropertyToID("_BackLayerTo");
    private static readonly int LayerBlendId = Shader.PropertyToID("_BackLayerBlend");
    private const float LayerTransitionSeconds = 1.25f;
    // Small color shifts retain the original soil artwork and its world-space scrolling.
    private static readonly Color[] Strata = {
        new(1f,1f,1f,0f), new(1.04f,.96f,.9f,.25f), new(1.06f,.94f,.86f,.28f), new(.96f,.94f,.9f,.3f),
        new(.90f,.94f,.96f,.32f), new(.84f,.91f,.94f,.34f), new(.86f,.94f,.9f,.34f), new(.9f,.95f,.86f,.34f),
        new(1.02f,.95f,.84f,.34f), new(1.05f,.91f,.8f,.34f), new(1.05f,.88f,.84f,.34f), new(.98f,.88f,.9f,.34f),
        new(.92f,.89f,.96f,.34f), new(.88f,.92f,.97f,.34f), new(.89f,.96f,.96f,.34f), new(1.04f,.93f,.84f,.34f)
    };
    private PlayerSystem playerSystem;
    private Color stratumTint = new(1f,1f,1f,0f), fromTint = new(1f,1f,1f,0f), targetTint = new(1f,1f,1f,0f);
    private int stratumIndex;
    private float stratumTransition = 1f;
    private DepthLayer fromLayer, toLayer;
    private float layerTransition = 1f;
    private SpriteRenderer spriteRenderer;
    private MaterialPropertyBlock properties;
    private Vector3 previousPlayerPosition;
    private Vector2 scroll;
    private float backgroundZ;
    private float followedY;
    private bool initialized;
    public bool HubDrift { get; set; }

    public Vector2 ScrollOffset => scroll;

    private void OnEnable()
    {
        initialized = false;
        if (player == null)
        {
            var movement = FindFirstObjectByType<PlayerMovement>();
            if (movement != null) player = movement.transform;
        }
        if (worldCamera == null) worldCamera = Camera.main;
        playerSystem = player != null ? player.GetComponent<PlayerSystem>() : null;
        stratumIndex = 0; stratumTint = fromTint = targetTint = Strata[0]; stratumTransition = 1f;
        fromLayer = toLayer = null;
        layerTransition = 1f;
        spriteRenderer = GetComponent<SpriteRenderer>();
        properties ??= new MaterialPropertyBlock();
        RefreshBackground();
    }

    private void LateUpdate() => RefreshBackground();

    public void RefreshBackground()
    {
        if (player == null || spriteRenderer == null || spriteRenderer.sprite == null) return;
        Vector2 safeCell = new(Mathf.Max(0.001f, cellSize.x), Mathf.Max(0.001f, cellSize.y));
        Vector2 tileSize = safeCell * Mathf.Max(1, cellsPerTexture);
        if (!initialized)
        {
            previousPlayerPosition = player.position;
            backgroundZ = transform.position.z;
            followedY = player.position.y + followOffset.y;
            scroll = followOffset;
            // Following position separately avoids inheriting the drill's rotation.
            if (Application.isPlaying && transform.IsChildOf(player)) transform.SetParent(null, true);
            initialized = true;
        }
        if (Application.isPlaying)
        {
            Vector3 delta = player.position - previousPlayerPosition;
            scroll.x += delta.x;
            if (HubDrift) scroll.x += Time.deltaTime * 0.8f;
            // Hold both the sprite and UV phase on ascent. Resume below the held depth,
            // like the downward-only camera, keeping the soil fixed in world space.
            float nextY = Mathf.Min(followedY, player.position.y + followOffset.y);
            scroll.y += nextY - followedY;
            followedY = nextY;
        }
        else
        {
            scroll = followOffset;
            followedY = player.position.y + followOffset.y;
        }
        previousPlayerPosition = player.position;
        scroll.x = Mathf.Repeat(scroll.x, tileSize.x);
        scroll.y = Mathf.Repeat(scroll.y, tileSize.y);
        Vector3 position = new(player.position.x + followOffset.x,
            followedY, backgroundZ);
        if (transform.position != position || transform.rotation != Quaternion.identity)
            transform.SetPositionAndRotation(position, Quaternion.identity);

        if (worldCamera != null && worldCamera.orthographic)
        {
            float halfHeight = worldCamera.orthographicSize;
            float halfWidth = halfHeight * worldCamera.aspect;
            Vector3 centerDelta = worldCamera.transform.position - transform.position;
            Vector2 size = new(2f * (halfWidth + Mathf.Abs(centerDelta.x) + viewportPadding),
                2f * (halfHeight + Mathf.Abs(centerDelta.y) + viewportPadding));
            Vector3 spriteSize = spriteRenderer.sprite.bounds.size;
            Vector3 scale = new(size.x / spriteSize.x, size.y / spriteSize.y, 1f);
            if (transform.localScale != scale) transform.localScale = scale;
        }
        spriteRenderer.GetPropertyBlock(properties);
        properties.SetVector(AnchorId, transform.position);
        properties.SetVector(ScrollId, new Vector4(scroll.x, scroll.y, 0f, 0f));
        properties.SetVector(TileSizeId, new Vector4(tileSize.x, tileSize.y, 0f, 0f));
        properties.SetVector(CellSizeId, new Vector4(safeCell.x, safeCell.y, 0f, 0f));
        properties.SetFloat(GridWidthId, gridWidth);
        if (Application.isPlaying && playerSystem != null)
        {
            int layer = Mathf.Clamp(Mathf.FloorToInt(playerSystem.MaximumDepth / 1000f), 0, Strata.Length - 1);
            if (layer != stratumIndex)
            {
                stratumIndex = layer; fromTint = stratumTint; targetTint = Strata[layer]; stratumTransition = 0f;
            }
            if (stratumTransition < 1f)
            {
                stratumTransition = Mathf.MoveTowards(stratumTransition, 1f, Time.deltaTime / 2.5f);
                float eased = stratumTransition * stratumTransition * (3f - 2f * stratumTransition);
                stratumTint = Color.Lerp(fromTint, targetTint, eased);
            }
            UpdateDepthLayer(playerSystem.MaximumDepth, Time.deltaTime);
        }
        float blend = layerTransition * layerTransition * (3f - 2f * layerTransition);
        if (fromLayer != null) properties.SetTexture(FromTextureId, fromLayer.soil);
        if (toLayer != null) properties.SetTexture(ToTextureId, toLayer.soil);
        properties.SetVector(LayerBlendId, new Vector4(fromLayer != null ? 1f : 0f, toLayer != null ? 1f : 0f, blend, 0f));
        properties.SetColor(GridColorId, Color.Lerp(fromLayer?.grid ?? gridColor, toLayer?.grid ?? gridColor, blend));
        properties.SetColor(StratumTintId, Application.isPlaying ? stratumTint : Strata[0]);
        spriteRenderer.SetPropertyBlock(properties);
    }

    private void UpdateDepthLayer(float depth, float deltaTime)
    {
        // Finish an in-progress blend before accepting another target, even after a depth jump.
        if (layerTransition >= 1f)
        {
            DepthLayer next = null;
            foreach (var layer in depthLayers)
                if (layer != null && layer.soil != null && layer.depth <= depth &&
                    (next == null || layer.depth > next.depth))
                    next = layer;
            if (next == toLayer) return;
            fromLayer = toLayer;
            toLayer = next;
            layerTransition = 0f;
        }
        layerTransition = Mathf.MoveTowards(layerTransition, 1f, deltaTime / LayerTransitionSeconds);
    }
}
