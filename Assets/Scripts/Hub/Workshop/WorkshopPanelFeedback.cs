using UnityEngine;
using UnityEngine.EventSystems;

// Installed only on workshop buttons, so other menus retain their event routing.
[RequireComponent(typeof(CrusherPixelPanel))]
public sealed class WorkshopPanelFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    private CrusherPixelPanel panel;
    private bool hovered,focused,pressed;
    private void Awake()=>panel=GetComponent<CrusherPixelPanel>();
    private void Refresh(){if(panel!=null)panel.SetWorkshopFeedback(hovered,focused,pressed);}
    public void OnPointerEnter(PointerEventData e){hovered=true;Refresh();}
    public void OnPointerExit(PointerEventData e){hovered=pressed=false;Refresh();}
    public void OnPointerDown(PointerEventData e){pressed=e.button==PointerEventData.InputButton.Left;Refresh();}
    public void OnPointerUp(PointerEventData e){pressed=false;Refresh();}
    public void OnSelect(BaseEventData e){focused=true;Refresh();}
    public void OnDeselect(BaseEventData e){focused=pressed=false;Refresh();}
    private void OnDisable(){hovered=focused=pressed=false;Refresh();}
}
