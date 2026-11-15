using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>Schedules small optional encounters on loaded cells in front of the drill.
/// Encounter implementations own their state; the director owns cadence and presentation.</summary>
[DefaultExecutionOrder(150)]
public sealed class RunEncounterDirector : MonoBehaviour
{
    [SerializeField] private RockGridSpawner grid;
    [SerializeField] private PlayerSystem player;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private RockEconomy economy;
    [Header("Editable encounter prefabs (one cell = 3 local units)")]
    [SerializeField] private RunEncounterView forkPrefab, cargoPrefab, unstablePrefab, mechanismPrefab;
    // Retained only as source art for the one-time prefab migration tool.
    [SerializeField, HideInInspector] private Sprite cargoSprite, relaySprite, markerSprite, coinSprite, experienceSprite;
    [SerializeField, HideInInspector] private Sprite[] crackSprites;
    [SerializeField, HideInInspector] private Sprite forkCrystalSprite, unstableDepositSprite;
    [SerializeField] private GameObject sparksEffect;
    private readonly GameObject[] effectPool = new GameObject[4];
    private int nextEffect;
    [SerializeField, HideInInspector] private TMP_FontAsset encounterFont;
    [SerializeField, Min(0)] private float[] firstDepths = { 150f, 400f, 750f, 1100f };
    [SerializeField, Min(0)] private float minimumGapSeconds = 28f;
    [SerializeField, Min(0)] private float minimumGapMeters = 180f;
    [SerializeField, Min(0)] private float repeatGapMeters = 600f;
    [SerializeField, Min(1)] private float abandonSeconds = 35f;

    private Encounter[] encounters;
    private Encounter active;
    private int nextIntroduction;
    private int nextRepeat;
    private float lastStartedAt = -10000f, lastStartedDepth = -10000f;
    private float nextAttempt;
    public bool TutorialMode {get;private set;}
    public event Action<int,bool> TutorialEncounterFinished;
    internal bool TryGetTutorialFocus(out Vector3 center,out Vector2 size)
    {
        center=default;size=default;
        if(!TutorialMode||active==null)return false;
        Vector2Int min=Vector2Int.zero,max=Vector2Int.zero;
        foreach(var offset in active.RequiredCells)
        {
            min=Vector2Int.Min(min,offset);
            max=Vector2Int.Max(max,offset);
        }
        center=(grid.WorldAt(active.Anchor+min)+grid.WorldAt(active.Anchor+max))*.5f;
        size=Vector2.Scale((Vector2)(max-min+Vector2Int.one),grid.CellSize);
        return true;
    }

    public void SetTutorialMode(bool enabled)
    {
        if(TutorialMode==enabled)return;
        if(active!=null){active.End();active=null;}
        TutorialMode=enabled;
        if(!enabled&&player!=null){lastStartedAt=Time.time;lastStartedDepth=player.MaximumDepth;}
    }
    public bool TryStartTutorialEncounter(int index)
    {
        if(!TutorialMode||active!=null||encounters==null||index<0||index>=encounters.Length||player==null||!player.IsPlaying)return false;
        var candidate=encounters[index];if(!TryFindPlacement(candidate,out Vector2Int anchor))return false;
        active=candidate;candidate.Begin(anchor);return true;
    }
    public void CancelTutorialEncounter(){if(TutorialMode&&active!=null){active.End();active=null;}}

    private void Awake()
    {
        if (grid == null) grid = GetComponent<RockGridSpawner>();
        if (player == null) player = FindFirstObjectByType<PlayerSystem>();
        if (worldCamera == null) worldCamera = Camera.main;
        if (economy == null) economy = FindFirstObjectByType<RockEconomy>();
        // Add an implementation here and its first depth in the inspector to extend the pool.
        encounters = new Encounter[] { new Fork(), new Cargo(), new Unstable(), new Mechanism() };
        foreach (var encounter in encounters) encounter.Owner = this;
    }

    private void OnEnable()
    {
        if (grid != null) { grid.RockDestroyed += OnDestroyed; grid.RockHit += OnHit; }
        if (player != null) player.RunPhaseChanged += OnRunPhaseChanged;
    }
    private void OnDisable()
    {
        if (grid != null) { grid.RockDestroyed -= OnDestroyed; grid.RockHit -= OnHit; }
        if (player != null) player.RunPhaseChanged -= OnRunPhaseChanged;
        if (active != null) active.End();
        active = null;
    }

