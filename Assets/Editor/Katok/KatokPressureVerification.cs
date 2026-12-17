using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>Isolated deterministic checks; does not change the live save or wallet.</summary>
public static class KatokPressureVerification
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static void Field(object o,string n,object value)=>o.GetType().GetField(n,Flags).SetValue(o,value);
    static void Property(object o,string n,object value)=>o.GetType().GetProperty(n,Flags).SetValue(o,value);
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Play Mode required.");
        var report=new List<string>();int passed=0,failed=0;float oldScale=Time.timeScale;
        Action<bool,string> check=(ok,name)=>{report.Add((ok?"PASS ":"FAIL ")+name);if(ok)passed++;else failed++;};
        using(var f=new KatokBonusesVerification.Fixture())
        try
        {
            Time.timeScale=1;
            var pressure=f.C.GetComponent<KatokPressure>();
            if(pressure==null)throw new InvalidOperationException("Pressure component missing on pursuer.");
            var grid=UnityEngine.Object.FindFirstObjectByType<RockGridSpawner>();
            Field(pressure,"pursuer",f.C);Field(pressure,"player",f.P);Field(pressure,"movement",f.M);Field(pressure,"grid",grid);Field(pressure,"hub",null);
            Property(f.P,"PursuitStatus",f.S);f.C.enabled=true;Property(f.C,"IsChasing",true);
            var start=(Action<bool>)Delegate.CreateDelegate(typeof(Action<bool>),pressure,typeof(KatokPressure).GetMethod("OnStep",Flags));
            var advance=(Action<float>)Delegate.CreateDelegate(typeof(Action<float>),pressure,typeof(KatokPressure).GetMethod("Advance",Flags));
            var update=(Action)Delegate.CreateDelegate(typeof(Action),pressure,typeof(KatokPressure).GetMethod("Update",Flags));
            int warnings=0;pressure.WarningStarted+=()=>warnings++;
            Vector3 origin=f.P.transform.position;Vector2 cell=f.M.CellSize;
            start(false);check(!pressure.IsWatching,"Empty moves do not start a timer");
            start(true);check(pressure.IsWatching&&Mathf.Approximately(pressure.Remaining,4),"First rock hit starts one four-second timer");
            advance(.000001f);long before=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<10000;i++)advance(.000001f);long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
            check(allocated==0,"Ten thousand watch updates allocate no managed memory");
            Field(pressure,"remaining",4f);
            advance(1);start(true);check(Mathf.Abs(pressure.Remaining-3)<.001f,"Repeated hits cannot restart the timer");
            f.P.transform.position=origin+new Vector3(cell.x*7,-cell.y*14);advance(.01f);
            check(pressure.IsWatching,"The bottom corner of the top-anchored 15x15 area is inside");
            f.P.transform.position=origin+Vector3.down*(cell.y*15);advance(.01f);
            check(!pressure.IsWatching&&!pressure.IsBoosting,"Exiting the 15x15 area cancels pressure");
            f.P.transform.position=origin;start(true);advance(3);check(pressure.IsWarning&&warnings==1,"Warning triggers once one second before boost");
            advance(.5f);check(warnings==1&&!pressure.IsBoosting,"Warning does not repeat");
            Property(f.S,"FrozenSeconds",2f);float waiting=pressure.Remaining;advance(1);
            check(Mathf.Approximately(waiting,pressure.Remaining),"Freeze suspends the watch timer");Property(f.S,"FrozenSeconds",0f);
            Time.timeScale=0;update();check(Mathf.Approximately(waiting,pressure.Remaining),"Pause suspends the timer");Time.timeScale=1;
            advance(.5f);check(pressure.IsBoosting&&Mathf.Abs(pressure.Remaining-3)<.001f,"Timeout grants the three-second boost");
            check(Mathf.Abs(f.B.SpeedMultiplier-1.25f)<.001f,"Pressure adds 25 percent to pursuer speed");
            Property(f.C,"StoppedSeconds",2f);advance(1);check(Mathf.Abs(pressure.Remaining-3)<.001f,"Stopped pursuer does not waste its boost");Property(f.C,"StoppedSeconds",0f);
            advance(3);check(!pressure.IsBoosting&&!pressure.IsWatching&&Mathf.Abs(pressure.Remaining-8)<.001f,"Boost ends and starts eight-second cooldown");
            start(true);check(!pressure.IsWatching,"Hits during cooldown cannot start another timer");
            advance(8);check(pressure.IsWatching&&Mathf.Abs(pressure.Remaining-4)<.001f,"Lingering through cooldown starts a fresh watch");
            advance(4);advance(3);f.P.transform.position=origin+Vector3.up*(cell.y*3);advance(8);
            check(!pressure.IsWatching&&!pressure.IsBoosting,"Leaving during cooldown prevents an unwanted rearm");
            f.P.transform.position=origin;start(true);f.B.Run.Grant(KatokBonusKind.Motor,2);f.B.Run.Grant(KatokBonusKind.Turbo,2);Property(f.B,"TurboSeconds",4f);f.B.ApplyMark(2);advance(4);
            check(f.B.SpeedMultiplier<=f.Config.maximumSpeedMultiplier+.001f,"Speed bonuses respect the existing cap");
        }
        finally{Time.timeScale=oldScale;}
        report.Add("RESULT: "+passed+" passed, "+failed+" failed");return string.Join("\n",report);
    }
}
