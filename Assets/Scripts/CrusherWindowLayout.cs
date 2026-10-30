using UnityEngine;

// Local design units are pixels; fit the window inside the screen safe area.
[ExecuteAlways]
public sealed class CrusherWindowLayout : MonoBehaviour
{
    [SerializeField] private RectTransform design, title, depth, stage, reward, continueButton;
    private Vector2 lastSize;
    private Rect lastSafeArea;
    private void OnEnable()=>Refresh();
    private void LateUpdate()=>Refresh();
    private void OnRectTransformDimensionsChange()=>Refresh();
    public void Refresh()
    {
        if(design==null)return;
        var host=(RectTransform)transform;
        Vector2 size=host.rect.size; Rect safe=Screen.safeArea;
        if(size==lastSize&&safe==lastSafeArea)return;
        lastSize=size;lastSafeArea=safe;
        float sw=Mathf.Max(1,Screen.width),sh=Mathf.Max(1,Screen.height);
        Vector2 available=new(size.x*safe.width/sw,size.y*safe.height/sh);
        bool wide=available.x>available.y*1.2f;
        Vector2 dimensions=wide?new(440,240):new(240,400);
        design.sizeDelta=dimensions;
        design.anchoredPosition=new Vector2(((safe.center.x/sw)-.5f)*size.x,((safe.center.y/sh)-.5f)*size.y);
        float scale=Mathf.Min(available.x/dimensions.x,available.y/dimensions.y)*.96f;
        design.localScale=Vector3.one*Mathf.Max(.01f,scale);
        title.anchoredPosition=new(0,wide?95:173);
        depth.anchoredPosition=new(0,wide?74:146);
        stage.anchoredPosition=wide?new(-100,-23):new(0,15);
        stage.localScale=Vector3.one*(wide?.72f:1f);
        reward.anchoredPosition=wide?new(106,9):new(0,-123);
        reward.sizeDelta=wide?new(184,66):new(210,66);
        continueButton.anchoredPosition=wide?new(106,-64):new(0,-175);
        continueButton.sizeDelta=wide?new(184,29):new(210,29);
    }
}
