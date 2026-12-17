using System;
using UnityEngine;

/// <summary>Presentation only: authored mounting points, moving joints, light and exhaust.</summary>
public sealed class PassiveItemVisual : MonoBehaviour
{
    [SerializeField] private int itemNumber;
    public int ItemNumber=>itemNumber;
    internal Transform EffectOrigin
    {
        get
        {
            if(exhaust!=null)return exhaust.transform;
            if(beam!=null)return beam.transform;
            if(indicators!=null&&indicators.Length>0&&indicators[0]!=null)return indicators[0].transform;
            if(joints!=null&&joints.Length>0&&joints[0].target!=null)return joints[0].target;
            return transform;
        }
    }
    private RunItemController items;
    private float pulseUntil,nextScan;
    private Vector3? scanTarget;
    public void Bind(RunItemController controller){items=controller;}
    internal void SetStatOnly(bool statOnly)
    {
        enabled=!statOnly;
        if(beam!=null)beam.enabled=!statOnly;
        if(exhaust!=null)exhaust.enabled=!statOnly;
    }
    public void Pulse(){pulseUntil=Time.time+.4f;}
    [Serializable] public sealed class Joint
    {
        public Transform target;
        public Vector3 travel;
        public float swingDegrees,speed=3,phase;
        public bool continuousRotation;
        [NonSerialized] public Vector3 origin;
        [NonSerialized] public Quaternion rotation;
        [NonSerialized] public float turn;
    }
    [SerializeField] private Joint[] joints;
    [SerializeField] private SpriteRenderer[] indicators;
    [SerializeField] private Color idleTint=Color.white,activeTint=Color.white;
    [SerializeField] private MeshRenderer beam;
    [SerializeField] private SpriteRenderer exhaust;
    [SerializeField] private Sprite[] exhaustFrames;
    private PlayerMovement movement;
    private MaterialPropertyBlock beamProperties;
    private bool initialized;
    private float previousSeconds;
    private static readonly int ColorId=Shader.PropertyToID("_Color");

    private void Awake()=>Initialize();
    public void Initialize()
    {
        movement=GetComponentInParent<PlayerMovement>();
        if(joints!=null)foreach(var joint in joints)if(joint.target!=null)
        {joint.origin=joint.target.localPosition;joint.rotation=joint.target.localRotation;}
        if(beam!=null)beamProperties=new MaterialPropertyBlock();
        initialized=true;
        previousSeconds=Time.time;
    }
    private void LateUpdate()
    {
        float activity=movement==null?.6f:movement.IsMoving?1f:0f;
        if(items!=null)
        {
            if(itemNumber==10)activity=items.Player.CurrentMoves<items.Player.MaxMoves?1:0;
            if(itemNumber==17)activity=Time.time<pulseUntil?1:0;
            if(itemNumber==36)activity=items.RockEffects!=null&&(items.RockEffects.SpeedSeconds>0||items.RockEffects.HasShield||items.RockEffects.MoneyComboSeconds>0)?1:0;
            if(itemNumber==16&&Time.time>=nextScan){nextScan=Time.time+.25f;FindScanTarget();}
        }
        Animate(Time.time,activity);
    }
    private void FindScanTarget()
    {
        var previous=scanTarget;
        scanTarget=null;if(items.Grid==null||items.Economy==null)return;
        var center=items.Grid.CellAt(items.Player.transform.position);float best=float.MaxValue;
        for(int x=-3;x<=3;x++)for(int y=-3;y<=3;y++)
        {
            var cell=center+new Vector2Int(x,y);if(!items.Grid.IsVisibleRock(cell))continue;
            var point=items.Grid.WorldAt(cell);var type=items.Economy.Catalog.Find(items.Grid.GetRockTypeIdAt(point));
            if(type==null||type.RequiredInPool||!items.Economy.Progression.IsEnabled(type))continue;
            float distance=(point-transform.position).sqrMagnitude;if(distance<best){best=distance;scanTarget=point;}
        }
        if(scanTarget.HasValue&&scanTarget!=previous&&items.Player.IsPlaying&&!items.Player.IsDead)
            items.ShowItemEffect(itemNumber,scanTarget.Value);
    }
    public void Animate(float seconds,float activity)
    {
        if(!initialized)return;
        activity=Mathf.Clamp01(activity);
        float delta=Mathf.Clamp(seconds-previousSeconds,0,.1f);
        previousSeconds=seconds;
        if(joints!=null)foreach(var joint in joints)if(joint.target!=null)
        {
            float wave=Mathf.Sin(seconds*joint.speed+joint.phase);
            joint.turn+=delta*joint.speed*(.25f+activity*.75f);
            float angle=joint.continuousRotation?Mathf.Floor(joint.turn)*30:wave*joint.swingDegrees*(.2f+.8f*activity);
            if(itemNumber==16&&scanTarget.HasValue)
            {
                var direction=joint.target.parent.InverseTransformVector(scanTarget.Value-joint.target.position);
                float desired=Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg-90;
                angle+=Mathf.Clamp(Mathf.DeltaAngle(joint.rotation.eulerAngles.z,desired),-55,55);
            }
            joint.target.localPosition=joint.origin+joint.travel*wave*activity;
            joint.target.localRotation=joint.rotation*Quaternion.Euler(0,0,angle);
        }
        float pulse=.5f+.5f*Mathf.Sin(seconds*3.2f);
        float strength=Mathf.Lerp(.1f,.35f,pulse)+activity*.5f;
        if(items!=null&&itemNumber==5)strength=(float)items.Player.CurrentMoves/Mathf.Max(1,items.Player.MaxMoves);
        if(items!=null&&itemNumber==28){var slot=items.Inventory.Find(28);strength=slot!=null?(float)slot.Counter/Mathf.Max(1,slot.Settings.every):0;}
        if(seconds<pulseUntil)strength=1;
        if(indicators!=null)foreach(var indicator in indicators)if(indicator!=null)
            indicator.color=Color.Lerp(idleTint,activeTint,strength);
        if(beam!=null)
        {
            beamProperties.SetColor(ColorId,new Color(1,.95f,.78f,seconds<pulseUntil?1:.65f+activity*.25f+pulse*.05f));
            beam.SetPropertyBlock(beamProperties);
        }
        if(exhaust!=null)
        {
            if(exhaustFrames!=null&&exhaustFrames.Length>0)exhaust.sprite=exhaustFrames[Mathf.FloorToInt(seconds*10)%exhaustFrames.Length];
            exhaust.color=new Color(.5f,.9f,1,Mathf.Lerp(.22f,.78f,activity));
        }
    }
    private void OnDisable()=>ResetPose();
    public void ResetPose()
    {
        if(!initialized||joints==null)return;
        foreach(var joint in joints)if(joint.target!=null){joint.target.localPosition=joint.origin;joint.target.localRotation=joint.rotation;}
    }
}