    private void PlaySparks(Vector3 position)
    {
        if (sparksEffect == null) return;
        int slot = nextEffect++ % effectPool.Length;
        var effect = effectPool[slot];
        if (effect == null)
        {
            effect = Instantiate(sparksEffect, transform);
            effectPool[slot] = effect;
            var cfx = effect.GetComponent<CartoonFX.CFXR_Effect>();
            if (cfx != null) cfx.clearBehavior = CartoonFX.CFXR_Effect.ClearBehavior.Disable;
            foreach (var renderer in effect.GetComponentsInChildren<ParticleSystemRenderer>(true)) renderer.sortingOrder = 18;
        }
        effect.SetActive(false);
        effect.transform.position = position + new Vector3(0, 0, -.4f);
        effect.transform.localScale = Vector3.one * grid.CellSize.x * .35f;
        effect.SetActive(true);
        foreach (var particle in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            particle.Play(false);
        }
    }

    private void OnRunPhaseChanged(RunPhase phase)
    {
        if(phase!=RunPhase.Starting)return;
        if(active!=null)active.End();active=null;
        nextIntroduction=0;nextRepeat=0;lastStartedAt=-10000f;lastStartedDepth=-10000f;nextAttempt=0;
    }

    private void Update()
    {
        if (player == null || grid == null || worldCamera == null || !player.IsPlaying || player.IsDead || player.IsHubLaunching || Time.timeScale<=0f) return;
        if (active != null)
        {
            var running = active;
            running.Animate();
            running.Tick(Time.deltaTime);
            if (active == running && (Time.time - running.StartedAt > (TutorialMode?Mathf.Max(60f,abandonSeconds):abandonSeconds) ||
                grid.CellAt(player.transform.position).y < running.Anchor.y - 4)) Finish(running);
            return;
        }
        if(TutorialMode)return;
        if (Time.time < nextAttempt || Time.time - lastStartedAt < minimumGapSeconds ||
            player.MaximumDepth - lastStartedDepth < minimumGapMeters) return;
        int index;
        if (nextIntroduction < encounters.Length)
        {
            float threshold = nextIntroduction < firstDepths.Length ? firstDepths[nextIntroduction] : 1100f + (nextIntroduction - 3) * repeatGapMeters;
            if (player.MaximumDepth < threshold) return;
            index = nextIntroduction;
        }
        else
        {
            if (player.MaximumDepth - lastStartedDepth < repeatGapMeters) return;
            index = nextRepeat % encounters.Length;
        }
        nextAttempt = Time.time + .5f;
        var candidate = encounters[index];
        if (!TryFindPlacement(candidate, out Vector2Int anchor)) return;
        active = candidate;
        candidate.Begin(anchor);
        lastStartedAt = Time.time; lastStartedDepth = player.MaximumDepth;
        if (nextIntroduction < encounters.Length) nextIntroduction++; else nextRepeat++;
    }

    private bool TryFindPlacement(Encounter e, out Vector2Int anchor)
    {
        if(e.Prefab==null){anchor=default;return false;}
        Vector2Int p = grid.CellAt(player.transform.position);
        for (int row = 2; row <= 4; row++)
        for (int shift = 0; shift < 3; shift++)
        {
            int dx = shift == 0 ? 0 : shift == 1 ? -1 : 1;
            var origin = new Vector2Int(p.x + dx, p.y - row);
            bool valid = true;
            foreach (var offset in e.RequiredCells)
            {
                var cell = origin + offset;
                if (!grid.IsEncounterRock(cell)) { valid = false; break; }
                var v = worldCamera.WorldToViewportPoint(grid.WorldAt(cell));
                if (v.z < 0 || v.x < .08f || v.x > .92f || v.y < .08f || v.y > .83f) { valid = false; break; }
            }
            if (valid) { anchor = origin; return true; }
        }
        anchor = default; return false;
    }

