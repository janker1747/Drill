using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Responds on touch-down so fast directional taps use the normal movement buffer.</summary>
public sealed class MobileArrowButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [SerializeField] private MobileArrowControls controls;
    [SerializeField] private Vector2Int direction;
    [SerializeField] private MobileArrowGraphic arrow;
    private int? pointerId;
    internal Vector2Int Direction => direction;
    public void OnPointerDown(PointerEventData data)
    {
        if(data.button!=PointerEventData.InputButton.Left||pointerId.HasValue)return;
        pointerId=data.pointerId;
        if(arrow!=null)arrow.Pressed=true;
        controls?.Step(direction);
    }
    public void OnPointerUp(PointerEventData data){if(pointerId==data.pointerId)Release();}
    public void OnPointerExit(PointerEventData data){if(pointerId==data.pointerId)Release();}
    private void OnDisable()=>Release();
    private void Release()
    {
        if(!pointerId.HasValue)return;
        pointerId=null;
        if(arrow!=null)arrow.Pressed=false;
        controls?.Release(direction);
    }
}

