using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

/// <summary>Bounded 2D audio voices, with distance/rock attenuation for world events.</summary>
[DisallowMultipleComponent]
public sealed class GameAudio : MonoBehaviour
{
    [SerializeField] private AudioClip[] footsteps,digging,impacts,explosions,clicks,machines,boosts;
    [SerializeField] private AudioClip warning,lowHealth,damage,death,level,power,shield,ambient;
    [SerializeField] private AudioClip runMusic,menuMusic,itemChoiceMusic;
    [SerializeField] private string runMusicAddress;
    private AsyncOperationHandle<AudioClip> runMusicHandle;
    private bool runMusicRequested;
    private int runMusicRequestFrame=-1;
    private float nextMusicRetry;
    [SerializeField,Range(0,1)] private float effectsVolume=.36f;
    [SerializeField,Range(0,1)] private float ambienceVolume=.055f;
    [SerializeField,Range(0,1)] private float musicVolume=.045f;
    [SerializeField,Range(0,1)] private float menuMusicVolume=.05f;
    [SerializeField,Range(0,1)] private float itemChoiceMusicVolume=.045f;
    [SerializeField,Range(4,12)] private int voiceCount=8;
    private AudioSource[] voices;
    private int[] priorities;
    private AudioSource ambienceSource;
    private AudioSource musicSource;
    private AudioSource menuMusicSource;
    private AudioSource itemChoiceMusicSource;
    private bool musicPaused;
    private bool menuMusicPaused;
    private float musicSetting=1f,effectsSetting=1f;
    public float MusicSetting => musicSetting;
    public float EffectsSetting => effectsSetting;
    public void SetMusicSetting(float value){musicSetting=Mathf.Clamp01(value);PlayerPrefs.SetFloat("audio.music",musicSetting);}
    public void SetEffectsSetting(float value){effectsSetting=Mathf.Clamp01(value);PlayerPrefs.SetFloat("audio.effects",effectsSetting);}
    private readonly System.Random random=new System.Random();
    private PlayerSystem player;
    private RunPauseController pauseController;
    private RunItemDraft itemDraft;
    private PlayerMovement movement;
    private PlayerRockEffects effects;
    private PlayerPursuitStatus status;
    private RockGridSpawner grid;
    private HubController hub;
    private ChazerController chaser;
    private KatokRunBonuses katok;
    private KatokPressure pressure;
    private Button[] buttons;
    private float lastStep=-100,lastBreak=-100,lastClick=-100,lastPower=-100,lastAlert=-100,lastBoostBreak=-100,lastReel=-100,nextPursuer,nextLowHealth,duckUntil;
    private int prevStep=-1,prevDig=-1,prevImpact=-1,prevExplosion=-1,prevClick=-1,prevMachine=-1,prevBoost=-1;
    private bool previousBoost,previousDash,previousWinding,previousFrozen,previousOverheat;
    public int VoiceLimit=>voices!=null?voices.Length:voiceCount;

