using UnityEngine;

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

    private static readonly int AnchorId = Shader.PropertyToID("_BackAnchor");
    private static readonly int ScrollId = Shader.PropertyToID("_BackScroll");
    private static readonly int TileSizeId = Shader.PropertyToID("_BackTileSize");
    private static readonly int CellSizeId = Shader.PropertyToID("_BackCellSize");
    private static readonly int GridColorId = Shader.PropertyToID("_BackGridColor");
    private static readonly int GridWidthId = Shader.PropertyToID("_BackGridWidth");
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
        properties.SetColor(GridColorId, gridColor);
        properties.SetFloat(GridWidthId, gridWidth);
        spriteRenderer.SetPropertyBlock(properties);
    }
}
