using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Responds on touch-down so fast directional taps use the normal movement buffer.</summary>
public sealed class MobileArrowButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [SerializeField] private MobileArrowControls controls;
    [SerializeField] private Vector2Int direction;
    [SerializeField] private MobileArrowGraphic arrow;
    public void OnPointerDown(PointerEventData data)
    {if(data.button!=PointerEventData.InputButton.Left)return;if(arrow!=null)arrow.Pressed=true;controls?.Step(direction);}
    public void OnPointerUp(PointerEventData data){if(arrow!=null)arrow.Pressed=false;}
    public void OnPointerExit(PointerEventData data){if(arrow!=null)arrow.Pressed=false;}
    private void OnDisable(){if(arrow!=null)arrow.Pressed=false;}
}