    private void Awake()
    {
        musicSetting=Mathf.Clamp01(PlayerPrefs.GetFloat("audio.music",1f));effectsSetting=Mathf.Clamp01(PlayerPrefs.GetFloat("audio.effects",1f));
        player=FindFirstObjectByType<PlayerSystem>();
        if(player!=null){movement=player.GetComponent<PlayerMovement>();hub=player.GetComponent<HubController>();effects=player.GetComponent<PlayerRockEffects>();status=player.GetComponent<PlayerPursuitStatus>();pauseController=player.GetComponent<RunPauseController>();itemDraft=player.GetComponent<RunItemDraft>();}
        grid=FindFirstObjectByType<RockGridSpawner>();chaser=FindFirstObjectByType<ChazerController>();katok=FindFirstObjectByType<KatokRunBonuses>();pressure=chaser!=null?chaser.GetComponent<KatokPressure>():null;
        int count=Mathf.Clamp(voiceCount,4,12);voices=new AudioSource[count];priorities=new int[count];
        for(int i=0;i<count;i++){var a=gameObject.AddComponent<AudioSource>();a.playOnAwake=false;a.spatialBlend=0;a.loop=false;voices[i]=a;}
        ambienceSource=gameObject.AddComponent<AudioSource>();ambienceSource.playOnAwake=false;ambienceSource.spatialBlend=0;ambienceSource.loop=true;ambienceSource.clip=ambient;ambienceSource.volume=0;
        musicSource=gameObject.AddComponent<AudioSource>();musicSource.playOnAwake=false;musicSource.spatialBlend=0;musicSource.loop=true;musicSource.clip=runMusic;musicSource.volume=0;
        menuMusicSource=gameObject.AddComponent<AudioSource>();menuMusicSource.playOnAwake=false;menuMusicSource.spatialBlend=0;menuMusicSource.loop=true;menuMusicSource.clip=menuMusic;menuMusicSource.volume=0;
        itemChoiceMusicSource=gameObject.AddComponent<AudioSource>();itemChoiceMusicSource.playOnAwake=false;itemChoiceMusicSource.spatialBlend=0;itemChoiceMusicSource.loop=true;itemChoiceMusicSource.clip=itemChoiceMusic;itemChoiceMusicSource.volume=0;
    }
    private void Start()
    {
        if(player!=null){player.Damaged+=OnDamage;player.Died+=OnDeath;player.LevelChanged+=OnLevel;}
        if(movement!=null)movement.StepStarted+=OnStep;
        if(grid!=null){grid.RockDestroyed+=OnRock;grid.BoostRockBroken+=OnBoostRock;}
        if(effects!=null){effects.EffectApplied+=OnRockEffect;effects.ShieldHit+=OnShieldHit;}
        if(status!=null)status.Changed+=OnStatus;
        if(katok!=null){katok.RocketImpact+=OnRocket;katok.SpinStarted+=OnSpinStart;katok.ReelStopped+=OnReelStopped;katok.SpinResolved+=OnSpinResult;}
        if(pressure!=null)pressure.WarningStarted+=OnPressureWarning;
        buttons=FindObjectsByType<Button>(FindObjectsInactive.Include,FindObjectsSortMode.None);
        foreach(var b in buttons)if(b!=null)b.onClick.AddListener(OnClick);
    }
    private void OnDestroy()
    {
        if(runMusicHandle.IsValid()){runMusicHandle.Completed-=OnRunMusicLoaded;Addressables.Release(runMusicHandle);}
        if(player!=null){player.Damaged-=OnDamage;player.Died-=OnDeath;player.LevelChanged-=OnLevel;}
        if(movement!=null)movement.StepStarted-=OnStep;
        if(grid!=null){grid.RockDestroyed-=OnRock;grid.BoostRockBroken-=OnBoostRock;}
        if(effects!=null){effects.EffectApplied-=OnRockEffect;effects.ShieldHit-=OnShieldHit;}
        if(status!=null)status.Changed-=OnStatus;
        if(katok!=null){katok.RocketImpact-=OnRocket;katok.SpinStarted-=OnSpinStart;katok.ReelStopped-=OnReelStopped;katok.SpinResolved-=OnSpinResult;}
        if(pressure!=null)pressure.WarningStarted-=OnPressureWarning;
        if(buttons!=null)foreach(var b in buttons)if(b!=null)b.onClick.RemoveListener(OnClick);
    }
    private void OnDisable()
    {if(voices!=null)foreach(var voice in voices)if(voice!=null)voice.Stop();if(ambienceSource!=null)ambienceSource.Stop();if(musicSource!=null)musicSource.Stop();if(menuMusicSource!=null)menuMusicSource.Stop();if(itemChoiceMusicSource!=null)itemChoiceMusicSource.Stop();musicPaused=menuMusicPaused=false;}
    private AudioClip Pick(AudioClip[] options,ref int last)
    {
        if(options==null||options.Length==0)return null;
        int n=options.Length==1?0:random.Next(options.Length-1);
        if(options.Length>1&&n>=last&&last>=0)n++;
        last=n;return options[n];
    }
    private void Play(AudioClip clip,float gain,int priority,float pan=0,bool vary=true)
    {
        if(!isActiveAndEnabled||clip==null||effectsVolume<=0||voices==null)return;
        int slot=-1,lowest=priority;
        for(int i=0;i<voices.Length;i++)
        {
            if(!voices[i].isPlaying){slot=i;break;}
            if(priorities[i]<lowest){lowest=priorities[i];slot=i;}
        }
        if(slot<0)return;
        var voice=voices[slot];voice.Stop();voice.clip=clip;voice.panStereo=Mathf.Clamp(pan,-.65f,.65f);
        voice.pitch=vary?Mathf.Lerp(.94f,1.06f,(float)random.NextDouble()):1;
        voice.volume=Mathf.Clamp01(effectsVolume*effectsSetting*gain*(vary?Mathf.Lerp(.92f,1,(float)random.NextDouble()):1));
        voice.priority=Mathf.Clamp(200-priority*35,0,255);priorities[slot]=priority;voice.Play();
        if(priority>=4)duckUntil=Time.unscaledTime+.7f;
    }
    private void PlayWorld(AudioClip clip,Vector3 position,float gain,int priority)
    {
        if(player==null||grid==null)return;
        Vector3 delta=position-player.transform.position;float cell=Mathf.Max(.01f,grid.CellSize.y);
        float distance=delta.magnitude/cell;if(distance>=20)return;
        float volume=Mathf.Lerp(1,.12f,Mathf.InverseLerp(1,20,distance));
        // Few bounded samples approximate muffling through rock without physics queries or WebGL audio filters.
        int checks=Mathf.Min(8,Mathf.FloorToInt(distance));int blocked=0;
        for(int i=1;i<=checks;i++)if(grid.GetRockHealthAt(Vector3.Lerp(player.transform.position,position,i/(float)(checks+1)))>0)blocked++;
        volume*=Mathf.Pow(.88f,Mathf.Min(blocked,5));
        Play(clip,gain*volume,priority,Mathf.Clamp(delta.x/(cell*5),-1,1));
    }
    private void OnStep(bool hit)
    {
        if(Time.unscaledTime-lastStep<(hit ? .13f : .16f))return;lastStep=Time.unscaledTime;
        Play(hit?Pick(digging,ref prevDig):Pick(footsteps,ref prevStep),hit ? .28f : .16f,1);
    }
    private void OnRock(RockDestroyedInfo info)
    {if(Time.unscaledTime-lastBreak<.14f)return;lastBreak=Time.unscaledTime;PlayWorld(Pick(impacts,ref prevImpact),info.WorldPosition,.28f,1);}
    private void OnBoostRock(Vector3 position)
    {if(Time.unscaledTime-lastBoostBreak<.15f)return;lastBoostBreak=Time.unscaledTime;PlayWorld(Pick(impacts,ref prevImpact),position,.42f,2);}
    private void OnSpinStart(bool quick)
    {Play(Pick(machines,ref prevMachine),quick ? .18f : .27f,2);}
    private void OnReelStopped(int index,bool quick)
    {
        if(Time.unscaledTime-lastReel<.055f)return;
        lastReel=Time.unscaledTime;Play(Pick(clicks,ref prevClick),quick ? .23f : .32f,2);
    }
    private void OnSpinResult(int rank,bool quick)
    {Play(rank==0?level:rank==1?lowHealth:damage,quick ? .32f : .45f,rank==2?4:3,0,false);}
    private void OnClick()
    {if(Time.unscaledTime-lastClick<.07f)return;lastClick=Time.unscaledTime;Play(Pick(clicks,ref prevClick),.24f,2);}
    private void OnDamage(){if(player!=null&&!player.IsDead)Play(damage,.62f,5,0,false);}
    private void OnDeath()=>Play(death,.48f,5,0,false);
    private void OnShieldHit()=>Play(shield,.47f,4,0,false);
    private void OnLevel(int value)=>Play(level,.35f,3,0,false);
    public void PlayTutorialSuccess()=>Play(level,.3f,3,0,false);
    public void PlayTutorialCue()
    {
        if(Time.unscaledTime-lastClick<.5f)return;
        lastClick=Time.unscaledTime;Play(Pick(clicks,ref prevClick),.16f,1);
    }
    private void OnRocket(Vector3 position)=>PlayWorld(Pick(explosions,ref prevExplosion),position,.60f,4);
    private void OnPressureWarning()=>Play(warning,.32f,4,0,false);
    private void OnRockEffect(RockEffectKind kind)
    {
        if(Time.unscaledTime-lastPower<.3f)return;
        if(kind==RockEffectKind.Explosion){lastPower=Time.unscaledTime;Play(Pick(explosions,ref prevExplosion),.28f,2);}
        else if(kind==RockEffectKind.Shield){lastPower=Time.unscaledTime;Play(shield,.36f,3);}
        else if(kind==RockEffectKind.Charge||kind==RockEffectKind.Meteor||kind==RockEffectKind.MoneyCombo||kind==RockEffectKind.FreeSteps||kind==RockEffectKind.Speed||kind==RockEffectKind.Luck||kind==RockEffectKind.Gold||kind==RockEffectKind.Stabilizer)
        {lastPower=Time.unscaledTime;Play(power,.25f,2);}
        else if(kind==RockEffectKind.Puddle||kind==RockEffectKind.Scream||kind==RockEffectKind.Beam||kind==RockEffectKind.Beacon)
        {lastPower=Time.unscaledTime;Play(shield,.28f,2);}
    }
    private void OnStatus()
    {
        if(status==null||player==null||!player.IsPlaying)return;
        bool ice=status.IsFrozen,heat=status.HeatSeconds>0;
        if((ice&&!previousFrozen)||(heat&&!previousOverheat))Play(lowHealth,.43f,4,0,false);
        previousFrozen=ice;previousOverheat=heat;
    }
    private void Update()
    {
        bool playing=player!=null&&player.IsPlaying&&!player.IsDead;
        if(playing&&runMusic==null&&!string.IsNullOrEmpty(runMusicAddress)&&!runMusicRequested&&Time.unscaledTime>=nextMusicRetry)
        {
            if(runMusicRequestFrame<0)runMusicRequestFrame=Time.frameCount+2;
            if(Time.frameCount>=runMusicRequestFrame)
            {
                runMusicRequested=true;
                runMusicHandle=Addressables.LoadAssetAsync<AudioClip>(runMusicAddress);
                runMusicHandle.Completed+=OnRunMusicLoaded;
            }
        }
        bool choosing=itemDraft!=null&&itemDraft.IsOpen&&player!=null&&!player.IsDead;
        bool choiceAudible=choosing&&(pauseController==null||(pauseController.Reasons&RunPauseReason.Focus)==0);
        bool boostActive=playing&&hub!=null&&hub.IsReactiveBoosting;
        bool dash=playing&&movement!=null&&movement.IsDashing;
        if((boostActive&&!previousBoost)||(dash&&!previousDash))Play(Pick(boosts,ref prevBoost),.34f,3);
        previousBoost=boostActive;previousDash=dash;
        bool winding=playing&&katok!=null&&katok.IsWinding&&katok.PreparingKind!=KatokBonusKind.Turbo;
        if(winding&&!previousWinding&&Time.unscaledTime-lastAlert>1f){lastAlert=Time.unscaledTime;Play(warning,.52f,5,0,false);}
        previousWinding=winding;
        if(playing&&Time.timeScale>0&&player.CurrentHealth<=1&&Time.unscaledTime>=nextLowHealth)
        {nextLowHealth=Time.unscaledTime+6;Play(lowHealth,.30f,4,0,false);}
        if(playing&&Time.timeScale>0&&chaser!=null&&chaser.IsChasing&&!chaser.IsStopped&&Time.unscaledTime>=nextPursuer)
        {nextPursuer=Time.unscaledTime+1.8f;PlayWorld(Pick(machines,ref prevMachine),chaser.transform.position,.24f,1);}
        if(ambienceSource!=null&&ambient!=null)
        {
            bool active=playing&&Time.timeScale>0;float duck=Time.unscaledTime<duckUntil ? .35f : 1;
            float target=active?ambienceVolume*effectsSetting*duck:0;
            ambienceSource.volume=Mathf.MoveTowards(ambienceSource.volume,target,Time.unscaledDeltaTime*.08f);
            if(active&&!ambienceSource.isPlaying)ambienceSource.Play();
            if(!active&&ambienceSource.volume<=0&&ambienceSource.isPlaying)ambienceSource.Stop();
        }
        if(musicSource!=null&&runMusic!=null)
        {
            bool active=!choosing&&playing&&(Time.timeScale>0||(pauseController!=null&&pauseController.Reasons==RunPauseReason.Menu));
            float target=active?musicVolume*musicSetting*(Time.unscaledTime<duckUntil ? .4f : 1):0;
            musicSource.volume=Mathf.MoveTowards(musicSource.volume,target,Time.unscaledDeltaTime*.18f);
            if(active&&musicPaused){musicSource.UnPause();musicPaused=false;}
            else if(active&&!musicSource.isPlaying)musicSource.Play();
            if(!active&&musicSource.volume<=0)
            {
                if(playing&&musicSource.isPlaying){musicSource.Pause();musicPaused=true;}
                else if(!playing){musicSource.Stop();musicPaused=false;}
            }
        }
        if(menuMusicSource!=null&&menuMusic!=null)
        {
            bool open=!choosing&&player!=null&&!player.IsDead&&(player.CanUpgrade||player.Phase==RunPhase.Starting)&&Time.timeScale>0;
            float target=open?menuMusicVolume*musicSetting*(Time.unscaledTime<duckUntil ? .4f : 1):0;
            menuMusicSource.volume=Mathf.MoveTowards(menuMusicSource.volume,target,Time.unscaledDeltaTime*.18f);
            if(open&&menuMusicPaused){menuMusicSource.UnPause();menuMusicPaused=false;}
            else if(open&&!menuMusicSource.isPlaying)menuMusicSource.Play();
            if(!open&&menuMusicSource.volume<=0&&menuMusicSource.isPlaying)
            {if(choosing){menuMusicSource.Pause();menuMusicPaused=true;}else{menuMusicSource.Stop();menuMusicPaused=false;}}
            if(!open&&!choosing&&menuMusicPaused){menuMusicSource.Stop();menuMusicPaused=false;}
        }
        if(itemChoiceMusicSource!=null&&itemChoiceMusic!=null)
        {
            float target=choiceAudible?itemChoiceMusicVolume*musicSetting:0;
            itemChoiceMusicSource.volume=Mathf.MoveTowards(itemChoiceMusicSource.volume,target,Time.unscaledDeltaTime*.18f);
            if(choiceAudible&&!itemChoiceMusicSource.isPlaying)itemChoiceMusicSource.Play();
            if(!choiceAudible&&itemChoiceMusicSource.volume<=0&&itemChoiceMusicSource.isPlaying)itemChoiceMusicSource.Stop();
        }
    }

    private void OnRunMusicLoaded(AsyncOperationHandle<AudioClip> handle)
    {
        if(handle.Status==AsyncOperationStatus.Succeeded && handle.Result!=null)
        {
            runMusic=handle.Result;
            if(musicSource!=null)musicSource.clip=runMusic;
            return;
        }
        Debug.LogWarning("Run music could not be loaded; retrying later.");
        if(handle.IsValid())Addressables.Release(handle);
        runMusicRequested=false;runMusicRequestFrame=-1;nextMusicRetry=Time.unscaledTime+10f;
    }
}
