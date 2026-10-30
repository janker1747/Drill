using DG.Tweening;
using UnityEngine;

/// <summary>The complete carrier leaves as one assembly; its renderers never fade.</summary>
public sealed class HubWorld : MonoBehaviour
{
    [SerializeField] private Transform carrier, leftGate, rightGate;
    [SerializeField] private BackgroundScroll background;
    [SerializeField, Min(.1f)] private float departureDuration = .45f;
    [SerializeField, Min(.1f)] private float screenClearance = 2f;
    [SerializeField, Min(.05f)] private float airlockDuration = .2f;
    [SerializeField, Min(0f)] private float gateTravel = 2.25f;
    private SpriteRenderer[] visuals;
    private Vector3 leftClosed, rightClosed;
    private Camera worldCamera;
    public float DepartureDuration => departureDuration;
    public Bounds VisualBounds
    {
        get
        {
            visuals ??= GetComponentsInChildren<SpriteRenderer>(true);
            var bounds = new Bounds(transform.position, Vector3.zero);
            bool found = false;
            foreach (var visual in visuals)
            {
                if (visual == null || visual.sprite == null) continue;
                if (!found) { bounds = visual.bounds; found = true; }
                else bounds.Encapsulate(visual.bounds);
            }
            return bounds;
        }
    }
    private void Awake()
    {
        visuals = GetComponentsInChildren<SpriteRenderer>(true);
        leftClosed = leftGate.localPosition; rightClosed = rightGate.localPosition;
        worldCamera = Camera.main;
    }
    private void OnEnable() { if (background != null) background.HubDrift = true; }
    private void OnDisable()
    {
        if (background != null) background.HubDrift = false;
    }
    public void BeginDeparture()
    {
        if (background != null) background.HubDrift = false;
    }

    public Tween OpenAirlock()
    {
        return DOTween.Sequence()
            .Join(leftGate.DOLocalMoveX(leftClosed.x - gateTravel, airlockDuration).SetEase(Ease.OutQuad))
            .Join(rightGate.DOLocalMoveX(rightClosed.x + gateTravel, airlockDuration).SetEase(Ease.OutQuad));
    }

    public Tween CreateDepartureMotion()
    {
        Vector3 origin = transform.position;
        float leftOffset = VisualBounds.min.x - origin.x;
        float distance = 0;
        // Track the viewport while moving, so a browser resize cannot expose the carrier at cleanup.
        var motion = DOVirtual.Float(0, 1, departureDuration, progress =>
        {
            distance = Mathf.Max(distance, RightScreenEdge() + screenClearance - origin.x - leftOffset);
            transform.position = origin + Vector3.right * (distance * progress);
        }).SetEase(Ease.InQuad);
        return DOTween.Sequence().Join(motion)
            .Join(leftGate.DOLocalMoveX(leftClosed.x, .12f).SetEase(Ease.OutQuad))
            .Join(rightGate.DOLocalMoveX(rightClosed.x, .12f).SetEase(Ease.OutQuad));
    }

    private float RightScreenEdge()
    {
        if (worldCamera == null) worldCamera = Camera.main;
        if (worldCamera == null) return transform.position.x + 30;
        float depth = Mathf.Abs(transform.position.z - worldCamera.transform.position.z);
        return worldCamera.ViewportToWorldPoint(new Vector3(1, .5f, depth)).x;
    }
}
