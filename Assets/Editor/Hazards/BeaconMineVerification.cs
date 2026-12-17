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
                var turrets=terrain.AddComponent<RockTurrets>();
                Set(turrets,"player",f.P);
                Set(turrets,"worldCamera",f.Camera);
                Set(turrets,"chancePercent",100);
                string[] names={"Beacon","Rifle","Slime","Compressor","Arc-Coil","Barricade"};
                Set(turrets,"bodies",names.Select(name=>AssetDatabase.LoadAssetAtPath<Sprite>(
                    "Assets/Art/Hazards/Turrets/"+name+".png")).ToArray());
                Set(turrets,"rifleHead",AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Hazards/Turrets/Rifle-Head.png"));
                Set(turrets,"signalSprite",AssetDatabase.LoadAssetAtPath<Sprite>(ConfigureBeaconMine.SignalPath));
                Set(turrets,"shutterSprite",AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Hazards/Turrets/Barricade-Shutter.png"));
                terrain.SetActive(true);
                Set(turrets,"roller",f.C);
                Set(f.C,"rockSpawner",grid);
                Set(mines,"grid",grid);Set(mines,"player",f.P);Set(mines,"movement",f.M);Set(mines,"statuses",f.S);Set(mines,"view",f.Camera);
                Set(mines,"chancePercent",100);
                Set(f.M,"rockSpawner",grid);
                Set(f.Items,"grid",grid);
                Call(grid,"Start");for(int i=0;i<8;i++)Call(grid,"LateUpdate");grid.enabled=false;

                var active=Get<System.Collections.IList>(turrets,"active");
                Prop(f.P,"MaximumDepth",999f);
                Call(turrets,"RefreshTurrets");
                check(active.Count==0,"Turrets are absent immediately before 1000m");
                Call(turrets,"ConfigureRun",11);
                var previousDepths=Get<int[]>(turrets,"runUnlockDepths");
                var previousHash=(uint)Call(turrets,"Hash",Vector2Int.zero);
                Call(turrets,"OnPhaseChanged",RunPhase.Starting);
                check(Get<int[]>(turrets,"runUnlockDepths")==null,"Starting another run clears the previous turret order");
                Call(turrets,"ConfigureRun",12);
                var runDepths=Get<int[]>(turrets,"runUnlockDepths");
                check(runDepths.OrderBy(d=>d).SequenceEqual(new[]{1000,3000,4500,6500,7500,8500})&&
                    !runDepths.SequenceEqual(previousDepths)&&(uint)Call(turrets,"Hash",Vector2Int.zero)!=previousHash,
                    "Different run seeds change the unlock order and placement while preserving all six milestones");
                Prop(f.P,"MaximumDepth",1000f);
                Call(turrets,"RefreshTurrets");
                check(active.Count>0&&active.Cast<object>().All(t=>runDepths[Convert.ToInt32(Get<object>(t,"Type"))]==1000),
                    "Only the first randomly selected turret type spawns at 1000m");
                var firstCells=active.Cast<object>().Select(t=>Get<Vector2Int>(t,"Cell")).ToArray();
                Call(turrets,"ResetLiveState");
                Call(turrets,"RefreshTurrets");
                check(firstCells.SequenceEqual(active.Cast<object>().Select(t=>Get<Vector2Int>(t,"Cell"))),
                    "Restreaming the same rocks keeps their layout within a run");

                // Use a fixed layout for the individual turret behavior checks below.
                Call(turrets,"ResetLiveState");
                Call(turrets,"ConfigureRun",0);
                Set(turrets,"runUnlockDepths",new[]{1000,int.MaxValue,int.MaxValue,int.MaxValue,int.MaxValue,int.MaxValue});
                Call(turrets,"RefreshTurrets");
                var beacon=active[0];
                var cell=Get<Vector2Int>(beacon,"Cell");
                var at=grid.WorldAt(cell);
                var neighbor=grid.WorldAt(cell+Vector2Int.right);
                Set(turrets,"currentPlayer",(Vector2)(neighbor+Vector3.up*3f));
                Call(turrets,"Strike",beacon);
                check(f.S.MarkSeconds==0,"A vehicle outside the scan row is safe");
                Set(turrets,"currentPlayer",(Vector2)neighbor);
                Call(turrets,"Strike",beacon);
                check(Mathf.Abs(f.S.MarkSeconds-3f)<.01f&&f.B.MarkSeconds>0,"A player on the scanned row marks and briefly accelerates the pursuer");
                Call(turrets,"Render",beacon);
                var scanMarks=Get<SpriteRenderer[]>(beacon,"Marks").Where(r=>r!=null&&r.enabled).ToArray();
                check(scanMarks.Count(r=>r.sprite.name=="TargetCorners")==7 && scanMarks.Count(r=>r.sprite.name.StartsWith("Signal_"))==2,
                    "Beacon renders seven scanned cells, the reader, the beam and two animated wave fronts");
                Prop(f.C,"IsChasing",true);
                f.C.enabled=true;
                check(grid.TryDestroyRockAt(at)&&f.C.IsStopped,"Destroying the beacon briefly stalls the Roller");
                check(!(bool)Call(turrets,"Occupies",cell),"A destroyed turret releases its host cell");

                Call(turrets,"ResetLiveState");
                Set(mines,"chancePercent",0);
                Prop(f.P,"MaximumDepth",9000f);
                for(int index=1;index<names.Length;index++)
                {
                    Call(turrets,"ResetLiveState");
                    int[] depths=Enumerable.Repeat(int.MaxValue,6).ToArray();
                    depths[index]=0;
                    Set(turrets,"runUnlockDepths",depths);
                    Call(turrets,"RefreshTurrets");
                    check(active.Count>0,"The streaming pass spawns "+names[index]);
                    var unit=active.Cast<object>().First(t=>Get<object>(t,"Type").ToString()==
                        (index==4?"Arc":names[index]));
                    cell=Get<Vector2Int>(unit,"Cell");
                    Call(turrets,"Render",unit);
                    check(Get<SpriteRenderer[]>(unit,"Parts").Any(r=>r!=null&&r.enabled&&r.sprite!=null),
                        "The "+names[index]+" idle pose renders");
                    at=grid.WorldAt(cell);
                    HashSet<Vector2Int> Corners() => Get<SpriteRenderer[]>(unit,"Marks")
                        .Where(r=>r!=null&&r.enabled&&r.sprite.name=="TargetCorners")
                        .Select(r=>grid.CellAt(r.transform.position)).ToHashSet();
                    void PreviewWarning()
                    {
                        Set(unit,"Phase",Enum.Parse(Get<object>(unit,"Phase").GetType(),"Warning"));
                        Set(unit,"Remaining",.4f);
                        Call(turrets,"Render",unit);
                    }
                    if(index==1)
                    {
                        var warning=Enum.Parse(Get<object>(unit,"Phase").GetType(),"Warning");
                        Set(unit,"Phase",warning);Set(unit,"Remaining",2f);
                        Set(turrets,"currentPlayer",(Vector2)grid.WorldAt(cell+Vector2Int.right));
                        Call(turrets,"AdvanceTurret",unit,.4f);
                        var aim=Get<Vector2>(unit,"Aim");
                        Set(turrets,"currentPlayer",(Vector2)grid.WorldAt(cell+Vector2Int.up));
                        Call(turrets,"AdvanceTurret",unit,.7f);
                        check(aim.x>0f&&Get<Vector2>(unit,"Aim")==aim,"Rifle tracks first and holds its laser during the final second");
                        check(Corners().SetEquals(Enumerable.Range(0,7).Select(x=>cell+Vector2Int.right*x)),
                            "Locked rifle corners mark the full firing lane through terrain");
                        var openCell=new Vector2Int(0,20);
                        Set(unit,"Cell",openCell);
                        Set(unit,"Aim",Vector2.right);
                        Call(turrets,"Render",unit);
                        check(Corners().SetEquals(Enumerable.Range(0,7).Select(x=>openCell+Vector2Int.right*x)),
                            "Rifle marks the entire clear firing lane");
                        Set(unit,"Aim",Vector2.one);
                        Call(turrets,"Render",unit);
                        check(Corners().SetEquals(Enumerable.Range(0,5).Select(x=>openCell+Vector2Int.one*x)),
                            "Turning the rifle replaces the old markers with the diagonal firing lane");
                        Set(unit,"Cell",cell);
                        grid.TryDestroyRockAt(at);
                        check((int)turrets.GetType().GetProperty("Ammo",F).GetValue(turrets)==1,"Drilling a rifle turret grants an automatic round");
                        var target=active.Cast<object>().First(t=>Get<object>(t,"Type").ToString()=="Rifle");
                        var targetCell=Get<Vector2Int>(target,"Cell");
                        Set(turrets,"currentPlayer",(Vector2)grid.WorldAt(targetCell+Vector2Int.up));
                        Call(turrets,"AdvanceAmmo",.01f);
                        Call(turrets,"AdvanceAmmo",.25f);
                        check(!(bool)Call(turrets,"Occupies",targetCell)&&grid.GetRockHealthAt(grid.WorldAt(targetCell))>0,
                            "The stored round removes an adjacent turret attachment and preserves its rock");

                        Call(turrets,"ResetLiveState");
                        var origins=from y in Enumerable.Range(-6,6)
                                    from x in Enumerable.Range(-3,4)
                                    let origin=new Vector2Int(x,y)
                                    where grid.IsEncounterRock(origin+Vector2Int.right)
                                       && grid.IsEncounterRock(origin+2*Vector2Int.right)
                                    select origin;
                        var firingCell=origins.First();
                        var firstCover=firingCell+Vector2Int.right;
                        var secondCover=firingCell+2*Vector2Int.right;
                        var playerCell=firingCell+3*Vector2Int.right;
                        grid.OpenBoostCell(grid.WorldAt(playerCell));
                        var cameraPosition=f.Camera.transform.position;
                        var originPosition=grid.WorldAt(firingCell);
                        f.Camera.transform.position=new Vector3(originPosition.x,originPosition.y,cameraPosition.z);
                        Set(unit,"Cell",firingCell);
                        var playerPosition=(Vector2)grid.WorldAt(playerCell);
                        Set(turrets,"currentPlayer",playerPosition);
                        Set(turrets,"previousPlayer",playerPosition);
                        var idle=Enum.Parse(warning.GetType(),"Idle");
                        Set(unit,"Phase",idle);
                        Call(turrets,"PlaceReinforcement",firingCell,secondCover,firstCover);

                        Call(turrets,"StartWarning",unit);
                        check(Get<object>(unit,"Phase").Equals(warning),"A reinforced rock does not block rifle acquisition");
                        Call(turrets,"Render",unit);
                        check(Corners().Contains(firstCover)&&Corners().Contains(secondCover)&&Corners().Contains(playerCell),
                            "The warning extends through both rocks to the drill");
                        int before=f.P.CurrentHealth;
                        int firstHealth=grid.GetRockHealthAt(grid.WorldAt(firstCover));
                        int secondHealth=grid.GetRockHealthAt(grid.WorldAt(secondCover));
                        Call(turrets,"Strike",unit);
                        var shots=Get<Array>(turrets,"hostileShots");
                        var advance=typeof(RockTurrets).GetMethod("AdvanceHostile",F);
                        for(int frame=0;frame<14&&f.P.CurrentHealth==before;frame++)
                        {
                            var args=new[]{shots.GetValue(0),(object).05f};
                            advance.Invoke(turrets,args);
                            shots.SetValue(args[0],0);
                        }
                        check(f.P.CurrentHealth==before-1&&grid.GetRockHealthAt(grid.WorldAt(firstCover))==firstHealth
                            &&grid.GetRockHealthAt(grid.WorldAt(secondCover))==secondHealth,
                            "A rifle shot crosses ordinary and reinforced rock without damaging either rock or removing armor");
                        f.P.RestoreHealth();
                        Call(turrets,"ResetLiveState");
                        f.Camera.transform.position=cameraPosition;
                    }
                    if(index==2)
                    {
                        void Stand(int x,int y)
                        {
                            Vector2 position=grid.WorldAt(cell+new Vector2Int(x,y));
                            Set(turrets,"currentPlayer",position);
                            Set(turrets,"previousPlayer",position);
                        }
                        var warning=Enum.Parse(Get<object>(unit,"Phase").GetType(),"Warning");
                        Set(unit,"Phase",warning);
                        Set(unit,"Remaining",.4f);
                        Call(turrets,"Render",unit);
                        var marks=Get<SpriteRenderer[]>(unit,"Marks");
                        var markedCells=marks.Where(r=>r!=null&&r.enabled&&r.sprite.name=="TargetCorners")
                            .Select(r=>grid.CellAt(r.transform.position)).ToHashSet();
                        check(markedCells.Count==21 && markedCells.All(p=>Mathf.Abs(p.x-cell.x)==Mathf.Abs(p.y-cell.y)
                            && Mathf.Abs(p.x-cell.x)<=5),"Open corner markers cover the center and five cells on each diagonal");
                        Stand(5,-5);
                        Call(turrets,"Strike",unit);
                        Call(turrets,"AdvanceTurret",unit,.54f);
                        check(f.S.SlimeSeconds==0 && marks.Any(r=>r!=null&&r.enabled&&r.sprite.name=="ResinSpit"),
                            "Visible resin flies toward the fifth cell before the slow can apply there");
                        Call(turrets,"AdvanceTurret",unit,.07f);
                        check(f.S.SlimeSeconds>0 && marks.Any(r=>r!=null&&r.enabled&&r.sprite.name=="ResinSplash"
                            && grid.CellAt(r.transform.position)==cell+new Vector2Int(5,-5)),
                            "A splash landing on the fifth cell applies the slow");
                        f.S.Clear();
                        Stand(6,6);
                        Call(turrets,"Strike",unit);
                        Call(turrets,"AdvanceTurret",unit,.9f);
                        check(f.S.SlimeSeconds==0,"Resin cannot hit a sixth diagonal cell even on a long frame");
                        Stand(3,2);
                        Call(turrets,"Strike",unit);
                        Call(turrets,"AdvanceTurret",unit,.9f);
                        check(f.S.SlimeSeconds==0,"The gap between diagonal streams is safe");
                        Stand(1,1);
                        Call(turrets,"Strike",unit);
                        Call(turrets,"AdvanceTurret",unit,.17f);
                        check(f.S.SlimeSeconds>0,"The diagonal volley slows the vehicle");
                        grid.TryDestroyRockAt(at);
                        check(f.S.SlimeSeconds==0&&f.S.SlimeImmunitySeconds==3f&&!f.S.ApplyRocket(KatokBonusKind.Slime,1),
                            "Breaking the slime turret clears slime and grants three seconds of immunity");
                    }
                    if(index==3)
                    {
                        var direction=Vector2Int.down;
                        var start=grid.WorldAt(cell+direction);
                        var end=grid.WorldAt(cell+2*direction);
                        grid.OpenBoostCell(start);grid.OpenBoostCell(end);
                        Set(unit,"Direction",direction);
                        PreviewWarning();
                        check(Corners().Contains(cell+direction)&&Corners().Contains(cell+2*direction),
                            "Compressor marks the open cells in front of its nozzle");
                        f.M.enabled=true;f.Actor.transform.position=start;
                        Set(turrets,"currentPlayer",(Vector2)start);
                        int before=f.P.CurrentMoves;
                        Call(turrets,"Strike",unit);
                        var step=Get<DG.Tweening.Sequence>(f.M,"moveSequence");
                        check(step!=null,"The compressor starts a real movement step");
                        DG.Tweening.TweenExtensions.Complete(step,true);
                        check(grid.CellAt(f.Actor.transform.position)==cell+2*direction&&f.P.CurrentMoves==before,
                            "The compressor pushes one free cell without paying a move");
                        f.Actor.transform.position=grid.WorldAt(Vector2Int.zero);
                    }
                    if(index==4)
                    {
                        var gap=cell+Vector2Int.right;
                        grid.OpenBoostCell(grid.WorldAt(gap));
                        grid.OpenBoostCell(grid.WorldAt(gap+Vector2Int.right));
                        PreviewWarning();
                        check(Corners().SetEquals(new[]{gap,gap+Vector2Int.right}),"Splitter marks only the two cells between the jaws");
                        Set(turrets,"currentPlayer",(Vector2)grid.WorldAt(gap));
                        int hp=f.P.CurrentHealth;
                        Call(turrets,"Strike",unit);
                        Call(turrets,"AdvanceTurret",unit,.1f);
                        Call(turrets,"AdvanceTurret",unit,.1f);
                        check(f.P.CurrentHealth==hp-1,"The arc hits once while the drill is between separated coils");
                    }
                    if(index==5)
                    {
                        foreach(var other in active.Cast<object>().Where(t=>t!=unit).ToArray())
                            Call(turrets,"Release",other);
                        check((bool)Call(turrets,"ChooseArmorTargets",unit),"The brace launcher targets actual rocks");
                        var first=Get<Vector2Int>(unit,"ArmorA");
                        var second=Get<Vector2Int?>(unit,"ArmorB");
                        int firstHealth=grid.GetRockHealthAt(grid.WorldAt(first));
                        int secondHealth=second.HasValue?grid.GetRockHealthAt(grid.WorldAt(second.Value)):0;
                        check(second.HasValue&&firstHealth>0&&secondHealth>0,"The launcher found two neighboring solid rocks");
                        PreviewWarning();
                        check(Corners().SetEquals(new[]{first,second.Value}),"The warning marks both rocks before adding armor");
                        Call(turrets,"Strike",unit);
                        check(grid.GetRockHealthAt(grid.WorldAt(first))==firstHealth+1&&
                            grid.GetRockHealthAt(grid.WorldAt(second.Value))==secondHealth+1,"Both rocks receive one extra point of health");
                        var armor=Get<System.Collections.IDictionary>(turrets,"reinforcedRocks");
                        var firstArmor=armor[first];
                        var secondArmor=armor[second.Value];
                        check(Get<SpriteRenderer>(firstArmor,"View").enabled&&Get<SpriteRenderer>(secondArmor,"View").enabled,
                            "The grilles render over the reinforced rocks");
                        var hit=grid.HitRockAt(grid.WorldAt(first),1,false,Vector2Int.right);
                        check(hit.HadRock&&!hit.Destroyed&&hit.RemainingHealth==firstHealth&&
                            grid.GetRockHealthAt(grid.WorldAt(first))==firstHealth&&Get<SpriteRenderer>(firstArmor,"View").enabled,
                            "Drill damage spends the bonus health and leaves the grille until the rock breaks");
                        Call(turrets,"AdvanceTurret",unit,8f);
                        check(grid.GetRockHealthAt(grid.WorldAt(second.Value))==secondHealth+1&&
                            Get<SpriteRenderer>(secondArmor,"View").enabled,"Both grilles survive the turret's attack cycle");

                        var cameraPosition=f.Camera.transform.position;
                        f.Camera.transform.position+=Vector3.up*10000f;
                        Call(turrets,"RefreshTurrets");
                        check(!active.Contains(unit)&&Get<SpriteRenderer>(secondArmor,"View")==null&&
                            grid.GetRockHealthAt(grid.WorldAt(second.Value))==secondHealth+1,
                            "Streaming the turret out hides the grille and preserves its extra health");
                        f.Camera.transform.position=cameraPosition;
                        Call(turrets,"RefreshTurrets");
                        check(Get<SpriteRenderer>(firstArmor,"View").enabled&&Get<SpriteRenderer>(secondArmor,"View").enabled,
                            "Returning to the rocks restores both grilles, including the damaged one");

                        check(grid.TryDestroyRockAt(grid.WorldAt(first))&&!armor.Contains(first)&&
                            Get<SpriteRenderer>(firstArmor,"View")==null,"Destroying a rock removes its grille");
                        check(grid.TryDestroyRockAt(grid.WorldAt(cell))&&!armor.Contains(second.Value)&&
                            grid.GetRockHealthAt(grid.WorldAt(second.Value))==secondHealth&&Get<SpriteRenderer>(secondArmor,"View")==null,
                            "Destroying the source turret removes its remaining grille and the unused bonus without breaking the rock");
                    }
                }
                Call(turrets,"ResetLiveState");
                Set(mines,"chancePercent",100);
                RockMineKind[] Kinds(float depth)
                {
                    Prop(f.P,"MaximumDepth",depth);
                    return Enumerable.Range(-3,7).SelectMany(x=>Enumerable.Range(1,6).Select(y=>
                        mines.KindAt(grid.WorldAt(new Vector2Int(x,-y))))).Distinct().ToArray();
                }
                check(Kinds(4999f).All(k=>k==RockMineKind.None),"Mines are absent before 5000m");
                var atFive=Kinds(5000f);
                check(atFive.Contains(RockMineKind.Area)&&atFive.Contains(RockMineKind.PursuerSpeed)&&!atFive.Contains(RockMineKind.Fire),
                    "Area and pursuit speed mines unlock at 5000m");
                check(Kinds(6000f).Contains(RockMineKind.Fire),"Fire mines unlock at 6000m");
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
