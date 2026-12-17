using System;
using System.IO;
using System.Reflection;
using System.Text;
using DG.Tweening;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class PilotVerification
{
    private const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    private sealed class Memory:IRockEconomyStorage { public string data; public string Load()=>data; public void Save(string json)=>data=json; }
    private static void Set(object o,string name,object value)=>o.GetType().GetField(name,F).SetValue(o,value);
    private static T Get<T>(object o,string name)=>(T)o.GetType().GetField(name,F).GetValue(o);
    private static void Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,F).Invoke(o,args);
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Run in Play Mode.");
        var report=new StringBuilder();int checks=0,failed=0;
        Action<bool,string> check=(ok,label)=>{checks++;if(!ok)failed++;report.AppendLine((ok?"PASS ":"FAIL ")+label);};
        var main=Object.FindFirstObjectByType<RockEconomy>();string original=PlayerPrefs.GetString("Drill.RockEconomy.v1","");
        var memory=new Memory{data="{\"balance\":1200}"};var profile=new RockProgression(main.Catalog,memory,main.Artifacts);
        check(profile.SelectedPilot=="engineer"&&profile.IsPilotHired("engineer")&&!profile.IsPilotHired("electrician"),"Old saves start with the engineer and retain locked hires");
        check(!profile.SelectPilot("electrician")&&!profile.HirePilot("electrician",1500)&&profile.Balance==1200,"Locked pilot cannot be selected or hired without enough coins");
        check(profile.HirePilot("electrician",500)&&profile.Balance==700&&profile.SelectedPilot=="electrician","Hiring spends the correct balance and selects the pilot");
        check(!profile.HirePilot("electrician",500)&&profile.Balance==700,"Hiring twice does not charge twice");
        var reload=new RockProgression(main.Catalog,memory,main.Artifacts);
        check(reload.IsPilotHired("electrician")&&reload.SelectedPilot=="electrician"&&reload.Balance==700,"Pilot selection and ownership survive reload");
        GameObject root=null;PilotDefinition pilot=null;
        try
        {
            root=new GameObject("Pilot verification fixture");root.SetActive(false);
            var actor=new GameObject("Fixture player");actor.transform.SetParent(root.transform);
            var p=actor.AddComponent<PlayerSystem>();var m=actor.AddComponent<PlayerMovement>();var fx=actor.AddComponent<PlayerRockEffects>();var items=actor.AddComponent<RunItemController>();
            var terrain=new GameObject("Fixture grid");terrain.transform.SetParent(root.transform);var grid=terrain.AddComponent<RockGridSpawner>();var econ=terrain.AddComponent<RockEconomy>();
            econ.Initialize(main.Catalog,new Memory{data="{\"balance\":5000}"},main.Artifacts);
            Set(econ,"player",p);Set(econ,"spawner",grid);Set(p,"economy",econ);Set(p,"rockSpawner",grid);
            Set(p,"maxHealth",2);Set(p,"maxMoves",10);Set(p,"movementSpeed",10f);Set(p,"criticalHitChancePercent",0f);
            Set(grid,"catalog",main.Catalog);Set(grid,"economy",econ);Set(grid,"player",actor.transform);Set(grid,"useCameraBounds",false);Set(grid,"horizontalRadius",2);Set(grid,"rowsAhead",4);Set(grid,"rowsBehind",2);Set(grid,"maxRockObjects",64);
            Set(fx,"player",p);Set(fx,"grid",grid);Set(fx,"catalog",main.Catalog);Set(fx,"economy",econ);
            Set(m,"rockSpawner",grid);Set(m,"playerSystem",p);Set(m,"limitToCameraTop",false);
            Set(items,"player",p);Set(items,"grid",grid);Set(items,"economy",econ);Set(items,"rockEffects",fx);
            pilot=ScriptableObject.CreateInstance<PilotDefinition>();Set(pilot,"hasDashPanels",true);Set(pilot,"panelKind",PilotDefinition.PanelKind.Charge);Set(items,"pilot",pilot);
            root.SetActive(true);Call(grid,"Start");grid.enabled=false;Call(p,"BeginRun");Call(p,"CompleteRunStart",false);
            Vector3 panel=Vector3.zero;bool found=false;
            for(int y=3;y<300&&!found;y++)for(int x=-60;x<60&&!found;x++)
            {
                var candidate=new Vector3(x*3,-y*3,0);Vector2Int d;
                if(!grid.TryGetDashDirectionAt(candidate,out d))continue;
                bool clear=true;for(int n=1;n<=5;n++)if(grid.TryGetDashDirectionAt(candidate+Vector3.right*(3*n),out d))clear=false;
                if(clear){panel=candidate;found=true;}
            }
            check(found,"A selected pilot generates usable panels");
            if(found)
            {
                actor.transform.position=panel;Set(m,"lastTravelDirection",Vector2Int.right);
                Call(m,"ContinueAfterStep");Call(m,"ContinueAfterStep");
                check(m.PilotCharge==2&&!m.IsMoving,"Two panels retain visible charge without starting a dash");
                Call(m,"ContinueAfterStep");check(m.PilotCharge==0&&m.IsPiercingDash,"Third panel consumes the charges and starts a piercing dash");
                int steps=0;while(m.IsMoving&&steps<8){var tween=Get<Sequence>(m,"moveSequence");if(tween==null)break;tween.Complete(true);steps++;}
                check(steps==5&&Vector3.Distance(actor.transform.position,panel+Vector3.right*15)<.01f,"The charged dash completes exactly five grid cells in the incoming direction");
            }
            Vector3 clay=Vector3.zero;bool clayFound=false;
            for(int y=3;y<300&&!clayFound;y++)for(int x=-60;x<60&&!clayFound;x++){var q=new Vector3(x*3,-y*3,0);if(grid.GetRockTypeIdAt(q)==9&&grid.GetRockHealthAt(q)>0){clay=q;clayFound=true;}}
            check(clayFound&&grid.HitRockAt(clay,1,false,Vector2Int.right,true).Destroyed,"Piercing dash breaks the two-hit clay rock in one hit");
            Set(pilot,"panelKind",PilotDefinition.PanelKind.Explosion);grid.ApplySelectedTypes();
            Vector3 blastPanel=Vector3.zero,blastRock=Vector3.zero;int before=0;bool blastFound=false;
            var offsets=new[]{Vector3.right,Vector3.left,Vector3.up,Vector3.down};
            for(int y=3;y<300&&!blastFound;y++)for(int x=-60;x<60&&!blastFound;x++)
            {
                var q=new Vector3(x*3,-y*3,0);Vector2Int d;if(!grid.TryGetDashDirectionAt(q,out d))continue;
                foreach(var offset in offsets){var rock=q+offset*3;int hp=grid.GetRockHealthAt(rock);if(hp>=3&&grid.GetRockTypeIdAt(rock)!=9){blastPanel=q;blastRock=rock;before=hp;blastFound=true;break;}}
            }
            if(blastFound){actor.transform.position=blastPanel;int health=p.CurrentHealth;Call(m,"ContinueAfterStep");check(grid.GetRockHealthAt(blastRock)==before-2&&p.CurrentHealth==health,"Explosive panel damages adjacent rock by two without harming the player");}
            else check(false,"Found an explosive panel next to a tough rock");
            check(profile.SelectPilot("engineer")&&profile.SelectedPilot=="engineer","The player can return to an owned pilot for free");
        }
        catch(Exception ex){check(false,"Fixture exception: "+ex);}
        finally{if(root!=null)Object.DestroyImmediate(root);if(pilot!=null)Object.DestroyImmediate(pilot);}
        check(original==PlayerPrefs.GetString("Drill.RockEconomy.v1",""),"Verification leaves the real profile unchanged");
        report.AppendLine("RESULT: "+(checks-failed)+"/"+checks);Directory.CreateDirectory("Docs/Previews/Pilots");File.WriteAllText("Docs/Previews/Pilots/verification.txt",report.ToString());return report.ToString();
    }
}
