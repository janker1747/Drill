using DG.Tweening;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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
    private MobileArrowControls touchControls;
    private DeferredWorkstationArt workstationArt;
    public bool IsLaunching { get; private set; }
    public bool IsReactiveBoosting { get; private set; }
    public bool IsDocked => player != null && player.CanUpgrade;
    public bool BlocksManualInput => IsDocked || IsLaunching;
    public Vector3 DockPosition { get; private set; }
    public Vector3 ExitPosition => DockPosition + Vector3.down * (grid.CellSize.y * grid.HubExitCells);

    private void OnEnable() { if (player != null) player.Died += OnDeath; }
    private void Start()
    {
        // The authoring scene may hide the UI to inspect the dock and pilot.
        // The actual hub, shop and starter choice need their Canvas on at runtime.
        if(view!=null)
        {
            var canvases=view.GetComponentsInParent<Canvas>(true);
            if(canvases.Length>0)canvases[canvases.Length-1].gameObject.SetActive(true);
        }
        touchControls=FindFirstObjectByType<MobileArrowControls>(FindObjectsInactive.Include);
        workstationArt=FindFirstObjectByType<DeferredWorkstationArt>(FindObjectsInactive.Include);
        DockPosition = grid.SnapToCell(transform.position);
        transform.position = DockPosition;
    }
    private void Update(){if(Input.GetKeyDown(KeyCode.Space))TryLaunchFromKeyboard();}
    public bool TryLaunchFromKeyboard()
    {
        if(Application.isMobilePlatform||(touchControls!=null&&touchControls.IsSupported))return false;
        var pause=player!=null?player.GetComponent<RunPauseController>():null;
        if(pause!=null&&pause.Reasons!=RunPauseReason.None)return false;
        var selected=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
        if(selected!=null&&(selected.GetComponentInParent<TMPro.TMP_InputField>()!=null||selected.GetComponentInParent<InputField>()!=null))return false;
        return RequestLaunch();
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
        if (!FirstRunTutorial.AllowsLaunch) return false;
        if (!isActiveAndEnabled || !IsDocked || IsLaunching || movement.IsMoving || Time.timeScale <= 0 ||
            (shop != null && shop.IsOpen) || (workshop != null && workshop.BlocksMovement) ||
            (scanSelection != null && scanSelection.IsOpen) || (view != null && view.DockWindowOpen) ||
            (workstationArt != null && workstationArt.IsShowing)) return false;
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
        float metersPerCell = grid.CellSize.y * PlayerSystem.DepthMetersPerWorldUnit;
        int cells = Mathf.Clamp(Mathf.RoundToInt(meters / metersPerCell),
            Mathf.CeilToInt(500 / metersPerCell), Mathf.FloorToInt(2000 / metersPerCell));
        Vector3 target=grid.SnapToCell(transform.position+Vector3.down*(cells*grid.CellSize.y));
        Camera.main?.GetComponent<CameraFollow>()?.Shake(.06f,.18f);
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
                float acceleration=Mathf.SmoothStep(.2f,1,Mathf.Clamp01(elapsed/.55f));
                float braking=Mathf.SmoothStep(.28f,1,Mathf.Clamp01(remaining/Mathf.Min(total,grid.CellSize.y*10)));
                // Cap distance per rendered frame so streaming can keep up even at low FPS.
                float step=Mathf.Min(remaining,Mathf.Min(grid.CellSize.y*1.5f,grid.CellSize.y*70f*Time.deltaTime*acceleration*braking));
                // Clear the rock as the drill reaches it, slightly ahead of the cabin.
                var oldCell=grid.CellAt(transform.position+Vector3.down*grid.CellSize.y*.45f);transform.position+=Vector3.down*step;
                player.RefreshReactiveDepth();
                var newCell=grid.CellAt(transform.position+Vector3.down*grid.CellSize.y*.45f);
                for(int y=oldCell.y;y>=newCell.y;y--)grid.OpenBoostCell(grid.WorldAt(new Vector2Int(newCell.x,y)),y%3==0);
            }
            yield return null;
        }
        reactiveFlight=null;transform.position=target;player.RefreshReactiveDepth();grid.OpenBoostCell(target);
        var chaser=FindFirstObjectByType<ChazerController>();if(chaser!=null)chaser.StartFromBoost(target);
        IsReactiveBoosting=false;IsLaunching=false;player.IsHubLaunching=false;
        Camera.main?.GetComponent<CameraFollow>()?.Shake(.07f,.22f);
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
