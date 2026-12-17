using UnityEngine;
using UnityEngine.Serialization;

/// <summary>Screen-space dead zone, bounded damping and pixel-aligned presentation.</summary>
[RequireComponent(typeof(Camera)), DefaultExecutionOrder(90)]
public sealed class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector2 offset;
    [SerializeField, Min(0f)] private float smoothTime = .14f;
    [SerializeField, Min(.1f)] private float maxFollowSpeed = 30f;
    [SerializeField] private bool followDownOnly = true;
    [SerializeField, Tooltip("Full width/height of the stationary area as a fraction of the view.")]
    private Vector2 deadZoneSize = new(.30f, .12f);
    [SerializeField, Tooltip("Outer limits around the offset target. Dash safety overrides damping here.")]
    private Vector2 hardLimitSize = new(.70f, .42f);
    [SerializeField] private bool snapToScreenPixels = true;
    [FormerlySerializedAs("reactiveZoomOut")]
    [SerializeField, Range(0f,.2f), Tooltip("Temporary zoom in during reactive launch.")]
    private float reactiveZoomIn = .035f;
    private Vector3 velocity, logicalPosition, renderedPosition;
    private float previousTargetX, previousTargetY;
    private float horizontalTravel, horizontalLead;
    private int horizontalDirection;
    private float shakeTime, shakeDuration, shakeStrength;
    private Vector3 unshakenPosition;
    public void Shake(float strength, float duration)
    {
        if(strength<=0 || duration<=0)return;
        shakeStrength=Mathf.Min(.24f,Mathf.Max(shakeStrength,strength));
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
            targetMovement=target.GetComponent<PlayerMovement>();targetSystem=target.GetComponent<PlayerSystem>();
            hub=target.GetComponent<HubController>();
        }
    }
    private void OnEnable()
    {
        view=GetComponent<Camera>();velocity=Vector3.zero;
        logicalPosition=renderedPosition=unshakenPosition=transform.position;shakeTime=shakeDuration=shakeStrength=0;
        if (target != null)
        {
            previousTargetX = target.position.x;
            previousTargetY = target.position.y;
        }
        horizontalTravel = horizontalLead = 0f;
        horizontalDirection = 0;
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
        bool boosting = hub != null && hub.IsReactiveBoosting;
        if(view.orthographic)
        {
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
        Vector3 p=targetMovement!=null?targetMovement.ProgressPosition:target.position;
        if (transform.position != renderedPosition)
        {
            logicalPosition = unshakenPosition = transform.position;
            velocity = Vector3.zero;
            previousTargetX = p.x;
            horizontalTravel = horizontalLead = 0f;
            horizontalDirection = 0;
        }
        float halfHeight=view.orthographic?view.orthographicSize:Vector3.Distance(transform.position,p)*Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad);
        Vector2 halfView=new(halfHeight*view.aspect,halfHeight);
        Vector2 dead = Vector2.Scale(halfView, deadZoneSize);
        Vector2 hard = Vector2.Scale(halfView, hardLimitSize);
        if (targetMovement != null)
            dead.x = Mathf.Min(dead.x, targetMovement.CellSize.x * 1.15f);
        float focusX = p.x + offset.x + UpdateHorizontalLead(p.x, halfView.x, deltaTime);
        float focusY = p.y + offset.y;
        float response = boosting ? Mathf.Min(smoothTime, .08f) : smoothTime;
        float catchUpSpeed = boosting ? Mathf.Max(maxFollowSpeed, 300f) : maxFollowSpeed;
        float pixel=snapToScreenPixels?halfHeight*2/Mathf.Max(1,view.pixelHeight):0;
        bool holdY=followDownOnly&&((targetMovement!=null&&targetMovement.IsMovingUp)||p.y>previousTargetY);
        previousTargetY=p.y;
        logicalPosition.x = AdvanceAxis(logicalPosition.x, focusX, dead.x, hard.x,
            ref velocity.x, deltaTime, pixel, response, catchUpSpeed);
        float oldY=logicalPosition.y;
        if (holdY || (followDownOnly && focusY >= oldY))
            velocity.y = 0f;
        else
        {
            logicalPosition.y = AdvanceAxis(oldY, focusY, dead.y, hard.y,
                ref velocity.y, deltaTime, pixel, response, catchUpSpeed);
            if(followDownOnly){logicalPosition.y=Mathf.Min(oldY,logicalPosition.y);velocity.y=Mathf.Min(0,velocity.y);}
        }
        Vector3 next=SnapToPixels(logicalPosition, pixel);
        if(holdY)next.y=unshakenPosition.y;
        if(followDownOnly)next.y=Mathf.Min(unshakenPosition.y,next.y);
        unshakenPosition=next;
        if(shakeTime>0)
        {
            shakeTime=Mathf.Max(0,shakeTime-Time.unscaledDeltaTime);
            float power=shakeStrength*(shakeTime/Mathf.Max(.001f,shakeDuration));
            float t=Time.unscaledTime;
            if (power > 0f)
                next = SnapToPixels(next + new Vector3(Mathf.Sin(t*13f),Mathf.Sin(t*17f+1.4f),0)*power, pixel);
            if(shakeTime<=0)shakeDuration=shakeStrength=0;
        }
        renderedPosition = next;
        transform.position = renderedPosition;
    }

    private float UpdateHorizontalLead(float targetX, float halfWidth, float deltaTime)
    {
        float distance = targetX - previousTargetX;
        previousTargetX = targetX;
        if (targetMovement == null) return 0f;

        int direction = targetMovement.PredictionDirection.x;
        if (horizontalDirection != direction)
        {
            horizontalDirection = direction;
            horizontalTravel = 0f;
        }
        float cell = targetMovement.CellSize.x;
        horizontalTravel = Mathf.Min(2f * cell, horizontalTravel + Mathf.Max(0f, distance * direction));
        float leadLimit = Mathf.Min(halfWidth * .14f, cell * .45f);
        // A single sideways correction fits inside the dead zone. Look ahead on a run of steps.
        float desired = direction * leadLimit * Mathf.InverseLerp(cell, 2f * cell, horizontalTravel);
        horizontalLead = Mathf.MoveTowards(horizontalLead, desired, leadLimit * 6f * deltaTime);
        return horizontalLead;
    }

    private static float AdvanceAxis(float current, float focus, float dead, float hard, ref float speed,
        float dt, float pixel, float response, float followSpeed)
    {
        float error=focus-current;
        if(Mathf.Abs(error)<=dead){speed=0;return current;}
        float edge=focus-Mathf.Sign(error)*dead;
        if (speed * error < 0f) speed = 0f;
        float clearance = hard - dead;
        float urgency = Mathf.InverseLerp(clearance * .45f, clearance, Mathf.Abs(error) - dead);
        response *= Mathf.Lerp(1f, .45f, urgency * urgency);
        float next=response<=0?edge:Mathf.SmoothDamp(current,edge,ref speed,response,followSpeed,dt);
        if(Mathf.Abs(next-edge)<=Mathf.Max(.001f,pixel*.5f)){next=edge;speed=0;}
        float bounded=Mathf.Clamp(next,focus-hard,focus+hard);
        if(bounded!=next)speed=0;
        return bounded;
    }

    private static Vector3 SnapToPixels(Vector3 position, float pixel)
    {
        if (pixel <= 0f) return position;
        position.x = Mathf.Round(position.x / pixel) * pixel;
        position.y = Mathf.Round(position.y / pixel) * pixel;
        return position;
    }
    private void OnValidate()
    {
        smoothTime=Mathf.Max(0,smoothTime);maxFollowSpeed=Mathf.Max(.1f,maxFollowSpeed);
        deadZoneSize=new Vector2(Mathf.Clamp(deadZoneSize.x,0,.65f),Mathf.Clamp(deadZoneSize.y,0,.65f));
        hardLimitSize=new Vector2(Mathf.Clamp(hardLimitSize.x,deadZoneSize.x+.05f,.95f),Mathf.Clamp(hardLimitSize.y,deadZoneSize.y+.05f,.9f));
    }
}
