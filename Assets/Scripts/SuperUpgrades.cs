using UnityEngine;

/// <summary>Permanent unlocks and bounded per-run freezing mines.</summary>
[DisallowMultipleComponent,RequireComponent(typeof(PlayerSystem),typeof(PlayerMovement))]
public sealed class SuperUpgrades : MonoBehaviour
{
    private PlayerSystem player;
    private PlayerMovement movement;
    private RockEconomy economy;
    private ChazerController chaser;
    private RockGridSpawner grid;
    private PlayerRockEffects rockEffects;
    private int steps,nextMine;
    private struct Mine { public Vector3 Position; public float Remaining; public SpriteRenderer Visual; }
    private readonly Mine[] mines=new Mine[32];
    private readonly SpriteRenderer[] modules=new SpriteRenderer[3];
    [SerializeField] private Sprite freezeMineSprite;
    [SerializeField] private Sprite launchModule,doubleModule,doubleModuleMoving,freezeModule,freezeModuleActive;
    [SerializeField] private Sprite ricochetBullet;
    [SerializeField] private Sprite[] ricochetBurstFrames;
    [SerializeField] private Sprite[] boostFrames;
    [SerializeField] private Sprite boostFace;
    [SerializeField] private Sprite boostFaceOpen;
    [SerializeField] private SpriteRenderer faceRenderer;
    private SpriteRenderer boostTrail;
    private readonly SpriteRenderer[] boostFlames=new SpriteRenderer[2];
    private Sprite normalFace;
    private bool boostFaceActive;
    private float freezeModuleUntil;
    private float ricochetModuleUntil;
    private SpriteRenderer ricochetShot, ricochetBurst;
    private RockTarget ricochetTarget;
    private Vector2Int ricochetDirection;
    private Vector3 hopStart, hopEnd;
    private int ricochetDamage, hopsRemaining;
    private float hopElapsed, burstElapsed;
    private const float HopSeconds = .11f, BurstFrameSeconds = .042f;
    public bool RicochetInFlight => hopsRemaining > 0;
    private HubController hub;
    public bool Enabled(int id)=>economy?.Progression?.SuperEnabled(id)==true;
    void Awake()
    {
        player=GetComponent<PlayerSystem>();movement=GetComponent<PlayerMovement>();economy=FindFirstObjectByType<RockEconomy>();
        chaser=FindFirstObjectByType<ChazerController>();grid=FindFirstObjectByType<RockGridSpawner>();
        rockEffects=GetComponent<PlayerRockEffects>();
        hub=GetComponent<HubController>();
        SpriteRenderer body=null;
        foreach(var r in GetComponentsInChildren<SpriteRenderer>(true))
        {if(r.name=="body")body=r;else if(faceRenderer==null&&r.name=="Face")faceRenderer=r;}
        var trail=new GameObject("Reactive start exhaust");trail.transform.SetParent(transform,false);trail.transform.localPosition=new Vector3(0,1.15f,.1f);
        boostTrail=trail.AddComponent<SpriteRenderer>();
        if(body!=null){boostTrail.sortingLayerID=body.sortingLayerID;boostTrail.sortingOrder=body.sortingOrder-1;}
        boostTrail.enabled=false;
        for(int i=0;i<boostFlames.Length;i++)
        {
            var flame=new GameObject("Reactive start side flame "+i);flame.transform.SetParent(transform,false);
            flame.transform.localPosition=new Vector3(i==0?-1.18f:1.18f,.28f,.1f);
            var r=flame.AddComponent<SpriteRenderer>();if(body!=null){r.sortingLayerID=body.sortingLayerID;r.sortingOrder=body.sortingOrder-1;}
            r.flipX=i==1;r.enabled=false;boostFlames[i]=r;
        }
        for(int i=0;i<mines.Length;i++)
        {var o=new GameObject("Player freeze mine");o.transform.SetParent(grid!=null?grid.transform:null,false);var r=o.AddComponent<SpriteRenderer>();r.sprite=freezeMineSprite;r.sortingOrder=70;r.enabled=false;mines[i].Visual=r;}
        for(int i=0;i<modules.Length;i++)
        {
            var o=new GameObject("Super upgrade module "+i);o.transform.SetParent(transform,false);
            var r=o.AddComponent<SpriteRenderer>();r.sprite=i==0?launchModule:i==1?doubleModule:freezeModule;
            if(body!=null){r.sharedMaterial=body.sharedMaterial;r.sortingLayerID=body.sortingLayerID;r.sortingOrder=body.sortingOrder+2;}
            r.enabled=false;modules[i]=r;
        }
        if (ricochetBullet != null)
        {
            ricochetShot = CreateRicochetSprite("Ricochet projectile", body);
            ricochetBurst = CreateRicochetSprite("Ricochet burst", body);
        }
    }
    private SpriteRenderer CreateRicochetSprite(string objectName, SpriteRenderer body)
    {
        var visual = new GameObject(objectName, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        visual.transform.SetParent(grid != null ? grid.transform : null, false);
        if (body != null)
        {
            visual.sharedMaterial = body.sharedMaterial;
            visual.sortingLayerID = body.sortingLayerID;
            visual.sortingOrder = body.sortingOrder + 10;
        }
        visual.enabled = false;
        return visual;
    }
    void OnEnable(){if(player!=null){player.DepthChanged+=Depth;player.RunPhaseChanged+=Phase;}if(movement!=null)movement.StepCompleted+=Step;}
    void OnDisable(){if(player!=null){player.DepthChanged-=Depth;player.RunPhaseChanged-=Phase;}if(movement!=null)movement.StepCompleted-=Step;RestoreBoostFace();if(boostTrail!=null)boostTrail.enabled=false;foreach(var flame in boostFlames)if(flame!=null)flame.enabled=false;Clear();}
    void OnDestroy(){foreach(var m in mines)if(m.Visual!=null)Destroy(m.Visual.gameObject);if(ricochetShot!=null)Destroy(ricochetShot.gameObject);if(ricochetBurst!=null)Destroy(ricochetBurst.gameObject);}
    void Depth(float depth){if(player.IsPlaying)economy?.Progression?.RecordSuperDepth(depth);}
    void Phase(RunPhase phase){if(phase!=RunPhase.Playing)Clear();}
    public void CarryDamage(Vector3 firstRock, Vector2Int direction, int excessDamage)
    {
        if (!Enabled(1) || grid == null || player == null || player.IsDead || excessDamage <= 0) return;
        if (!grid.TryCaptureRock(grid.WorldAt(grid.CellAt(firstRock) + direction), out ricochetTarget)) return;
        ricochetDirection = direction;
        ricochetDamage = excessDamage;
        hopsRemaining = 2; // The rock hit by the drill is the first of three.
        ricochetModuleUntil = Time.time + .2f;
        if (ricochetShot == null)
        {
            // Headless or alternate scenes without art retain the same damage rules.
            while (RicochetInFlight) LandRicochet();
            return;
        }
        BeginRicochetHop(transform.TransformPoint(new Vector3(.94f,-.75f,0f)));
    }
    private void BeginRicochetHop(Vector3 start)
    {
        hopStart = start;
        hopEnd = grid.WorldAt(ricochetTarget.Cell);
        hopElapsed = 0f;
        SetRicochetSprite(ricochetShot, ricochetBullet, 1.35f);
        PositionRicochetShot(0f);
    }
    private void PositionRicochetShot(float t)
    {
        Vector3 side = ricochetDirection.x != 0 ? Vector3.up : Vector3.right;
        Vector3 arc = side * grid.CellSize.x * .28f;
        Vector3 position = Vector3.Lerp(hopStart, hopEnd, t) + arc * (4f*t*(1f-t));
        Vector2 tangent = hopEnd - hopStart + arc * (4f-8f*t);
        ricochetShot.transform.SetPositionAndRotation(position, Quaternion.Euler(0f,0f,Vector2.SignedAngle(Vector2.down,tangent)));
    }
    private void LandRicochet()
    {
        Vector2Int cell = ricochetTarget.Cell;
        Vector3 position = grid.WorldAt(cell);
        RockHitResult hit = grid.Matches(ricochetTarget)
            ? grid.HitRockAt(position, ricochetDamage, secondary: true, direction: ricochetDirection) : default;
        if (hit.HadRock) rockEffects?.ShowImpact(position);
        if (--hopsRemaining > 0 && hit.ExcessDamage > 0 &&
            grid.TryCaptureRock(grid.WorldAt(cell + ricochetDirection), out ricochetTarget))
        {
            ricochetDamage = hit.ExcessDamage;
            if (ricochetShot != null) BeginRicochetHop(position);
            return;
        }
        hopsRemaining = 0;
        if (ricochetShot == null) return;
        ricochetShot.enabled = false;
        if (ricochetBurstFrames == null || ricochetBurstFrames.Length == 0) return;
        burstElapsed = 0f;
        ricochetBurst.transform.position = position;
        SetRicochetSprite(ricochetBurst, ricochetBurstFrames[0], 2.2f);
    }
    private void UpdateRicochet(float delta)
    {
        if (ricochetBurst != null && ricochetBurst.enabled)
        {
            burstElapsed += delta;
            int frame = (int)(burstElapsed / BurstFrameSeconds);
            if (frame >= ricochetBurstFrames.Length) ricochetBurst.enabled = false;
            else if (ricochetBurst.sprite != ricochetBurstFrames[frame])
                SetRicochetSprite(ricochetBurst, ricochetBurstFrames[frame], 2.2f);
        }
        if (!RicochetInFlight || ricochetShot == null || delta <= 0f) return;
        hopElapsed += delta;
        while (RicochetInFlight && hopElapsed >= HopSeconds)
        {
            float remaining = hopElapsed - HopSeconds;
            LandRicochet();
            hopElapsed = remaining;
        }
        if (RicochetInFlight) PositionRicochetShot(hopElapsed / HopSeconds);
    }
    private static void SetRicochetSprite(SpriteRenderer visual, Sprite sprite, float width)
    {
        visual.sprite = sprite;
        visual.enabled = sprite != null;
        if (sprite != null) visual.transform.localScale = Vector3.one * (width / sprite.bounds.size.x);
    }
    void Step(Vector3 from,Vector3 to,bool drilled)
    {
        if(!Enabled(2)||movement.IsDashing||!player.IsPlaying)return;
        if(++steps<10)return;steps=0;
        freezeModuleUntil=Time.time+.3f;
        int i=nextMine++%mines.Length;var r=mines[i].Visual;mines[i].Position=from;mines[i].Remaining=30;
        r.transform.position=from+new Vector3(0,0,-.4f);r.transform.localScale=Vector3.one*(grid!=null?grid.CellSize.x*.5f:1.5f);r.enabled=true;
    }
    void Update()
    {
        bool boosting=hub!=null&&hub.IsReactiveBoosting&&player!=null&&!player.IsDead;
        bool dashFace=(boosting||(movement!=null&&movement.IsDashing))&&player!=null&&!player.IsDead;
        if(dashFace&&!boostFaceActive&&faceRenderer!=null&&boostFace!=null)
        {normalFace=faceRenderer.sprite;faceRenderer.sprite=boostFace;boostFaceActive=true;}
        else if(!dashFace)RestoreBoostFace();
        if(boostFaceActive&&faceRenderer!=null&&boostFaceOpen!=null)
            faceRenderer.sprite=boostFaceOpen;
        if(boostTrail!=null)
        {
            bool burning=boosting&&boostFrames!=null&&boostFrames.Length>0;
            boostTrail.enabled=burning;
            if(burning){var frame=boostFrames[Mathf.FloorToInt(Time.time*8)%boostFrames.Length];boostTrail.sprite=frame;if(frame!=null){var size=frame.bounds.size;boostTrail.transform.localScale=new Vector3(.75f/Mathf.Max(.01f,size.x),1.8f/Mathf.Max(.01f,size.y),1);}}
            for(int i=0;i<boostFlames.Length;i++)
            {
                var flame=boostFlames[i];if(flame==null)continue;flame.enabled=burning;
                if(!burning)continue;
                var frame=boostFrames[(Mathf.FloorToInt(Time.time*8)+i*5)%boostFrames.Length];flame.sprite=frame;
                if(frame==null)continue;var size=frame.bounds.size;
                float pulse=1f+.04f*Mathf.Sin(Time.time*5+i*2);
                flame.transform.localScale=new Vector3(.78f/Mathf.Max(.01f,size.x)*pulse,2.65f/Mathf.Max(.01f,size.y),1);
            }
        }
        for(int i=0;i<modules.Length;i++)if(modules[i]!=null)modules[i].enabled=player!=null&&!player.IsDead&&Enabled(i);
        if(modules[1]!=null)modules[1].sprite=Time.time<ricochetModuleUntil&&doubleModuleMoving!=null?doubleModuleMoving:doubleModule;
        if(modules[2]!=null)modules[2].sprite=Time.time<freezeModuleUntil&&freezeModuleActive!=null?freezeModuleActive:freezeModule;
        if(player==null||!player.IsPlaying||player.IsDead)return;
        UpdateRicochet(Time.deltaTime);
        for(int i=0;i<mines.Length;i++)
        {
            if(mines[i].Remaining<=0)continue;
            mines[i].Remaining=Mathf.Max(0,mines[i].Remaining-Time.deltaTime);
            if(mines[i].Remaining<=0){mines[i].Visual.enabled=false;continue;}
            if(chaser!=null&&chaser.IsChasing&&!chaser.IsStopped&&Vector2.Distance(chaser.transform.position,mines[i].Position)<(grid!=null?grid.CellSize.x*.35f:1f)&&chaser.StopFor(3))
            {mines[i].Remaining=0;mines[i].Visual.enabled=false;}
        }
    }
    void RestoreBoostFace(){if(boostFaceActive&&faceRenderer!=null)faceRenderer.sprite=normalFace;boostFaceActive=false;normalFace=null;}
    void Clear(){steps=nextMine=0;ricochetModuleUntil=0;hopsRemaining=0;if(ricochetShot!=null)ricochetShot.enabled=false;if(ricochetBurst!=null)ricochetBurst.enabled=false;for(int i=0;i<mines.Length;i++){mines[i].Remaining=0;if(mines[i].Visual!=null)mines[i].Visual.enabled=false;}}
}
