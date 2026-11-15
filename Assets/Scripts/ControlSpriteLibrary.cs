using UnityEngine;

/// <summary>Shared, scene-referenced frames from the keyboard and cursor sheets.</summary>
[CreateAssetMenu(menuName="Drill/Control sprites")]
public sealed class ControlSpriteLibrary : ScriptableObject
{
    [SerializeField] private Sprite[] up,down,left,right;
    [SerializeField] private Sprite[] swipeHand,crosshair,brackets;

    public Sprite Key(Vector2 direction,bool pressed)
    {
        var frames=Mathf.Abs(direction.x)>Mathf.Abs(direction.y)
            ? (direction.x<0?left:right) : (direction.y<0?down:up);
        return Frame(frames,pressed?1:0);
    }
    public Sprite Hand(bool pressed)=>Frame(swipeHand,pressed?1:0);
    public Sprite Crosshair(float seconds)=>Frame(crosshair,Mathf.FloorToInt(seconds*8f));
    public Sprite Brackets(float seconds)=>Frame(brackets,Mathf.FloorToInt(seconds*4f));
    private static Sprite Frame(Sprite[] frames,int index)
        =>frames!=null&&frames.Length>0?frames[index%frames.Length]:null;
}
