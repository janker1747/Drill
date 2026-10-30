using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DG.Tweening;
using UnityEngine;
using Object=UnityEngine.Object;

public static class KatokRocketVerification
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static readonly List<string> log=new();
    static T Get<T>(object o,string n)=>(T)o.GetType().GetField(n,F).GetValue(o);
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,F).SetValue(o,v);
    static void Prop(object o,string n,object v)=>o.GetType().GetProperty(n,F).SetValue(o,v);
    static void Check(bool ok,string label)=>log.Add((ok?"PASS ":"FAIL ")+label);
    static bool Near(Vector3 a,Vector3 b)=>(a-b).sqrMagnitude<.0001f;
    static Vector3 Center(LineRenderer l)=>(l.GetPosition(0)+l.GetPosition(2))*.5f;
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Play Mode in the hub required.");
        log.Clear();float time=Time.timeScale;string save=PlayerPrefs.GetString("Drill.RockEconomy.v1","");
        int health=Object.FindFirstObjectByType<PlayerSystem>().CurrentHealth;
        try
        {
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.ReadyRocket(KatokBonusKind.Ice);f.M.enabled=true;
                var directions=new[]{Vector2Int.down,Vector2Int.left,Vector2Int.right};
                bool ahead=true,aligned=true;
                foreach(var dir in directions)
                {
                    f.ReadyRocket(KatokBonusKind.Ice);f.M.TryMove(dir);
                    f.B.AdvanceAbilities(.01f);var delta=f.B.AimPosition-f.M.SnapToCell(f.M.ProgressPosition);
                    ahead&=Vector2.Dot((Vector2)delta,dir)>0&&delta.magnitude<=f.Config.rocketLeadCells*3+.01f;
                    aligned&=Near(f.B.AimPosition,f.M.SnapToCell(f.B.AimPosition));
                    f.B.Interrupt();f.M.enabled=false;f.M.enabled=true;
                }
                Check(ahead,"Moving player is targeted ahead, with a bounded lead in all forward/lateral directions");
                Check(aligned,"Predicted landing targets are aligned to the gameplay grid");
                f.ReadyRocket(KatokBonusKind.Ice);f.B.AdvanceAbilities(.01f);
                Check(Near(f.B.AimPosition,f.M.SnapToCell(f.Actor.transform.position)),"Stationary player is targeted at the current cell");
                var outer=Get<LineRenderer>(f.B,"targetOutline");var countdown=Get<LineRenderer>(f.B,"targetCountdown");
                Check(outer.enabled&&countdown.enabled&&Near(Center(outer),f.B.AimPosition),"Landing boundary and countdown appear before launch");
                Vector3 aim=f.B.AimPosition;float radius=Mathf.Abs(countdown.GetPosition(0).x-aim.x);
                f.Actor.transform.position+=Vector3.right*3;f.B.AdvanceAbilities(.3f);
                Check(Near(f.B.AimPosition,aim)&&Mathf.Abs(countdown.GetPosition(0).x-aim.x)<radius,"Countdown shrinks while the announced target stays fixed during a dodge");
                f.B.AdvanceAbilities(Get<float>(f.B,"windup"));
                Check(f.B.HasProjectile&&outer.enabled&&countdown.enabled&&Near(Center(outer),aim),"Ground warning remains visible after launch");
                float duration=f.B.FlightRemaining;Vector3 start=f.B.ProjectilePosition;
                f.B.AdvanceAbilities(duration*.5f);Vector3 midpoint=f.B.ProjectilePosition;
                Check(midpoint.y>Vector3.Lerp(start,aim,.5f).y+f.Config.rocketArcHeight*.8f,"Existing rocket sprite follows an elevated arc to the ground target");
                Check(f.B.ProjectileHits==0&&!f.S.IsFrozen,"Flying sprite cannot apply its effect before landing");
                f.B.AdvanceAbilities(duration*.5f+.01f);
                Check(!f.B.HasProjectile&&!f.S.IsFrozen&&f.B.ProjectileHits==0,"Moving to the adjacent cell dodges the ground explosion");
                Check(!outer.enabled&&!countdown.enabled&&Get<LineRenderer>(f.B,"impactOutline").enabled&&Near(f.B.ProjectilePosition,aim),"Marker ends exactly at impact in the advertised location");
                f.M.enabled=false;
                foreach(var kind in new[]{KatokBonusKind.Ice,KatokBonusKind.Slime,KatokBonusKind.Drain,KatokBonusKind.Heat,KatokBonusKind.Mark})
                {
                    f.ReadyRocket(kind,2);Prop(f.P,"CurrentMoves",10);f.Fire();f.Actor.transform.position=f.B.AimPosition;
                    int hits=f.B.ProjectileHits,hp=f.P.CurrentHealth;f.B.AdvanceAbilities(f.B.FlightRemaining+.01f);
                    Check(f.B.ProjectileHits==hits+1&&f.P.CurrentHealth==hp,"Landing applies "+kind+" without health damage");
                }
                f.ReadyRocket(KatokBonusKind.Ice);f.Fire();f.Actor.transform.position=f.B.AimPosition;
                f.Fx.ApplyEffect(RockEffectKind.Shield,f.Actor.transform.position,Vector2Int.down);f.B.AdvanceAbilities(f.B.FlightRemaining+.01f);
                Check(!f.S.IsFrozen&&!f.Fx.HasShield,"Shield absorbs the complete landing effect");
                f.ReadyRocket(KatokBonusKind.Ice);f.Fire();aim=f.B.AimPosition;f.C.transform.position+=Vector3.right*1000;f.B.AdvanceAbilities(.1f);
                Check(f.B.HasProjectile&&outer.enabled&&countdown.enabled&&Near(Center(outer),aim),"Already-launched target stays visible even when the launcher leaves camera");
                f.ReadyRocket(KatokBonusKind.Ice);f.Fire();f.C.enabled=true;f.C.StopFor(3);
                Check(f.B.HasProjectile&&outer.enabled&&countdown.enabled,"Stopping Katok does not erase an in-flight warning");f.C.enabled=false;
                f.ReadyRocket(KatokBonusKind.Ice);f.B.AdvanceAbilities(.01f);f.B.Interrupt();
                Check(!f.B.HasProjectile&&!outer.enabled&&!countdown.enabled,"Cancelling preparation removes both markers without firing");
                f.ReadyRocket(KatokBonusKind.Ice);f.B.AdvanceAbilities(.01f);aim=f.B.AimPosition;
                f.Actor.transform.position=aim+Vector3.left*3;f.B.AdvanceAbilities(Get<float>(f.B,"windup"));
                duration=f.B.FlightRemaining;f.Actor.transform.position=aim+Vector3.right*3;int before=f.B.ProjectileHits;
                f.B.AdvanceAbilities(duration*2);
                Check(f.B.ProjectileHits==before+1,"Low-FPS overshoot tests the player at actual landing time inside the frame");
                f.ReadyRocket(KatokBonusKind.Ice);f.B.AdvanceAbilities(.01f);aim=f.B.AimPosition;
                f.Actor.transform.position=aim+Vector3.left*3;f.B.AdvanceAbilities(Get<float>(f.B,"windup"));
                f.Actor.transform.position=aim+Vector3.right*3;before=f.B.ProjectileHits;f.B.AdvanceAbilities(f.B.FlightRemaining);
                Check(f.B.ProjectileHits==before,"Crossing the target earlier is safe when outside at the actual impact");
                f.ReadyRocket(KatokBonusKind.Ice);f.Fire();duration=f.B.FlightRemaining;f.B.AdvanceAbilities(0);
                Check(f.B.FlightRemaining==duration&&outer.enabled,"A true pause freezes flight without removing the warning");
                f.ReadyRocket(KatokBonusKind.Ice);f.M.enabled=true;f.Actor.transform.position=new Vector3(40010,0,0);f.C.transform.position=f.Actor.transform.position+Vector3.up*9;
                f.M.TryMove(Vector2Int.right);f.B.AdvanceAbilities(.01f);var vp=f.Camera.WorldToViewportPoint(f.B.AimPosition);
                Check(f.B.IsWinding&&vp.x>=.03f&&vp.x<=.97f&&vp.y>=.04f&&vp.y<=.96f,"Prediction shortens near camera edges so the player can see the warning");
                f.M.enabled=false;
                f.ReadyRocket(KatokBonusKind.Ice);f.Fire();f.P.TakeDamage(999);
                Check(!f.B.HasProjectile&&!outer.enabled&&!countdown.enabled,"Death cancels projectile and all landing warnings");
            }
            using(var f=new KatokBonusesVerification.Fixture())
            {
                f.ReadyRocket(KatokBonusKind.Ice,1);f.Fire();f.Actor.transform.position=f.B.AimPosition;f.B.Run.Grant(KatokBonusKind.Ice,2);f.B.AdvanceAbilities(f.B.FlightRemaining+.01f);
                Check(Mathf.Abs(f.S.FrozenSeconds-.4f)<.001f,"A launched rank-I rocket retains its effect after a rank-II upgrade");
            }
            Check(save==PlayerPrefs.GetString("Drill.RockEconomy.v1","")&&health==Object.FindFirstObjectByType<PlayerSystem>().CurrentHealth,"Live profile and player health unchanged");
        }
        catch(Exception e){log.Add("FAIL "+e);}
        finally{Time.timeScale=time;}
        log.Add("RESULT: "+log.Count(x=>x.StartsWith("PASS"))+" passed, "+log.Count(x=>x.StartsWith("FAIL"))+" failed");
        Directory.CreateDirectory("Docs/Previews/KatokRockets");File.WriteAllLines("Docs/Previews/KatokRockets/verification.txt",log);return string.Join("\n",log);
    }
}
