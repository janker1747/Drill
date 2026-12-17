using DG.Tweening;
using UnityEngine;

/// <summary>The complete carrier leaves as one assembly; its renderers never fade.</summary>
public sealed class HubWorld : MonoBehaviour
{
    // Lamp interiors in HubCarrier-Pixel-v2, measured from the top left of the artwork.
    private static readonly Rect[] LampAreas =
    {
        new(791,110,12,39), new(860,110,12,39),
        new(697,567,8,25), new(893,567,8,25)
    };
    private static readonly Color AmberLight=new Color32(255,221,146,255);
    private static readonly Color CyanLight=new Color32(140,246,255,255);
    [SerializeField] private Transform carrier, leftGate, rightGate;
    [SerializeField] private BackgroundScroll background;
    [SerializeField, Min(.1f)] private float departureDuration = .45f;
    [SerializeField, Min(.1f)] private float screenClearance = 2f;
    [SerializeField, Min(.05f)] private float airlockDuration = .2f;
    [SerializeField, Min(0f)] private float gateTravel = 2.25f;
    private SpriteRenderer[] visuals;
    private SpriteRenderer[] idleLamps;
    private Sprite lampPixel;
    private bool docked;
    private float idlePhase;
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
        CreateIdleLamps();
    }
    private void OnEnable()
    {
        docked=true;
        if (background != null) background.HubDrift = true;
        SetIdleLamps(true);
    }
    private void OnDisable()
    {
        if (background != null) background.HubDrift = false;
        SetIdleLamps(false);
    }
    public void BeginDeparture()
    {
        docked=false;
        if (background != null) background.HubDrift = false;
        SetIdleLamps(false);
    }

    private void CreateIdleLamps()
    {
        var shell=carrier!=null?carrier.GetComponent<SpriteRenderer>():null;
        if(shell==null||shell.sprite==null||shell.sprite.name!="HubCarrier-Pixel-v2")return;
        lampPixel=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,1,1),Vector2.one*.5f,1);
        idleLamps=new SpriteRenderer[LampAreas.Length];
        var bounds=shell.sprite.bounds;
        Vector2 unitsPerPixel=new(bounds.size.x/1774,bounds.size.y/887);
        for(int i=0;i<idleLamps.Length;i++)
        {
            var area=LampAreas[i];
            var lamp=new GameObject("Carrier idle lamp").AddComponent<SpriteRenderer>();
            lamp.gameObject.layer=shell.gameObject.layer;
            lamp.transform.SetParent(carrier,false);
            lamp.transform.localPosition=new Vector3(bounds.min.x+area.center.x*unitsPerPixel.x,
                bounds.max.y-area.center.y*unitsPerPixel.y,0);
            lamp.transform.localScale=new Vector3(area.width*unitsPerPixel.x,area.height*unitsPerPixel.y,1);
            lamp.sprite=lampPixel;
            lamp.sharedMaterial=shell.sharedMaterial;
            lamp.sortingLayerID=shell.sortingLayerID;
            lamp.sortingOrder=shell.sortingOrder+1;
            idleLamps[i]=lamp;
        }
        PaintIdleLamps();
    }

    private void Update()
    {
        if(!docked||idleLamps==null||Time.deltaTime<=0)return;
        idlePhase=Mathf.Repeat(idlePhase+Time.deltaTime*1.55f,2*Mathf.PI);
        PaintIdleLamps();
    }

    private void PaintIdleLamps()
    {
        for(int i=0;i<idleLamps.Length;i++)
        {
            Color light=i<2?AmberLight:CyanLight;
            float wave=(1-Mathf.Cos(idlePhase+i*.9f))*.5f;
            light.a=.05f+.48f*wave;
            idleLamps[i].color=light;
        }
    }

    private void SetIdleLamps(bool enabled)
    {
        if(idleLamps==null)return;
        foreach(var lamp in idleLamps)
            if(lamp!=null)lamp.enabled=enabled;
    }

    private void OnDestroy() { if(lampPixel!=null)Destroy(lampPixel); }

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
