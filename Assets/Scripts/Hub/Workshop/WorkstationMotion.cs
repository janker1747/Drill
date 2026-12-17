using System;
using UnityEngine;

// Decorative movement only: never moves controls, text or a physics body.
public sealed class WorkstationMotion : MonoBehaviour
{
    [Serializable] public sealed class Part
    {
        public RectTransform target;
        public RectTransform companion;
        [Min(0)] public float height=2;
        public float tilt=1,delay;
        [NonSerialized] public Vector2 origin;
        [NonSerialized] public Quaternion rotation;
        [NonSerialized] public Vector2 companionOrigin;
        [NonSerialized] public Quaternion companionRotation;
        [NonSerialized] public Vector3 companionOffset;
        [NonSerialized] public RectTransform companionParent;
        [NonSerialized] public Vector2 companionAnchorDelta;
    }
    [SerializeField] private Part[] parts;
    [SerializeField] private CanvasGroup visibility;
    [SerializeField,Min(.1f)] private float minimumInterval=2.4f,maximumInterval=4.6f;
    [SerializeField,Min(.1f)] private float duration=.65f;
    private System.Random random;
    private float elapsed,nextBump,bumpStart=-100;
    private bool visible;
    private bool captured;
    public int PartCount=>parts?.Length??0;
    private void OnEnable()
    {
        random=new System.Random(unchecked(GetInstanceID()*397));elapsed=0;bumpStart=-100;captured=true;
        if(parts!=null)foreach(var p in parts)if(p.target!=null)
        {
            p.origin=p.target.anchoredPosition;p.rotation=p.target.localRotation;
            if(p.companion!=null)
            {
                p.companionOrigin=p.companion.anchoredPosition;p.companionRotation=p.companion.localRotation;
                p.companionOffset=p.companion.localPosition-p.target.localPosition;
                p.companionParent=p.target.parent==p.companion.parent?p.target.parent as RectTransform:null;
                p.companionAnchorDelta=AnchorReference(p.companion)-AnchorReference(p.target);
            }
        }
        Schedule();
    }
    private void Schedule()=>nextBump=elapsed+Mathf.Lerp(minimumInterval,Mathf.Max(minimumInterval,maximumInterval),(float)random.NextDouble());
    private static Vector2 AnchorReference(RectTransform r)=>r.anchorMin+Vector2.Scale(r.anchorMax-r.anchorMin,r.pivot);
    private void Update()
    {
        bool show=visibility==null||visibility.alpha>.001f;
        if(!show){if(visible)ResetPose();visible=false;return;}
        visible=true;Advance(Time.unscaledDeltaTime);
    }
    public void Advance(float dt)
    {
        if(dt<=0||parts==null)return;elapsed+=dt;
        if(elapsed>=nextBump){bumpStart=elapsed;Schedule();}
        foreach(var p in parts)
        {
            if(p.target==null)continue;
            float t=(elapsed-bumpStart-p.delay)/duration;
            float lift=t>0&&t<1?Mathf.Sin(t*Mathf.PI):0;lift*=lift;
            Vector2 offset=Vector2.up*(lift*p.height);
            var tilt=Quaternion.Euler(0,0,lift*Mathf.Sin(t*Mathf.PI*2)*p.tilt);
            p.target.anchoredPosition=p.origin+offset;
            p.target.localRotation=p.rotation*tilt;
            if(p.companion!=null)
            {
                // Both pieces rotate around the character's pivot, preserving
                // the authored contact with the seat and backrest.
                Vector3 relative=p.companionOffset;
                if(p.companionParent!=null)
                {
                    // Re-evaluate the anchor distance after an adaptive layout
                    // resize; cached pixel distances would drift on rotation.
                    Vector2 current=Vector2.Scale(p.companionParent.rect.size,p.companionAnchorDelta)+p.companionOrigin-p.origin;
                    relative.x=current.x;relative.y=current.y;
                }
                p.companion.anchoredPosition=p.companionOrigin+offset+(Vector2)(tilt*relative-relative);
                p.companion.localRotation=p.companionRotation*tilt;
            }
        }
    }
    private void ResetPose()
    {
        if(captured&&parts!=null)foreach(var p in parts)if(p.target!=null)
        {
            p.target.anchoredPosition=p.origin;p.target.localRotation=p.rotation;
            if(p.companion!=null){p.companion.anchoredPosition=p.companionOrigin;p.companion.localRotation=p.companionRotation;}
        }
    }
    private void OnDisable()=>ResetPose();
}
