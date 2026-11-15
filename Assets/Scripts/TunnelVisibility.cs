using UnityEngine;

/// <summary>Pixel-sized cave darkness below warning markers and the gameplay HUD.</summary>
[RequireComponent(typeof(Camera)), DisallowMultipleComponent, DefaultExecutionOrder(300)]
public sealed class TunnelVisibility : MonoBehaviour
{
    [SerializeField] private RockGridSpawner grid;
    [SerializeField] private PlayerSystem player;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private Material fogMaterial;
    [SerializeField, Min(1f)] private float clearRadiusCells = 2f;
    [SerializeField, Min(.1f)] private float featherCells = 1.25f;
    [SerializeField, Range(0f, 1f)] private float darkness = .94f;
    [SerializeField, Min(.01f)] private float enterSeconds = .45f, exitSeconds = .65f;
    private Camera view;
    private Material material;
    private Sprite sprite;
    private SpriteRenderer veil;
    public float Strength { get; private set; }

    private void Awake()
    {
        view = GetComponent<Camera>();
        if (grid == null) grid = FindFirstObjectByType<RockGridSpawner>();
        if (player == null) player = FindFirstObjectByType<PlayerSystem>();
        if (movement == null && player != null) movement = player.GetComponent<PlayerMovement>();
        if (fogMaterial == null || !fogMaterial.shader.isSupported) { enabled = false; return; }
        material = new Material(fogMaterial) { hideFlags = HideFlags.DontSave };
        var obj = new GameObject("Tunnel darkness") { hideFlags = HideFlags.DontSave, layer = gameObject.layer };
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = new Vector3(0, 0, Mathf.Max(view.nearClipPlane + .1f, 1f));
        sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 2, 2), new Vector2(.5f, .5f), 2f);
        veil = obj.AddComponent<SpriteRenderer>();
        veil.sprite = sprite; veil.sharedMaterial = material;
        // World sprites use orders below 65; mines and rocket telegraphs use 80+.
        veil.sortingOrder = 65;
        veil.enabled = false;
    }

    private void LateUpdate() => Advance(Time.deltaTime);
    private void Advance(float seconds)
    {
        if (veil == null) return;
        bool playing = player != null && player.IsPlaying && !player.IsDead && !player.IsHubLaunching;
        if (!playing) Strength = 0;
        else if (seconds > 0 && Time.timeScale > 0)
        {
            var position = movement != null ? movement.ProgressPosition : player.transform.position;
            bool tunnel = grid != null && grid.GetTerrainPhaseAt(position) == RockGridSpawner.TerrainPhase.Tunnel;
            Strength = Mathf.MoveTowards(Strength, tunnel ? 1 : 0, seconds / (tunnel ? enterSeconds : exitSeconds));
        }
        Render();
    }

    private void Render()
    {
        veil.enabled = isActiveAndEnabled && Strength > .001f && view.orthographic;
        if (!veil.enabled) return;
        float cell = grid != null ? Mathf.Min(grid.CellSize.x, grid.CellSize.y) : 3f;
        Vector3 center = movement != null ? movement.ProgressPosition : player.transform.position;
        veil.transform.localScale = new Vector3(view.orthographicSize * 2f * view.aspect + cell,
            view.orthographicSize * 2f + cell, 1);
        material.SetVector("_VisionCenter", center);
        material.SetFloat("_VisionRadius", clearRadiusCells * cell);
        material.SetFloat("_VisionFeather", featherCells * cell);
        material.SetFloat("_PixelSize", cell / 16f);
        material.SetFloat("_FogAmount", Strength * darkness);
    }

    private void OnDisable() { Strength = 0; if (veil != null) veil.enabled = false; }
    private void OnDestroy()
    {
        if (veil != null) Destroy(veil.gameObject);
        if (material != null) Destroy(material);
        if (sprite != null) Destroy(sprite);
    }
}
