using UnityEngine;
using UnityEngine.Serialization;

/// <summary>Screen-space dead zone, bounded damping and pixel-aligned presentation.</summary>
[RequireComponent(typeof(Camera))]
public sealed class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector2 offset;
    [SerializeField, Min(0f)] private float smoothTime = .14f;
    [SerializeField, Min(.1f)] private float maxFollowSpeed = 30f;
    [SerializeField] private bool followDownOnly = true;
    [SerializeField, Tooltip("Full width/height of the stationary area as a fraction of the view.")]
    private Vector2 deadZoneSize = new(.42f, .55f);
    [SerializeField, Tooltip("Outer limits around the offset target. Dash safety overrides damping here.")]
    private Vector2 hardLimitSize = new(.70f, .83f);
    [SerializeField] private bool snapToScreenPixels = true;
    [FormerlySerializedAs("reactiveZoomOut")]
    [SerializeField, Range(0f,.2f), Tooltip("Temporary zoom in during reactive launch.")]
    private float reactiveZoomIn = .1f;
    private Vector3 velocity, logicalPosition, renderedPosition;
    private float previousTargetY;
    private bool shiftingDown;
    private float downDestination;
    private float shakeTime, shakeDuration, shakeStrength;
    private Vector3 unshakenPosition;
    public void Shake(float strength, float duration)
    {
        if(strength<=0 || duration<=0)return;
        shakeStrength=Mathf.Min(.45f,Mathf.Max(shakeStrength,strength));
        shakeDuration=Mathf.Max(shakeDuration,duration);shakeTime=Mathf.Max(shakeTime,duration);
    }
    private PlayerMovement targetMovement;
    private PlayerSystem targetSystem;
    private Camera view;
    private HubController hub;
    private float baseOrthoSize, reactiveZoom;
    private bool ownsReactiveZoom;
    private void Awake()
    {
        view=GetComponent<Camera>();
        if(target==null){var player=GameObject.Find("Player");if(player!=null)target=player.transform;}
        if(target!=null)
        {
            previousTargetY=target.position.y;
            targetMovement=target.GetComponent<PlayerMovement>();targetSystem=target.GetComponent<PlayerSystem>();
            hub=target.GetComponent<HubController>();
        }
    }
    private void OnEnable()
    {
        view=GetComponent<Camera>();velocity=Vector3.zero;
        logicalPosition=renderedPosition=unshakenPosition=transform.position;shakeTime=shakeDuration=shakeStrength=0;
        shiftingDown=false;
        if(target!=null)previousTargetY=target.position.y;
    }
    private void LateUpdate()=>Follow(Time.deltaTime);
    private void OnDisable()
    {
        if(ownsReactiveZoom&&view!=null&&view.orthographic)view.orthographicSize=baseOrthoSize;
        ownsReactiveZoom=false;reactiveZoom=0;
    }
    private void Follow(float deltaTime)
    {
        if(target==null||deltaTime<=0)return;
        if(view.orthographic)
        {
            bool boosting=hub!=null&&hub.IsReactiveBoosting;
            if(boosting&&!ownsReactiveZoom){baseOrthoSize=view.orthographicSize;ownsReactiveZoom=true;}
            if(ownsReactiveZoom)
            {
                reactiveZoom=Mathf.MoveTowards(reactiveZoom,boosting?1:0,deltaTime/(boosting?.6f:.8f));
                float eased=reactiveZoom*reactiveZoom*(3-2*reactiveZoom);
                view.orthographicSize=baseOrthoSize*(1-reactiveZoomIn*eased);
                if(!boosting&&reactiveZoom<=0){view.orthographicSize=baseOrthoSize;ownsReactiveZoom=false;}
            }
        }
        if(targetSystem!=null&&!targetSystem.IsPlaying&&!targetSystem.IsHubLaunching)return;
        if(transform.position!=renderedPosition){logicalPosition=unshakenPosition=transform.position;velocity=Vector3.zero;shiftingDown=false;}
        Vector3 p=targetMovement!=null?targetMovement.ProgressPosition:target.position;
        Vector3 focus=new(p.x+offset.x,p.y+offset.y,logicalPosition.z);
        float halfHeight=view.orthographic?view.orthographicSize:Vector3.Distance(transform.position,p)*Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad);
        Vector2 halfView=new(halfHeight*view.aspect,halfHeight);
        // During the close-up, ease the focus toward the vehicle without moving
        // the camera backwards or changing its usual dead zone after the launch.
        float focusScale=Mathf.Lerp(1f,.55f,reactiveZoom*reactiveZoom*(3-2*reactiveZoom));
        Vector2 dead=Vector2.Scale(halfView,deadZoneSize)*focusScale,hard=Vector2.Scale(halfView,hardLimitSize);
        float pixel=snapToScreenPixels?halfHeight*2/Mathf.Max(1,view.pixelHeight):0;
        bool holdY=followDownOnly&&((targetMovement!=null&&targetMovement.IsMovingUp)||p.y>previousTargetY);
        previousTargetY=p.y;
        logicalPosition.x=AdvanceAxis(logicalPosition.x,focus.x,dead.x,hard.x,ref velocity.x,deltaTime,pixel);
        float oldY=logicalPosition.y;
        if(holdY){velocity.y=0;shiftingDown=false;}
        else
        {
            if(followDownOnly&&(hub==null||!hub.IsLaunching))
                logicalPosition.y=AdvanceDown(oldY,focus.y,dead.y,hard.y,halfHeight,deltaTime,pixel);
            else
            {
                shiftingDown=false;
                logicalPosition.y=AdvanceAxis(oldY,focus.y,dead.y,hard.y,ref velocity.y,deltaTime,pixel);
            }
            if(followDownOnly){logicalPosition.y=Mathf.Min(oldY,logicalPosition.y);velocity.y=Mathf.Min(0,velocity.y);}
        }
        Vector3 next=logicalPosition;
        if(pixel>0){next.x=Mathf.Round(next.x/pixel)*pixel;next.y=Mathf.Round(next.y/pixel)*pixel;}
        if(holdY)next.y=unshakenPosition.y;
        if(followDownOnly)next.y=Mathf.Min(unshakenPosition.y,next.y);
        unshakenPosition=next;
        if(shakeTime>0)
        {
            shakeTime=Mathf.Max(0,shakeTime-Time.unscaledDeltaTime);
            float power=shakeStrength*(shakeTime/Mathf.Max(.001f,shakeDuration));
            float t=Time.unscaledTime;
            next+=new Vector3(Mathf.Sin(t*13f),Mathf.Sin(t*17f+1.4f),0)*power;
            if(shakeTime<=0)shakeDuration=shakeStrength=0;
        }
        renderedPosition=next;transform.position=next;
    }
    private float AdvanceDown(float current,float focus,float dead,float hard,float halfHeight,float dt,float pixel)
    {
        if(!shiftingDown)
        {
            if(current-focus<=dead){velocity.y=0;return current;}
            downDestination=focus+dead*.10f;
            shiftingDown=true;
        }
        float next=smoothTime<=0?downDestination:Mathf.SmoothDamp(current,downDestination,ref velocity.y,
            Mathf.Min(smoothTime,.055f),Mathf.Max(maxFollowSpeed,halfHeight*5f),dt);
        next=Mathf.Min(next,focus+hard);
        if(next-downDestination<=Mathf.Max(.075f,pixel)){shiftingDown=false;velocity.y=0;}
        return next;
    }
    private float AdvanceAxis(float current,float focus,float dead,float hard,ref float speed,float dt,float pixel)
    {
        float error=focus-current;
        if(Mathf.Abs(error)<=dead){speed=0;return current;}
        float edge=focus-Mathf.Sign(error)*dead;
        bool boosting=hub!=null&&hub.IsReactiveBoosting;
        float response=boosting?Mathf.Min(smoothTime,.08f):smoothTime;
        float followSpeed=boosting?Mathf.Max(maxFollowSpeed,300f):maxFollowSpeed;
        float next=response<=0?edge:Mathf.SmoothDamp(current,edge,ref speed,response,followSpeed,dt);
        if(Mathf.Abs(next-edge)<=Mathf.Max(.001f,pixel*.5f)){next=edge;speed=0;}
        float bounded=Mathf.Clamp(next,focus-hard,focus+hard);
        if(bounded!=next)speed=0;
        return bounded;
    }
    private void OnValidate()
    {
        smoothTime=Mathf.Max(0,smoothTime);maxFollowSpeed=Mathf.Max(.1f,maxFollowSpeed);
        deadZoneSize=new Vector2(Mathf.Clamp(deadZoneSize.x,0,.65f),Mathf.Clamp(deadZoneSize.y,0,.65f));
        hardLimitSize=new Vector2(Mathf.Clamp(hardLimitSize.x,deadZoneSize.x+.05f,.95f),Mathf.Clamp(hardLimitSize.y,deadZoneSize.y+.05f,.9f));
    }
}
