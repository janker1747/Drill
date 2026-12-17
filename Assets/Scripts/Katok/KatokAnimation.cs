using UnityEngine;

/// <summary>Visual-only sprite cycles. The existing ChazerController owns all movement and combat.</summary>
[DefaultExecutionOrder(200), DisallowMultipleComponent]
public sealed class KatokAnimation : MonoBehaviour
{
    [SerializeField] private ChazerController controller;
    [SerializeField] private PlayerSystem playerSystem;
    [SerializeField] private Camera gameCamera;
    [SerializeField] private SpriteRenderer body, leftTrack, rightTrack, roller, beacon;
    [SerializeField] private Sprite[] leftTrackFrames, rightTrackFrames, rollerFrames, beaconFrames;
    [SerializeField, Min(1f)] private float framesPerSecond = 24f;
    [SerializeField, Min(0f)] private float coastTime = .06f;
    [SerializeField, Min(0f)] private float bodyVibration = .015f;
    [SerializeField, Min(.1f)] private float beaconCyclesPerSecond = 1.5f;

    private readonly Plane[] planes = new Plane[6];
    private SpriteRenderer[] parts;
    private Vector3 previousPosition, bodyOrigin, beaconOrigin, bodyScale;
    private Quaternion bodyRotation;
    private float driveTime, beaconTime, coastRemaining;
    private bool ready, hadDrivePose;
    public bool IsInGameCamera { get; private set; }
    public bool IsAnimating { get; private set; }
    public bool IsDriveAnimating { get; private set; }
    public float VisibleAnimationTime { get; private set; }

    private void Awake()
    {
        if (controller == null) controller = GetComponent<ChazerController>();
        if (gameCamera == null) gameCamera = Camera.main;
        parts = new[] { body, leftTrack, rightTrack, roller, beacon };
        if (body == null || leftTrack == null || rightTrack == null || roller == null || beacon == null)
        {
            Debug.LogError("KatokAnimation needs its five visual parts.", this);
            enabled = false;
            return;
        }
        bodyOrigin = body.transform.localPosition;
        bodyScale = body.transform.localScale;bodyRotation=body.transform.localRotation;
        beaconOrigin = beacon.transform.localPosition;
        previousPosition = transform.position;
        ready = true;
    }

    private void OnEnable() => previousPosition = transform.position;

    private void OnDisable()
    {
        IsInGameCamera = IsAnimating = IsDriveAnimating = false;
        driveTime = beaconTime = coastRemaining = 0f;
        if (!ready) return;
        ResetDrivePose();
        SetFrame(beacon, beaconFrames, 0);
    }

    private void LateUpdate() => Advance(Time.deltaTime);

    private void Advance(float deltaTime)
    {
        if (!ready) return;
        Vector3 current = transform.position;
        bool moved = ((Vector2)(current - previousPosition)).sqrMagnitude > .00000001f;
        previousPosition = current;
        IsInGameCamera = InGameCamera();
        IsAnimating = IsDriveAnimating = false;

        // Unlike Renderer.isVisible, this ignores Scene View and other cameras.
        // Offscreen phases, sprites and decorative transforms are left untouched.
        if (!IsInGameCamera)
        {
            coastRemaining = 0f;
            return;
        }
        if (deltaTime <= 0f) return;
        if (controller == null || !controller.isActiveAndEnabled || !controller.IsChasing ||
            (playerSystem != null && !playerSystem.IsPlaying && !controller.IsRetreating))
        {
            ResetDrivePose();
            return;
        }

        IsAnimating = true;
        if(controller.IsStopped){IsAnimating=false;ResetDrivePose();return;}
        VisibleAnimationTime += deltaTime;
        coastRemaining = moved ? Mathf.Max(coastTime,.14f) : Mathf.Max(0f, coastRemaining - deltaTime);
        IsDriveAnimating = moved || coastRemaining > 0f;
        if (IsDriveAnimating)
        {
            // Bound the clocks so a very long run never loses frame precision.
            driveTime = Mathf.Repeat(driveTime + deltaTime, 60f);
            int frame = Mathf.FloorToInt(driveTime * framesPerSecond);
            SetFrame(leftTrack, leftTrackFrames, frame);
            SetFrame(rightTrack, rightTrackFrames, frame);
            SetFrame(roller, rollerFrames, frame);
            float offset = (frame % 4 == 1 ? 1f : frame % 4 == 3 ? -1f : 0f) * bodyVibration;
            body.transform.localPosition = bodyOrigin + Vector3.up * offset;
            beacon.transform.localPosition = beaconOrigin + Vector3.up * offset;
            float phase=Mathf.Sin(driveTime*18f);
            body.transform.localRotation=bodyRotation*Quaternion.Euler(0,0,phase*1.4f);
            body.transform.localScale=Vector3.Scale(bodyScale,new Vector3(1f+phase*.012f,1f-phase*.012f,1f));
            hadDrivePose = true;
        }
        else ResetDrivePose();

        beaconTime = Mathf.Repeat(beaconTime + deltaTime * beaconCyclesPerSecond * (controller.TunnelPursuit ? 2f : 1f), 1f);
        int count = beaconFrames == null ? 0 : beaconFrames.Length;
        if (count > 0)
        {
            // Dim -> bright -> dim; no bloom or per-object material instance.
            float pulse = 1f - Mathf.Abs(beaconTime * 2f - 1f);
            SetFrame(beacon, beaconFrames, Mathf.Min(count - 1, Mathf.FloorToInt(pulse * count)));
        }
    }

    private bool InGameCamera()
    {
        if (gameCamera == null) gameCamera = Camera.main;
        if (gameCamera == null || !gameCamera.isActiveAndEnabled ||
            gameCamera.pixelRect.width <= 0 || gameCamera.pixelRect.height <= 0) return false;
        bool found = false;
        Bounds bounds = default;
        for (int i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            if (part == null || !part.enabled || !part.gameObject.activeInHierarchy || part.sprite == null ||
                part.color.a <= .001f || (gameCamera.cullingMask & (1 << part.gameObject.layer)) == 0) continue;
            if (!found) { bounds = part.bounds; found = true; }
            else bounds.Encapsulate(part.bounds);
        }
        if (!found) return false;
        GeometryUtility.CalculateFrustumPlanes(gameCamera, planes);
        return GeometryUtility.TestPlanesAABB(planes, bounds);
    }

    private void ResetDrivePose()
    {
        driveTime = coastRemaining = 0f;
        SetFrame(leftTrack, leftTrackFrames, 0);
        SetFrame(rightTrack, rightTrackFrames, 0);
        SetFrame(roller, rollerFrames, 0);
        if (!hadDrivePose) return;
        body.transform.localPosition = bodyOrigin;
        body.transform.localRotation=bodyRotation;body.transform.localScale=bodyScale;
        beacon.transform.localPosition = beaconOrigin;
        hadDrivePose = false;
    }

    private static void SetFrame(SpriteRenderer renderer, Sprite[] frames, int frame)
    {
        if (renderer == null || frames == null || frames.Length == 0) return;
        var sprite = frames[frame % frames.Length];
        if (sprite != null && renderer.sprite != sprite) renderer.sprite = sprite;
    }
}
