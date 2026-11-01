using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows the direct distance to the pursuer in grid-cell units.</summary>
public sealed class KatokProximityIndicator : MonoBehaviour
{
    [SerializeField] private ChazerController pursuer;
    [SerializeField] private PlayerSystem player;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private RectTransform panel;
    [SerializeField] private Image icon, dangerFill;
    [SerializeField] private TMP_Text label;
    [SerializeField, Min(1)] private float warningCells=12f, criticalCells=5f;
    private RectTransform host;
    private Vector2 lastSize;
    private Rect lastSafe;
    private int displayedMeters=-1;
    private bool shown;
    private bool displayedWarning;
    private KatokPressure pressure;

    private void Awake()
    {
        host=(RectTransform)transform;
        if(player==null)player=FindFirstObjectByType<PlayerSystem>();
        if(movement==null&&player!=null)movement=player.GetComponent<PlayerMovement>();
        if(pursuer==null)pursuer=FindFirstObjectByType<ChazerController>();
        if(pursuer!=null)pressure=pursuer.GetComponent<KatokPressure>();
        SetVisible(false);
    }
    private void OnDisable()=>SetVisible(false);
    private void LateUpdate()
    {
        if(panel==null||player==null||movement==null||pursuer==null)return;
        bool visible=player.IsPlaying&&!player.IsDead&&pursuer.isActiveAndEnabled&&pursuer.IsChasing;
        SetVisible(visible);if(!visible)return;
        Rect safe=MenuViewport.SafeRect(host);
        if(lastSize!=host.rect.size||lastSafe!=safe)Layout(safe);
        Vector3 delta=movement.ProgressPosition-pursuer.transform.position;
        Vector2 cell=movement.CellSize;
        float distance=new Vector2(delta.x/Mathf.Max(.001f,cell.x),delta.y/Mathf.Max(.001f,cell.y)).magnitude;
        // World units are the same metres used by the depth counter.
        int meters=Mathf.CeilToInt(((Vector2)delta).magnitude);
        bool alert=pressure!=null&&(pressure.IsWarning||pressure.IsBoosting);
        if(meters!=displayedMeters||alert!=displayedWarning){displayedMeters=meters;displayedWarning=alert;label.SetText(alert?"КАТОК!  {0} Мт":"КАТОК  {0} Мт",meters);}
        float danger=1f-Mathf.Clamp01(distance/Mathf.Max(1f,warningCells));
        Color tint=alert||distance<=criticalCells?new Color32(255,75,53,255):distance<=warningCells?new Color32(255,185,49,255):new Color32(83,218,238,255);
        label.color=tint;
        if(dangerFill!=null){dangerFill.rectTransform.anchorMax=new Vector2(Mathf.Max(.06f,danger),1f);dangerFill.color=tint;}
        if(icon!=null)
        {
            float pulse=alert||distance<=criticalCells?.75f+.25f*Mathf.Sin(Time.unscaledTime*8f):1f;
            icon.color=new Color(1f,pulse,pulse,1f);
            icon.rectTransform.localScale=Vector3.one*(alert||distance<=criticalCells?1f+.06f*(1f-pulse):1f);
        }
    }
    private void SetVisible(bool value)
    {
        if(panel!=null&&panel.gameObject.activeSelf!=value)panel.gameObject.SetActive(value);
        if(shown==value)return;shown=value;if(!value)displayedMeters=-1;
    }
    private void Layout(Rect safe)
    {
        lastSize=host.rect.size;lastSafe=safe;
        GameplayHudLayout.GetSlots(safe,out Rect slot,out _,out _);
        float scale=slot.width/160f;
        MenuViewport.Pin(panel,new Vector2(.5f,.5f),new Vector2(0,1),
            new Vector2(slot.xMin,slot.yMax),new Vector2(160,42));
        panel.localScale=Vector3.one*scale;
    }
}
