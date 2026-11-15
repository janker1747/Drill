using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Scene-authored touch controls, disabled until explicitly enabled by the player.</summary>
public sealed class MobileArrowControls : MonoBehaviour
{
    private const string PreferenceKey="controls.touchArrows";
    [SerializeField] private GameObject arrows;
    [SerializeField] private RectTransform left,right,down;
    [SerializeField] private bool previewMobileInEditor;
    private PlayerSystem player;
    private RunPauseController pause;
    private PlayerMovement movement;
    private RectTransform host;
    private bool supported,enabledByPlayer;
    private Vector2 lastSize;
    private Rect lastSafe;
    public bool IsSupported=>supported;
    public bool EnabledByPlayer=>enabledByPlayer;
    private readonly Vector3[] controlCorners=new Vector3[4];
    public bool OverlapsControls(RectTransform destination,Rect bounds)
    {
        if(!supported||!enabledByPlayer)return false;
        return Overlaps(left,destination,bounds)||Overlaps(right,destination,bounds)||Overlaps(down,destination,bounds);
    }
    private bool Overlaps(RectTransform control,RectTransform destination,Rect bounds)
    {
        if(control==null)return false;
        control.GetWorldCorners(controlCorners);
        var low=destination.InverseTransformPoint(controlCorners[0]);
        var high=destination.InverseTransformPoint(controlCorners[2]);
        return bounds.Overlaps(Rect.MinMaxRect(low.x-8,low.y-8,high.x+8,high.y+8));
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern int DrillIsMobilePhone();
#endif
    private void Awake()
    {
#if UNITY_EDITOR
        supported=previewMobileInEditor;
#elif UNITY_WEBGL
        supported=DrillIsMobilePhone()!=0;
#else
        supported=Application.isMobilePlatform;
#endif
        enabledByPlayer=PlayerPrefs.GetInt(PreferenceKey,0)!=0;
        player=FindFirstObjectByType<PlayerSystem>();
        if(player!=null){pause=player.GetComponent<RunPauseController>();movement=player.GetComponent<PlayerMovement>();}
        host=transform as RectTransform;
        arrows.SetActive(false);
    }
    public void SetEnabledByPlayer(bool value)
    {enabledByPlayer=value;PlayerPrefs.SetInt(PreferenceKey,value?1:0);PlayerPrefs.Save();RefreshVisibility();}
    private void Update()
    {
        if(host!=null&&(host.rect.size!=lastSize||Screen.safeArea!=lastSafe))Layout();
        RefreshVisibility();
    }
    private void RefreshVisibility()
    {
        if(arrows==null)return;
        bool visible=supported&&enabledByPlayer&&player!=null&&player.IsPlaying&&!player.IsDead&&!player.IsHubLaunching&&
            Time.timeScale>0&&(pause==null||pause.Reasons==RunPauseReason.None);
        if(arrows.activeSelf!=visible)arrows.SetActive(visible);
    }
    public void Step(Vector2Int direction)
    {
        if(arrows==null||!arrows.activeInHierarchy||movement==null)return;
        movement.SetScreenDirectionHeld(direction,true);
        movement.RequestScreenStep(direction);
    }
    internal void Release(Vector2Int direction)=>movement?.SetScreenDirectionHeld(direction,false);
    private void Layout()
    {
        lastSize=host.rect.size;lastSafe=Screen.safeArea;
        var safe=MenuViewport.Inset(MenuViewport.SafeRect(host),12);
        float side=Mathf.Min(safe.width*.21f,safe.height*.13f);
        side=Mathf.Max(1,side);
        Position(left,safe,.20f,.30f,side);Position(right,safe,.80f,.30f,side);Position(down,safe,.50f,.16f,side);
    }
    private static void Position(RectTransform r,Rect safe,float x,float y,float size)
    {MenuViewport.Pin(r,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(safe.xMin+safe.width*x,safe.yMin+safe.height*y),Vector2.one*size);}
}

