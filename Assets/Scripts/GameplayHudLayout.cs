using UnityEngine;

/// <summary>Shared safe-area slots for the pause button and pursuit/effect indicators.</summary>
public static class GameplayHudLayout
{
    public static readonly Vector2 LoadoutSize = new(248f, 94f);

    public static Rect FooterArea(RectTransform host) => MenuViewport.Inset(MenuViewport.SafeRect(host),12);

    public static float FooterHeight(Rect safe) => Mathf.Min(2f * LoadoutSize.y,
        Mathf.Min(safe.width * .36f * LoadoutSize.y / LoadoutSize.x, safe.height * .205f));

    public static Rect PursuitFooterSlot(Rect safe)
    {
        float height = FooterHeight(safe);
        float left = safe.xMin + safe.width * .40f;
        float right = safe.xMax - height - 12f;
        return Rect.MinMaxRect(left, safe.yMin, Mathf.Max(left + 1f, right), safe.yMin + height);
    }

    public static void GetEffectSlots(Rect area,out Rect buffs,out Rect debuffs)
    {
        Rect safe=MenuViewport.Inset(area,12);
        float scale=Mathf.Max(.1f,Mathf.Min(safe.width*.30f/160f,safe.height*.08f/42f));
        // Leave space for the move counter, which still occupies the upper left.
        float top=safe.yMax-Mathf.Clamp(safe.width*.105f,70f,110f)*1.55f-12f;
        float effectsLeft=safe.xMin+160f*scale+12f;
        float effectsRight=safe.xMax-safe.width*.17f-12f;
        float effectsWidth=Mathf.Max(1f,effectsRight-effectsLeft);
        float buffsHeight=Mathf.Clamp(safe.height*.075f,72f,150f);
        buffs=new Rect(effectsLeft,top-buffsHeight,effectsWidth,buffsHeight);
        float debuffHeight=Mathf.Min(safe.height*.12f,90f);
        debuffs=new Rect(effectsLeft,buffs.yMin-8f-debuffHeight,effectsWidth,debuffHeight);
    }
}
