using UnityEngine;

/// <summary>Connects editable mounted art to the actual six-slot run inventory.</summary>
[DefaultExecutionOrder(20)]
public sealed class PassiveItemLoadout:MonoBehaviour
{
    private RunItemController items;
    private PassiveItemVisual[] visuals;
    private void Awake()
    {
        items=GetComponentInParent<RunItemController>();
        visuals=GetComponentsInChildren<PassiveItemVisual>(true);
        foreach(var visual in visuals)visual.Bind(items);
        Refresh();
    }
    private void OnEnable()
    {
        if(items==null)return;
        items.Changed+=Refresh;items.ItemActivated+=Activated;Refresh();
    }
    private void OnDisable(){if(items!=null){items.Changed-=Refresh;items.ItemActivated-=Activated;}}
    private void Refresh()
    {
        if(visuals==null)return;
        foreach(var visual in visuals)
        {
            var slot=items!=null?items.Inventory.Find(visual.ItemNumber):null;
            bool equipped=slot!=null&&!items.Player.IsDead;
            if(equipped)visual.SetStatOnly(slot.Definition.IsStatAttachment);
            visual.gameObject.SetActive(equipped);
        }
    }
    private void Activated(int number)
    {
        foreach(var visual in visuals)if(visual.ItemNumber==number&&visual.isActiveAndEnabled)visual.Pulse();
    }
}
