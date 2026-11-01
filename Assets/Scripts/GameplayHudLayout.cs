using UnityEngine;

/// <summary>Shared safe-area slots for the pause button and pursuit/effect indicators.</summary>
public static class GameplayHudLayout
{
    public static void GetSlots(Rect area,out Rect pursuit,out Rect buffs,out Rect debuffs)
    {
        Rect safe=MenuViewport.Inset(area,12);
        float pause=Mathf.Clamp(safe.width*.105f,70f,110f);
        float scale=Mathf.Max(.1f,Mathf.Min(safe.width*.30f/160f,safe.height*.08f/42f));
        float top=safe.yMax-pause*2.55f-12f;
        float width=160f*scale,height=42f*scale;
        pursuit=new Rect(safe.xMin,top-height,width,height);
        float effectsLeft=pursuit.xMax+12f;
        float effectsRight=safe.xMax-safe.width*.17f-12f;
        float effectsWidth=Mathf.Max(1f,effectsRight-effectsLeft);
        float buffsHeight=Mathf.Clamp(safe.height*.075f,72f,150f);
        buffs=new Rect(effectsLeft,top-buffsHeight,effectsWidth,buffsHeight);
        float debuffHeight=Mathf.Min(safe.height*.12f,90f);
        debuffs=new Rect(effectsLeft,buffs.yMin-8f-debuffHeight,effectsWidth,debuffHeight);
    }
}
