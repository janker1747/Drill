using System;
using UnityEngine;

/// <summary>One brief white silhouette and a bounded real-time hit pulse, without moving the player.</summary>
[DefaultExecutionOrder(300), DisallowMultipleComponent]
[RequireComponent(typeof(PlayerSystem),typeof(RunPauseController))]
public sealed class PlayerHitFeedback:MonoBehaviour
{
    [Serializable] public sealed class Part
    {
        public SpriteRenderer source,overlay;
    }
    [SerializeField] private PlayerSystem player;
    [SerializeField] private RunPauseController pause;
    [SerializeField] private Part[] parts=Array.Empty<Part>();
    [SerializeField,Min(.01f)] private float flashDuration=.075f;
    [SerializeField,Min(0f)] private float flashHold=.02f;
    [SerializeField,Range(.1f,1f)] private float hitTimeMultiplier=.25f;
    [SerializeField,Min(0f)] private float slowdownHold=.05f;
    [SerializeField,Min(.001f)] private float slowdownRecovery=.1f;
    [SerializeField,Min(0f)] private float slowdownCooldown=.22f;
    private float flashRemaining,cooldownRemaining;
    private int triggeredFrame=-1;
    public bool IsFlashing=>flashRemaining>0;
    public float FlashStrength {get;private set;}
    private void Awake()
    {
        if(player==null)player=GetComponent<PlayerSystem>();
        if(pause==null)pause=GetComponent<RunPauseController>();
    }
    private void OnEnable()
    {
        if(player!=null){player.Damaged+=OnDamaged;player.Died+=OnDeath;}
        ApplyFlash(0);
    }
    private void OnDisable()
    {
        if(player!=null){player.Damaged-=OnDamaged;player.Died-=OnDeath;}
        flashRemaining=cooldownRemaining=0;ApplyFlash(0);pause?.CancelHitSlowdown();
    }
    private void OnDamaged()
    {
        triggeredFrame=Time.frameCount;flashRemaining=flashDuration;ApplyFlash(1);
        if(player.IsDead){pause?.CancelHitSlowdown();return;}
        if(player.IsPlaying&&cooldownRemaining<=0&&pause!=null)
        {
            pause.PulseHitSlowdown(hitTimeMultiplier,slowdownHold,slowdownRecovery);
            cooldownRemaining=slowdownCooldown;
        }
    }
    private void OnDeath()=>pause?.CancelHitSlowdown();
    private void LateUpdate()
    {
        // Damage may arrive in Chazer's LateUpdate; retain one full-white render
        // even on a slow frame, while copying the latest animated source sprites.
        if(triggeredFrame==Time.frameCount){ApplyFlash(FlashStrength);return;}
        Advance(Time.unscaledDeltaTime);
    }
    private void Advance(float seconds)
    {
        if(seconds<=0)return;
        if(cooldownRemaining>0)cooldownRemaining=Mathf.Max(0,cooldownRemaining-seconds);
        if(flashRemaining<=0)return;
        flashRemaining=Mathf.Max(0,flashRemaining-seconds);
        float fadeDuration=Mathf.Max(.001f,flashDuration-flashHold);
        ApplyFlash(Mathf.Clamp01(flashRemaining/fadeDuration));
    }
    private void ApplyFlash(float strength)
    {
        FlashStrength=strength;
        for(int i=0;i<parts.Length;i++)
        {
            var part=parts[i];if(part.source==null||part.overlay==null)continue;
            bool visible=strength>0&&part.source.enabled&&part.source.gameObject.activeInHierarchy;
            part.overlay.enabled=visible;
            if(!visible)continue;
            // Original sprite animation, materials, tint and property blocks stay intact.
            part.overlay.sprite=part.source.sprite;
            part.overlay.flipX=part.source.flipX;part.overlay.flipY=part.source.flipY;
            part.overlay.color=new Color(1,1,1,strength*part.source.color.a);
        }
    }
}
