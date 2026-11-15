using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public static class BeaconMineVerification
{
    private const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    private static T Get<T>(object o,string n)=>(T)o.GetType().GetField(n,F).GetValue(o);
    private static void Set(object o,string n,object v)=>o.GetType().GetField(n,F).SetValue(o,v);
    private static void Prop(object o,string n,object v)=>o.GetType().GetProperty(n,F).SetValue(o,v);
    private static object Call(object o,string n,params object[] args)=>o.GetType().GetMethods(F)
        .Single(m=>m.Name==n&&m.GetParameters().Length==args.Length).Invoke(o,args);
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode in the hub.");
        var lines=new List<string>();float time=Time.timeScale;string save=PlayerPrefs.GetString("Drill.RockEconomy.v1","");
        Action<bool,string> check=(ok,n)=>{if(!ok)throw new InvalidOperationException(n);lines.Add("PASS "+n);};
        try
        {
            using(var f=new KatokBonusesVerification.Fixture())
            {
                var terrain=new GameObject("Isolated beacon terrain");terrain.SetActive(false);terrain.transform.SetParent(f.Root.transform,false);
                var grid=terrain.AddComponent<RockGridSpawner>();
                Set(grid,"player",f.Actor.transform);Set(grid,"catalog",f.Bank.Catalog);Set(grid,"economy",f.Bank);Set(grid,"worldCamera",f.Camera);
                Set(grid,"useCameraBounds",false);Set(grid,"horizontalRadius",3);Set(grid,"rowsAhead",6);Set(grid,"rowsBehind",2);
                Set(grid,"maxRockObjects",128);Set(grid,"maxCreationsPerFrame",64);Set(grid,"maxActivationsPerFrame",64);
                var mines=terrain.AddComponent<RockMines>();
                Set(mines,"beaconSprite",AssetDatabase.LoadAssetAtPath<Sprite>(ConfigureBeaconMine.MinePath));Set(mines,"signalSprite",AssetDatabase.LoadAssetAtPath<Sprite>(ConfigureBeaconMine.SignalPath));
                terrain.SetActive(true);mines.enabled=false;
                Set(mines,"grid",grid);Set(mines,"player",f.P);Set(mines,"movement",f.M);Set(mines,"statuses",f.S);Set(mines,"view",f.Camera);Set(mines,"pursuer",f.C);
                Set(mines,"unlockDepth",0f);Set(mines,"chancePercent",100);mines.enabled=true;
                Call(grid,"Start");for(int i=0;i<8;i++)Call(grid,"LateUpdate");grid.enabled=false;
                Prop(f.P,"MaximumDepth",3000f);
                var cell=new Vector2Int(0,-2);var at=grid.WorldAt(cell);
                check(mines.KindAt(at)==RockMineKind.Beacon,"Fixture places a real visible beacon mine");
                Call(mines,"Update");var cells=Get<SpriteRenderer[]>(mines,"beaconCells");var dots=Get<SpriteRenderer[]>(mines,"signalDots");
                check(!cells.Any(r=>r.enabled),"Idle beacon mines do not highlight their area");
                check(Get<SpriteRenderer[]>(mines,"markers").Any(r=>r.enabled&&r.sprite!=null&&r.sprite.name=="Mine-Beacon"&&r.color==Color.white),"Beacon uses its dedicated purple radio sprite");
                Set(f.B,"mines",mines);Set(f.B,"rockSpawner",grid);

                Action<Vector3> prepare=position=>
                {
                    Get<HashSet<Vector2Int>>(mines,"cleared").Clear();Get<Queue<Vector2Int>>(mines,"order").Clear();Call(mines,"ClearBeaconEffects");
                    f.ReadyRocket(KatokBonusKind.Ice);f.Actor.transform.position=position;f.C.transform.position=position+Vector3.up*9;
                    f.Fire();Prop(f.B,"AimPosition",at);Set(f.B,"previousPlayer",position);Call(f.B,"RenderVisuals",0f);
                };
                prepare(at+new Vector3(3,3));
                check(!cells.Any(r=>r.enabled)&&!Get<LineRenderer[]>(f.B,"dangerLines").Any(r=>r!=null&&r.enabled),"Preparing and flying rockets do not expose the beacon cross");
                float radius=Mathf.Abs(Get<LineRenderer>(f.B,"targetOutline").GetPosition(0).x-at.x);
                check(radius<grid.CellSize.x*.5f,"Beacon targeting retains only the small rocket reticle");
                f.B.AdvanceAbilities(f.B.FlightRemaining+.001f);
                check(cells.Count(r=>r.enabled)==5,"Rocket impact flashes exactly the five cross cells");
                check(f.S.MarkSeconds==0&&!dots.Any(r=>r.enabled),"A player outside the cross receives no mark or signal");
                check(grid.GetRockHealthAt(at)==0&&grid.IsCellOpen(at),"The rocket destroys the rock beneath the detonated mine");
                Call(mines,"AdvanceBeaconEffects",1f);check(!cells.Any(r=>r.enabled),"Impact highlighting fades away");

                // The first impact removed its host. Test the next independent
                // beacon on an intact neighboring rock instead of resurrecting it.
                at=grid.WorldAt(new Vector2Int(0,-3));
                check(mines.KindAt(at)==RockMineKind.Beacon,"The next impact uses a separate intact beacon host");
                prepare(at+Vector3.right*3);f.B.AdvanceAbilities(f.B.FlightRemaining+.001f);
                check(f.S.MarkSeconds>0&&f.B.MarkSeconds>0,"A player inside the cross receives the existing mark effect");
                check(dots.Any(r=>r.enabled),"An applied beacon mark emits a purple signal");
                var head=dots.First(r=>r.enabled);float before=Vector2.Distance(head.transform.position,f.C.transform.position);
                Call(mines,"AdvanceBeaconEffects",.1f);
                check(Vector2.Distance(head.transform.position,f.C.transform.position)<before&&dots.Count(r=>r.enabled)>1,"Signal packets travel toward the ram with a short trail");
                var paused=head.transform.position;Call(mines,"AdvanceBeaconEffects",0f);
                check(head.transform.position==paused,"A paused simulation freezes the travelling signal");
                Call(mines,"AdvanceBeaconEffects",2f);check(!dots.Any(r=>r.enabled)&&!cells.Any(r=>r.enabled),"Signal and cross have bounded lifetimes");
                mines.NotifyBeaconHit(at);Call(mines,"PhaseChanged",RunPhase.Finished);
                check(!dots.Any(r=>r.enabled)&&!cells.Any(r=>r.enabled),"Ending a run clears beacon visuals");

                // Keyboard launch uses the same starter interception as the button, without launching the fixture.
                var hub=f.Actor.AddComponent<HubController>();Set(hub,"player",f.P);Set(hub,"movement",f.M);Set(hub,"grid",grid);
                f.Actor.AddComponent<RunItemDraft>();Prop(f.P,"Phase",RunPhase.WaitingForStart);Time.timeScale=1;
                check(hub.TryLaunchFromKeyboard(),"Desktop keyboard launch enters the normal starter flow");
                Prop(hub,"IsLaunching",true);check(!hub.TryLaunchFromKeyboard(),"Space cannot launch a second departure");Prop(hub,"IsLaunching",false);
                f.Pause.Set(RunPauseReason.Menu,true);check(!hub.TryLaunchFromKeyboard(),"Space cannot launch while a menu pauses the game");f.Pause.Set(RunPauseReason.Menu,false);
                var mobileObject=new GameObject("Inactive phone fixture");mobileObject.SetActive(false);mobileObject.transform.SetParent(f.Root.transform,false);
                var mobile=mobileObject.AddComponent<MobileArrowControls>();Set(mobile,"supported",true);Set(hub,"touchControls",mobile);
                check(!hub.TryLaunchFromKeyboard(),"Phone mode does not accept the desktop shortcut");Set(mobile,"supported",false);
                var shopObject=new GameObject("Inactive shop fixture");shopObject.SetActive(false);shopObject.transform.SetParent(f.Root.transform,false);
                var shop=shopObject.AddComponent<RockShopView>();var panel=new GameObject("Open shop panel");panel.transform.SetParent(f.Root.transform,false);Set(shop,"panel",panel);Set(hub,"shop",shop);
                check(!hub.TryLaunchFromKeyboard(),"Space does not launch through an open shop");panel.SetActive(false);
                var events=EventSystem.current;var selected=events!=null?events.currentSelectedGameObject:null;
                var fieldObject=new GameObject("Focused text fixture",typeof(RectTransform),typeof(InputField));fieldObject.transform.SetParent(f.Root.transform,false);
                try{if(events!=null)events.SetSelectedGameObject(fieldObject);check(events==null||!hub.TryLaunchFromKeyboard(),"Typing in an input field does not launch the run");}
                finally{if(events!=null)events.SetSelectedGameObject(selected);}
                Prop(f.P,"Phase",RunPhase.Playing);check(!hub.TryLaunchFromKeyboard(),"Space does not restart an active run");
            }
        }
        finally{Time.timeScale=time;}
        check(save==PlayerPrefs.GetString("Drill.RockEconomy.v1",""),"Verification leaves the real player profile unchanged");
        lines.Add("RESULT: "+lines.Count+" passed, 0 failed");Directory.CreateDirectory("Tests/BeaconMines");File.WriteAllLines("Tests/BeaconMines/verification.txt",lines);
        return string.Join("\n",lines);
    }
}
