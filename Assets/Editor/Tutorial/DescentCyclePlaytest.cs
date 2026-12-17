using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Opt-in editor driver. It only uses the isolated economy created by FirstRunTutorialVerification.
// Simulated inputs exercise actual drafts, drill steps, settlement, dock UI and scene restarts.
public static class DescentCyclePlaytest
{
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly List<string> report = new();
    private static PlayerSystem player;
    private static PlayerMovement movement;
    private static RunItemDraft draft;
    private static FirstRunTutorialView guide;
    private static HubController hub;
    private static RockEconomy economy;
    private static RockGridSpawner grid;
    private static float nextAction, began, deadline, stepReadyAt, rate;
    private static int run, target, actions;
    private static bool quick, finished, captured, sawOpportunity, sawThreat;
    private static string lastButton;
    public static string Status => string.Join("\n",report);

    public static void Start(int runs=5, bool fast=false, float simulationRate=1f)
    {
        if (!Application.isPlaying || RockEconomy.VerificationStorage==null)
            throw new InvalidOperationException("Use PlayWithFreshProfile() or PlayWithCarriedProfile() first.");
        EditorApplication.update -= Tick;
        report.Clear();
        player=null;
        quick=fast;
        rate=Mathf.Clamp(simulationRate,1,3);
        target=runs;
        run=0;
        deadline=Time.realtimeSinceStartup+900;
        EditorApplication.update += Tick;
    }

    public static void Stop()
    {
        EditorApplication.update -= Tick;
        if (Application.isPlaying && Time.timeScale>1) Time.timeScale=1;
    }
    private static void Note(string line)
    {
        report.Add(line);
        Debug.Log("CYCLE "+line);
    }
    private static void Shot(string suffix)
    {
        ScreenCapture.CaptureScreenshot("Temp/Cycle-"+(quick?"fast":"steady")+"-"+run+"-"+suffix+".png");
    }

    private static void Tick()
    {
        if(!EditorApplication.isPlaying || RockEconomy.VerificationStorage==null){Stop();return;}
        if(EditorApplication.isPaused)return;
        try { Advance(); }
        catch(Exception ex){Stop();Note("ERROR "+ex);}
    }

    private static void Advance()
    {
        float now=Time.realtimeSinceStartup;
        if(now>deadline){Note("TIMEOUT");Stop();return;}
        if(player==null)
        {
            player=Object.FindFirstObjectByType<PlayerSystem>();
            if(player==null)return;
            movement=player.GetComponent<PlayerMovement>();
            hub=player.GetComponent<HubController>();
            draft=player.GetComponent<RunItemDraft>();
            grid=Object.FindFirstObjectByType<RockGridSpawner>();
            guide=Object.FindFirstObjectByType<FirstRunTutorialView>(FindObjectsInactive.Include);
            economy=Object.FindFirstObjectByType<RockEconomy>();
            nextAction=now+.65f;
            run++;
            actions=0;
            stepReadyAt=0;
            lastButton="";
            began=now;
            finished=captured=sawOpportunity=sawThreat=false;
            Note($"Run {run}, best {economy.Progression.BestDepth:0}, tier {economy.Progression.AssistTier}");
            return;
        }
        if (now<nextAction)return;
        var profile=economy.Progression;
        if(player.IsDead)
        {
            if(!finished)
            {
                Note($"End {run}: {profile.LastDepth:0}m / {economy.Inventory.TotalRocks} rocks / {economy.RunDepthTokensEarned} tokens / {actions} actions / {now-began:0.0}s");
                finished=true;nextAction=now+.7f;return;
            }
            if(!captured){Shot("crusher"); captured=true;nextAction=now+2.6f;return;}
            var crusher=Object.FindFirstObjectByType<RockCrusherView>();
            if (crusher!=null && crusher.IsPlaying && now-nextAction<6f) return;
            if(crusher==null || crusher.IsPlaying || crusher.DisplayedCoins!=economy.Inventory.Coins)
                throw new InvalidOperationException("Crusher did not reconcile coins");
            if(run>=target)
            {
                Shot("summary");
                Note($"DONE {run}, completed={profile.TutorialCompleted}, record={profile.BestDepth:0}, tokens={profile.DepthTokenBalance}, moves={player.MaxMoves}");
                Stop();return;
            }
            Object.FindFirstObjectByType<UIPlayer>().TutorialRestartTarget.GetComponent<Button>().onClick.Invoke();
            nextAction=now+1;
            return;
        }
        if (draft.IsOpen)
        {
            if(!draft.InputReady)return;
            if(actions==0)Note("Draft "+draft.Service.Offers[0].Id);
            draft.Choose(0);nextAction=now+.1f;return;
        }
        if(player.CanUpgrade)
        {
            if(!player.GetComponent<FirstRunTutorial>().IsActive)
            {
                hub.RequestLaunch(); nextAction=now+.3f;return;
            }
            var focus=typeof(FirstRunTutorialView).GetField("target",Fields).GetValue(guide) as RectTransform;
            var button=focus!=null?focus.GetComponentInParent<Button>():null;
            if(button==null || !button.isActiveAndEnabled || !button.IsInteractable())return;
            if(lastButton!=button.name){Note("Dock "+button.name);lastButton=button.name;}
            button.onClick.Invoke();
            nextAction=now+.65f;
            return;
        }
        if(!player.IsPlaying || player.IsHubLaunching || Time.timeScale<=0)return;
        if (rate>1 && Time.timeScale==1) Time.timeScale=rate;
        if(movement.IsMoving || Time.time<stepReadyAt)return;
        if(!sawOpportunity && (int)typeof(RockGridSpawner).GetField("opportunityPool",Fields).GetValue(grid)>=0)
        {
            var cell=(Vector2Int)typeof(RockGridSpawner).GetField("opportunityCell",Fields).GetValue(grid);
            Note("Opportunity "+cell+" rock="+grid.GetRockTypeIdAt(grid.WorldAt(cell)));
            sawOpportunity=true;
        }
        if(!sawThreat && actions>=12){Shot("chase");sawThreat=true;}
        if(!player.CanMove || (quick && player.MaximumDepth>=1200))return;
        var dir=Vector2Int.down;
        if(quick && grid.GetRockHealthAt(player.transform.position+Vector3.down*movement.CellSize.y)>player.DrillDamage)
            dir=Vector2Int.right;
        if(movement.TryMove(dir))
        {
            actions++;
            stepReadyAt=Time.time+(quick?.18f:.52f);
        }
    }
}
