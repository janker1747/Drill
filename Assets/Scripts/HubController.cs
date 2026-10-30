using DG.Tweening;
using System.Collections;
using UnityEngine;

/// <summary>Owns the free, grid-aligned transition from the dock into the run.</summary>
public sealed class HubController : MonoBehaviour
{
    [SerializeField] private PlayerSystem player;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private RockGridSpawner grid;
    [SerializeField] private RockShopView shop;
    [SerializeField] private MetaProgressionMenu workshop;
    [SerializeField] private HubRockSelector scanSelection;
    [SerializeField] private HubView view;
    [SerializeField] private HubWorld world;
    [SerializeField, Min(.1f)] private float launchDuration = 1.1f;
    private Sequence launch;
    private Coroutine reactiveFlight;
    private RunItemDraft itemDraft;
    public bool IsLaunching { get; private set; }
    public bool IsReactiveBoosting { get; private set; }
    public bool IsDocked => player != null && player.CanUpgrade;
    public bool BlocksManualInput => IsDocked || IsLaunching;
    public Vector3 DockPosition { get; private set; }
    public Vector3 ExitPosition => DockPosition + Vector3.down * (grid.CellSize.y * grid.HubExitCells);

    private void OnEnable() { if (player != null) player.Died += OnDeath; }
    private void Start()
    {
        DockPosition = grid.SnapToCell(transform.position);
        transform.position = DockPosition;
    }
    private void OnDisable()
    {
        if (player != null) player.Died -= OnDeath;
        launch?.Kill();
        launch = null;
        if(reactiveFlight!=null){StopCoroutine(reactiveFlight);reactiveFlight=null;}
        FindFirstObjectByType<SuperUpgradeMenu>()?.CancelLaunch();
        IsLaunching = false;
        IsReactiveBoosting = false;
        if (player != null) player.IsHubLaunching = false;
    }
    public bool RequestLaunch()
    {
        if (!isActiveAndEnabled || !IsDocked || IsLaunching || movement.IsMoving || Time.timeScale <= 0 ||
            (shop != null && shop.IsOpen) || (workshop != null && workshop.BlocksMovement)||(scanSelection!=null&&scanSelection.IsOpen)||(view!=null&&view.PilotSelectionOpen)) return false;
        if(itemDraft==null)itemDraft=GetComponent<RunItemDraft>();
        if(itemDraft!=null&&itemDraft.InterceptLaunch())return true;
        IsLaunching = true;
        player.IsHubLaunching = true;
        player.BeginRun();
        view.BeginDeparture();
        world.BeginDeparture();
        launch = DOTween.Sequence();
        launch.Append(world.OpenAirlock());
        launch.Append(transform.DOMove(ExitPosition, launchDuration).SetEase(Ease.InOutQuad));
        // Clear the ramp first, then move the floor, shell and airlock away as one unit.
        launch.Append(world.CreateDepartureMotion());
        launch.OnComplete(CompleteDeparture);
        return true;
    }
    private void CompleteDeparture()
    {
        launch = null;
        transform.position = grid.SnapToCell(ExitPosition);
        IsLaunching = false;
        world.gameObject.SetActive(false);
        view.EndDeparture();
        player.CompleteRunStart(true);
        var superMenu=FindFirstObjectByType<SuperUpgradeMenu>();
        if(superMenu!=null)
        {
            IsLaunching=true;player.IsHubLaunching=true;
            if(superMenu.BeginLaunch(CompleteReactiveStart))return;
            IsLaunching=false;player.IsHubLaunching=false;
        }
    }
    private void CompleteReactiveStart(int meters)
    {
        if(player==null||player.IsDead){IsLaunching=false;return;}
        int cells=Mathf.Clamp(Mathf.RoundToInt(meters/grid.CellSize.y),Mathf.CeilToInt(500/grid.CellSize.y),Mathf.FloorToInt(2000/grid.CellSize.y));
        Vector3 target=grid.SnapToCell(transform.position+Vector3.down*(cells*grid.CellSize.y));
        Camera.main?.GetComponent<CameraFollow>()?.Shake(.3f,.3f);
        IsReactiveBoosting=true;
        reactiveFlight=StartCoroutine(FlyReactive(target));
    }
    private IEnumerator FlyReactive(Vector3 target)
    {
        float elapsed=0;float total=Vector3.Distance(transform.position,target);
        while(transform.position.y>target.y+.001f)
        {
            if(Time.timeScale>0&&!grid.HasVisiblePendingCells())
            {
                elapsed+=Time.deltaTime;
                float remaining=transform.position.y-target.y;
                float acceleration=Mathf.SmoothStep(.12f,1,Mathf.Clamp01(elapsed/.8f));
                float braking=Mathf.Lerp(.2f,1,Mathf.Clamp01(remaining/Mathf.Min(total,grid.CellSize.y*8)));
                // Cap distance per rendered frame so streaming can keep up even at low FPS.
                float step=Mathf.Min(remaining,Mathf.Min(grid.CellSize.y*1.25f,grid.CellSize.y*55f*Time.deltaTime*acceleration*braking));
                // Clear the rock as the drill reaches it, slightly ahead of the cabin.
                var oldCell=grid.CellAt(transform.position+Vector3.down*grid.CellSize.y*.45f);transform.position+=Vector3.down*step;
                player.RefreshReactiveDepth();
                var newCell=grid.CellAt(transform.position+Vector3.down*grid.CellSize.y*.45f);
                for(int y=oldCell.y;y>=newCell.y;y--)grid.OpenBoostCell(grid.WorldAt(new Vector2Int(newCell.x,y)),true);
            }
            yield return null;
        }
        reactiveFlight=null;transform.position=target;player.RefreshReactiveDepth();grid.OpenBoostCell(target);
        var chaser=FindFirstObjectByType<ChazerController>();if(chaser!=null)chaser.StartFromBoost(target);
        IsReactiveBoosting=false;IsLaunching=false;player.IsHubLaunching=false;
        Camera.main?.GetComponent<CameraFollow>()?.Shake(.22f,.32f);
    }
    private void OnDeath()
    {
        launch?.Kill();
        launch = null;
        if(reactiveFlight!=null){StopCoroutine(reactiveFlight);reactiveFlight=null;}
        FindFirstObjectByType<SuperUpgradeMenu>()?.CancelLaunch();
        IsLaunching = false;
        IsReactiveBoosting = false;
        player.IsHubLaunching = false;
        world.gameObject.SetActive(false);
        view.EndDeparture();
    }
}