    private void OnHit(Vector2Int cell) { if (active != null) active.Hit(cell); }
    private void OnDestroyed(RockDestroyedInfo info) { if (active != null) active.Destroyed(grid.CellAt(info.WorldPosition), info); }
    internal bool BlocksRock(Vector2Int cell) => active != null && active.Blocks(cell);
    internal void OnPursuerDestroyedRock(Vector2Int cell)
    {
        // Losing a required rock to an enemy cancels the encounter. It must
        // neither award its prize nor leave an impossible objective behind.
        if (ReservesCell(cell)) Finish(active);
    }
    internal bool ReservesCell(Vector2Int cell)
    {
        if(active==null)return false;
        foreach(var offset in active.RequiredCells)if(active.Anchor+offset==cell)return true;
        return false;
    }
    private void Finish(Encounter encounter,bool completed=false)
    {
        if (active != encounter) return;active = null;encounter.End();
        if(TutorialMode)TutorialEncounterFinished?.Invoke(Array.IndexOf(encounters,encounter),completed);
    }
    private void Reward(RewardKind reward, Vector3 where)
    {
        switch (reward)
        {
            case RewardKind.Coins: economy?.Inventory?.AddBonus(6); break;
            case RewardKind.Experience: player.AddExperience(4, where, experienceSprite); break;
            case RewardKind.Moves: player.RecoverMoves(2); break;
        }
    }
    private enum RewardKind { Coins, Experience, Moves }
    private static string RewardText(RewardKind kind) => kind == RewardKind.Coins ? "+6" + (DrillLanguage.IsEnglish ? " COINS" : " МОНЕТ") : kind == RewardKind.Experience ? "+4 XP" : "+2" + (DrillLanguage.IsEnglish ? " MOVES" : " ХОДА");

    private abstract class Encounter
    {
        public RunEncounterDirector Owner;
        public Vector2Int Anchor;
        public float StartedAt;
        protected RunEncounterView view;
        public abstract RunEncounterView Prefab { get; }
        public abstract Vector2Int[] RequiredCells { get; }
        public void Begin(Vector2Int anchor)
        {
            Anchor=anchor;StartedAt=Time.time;
            view=UnityEngine.Object.Instantiate(Prefab,Owner.transform);
            view.transform.position=At(anchor);
            view.transform.localScale=Vector3.Scale(Prefab.transform.localScale,new Vector3(Owner.grid.CellSize.x/3f,Owner.grid.CellSize.y/3f,1));
            Start();
        }
        protected abstract void Start();
        public virtual void Tick(float dt) { }
        public virtual void Hit(Vector2Int cell) { }
        public virtual void Destroyed(Vector2Int cell, RockDestroyedInfo info) { }
        public virtual bool Blocks(Vector2Int cell) => false;
        public virtual void End(){if(view!=null)UnityEngine.Object.Destroy(view.gameObject);view=null;}
        public void Animate(){if(view!=null)view.Animate(Time.time);}
        protected void Sparks(Vector2Int cell) => Owner.PlaySparks(At(cell));
        protected void Done() => Owner.Finish(this,true);
        protected Vector3 At(Vector2Int cell) => Owner.grid.WorldAt(cell);
    }

    private sealed class Fork : Encounter
    {
        private static readonly Vector2Int[] cells = { new(-1,0), new(1,0) };
        private bool left, right;
        public override RunEncounterView Prefab=>Owner.forkPrefab;
        public override Vector2Int[] RequiredCells => cells;
        protected override void Start()
        {
            left = right = false;
        }
        public override void Destroyed(Vector2Int c, RockDestroyedInfo info)
        {
            if (!left && c == Anchor + cells[0]) { left = true; Sparks(c); Owner.Reward(RewardKind.Coins, At(c)); view.HideObjective(0); }
            if (!right && c == Anchor + cells[1]) { right = true; Sparks(c); Owner.Reward(RewardKind.Experience, At(c)); view.HideObjective(1); }
            if ((left && right)||(Owner.TutorialMode&&(left||right))) Done();
        }
    }

    private sealed class Cargo : Encounter
    {
        private static readonly Vector2Int[] cells = { Vector2Int.zero, Vector2Int.left, Vector2Int.right, Vector2Int.down };
        private readonly bool[] broken = new bool[3];
        private TMP_Text counter;
        private RewardKind reward;
        public override RunEncounterView Prefab=>Owner.cargoPrefab;
        public override Vector2Int[] RequiredCells => cells;
        protected override void Start()
        {
            Array.Clear(broken,0,broken.Length); reward = (RewardKind)UnityEngine.Random.Range(0,3);
            counter=view.StatusLabel;if(counter!=null)counter.text="0/3  "+RewardText(reward);
        }
        public override bool Blocks(Vector2Int cell) => cell == Anchor;
        public override void Destroyed(Vector2Int cell, RockDestroyedInfo info)
        {
            for (int i=1;i<cells.Length;i++) if (!broken[i-1] && cell == Anchor+cells[i])
            {
                broken[i-1]=true; Sparks(cell); view.HideObjective(i);
                int count=(broken[0]?1:0)+(broken[1]?1:0)+(broken[2]?1:0);
                if (counter != null) counter.text = count + "/3  " + RewardText(reward);
                if (count == 3) { var owner=Owner; var at=At(Anchor); Sparks(Anchor); Done(); owner.grid.TryDestroyRockAt(at,true); owner.Reward(reward,at); }
                break;
            }
        }
    }

