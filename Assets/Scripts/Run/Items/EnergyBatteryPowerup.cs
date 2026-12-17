using UnityEngine;

/// <summary>A single optional collectible and its pause-aware temporary power.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(PlayerSystem), typeof(PlayerMovement))]
public sealed class EnergyBatteryPowerup : MonoBehaviour
{
    [SerializeField] private Sprite batterySprite;
    [SerializeField] private Material hologramMaterial, plasmaMaterial;
    [SerializeField] private SpriteRenderer[] playerParts;
    [SerializeField, Min(.1f)] private float duration = 10f;
    [SerializeField] private Vector2 firstDepthRange = new(100f, 200f);
    [SerializeField] private Vector2 repeatDepthRange = new(1200f, 1800f);

    private PlayerSystem player;
    private PlayerMovement movement;
    private RockGridSpawner grid;
    private RunEncounterDirector encounters;
    private Camera worldCamera;
    private SpriteRenderer battery, glow;
    private Sprite glowSprite;
    private Texture2D glowTexture;
    private Material[] originals;
    private bool[] applied;
    private Vector2Int cell;
    private bool placed;
    private float nextDepth, nextAttempt, remaining;
    internal event System.Action Collected;
    public bool IsActive => remaining > 0f;
    public float Remaining => remaining;
    public float Duration => Mathf.Max(.1f,duration);
    public bool IsPlaced => placed;
    public Vector2Int Cell => cell;

    private void Awake()
    {
        player=GetComponent<PlayerSystem>();movement=GetComponent<PlayerMovement>();
        grid=FindFirstObjectByType<RockGridSpawner>();worldCamera=Camera.main;
        if(grid!=null)encounters=grid.GetComponent<RunEncounterDirector>();
        originals=new Material[playerParts!=null?playerParts.Length:0];
        applied=new bool[originals.Length];
        CreateVisuals();ResetRun();
    }
    private void OnEnable()
    {
        if(player!=null)player.RunPhaseChanged+=OnPhase;
        if(movement!=null)movement.StepCompleted+=OnStep;
    }
    private void OnDisable()
    {
        if(player!=null)player.RunPhaseChanged-=OnPhase;
        if(movement!=null)movement.StepCompleted-=OnStep;
        ClearPower();SetPlaced(false);
    }
    private void OnDestroy()
    {
        if(battery!=null)Destroy(battery.gameObject);
        if(glow!=null)Destroy(glow.gameObject);
        if(glowSprite!=null)Destroy(glowSprite);
        if(glowTexture!=null)Destroy(glowTexture);
    }
    private void OnPhase(RunPhase phase)
    {
        if(phase==RunPhase.Starting)ResetRun();
        else if(phase==RunPhase.Finished){ClearPower();SetPlaced(false);}
    }
    private void ResetRun()
    {
        ClearPower();SetPlaced(false);nextDepth=RandomRange(firstDepthRange);nextAttempt=0f;
    }
    private static float RandomRange(Vector2 range)
        => Random.Range(Mathf.Max(0f,Mathf.Min(range.x,range.y)),Mathf.Max(range.x,range.y));

