using UnityEngine;

/// <summary>Fits authored modal art inside the visible area, including simulator insets.</summary>
[ExecuteAlways,RequireComponent(typeof(RectTransform))]
public sealed class SuperCanvasSafeArea : MonoBehaviour
{
    private Rect previous;
    private void OnEnable(){previous=default;Refresh();}
    private void OnRectTransformDimensionsChange(){previous=default;}
    private void LateUpdate()=>Refresh();
    private void Refresh()
    {
        var target=(RectTransform)transform;var host=target.parent as RectTransform;if(host==null)return;
        Rect safe=MenuViewport.SafeRect(host);safe=MenuViewport.Inset(safe,Mathf.Min(safe.width,safe.height)*.015f);
        if(safe==previous)return;MenuViewport.Pin(target,new Vector2(.5f,.5f),new Vector2(.5f,.5f),safe.center,safe.size);previous=safe;
    }
}