    private sealed class Unstable : Encounter
    {
        private static readonly Vector2Int[] cells = { Vector2Int.zero };
        private static readonly Vector2Int[] neighbours = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        private float remaining;
        private bool armed;
        private TMP_Text label;
        private SpriteRenderer cracks;
        private SpriteRenderer warning;
        public override RunEncounterView Prefab=>Owner.unstablePrefab;
        public override Vector2Int[] RequiredCells => cells;
        protected override void Start()
        {
            armed=false;remaining=3f;
            warning=view.Warning;label=view.StatusLabel;if(label!=null)label.text="!";
            cracks=view.Cracks;if(cracks!=null)cracks.enabled=false;
        }
        public override void Tick(float dt)
        {
            if (!armed && (Owner.grid.CellAt(Owner.player.transform.position)-Anchor).sqrMagnitude <= 4) armed=true;
            if (!armed) return;
            remaining-=dt; if (label != null) label.text = Mathf.Max(0,Mathf.CeilToInt(remaining)).ToString();
            if(warning!=null){float flash=(.5f+.5f*Mathf.Sin(Time.time*(remaining<1f?18f:7f)))*(remaining<1f?.8f:.35f);warning.color=Color.Lerp(view.WarningTint,Color.white,flash);}
            if(cracks!=null&&view.CrackFrames!=null&&view.CrackFrames.Length>0){cracks.enabled=true;int stage=Mathf.Clamp(Mathf.FloorToInt((3f-remaining)/3f*view.CrackFrames.Length),0,view.CrackFrames.Length-1);cracks.sprite=view.CrackFrames[stage];}
            if (remaining <= 0) Explode(true);
        }
        public override void Destroyed(Vector2Int cell, RockDestroyedInfo info) { if (cell == Anchor) Explode(false); }
        private void Explode(bool destroyCenter)
        {
            var owner=Owner;var anchor=Anchor;Sparks(anchor);Done();
            if (destroyCenter) owner.grid.TryDestroyRockAt(owner.grid.WorldAt(anchor),true);
            foreach(var offset in neighbours) owner.grid.HitRockAt(owner.grid.WorldAt(anchor+offset),1,true);
        }
    }

    private sealed class Mechanism : Encounter
    {
        private static readonly Vector2Int[] cells = { Vector2Int.left, Vector2Int.zero, Vector2Int.right };
        private readonly bool[] broken = new bool[3];
        private float remaining; private bool running; private TMP_Text label; private RewardKind reward;
        public override RunEncounterView Prefab=>Owner.mechanismPrefab;
        public override Vector2Int[] RequiredCells => cells;
        protected override void Start()
        {
            Array.Clear(broken,0,broken.Length);running=false;remaining=10f;reward=(RewardKind)UnityEngine.Random.Range(0,3);
            label=view.StatusLabel;if(label!=null)label.text="0/3  "+RewardText(reward);
        }
        public override void Hit(Vector2Int cell) { foreach(var offset in cells)if(cell==Anchor+offset){running=true;break;} }
        public override void Tick(float dt)
        {
            if (!running) return; remaining-=dt;
            if(label!=null)label.text=Mathf.Max(0,Mathf.CeilToInt(remaining))+"s  "+RewardText(reward);
            if(remaining<=0)Done();
        }
        public override void Destroyed(Vector2Int cell, RockDestroyedInfo info)
        {
            for(int i=0;i<cells.Length;i++)if(!broken[i]&&cell==Anchor+cells[i])
            {
                running=true;broken[i]=true;Sparks(cell);view.HideObjective(i);
                if(broken[0]&&broken[1]&&broken[2]){var owner=Owner;var at=At(Anchor);Done();owner.Reward(reward,at);}break;
            }
        }
    }
}
