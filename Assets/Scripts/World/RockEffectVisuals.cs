using UnityEngine;

public sealed class RockEffectVisuals:MonoBehaviour
{
    [SerializeField] private SpriteRenderer[] puddles,pulses;
    private float[] puddleLife,pulseLife;
    private Color[] pulseColors;
    private int nextPuddle,nextPulse;
    private void Awake(){puddleLife=new float[puddles.Length];pulseLife=new float[pulses.Length];pulseColors=new Color[pulses.Length];Clear();}
    public int Puddle(Vector3 position,float duration)
    {if(puddles==null||puddles.Length==0)return -1;int i=nextPuddle;nextPuddle=(nextPuddle+1)%puddles.Length;puddleLife[i]=duration;puddles[i].transform.position=new(position.x,position.y,.05f);puddles[i].color=Color.white;puddles[i].gameObject.SetActive(true);return i;}
    public void SpendPuddle(int index)
    {if(index>=0&&index<puddles.Length&&puddles[index]!=null)puddles[index].color=new Color(1,1,1,.3f);}
    public void HidePuddle(int index)
    {if(index>=0&&index<puddles.Length&&puddles[index]!=null){puddleLife[index]=0;puddles[index].gameObject.SetActive(false);}}
    public void Pulse(Vector3 position,Color color)
    {int i=nextPulse;nextPulse=(nextPulse+1)%pulses.Length;pulseLife[i]=.22f;pulseColors[i]=color;pulses[i].transform.position=new(position.x,position.y,0);pulses[i].color=color;pulses[i].gameObject.SetActive(true);}
    private void Update()
    {
        float dt=Time.deltaTime;
        for(int i=0;i<puddleLife.Length;i++)if(puddleLife[i]>0){puddleLife[i]=Mathf.Max(0,puddleLife[i]-dt);if(puddleLife[i]==0)puddles[i].gameObject.SetActive(false);}
        for(int i=0;i<pulseLife.Length;i++)if(pulseLife[i]>0){pulseLife[i]=Mathf.Max(0,pulseLife[i]-dt);var c=pulseColors[i];c.a=pulseLife[i]/.22f;pulses[i].color=c;if(pulseLife[i]==0)pulses[i].gameObject.SetActive(false);}
    }
    public void Clear()
    {if(puddleLife!=null)System.Array.Clear(puddleLife,0,puddleLife.Length);if(pulseLife!=null)System.Array.Clear(pulseLife,0,pulseLife.Length);foreach(var r in puddles)if(r!=null)r.gameObject.SetActive(false);foreach(var r in pulses)if(r!=null)r.gameObject.SetActive(false);}
}