    private void Update()
    {
        if(player==null||!player.IsPlaying||player.IsDead||Time.timeScale<=0)return;
        Advance(Time.deltaTime);
        if(grid==null||worldCamera==null||player.IsHubLaunching)return;
        bool tutorial=encounters!=null&&encounters.TutorialMode;
        if(placed)
        {
            // A missed pickup does not follow the player or accumulate off-screen objects.
            if(grid.CellAt(transform.position).y<cell.y-5){SetPlaced(false);nextDepth=player.MaximumDepth+RandomRange(repeatDepthRange);}
        }
        else if(!tutorial&&player.MaximumDepth>=nextDepth&&Time.time>=nextAttempt)
        {
            nextAttempt=Time.time+.5f;
            if(TryFindCell(out Vector2Int chosen))Place(chosen);
        }
        if(placed)
        {
            float pulse=.5f+.5f*Mathf.Sin(Time.time*3.2f);
            SetSpriteSize(battery,Mathf.Lerp(.69f,.79f,pulse)*grid.CellSize.x);
            SetSpriteSize(glow,Mathf.Lerp(.86f,.98f,pulse)*grid.CellSize.x);
            glow.color=new Color(.32f,.9f,1f,Mathf.Lerp(.25f,.42f,pulse));
        }
    }
    /// <summary>Place the real pickup for the guided lesson, using normal placement and collection rules.</summary>
    public bool TryPlaceTutorialPickup()
    {
        if(player==null||!player.IsPlaying||player.IsDead||player.IsHubLaunching||grid==null||worldCamera==null)return false;
        if(placed)return true;
        if(!TryFindCell(out var chosen))return false;
        Place(chosen);return true;
    }
    public void Advance(float seconds)
    {
        if(!IsActive||seconds<=0f)return;
        remaining=Mathf.Max(0f,remaining-seconds);
        if(remaining<=0f)RestoreMaterials();
    }
    private bool TryFindCell(out Vector2Int result)
    {
        var playerCell=grid.CellAt(transform.position);
        for(int row=2;row<=4;row++)
        for(int i=0;i<5;i++)
        {
            int x=i==0?0:i==1?-1:i==2?1:i==3?-2:2;
            var candidate=playerCell+new Vector2Int(x,-row);
            if(!grid.IsEncounterRock(candidate)||(encounters!=null&&encounters.ReservesCell(candidate)))continue;
            var screen=worldCamera.WorldToViewportPoint(grid.WorldAt(candidate));
            if(screen.z<=0f||screen.x<.1f||screen.x>.9f||screen.y<.1f||screen.y>.8f)continue;
            result=candidate;return true;
        }
        result=default;return false;
    }
    private void Place(Vector2Int chosen)
    {
        cell=chosen;grid.OpenBoostCell(grid.WorldAt(cell));
        Vector3 pos=grid.WorldAt(cell);battery.transform.position=pos+new Vector3(0,0,-.3f);
        glow.transform.position=pos+new Vector3(0,0,-.25f);SetPlaced(true);
    }
    private void OnStep(Vector3 from,Vector3 to,bool drilled)
    {
        if(!placed||grid==null||grid.CellAt(to)!=cell)return;
        SetPlaced(false);Activate();Collected?.Invoke();nextDepth=player.MaximumDepth+RandomRange(repeatDepthRange);
    }
    public void Activate()
    {
        if(player==null||player.IsDead)return;
        if(!IsActive&&plasmaMaterial!=null)
        {
            for(int i=0;i<originals.Length;i++)
                if(playerParts[i]!=null){originals[i]=playerParts[i].sharedMaterial;applied[i]=true;playerParts[i].sharedMaterial=plasmaMaterial;}
        }
        remaining=Mathf.Max(.1f,duration);
    }
    private void ClearPower(){remaining=0;RestoreMaterials();}
    private void RestoreMaterials()
    {
        if(playerParts==null||originals==null)return;
        for(int i=0;i<originals.Length;i++)
        {
            if(applied[i]&&playerParts[i]!=null&&playerParts[i].sharedMaterial==plasmaMaterial)
                playerParts[i].sharedMaterial=originals[i];
            originals[i]=null;applied[i]=false;
        }
    }
    private void SetPlaced(bool value)
    {
        placed=value;if(battery!=null)battery.enabled=value;if(glow!=null)glow.enabled=value;
    }
    private static void SetSpriteSize(SpriteRenderer r,float size)
    {
        if(r==null||r.sprite==null)return;float max=Mathf.Max(r.sprite.bounds.size.x,r.sprite.bounds.size.y);
        if(max>0)r.transform.localScale=Vector3.one*(size/max);
    }
    private void CreateVisuals()
    {
        var item=new GameObject("Energy battery pickup");battery=item.AddComponent<SpriteRenderer>();
        battery.sprite=batterySprite;if(hologramMaterial!=null)battery.sharedMaterial=hologramMaterial;battery.sortingOrder=12;battery.enabled=false;
        const int side=32;glowTexture=new Texture2D(side,side,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        var pixels=new Color32[side*side];
        for(int y=0;y<side;y++)for(int x=0;x<side;x++)
        {
            float dx=(x+0.5f-side*.5f)/(side*.5f),dy=(y+0.5f-side*.5f)/(side*.5f);
            float alpha=Mathf.Clamp01(1f-Mathf.Sqrt(dx*dx+dy*dy));alpha*=alpha;
            pixels[y*side+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(alpha*255));
        }
        glowTexture.SetPixels32(pixels);glowTexture.Apply(false,true);
        glowSprite=Sprite.Create(glowTexture,new Rect(0,0,side,side),new Vector2(.5f,.5f),side);
        var aura=new GameObject("Energy battery glow");glow=aura.AddComponent<SpriteRenderer>();glow.sprite=glowSprite;glow.sortingOrder=11;glow.enabled=false;
    }
}
