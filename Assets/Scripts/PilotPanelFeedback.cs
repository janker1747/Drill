using UnityEngine;

/// <summary>Small, reused pixel indicators on the drill for charge and panel movement.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(PlayerMovement))]
public sealed class PilotPanelFeedback : MonoBehaviour
{
    private PlayerMovement movement;
    private PlayerSystem player;
    private readonly SpriteRenderer[] charge=new SpriteRenderer[3];
    private readonly SpriteRenderer[] exhaust=new SpriteRenderer[2];
    private static Sprite pixel;
    private static Sprite Pixel
    {
        get
        {
            if(pixel!=null)return pixel;
            var t=new Texture2D(6,6,TextureFormat.RGBA32,false);t.filterMode=FilterMode.Point;t.wrapMode=TextureWrapMode.Clamp;
            var c=new Color32[36];for(int y=0;y<6;y++)for(int x=0;x<6;x++)c[y*6+x]=(x==0||y==0||x==5||y==5)?new Color32(10,30,47,255):new Color32(255,255,255,255);
            t.SetPixels32(c);t.Apply();pixel=Sprite.Create(t,new Rect(0,0,6,6),new Vector2(.5f,.5f),6);return pixel;
        }
    }
    private void Awake()
    {
        movement=GetComponent<PlayerMovement>();player=GetComponent<PlayerSystem>();
        var existing=GetComponentInChildren<SpriteRenderer>();
        for(int i=0;i<charge.Length;i++)charge[i]=Create("Pilot charge "+i,new Vector3((i-1)*.4f,.8f,-.2f),new Vector3(.3f,.3f,1),existing);
        for(int i=0;i<exhaust.Length;i++)exhaust[i]=Create("Panel exhaust "+i,new Vector3(i==0?-.65f:.65f,1.2f,-.2f),new Vector3(.22f,.7f,1),existing);
    }
    private SpriteRenderer Create(string label,Vector3 position,Vector3 scale,SpriteRenderer reference)
    {
        var obj=new GameObject(label);obj.transform.SetParent(transform,false);obj.transform.localPosition=position;obj.transform.localScale=scale;
        var s=obj.AddComponent<SpriteRenderer>();s.sprite=Pixel;if(reference!=null){s.sortingLayerID=reference.sortingLayerID;s.sortingOrder=reference.sortingOrder+20;}
        s.enabled=false;return s;
    }
    private void LateUpdate()
    {
        bool active=player==null||(!player.IsDead&&player.IsPlaying);
        float glow=.7f+.3f*Mathf.Sin(Time.time*8);
        for(int i=0;i<charge.Length;i++){charge[i].enabled=active&&i<movement.PilotCharge;charge[i].color=new Color(.2f,.9f,1,glow);}
        for(int i=0;i<exhaust.Length;i++){exhaust[i].enabled=active&&movement.IsDashing;exhaust[i].color=movement.IsPiercingDash?new Color(.2f,.9f,1,glow):new Color(1,.65f,.2f,glow);}
    }
}
