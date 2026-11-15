using System.Collections.Generic;
using UnityEngine;

public enum RockMineKind { None, Area, PursuerSpeed, Fire, Beacon }

/// <summary>Bounded, deterministic mines on visible rocks; cleared mines never damage the underlying rock.</summary>
[DisallowMultipleComponent]
public sealed class RockMines : MonoBehaviour
{
    [SerializeField, Min(0)] private float unlockDepth=2500;
    [SerializeField, Range(0,100)] private int chancePercent=7;
    [SerializeField] private Sprite[] mineSprites;
    [SerializeField] private Sprite[] fireFrames;
    [SerializeField] private Sprite beaconSprite, signalSprite;
    private RockGridSpawner grid;
    private PlayerSystem player;
    private Camera view;
    private readonly HashSet<Vector2Int> cleared=new HashSet<Vector2Int>();
    private readonly Queue<Vector2Int> order=new Queue<Vector2Int>();
    private readonly SpriteRenderer[] markers=new SpriteRenderer[128];
    private readonly SpriteRenderer[] beaconCells=new SpriteRenderer[40];
    private readonly HashSet<Vector2Int> highlightedCells=new HashSet<Vector2Int>();
    private Sprite beaconCellSprite;
    private Texture2D beaconCellTexture;
    private float refresh;
    private PlayerMovement movement;
    private PlayerPursuitStatus statuses;
    private ChazerController pursuer;
    private struct BeaconBlast { public Vector2Int Cell; public float Remaining; }
    private struct BeaconSignal { public Vector3 Origin; public float Elapsed,Duration; public bool Active; }
    private readonly BeaconBlast[] beaconBlasts=new BeaconBlast[8];
    private readonly BeaconSignal[] beaconSignals=new BeaconSignal[8];
    private readonly SpriteRenderer[] signalDots=new SpriteRenderer[24];
    private int nextBlast,nextSignal;
    private const float BeaconFlashSeconds=.55f;
    private static readonly Vector2Int[] BeaconCross={Vector2Int.zero,Vector2Int.up,Vector2Int.down,Vector2Int.left,Vector2Int.right};
    private struct FireCell { public Vector2Int Cell; public float Remaining; public SpriteRenderer Visual; }
    private readonly FireCell[] fire=new FireCell[32];
    private int nextFire;
    void Awake()
    {
        grid=FindFirstObjectByType<RockGridSpawner>();player=FindFirstObjectByType<PlayerSystem>();view=Camera.main;
        pursuer=FindFirstObjectByType<ChazerController>();
        if(player!=null){movement=player.GetComponent<PlayerMovement>();statuses=player.GetComponent<PlayerPursuitStatus>();}
        for(int i=0;i<markers.Length;i++)
        {
            var obj=new GameObject("Mine marker");obj.transform.SetParent(transform,false);
            var renderer=obj.AddComponent<SpriteRenderer>();renderer.sprite=mineSprites!=null&&mineSprites.Length>0?mineSprites[0]:null;renderer.sortingOrder=80;renderer.enabled=false;markers[i]=renderer;
        }
        const int side=16;
        beaconCellTexture=new Texture2D(side,side,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        var pixels=new Color32[side*side];
        for(int y=0;y<side;y++)for(int x=0;x<side;x++)
        {bool edge=x==0||y==0||x==side-1||y==side-1;pixels[y*side+x]=new Color32(255,255,255,(byte)(edge?190:42));}
        beaconCellTexture.SetPixels32(pixels);beaconCellTexture.Apply(false,true);
        beaconCellSprite=Sprite.Create(beaconCellTexture,new Rect(0,0,side,side),new Vector2(.5f,.5f),side);
        for(int i=0;i<beaconCells.Length;i++)
        {var obj=new GameObject("Beacon mine impact cell");obj.transform.SetParent(transform,false);var r=obj.AddComponent<SpriteRenderer>();r.sprite=beaconCellSprite;r.sortingOrder=81;r.color=new Color(.72f,.20f,1f,.8f);r.enabled=false;beaconCells[i]=r;}
        for(int i=0;i<signalDots.Length;i++)
        {var obj=new GameObject("Beacon signal packet");obj.transform.SetParent(transform,false);var r=obj.AddComponent<SpriteRenderer>();r.sprite=signalSprite;r.sortingOrder=90;r.enabled=false;signalDots[i]=r;}
        for(int i=0;i<fire.Length;i++)
        {var obj=new GameObject("Burning mine cell");obj.transform.SetParent(transform,false);var r=obj.AddComponent<SpriteRenderer>();r.sprite=fireFrames!=null&&fireFrames.Length>0?fireFrames[0]:null;r.sortingOrder=79;r.color=Color.white;r.enabled=false;fire[i].Visual=r;}
    }
    void OnEnable(){if(player!=null)player.RunPhaseChanged+=PhaseChanged;if(movement!=null)movement.StepCompleted+=OnStep;}
    void OnDisable(){if(player!=null)player.RunPhaseChanged-=PhaseChanged;if(movement!=null)movement.StepCompleted-=OnStep;Hide();ClearBeaconEffects();}
    void OnDestroy(){if(beaconCellSprite!=null)Destroy(beaconCellSprite);if(beaconCellTexture!=null)Destroy(beaconCellTexture);}
    void PhaseChanged(RunPhase phase){if(phase==RunPhase.WaitingForStart){cleared.Clear();order.Clear();}if(phase!=RunPhase.Playing){Hide();ClearFire();ClearBeaconEffects();}}
    bool Eligible(Vector2Int cell)
    {
        unchecked {uint h=(uint)cell.x*0x8da6b343u^(uint)cell.y*0xd8163841u^0xcb1ab31fu;h^=h>>16;h*=0x7feb352du;h^=h>>15;return h%100u<chancePercent;}
    }
    public bool HasMine(Vector3 position)
    {
        if(grid==null||player==null||!player.IsPlaying||player.IsDead||player.MaximumDepth<unlockDepth)return false;
        if(grid.GetTerrainPhaseAt(position)==RockGridSpawner.TerrainPhase.FreeRun)return false;
        Vector2Int c=grid.CellAt(position);
        return !cleared.Contains(c)&&Eligible(c)&&grid.IsVisibleRock(c)&&grid.GetRockHealthAt(position)>0;
    }
    public RockMineKind KindAt(Vector3 position)
    {
        if(!HasMine(position))return RockMineKind.None;
        Vector2Int c=grid.CellAt(position);
        unchecked {uint h=(uint)c.x*0x9e3779b9u^(uint)c.y*0x85ebca6bu;h^=h>>16;
            int count=player.MaximumDepth>=13000?4:player.MaximumDepth>=8000?3:player.MaximumDepth>=5000?2:1;
            int kind=(int)(h%(uint)count);return kind==0?RockMineKind.Beacon:(RockMineKind)kind;}
    }
    public bool Detonate(Vector3 position)
    {
        if(!HasMine(position))return false;
        Vector2Int c=grid.CellAt(position);
        if(cleared.Add(c))order.Enqueue(c);
        while(order.Count>1024)cleared.Remove(order.Dequeue());
        refresh=0;return true;
    }
    public RockMineKind DetonateKind(Vector3 position)
    {
        var kind=KindAt(position);if(kind==RockMineKind.None||!Detonate(position))return RockMineKind.None;
        if(kind==RockMineKind.Fire)Ignite(position);
        if(kind==RockMineKind.Beacon)ShowBeaconBlast(position);
        return kind;
    }
    private void ShowBeaconBlast(Vector3 position)
    {
        int i=nextBlast++%beaconBlasts.Length;
        beaconBlasts[i]=new BeaconBlast{Cell=grid.CellAt(position),Remaining=BeaconFlashSeconds};
        RenderBeaconFlashes();
    }
    /// <summary>Called only when the detonated beacon actually applies its mark to the player.</summary>
    public void NotifyBeaconHit(Vector3 position)
    {
        if(pursuer==null||signalSprite==null)return;
        int i=nextSignal++%beaconSignals.Length;
        beaconSignals[i]=new BeaconSignal{Origin=position,Duration=Mathf.Clamp(Vector2.Distance(position,pursuer.transform.position)/35f,.25f,.9f),Active=true};
        RenderBeaconSignal(i);
    }
    private void AdvanceBeaconEffects(float dt)
    {
        for(int i=0;i<beaconBlasts.Length;i++)beaconBlasts[i].Remaining=Mathf.Max(0,beaconBlasts[i].Remaining-dt);
        RenderBeaconFlashes();
        for(int i=0;i<beaconSignals.Length;i++)
        {
            if(beaconSignals[i].Active)
            {
                beaconSignals[i].Elapsed+=dt;
                if(beaconSignals[i].Elapsed>=beaconSignals[i].Duration+.1f)beaconSignals[i].Active=false;
            }
            RenderBeaconSignal(i);
        }
    }
    private void RenderBeaconFlashes()
    {
        if(grid==null)return;
        int count=0;highlightedCells.Clear();
        for(int i=0;i<beaconBlasts.Length;i++)if(beaconBlasts[i].Remaining>0)
            foreach(var offset in BeaconCross)
            {
                int before=count;HighlightBeaconCell(beaconBlasts[i].Cell+offset,grid.CellSize,ref count);
                if(count>before)beaconCells[before].color=new Color(.72f,.20f,1f,.85f*beaconBlasts[i].Remaining/BeaconFlashSeconds);
            }
        for(int i=count;i<beaconCells.Length;i++)beaconCells[i].enabled=false;
    }
    private void RenderBeaconSignal(int index)
    {
        var signal=beaconSignals[index];
        Vector3 destination=pursuer!=null?pursuer.transform.position:signal.Origin;
        var direction=destination-signal.Origin;direction.z=0;
        for(int tail=0;tail<3;tail++)
        {
            var dot=signalDots[index*3+tail];
            float t=(signal.Elapsed-tail*.035f)/Mathf.Max(.01f,signal.Duration);
            dot.enabled=signal.Active&&pursuer!=null&&t>=0&&t<1;
            if(!dot.enabled)continue;
            dot.transform.position=Vector3.Lerp(signal.Origin,destination,t)+new Vector3(0,0,-.8f);
            dot.transform.rotation=Quaternion.FromToRotation(Vector3.right,direction.sqrMagnitude>.001f?direction:Vector3.up);
            dot.transform.localScale=Vector3.one*(tail==0?.38f:tail==1?.25f:.15f);
            dot.color=tail==0?new Color(.9f,.65f,1f,1f):new Color(.65f,.2f,1f,1-tail*.23f);
        }
    }
    private void ClearBeaconEffects()
    {
        for(int i=0;i<beaconBlasts.Length;i++)beaconBlasts[i].Remaining=0;
        for(int i=0;i<beaconSignals.Length;i++)beaconSignals[i].Active=false;
        foreach(var r in beaconCells)if(r!=null)r.enabled=false;
        foreach(var r in signalDots)if(r!=null)r.enabled=false;
    }
    void Ignite(Vector3 position)
    {
        int i=nextFire++%fire.Length;var cell=grid.CellAt(position);var r=fire[i].Visual;
        fire[i].Cell=cell;fire[i].Remaining=10f;r.transform.position=grid.WorldAt(cell)+new Vector3(0,0,-.6f);
        r.transform.localScale=Vector3.one*grid.CellSize.x*.65f;r.enabled=true;
        if(movement!=null&&grid.CellAt(movement.transform.position)==cell)statuses?.ApplyFireExposure();
    }
    void OnStep(Vector3 from,Vector3 to,bool drilled)
    {
        if(grid==null)return;var cell=grid.CellAt(to);
        for(int i=0;i<fire.Length;i++)if(fire[i].Remaining>0&&fire[i].Cell==cell){statuses?.ApplyFireExposure();break;}
    }
    void ClearFire(){for(int i=0;i<fire.Length;i++){fire[i].Remaining=0;if(fire[i].Visual!=null)fire[i].Visual.enabled=false;}}
    void Update()
    {
        if(player!=null&&player.IsPlaying&&!player.IsDead)AdvanceBeaconEffects(Time.deltaTime);
        else ClearBeaconEffects();
        if(player!=null&&player.IsPlaying&&!player.IsDead)for(int i=0;i<fire.Length;i++)if(fire[i].Remaining>0)
        {fire[i].Remaining=Mathf.Max(0,fire[i].Remaining-Time.deltaTime);if(fire[i].Remaining==0)fire[i].Visual.enabled=false;else if(fireFrames!=null&&fireFrames.Length>0)fire[i].Visual.sprite=fireFrames[Mathf.FloorToInt(Time.time*7)%fireFrames.Length];}
        if(grid==null||view==null||player==null||!player.IsPlaying||player.IsDead||player.MaximumDepth<unlockDepth){Hide();return;}
        refresh-=Time.unscaledDeltaTime;if(refresh>0)return;refresh=.15f;
        Vector2 size=grid.CellSize;Vector2Int center=grid.CellAt(view.transform.position);
        int rx=Mathf.Min(30,Mathf.CeilToInt(view.orthographicSize*view.aspect/size.x)+1);
        int ry=Mathf.Min(30,Mathf.CeilToInt(view.orthographicSize/size.y)+1);int n=0;
        for(int y=-ry;y<=ry;y++)for(int x=-rx;x<=rx;x++)
        {
            if(n>=markers.Length)break;
            Vector2Int cell=center+new Vector2Int(x,y);
            if(!Eligible(cell)||cleared.Contains(cell)||!grid.IsVisibleRock(cell))continue;
            var kind=KindAt(grid.WorldAt(cell));if(kind==RockMineKind.None)continue;
            var marker=markers[n++];marker.transform.position=grid.WorldAt(cell)+new Vector3(0,0,-.5f);
            int kindIndex=kind==RockMineKind.Beacon?0:(int)kind-1;
            marker.sprite=kind==RockMineKind.Beacon&&beaconSprite!=null?beaconSprite:mineSprites!=null&&kindIndex>=0&&kindIndex<mineSprites.Length?mineSprites[kindIndex]:null;
            marker.color=Color.white;
            marker.transform.localScale=Vector3.one*size.x*.55f;marker.enabled=true;
        }
        for(int i=n;i<markers.Length;i++)markers[i].enabled=false;
    }
    private void HighlightBeaconCell(Vector2Int cell,Vector2 size,ref int count)
    {
        if(count>=beaconCells.Length||!highlightedCells.Add(cell))return;
        var r=beaconCells[count++];r.transform.position=grid.WorldAt(cell)+new Vector3(0,0,-.1f);
        r.transform.localScale=new Vector3(size.x*.98f,size.y*.98f,1);r.enabled=true;
    }
    void Hide(){for(int i=0;i<markers.Length;i++)if(markers[i]!=null)markers[i].enabled=false;for(int i=0;i<beaconCells.Length;i++)if(beaconCells[i]!=null)beaconCells[i].enabled=false;}
}
