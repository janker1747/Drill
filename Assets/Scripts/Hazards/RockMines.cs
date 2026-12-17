using System.Collections.Generic;
using UnityEngine;

public enum RockMineKind { None, Area, PursuerSpeed, Fire }

/// <summary>Bounded, deterministic mines on visible rocks; cleared mines never damage the underlying rock.</summary>
[DisallowMultipleComponent]
public sealed class RockMines : MonoBehaviour
{
    [SerializeField, Min(0)] private float unlockDepth=5000;
    [SerializeField, Min(0)] private float fireUnlockDepth=6000;
    [SerializeField, Range(0,100)] private int chancePercent=7;
    [SerializeField] private Sprite[] mineSprites;
    [SerializeField] private Sprite[] fireFrames;
    private RockGridSpawner grid;
    private PlayerSystem player;
    private Camera view;
    private readonly HashSet<Vector2Int> cleared=new HashSet<Vector2Int>();
    private readonly Queue<Vector2Int> order=new Queue<Vector2Int>();
    private readonly SpriteRenderer[] markers=new SpriteRenderer[128];
    private float refresh;
    private PlayerMovement movement;
    private PlayerPursuitStatus statuses;
    private struct FireCell { public Vector2Int Cell; public float Remaining; public SpriteRenderer Visual; }
    private readonly FireCell[] fire=new FireCell[32];
    private int nextFire;
    void Awake()
    {
        grid=GetComponent<RockGridSpawner>() ?? FindFirstObjectByType<RockGridSpawner>();player=FindFirstObjectByType<PlayerSystem>();view=Camera.main;
        if(player!=null){movement=player.GetComponent<PlayerMovement>();statuses=player.GetComponent<PlayerPursuitStatus>();}
        for(int i=0;i<markers.Length;i++)
        {
            var obj=new GameObject("Mine marker");obj.transform.SetParent(transform,false);
            var renderer=obj.AddComponent<SpriteRenderer>();renderer.sprite=mineSprites!=null&&mineSprites.Length>0?mineSprites[0]:null;renderer.sortingOrder=80;renderer.enabled=false;markers[i]=renderer;
        }
        for(int i=0;i<fire.Length;i++)
        {var obj=new GameObject("Burning mine cell");obj.transform.SetParent(transform,false);var r=obj.AddComponent<SpriteRenderer>();r.sprite=fireFrames!=null&&fireFrames.Length>0?fireFrames[0]:null;r.sortingOrder=79;r.color=Color.white;r.enabled=false;fire[i].Visual=r;}
    }
    void OnEnable(){if(player!=null)player.RunPhaseChanged+=PhaseChanged;if(movement!=null)movement.StepCompleted+=OnStep;}
    void OnDisable(){if(player!=null)player.RunPhaseChanged-=PhaseChanged;if(movement!=null)movement.StepCompleted-=OnStep;Hide();ClearFire();}
    void PhaseChanged(RunPhase phase){if(phase==RunPhase.WaitingForStart){cleared.Clear();order.Clear();}if(phase!=RunPhase.Playing){Hide();ClearFire();}}
    bool Eligible(Vector2Int cell)
    {
        unchecked {uint h=(uint)cell.x*0x8da6b343u^(uint)cell.y*0xd8163841u^0xcb1ab31fu;h^=h>>16;h*=0x7feb352du;h^=h>>15;return h%100u<chancePercent;}
    }
    public bool HasMine(Vector3 position) => KindAt(position) != RockMineKind.None;

    private bool CanPlace(Vector3 position)
    {
        if(grid==null||player==null||!player.IsPlaying||player.IsDead||player.MaximumDepth<unlockDepth)return false;
        if(grid.GetTerrainPhaseAt(position)==RockGridSpawner.TerrainPhase.FreeRun)return false;
        Vector2Int c=grid.CellAt(position);
        return !cleared.Contains(c)&&Eligible(c)&&grid.IsVisibleRock(c)&&grid.GetRockHealthAt(position)>0 && (grid.Turrets == null || !grid.Turrets.Occupies(c));
    }
    public RockMineKind KindAt(Vector3 position)
    {
        if(!CanPlace(position))return RockMineKind.None;
        Vector2Int c=grid.CellAt(position);
        unchecked {uint h=(uint)c.x*0x9e3779b9u^(uint)c.y*0x85ebca6bu;h^=h>>16;
            var kind = (RockMineKind)(1 + h % 3u);
            return kind == RockMineKind.Fire && player.MaximumDepth < fireUnlockDepth ? RockMineKind.None : kind;
        }
    }
    public bool Detonate(Vector3 position)
    {
        if(KindAt(position)==RockMineKind.None)return false;
        Vector2Int c=grid.CellAt(position);
        if(cleared.Add(c))order.Enqueue(c);
        while(order.Count>1024)cleared.Remove(order.Dequeue());
        refresh=0;return true;
    }
    public RockMineKind DetonateKind(Vector3 position)
    {
        var kind=KindAt(position);if(kind==RockMineKind.None||!Detonate(position))return RockMineKind.None;
        if(kind==RockMineKind.Fire)Ignite(position);
        return kind;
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
            int kindIndex = (int)kind - 1;
            marker.sprite = mineSprites != null && kindIndex < mineSprites.Length ? mineSprites[kindIndex] : null;
            marker.color=Color.white;
            marker.transform.localScale=Vector3.one*size.x*.55f;marker.enabled=true;
        }
        for(int i=n;i<markers.Length;i++)markers[i].enabled=false;
    }
    void Hide(){for(int i=0;i<markers.Length;i++)if(markers[i]!=null)markers[i].enabled=false;}
}
