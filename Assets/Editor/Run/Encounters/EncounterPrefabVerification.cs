using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

/// <summary>Exercises prefab-driven encounters with an isolated player, grid and in-memory wallet.</summary>
public static class EncounterPrefabVerification
{
    private const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private sealed class Memory:IRockEconomyStorage
    {public string Json;public string Load()=>Json;public void Save(string json)=>Json=json;}
    private static T Get<T>(object obj,string field)=>(T)obj.GetType().GetField(field,F).GetValue(obj);
    private static void Set(object obj,string field,object value)=>obj.GetType().GetField(field,F).SetValue(obj,value);
    private static object Call(object obj,string method,params object[] args)=>obj.GetType().GetMethod(method,F).Invoke(obj,args);

    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Run in Play Mode.");
        var log=new List<string>();
        Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidOperationException(name);log.Add("PASS "+name);};
        string save=PlayerPrefs.GetString("Drill.RockEconomy.v1","");
        var live=Object.FindFirstObjectByType<RunEncounterDirector>();var liveData=new SerializedObject(live);
        var mainBank=Object.FindFirstObjectByType<RockEconomy>();
        var root=new GameObject("Encounter prefab verification");root.SetActive(false);root.transform.position=Vector3.right*40000;
        try
        {
            var actor=new GameObject("Isolated player");actor.transform.SetParent(root.transform,false);
            var player=actor.AddComponent<PlayerSystem>();var movement=actor.AddComponent<PlayerMovement>();
            var terrain=new GameObject("Isolated grid");terrain.transform.SetParent(root.transform,false);
            var grid=terrain.AddComponent<RockGridSpawner>();grid.enabled=false;
            var bank=terrain.AddComponent<RockEconomy>();bank.Initialize(mainBank.Catalog,new Memory(),mainBank.Artifacts);
            var director=terrain.AddComponent<RunEncounterDirector>();
            Set(bank,"player",player);Set(bank,"spawner",grid);Set(player,"economy",bank);Set(player,"rockSpawner",grid);
            Set(grid,"player",actor.transform);Set(grid,"economy",bank);Set(grid,"catalog",mainBank.Catalog);
            Set(movement,"playerSystem",player);Set(movement,"rockSpawner",grid);
            Set(director,"player",player);Set(director,"grid",grid);Set(director,"worldCamera",Camera.main);Set(director,"economy",bank);
            Set(director,"experienceSprite",Get<Sprite>(live,"experienceSprite"));
            foreach(var field in new[]{"forkPrefab","cargoPrefab","unstablePrefab","mechanismPrefab"})
            {
                var prefab=(RunEncounterView)liveData.FindProperty(field).objectReferenceValue;
                check(prefab!=null&&PrefabUtility.IsPartOfPrefabAsset(prefab),field+" references an editable prefab");Set(director,field,prefab);
            }
            var power=actor.AddComponent<EnergyBatteryPowerup>();
            var sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Powerups/Energy-Battery-v2.png");Set(power,"batterySprite",sprite);
            root.SetActive(true);player.enabled=movement.enabled=director.enabled=power.enabled=false;
            int finished=-1;bool completed=false;
            director.TutorialEncounterFinished+=(index,success)=>{finished=index;completed=success;};
            director.SetTutorialMode(true);
            var entries=Get<Array>(director,"encounters");var anchor=new Vector2Int(0,-10);
            Func<int,object> begin=index=>
            {
                var e=entries.GetValue(index);Set(director,"active",e);finished=-1;completed=false;Call(e,"Begin",anchor);return e;
            };
            Action<object,Vector2Int> destroy=(e,cell)=>Call(e,"Destroyed",cell,new RockDestroyedInfo(grid.WorldAt(cell),0,null,0));

            var fork=begin(0);var forkView=Get<RunEncounterView>(fork,"view");
            var forkObjectives=Get<GameObject[]>(forkView,"objectives");
            check(forkView.GetComponentsInChildren<TMPro.TMP_Text>().Length==2,"Fork instantiates both authored reward labels");
            check(forkObjectives[0].GetComponentInChildren<TMPro.TMP_Text>().text == "+35" &&
                forkObjectives[1].GetComponentInChildren<TMPro.TMP_Text>().text ==
                    (DrillLanguage.IsEnglish ? "ARTIFACT" : "АРТЕФАКТ"),
                "First fork tells players what the two paths award before choosing");
            var coinLabel = forkObjectives[0].GetComponentInChildren<TMPro.TMP_Text>();
            var itemLabel = forkObjectives[1].GetComponentInChildren<TMPro.TMP_Text>();
            coinLabel.ForceMeshUpdate();
            itemLabel.ForceMeshUpdate();
            check(coinLabel.transform.TransformPoint(coinLabel.textBounds.max).x <
                  itemLabel.transform.TransformPoint(itemLabel.textBounds.min).x,
                "The two tutorial rewards have separate text bounds");
            var coinsBefore = bank.Inventory.Coins;
            destroy(fork,anchor+Vector2Int.left);
            check(!forkObjectives[0].activeSelf&&finished==0&&completed,"Tutorial fork hides the collected reward and completes after one choice");
            check(bank.Inventory.Coins == coinsBefore + 35,"First coin branch pays its displayed bonus");

            var startLevel = player.Level;
            fork=begin(0);
            destroy(fork,anchor+Vector2Int.right);
            check(finished==0 && completed && player.Level == startLevel + 1,
                "First experience branch advances exactly one artifact level through PlayerSystem");

            director.SetTutorialMode(false);fork=begin(0);forkView=Get<RunEncounterView>(fork,"view");
            coinsBefore = bank.Inventory.Coins;
            int xpBefore = player.CurrentExperience;
            destroy(fork,anchor+Vector2Int.left);check(Get<object>(director,"active")!=null,"Normal fork remains until both rewards are collected");
            destroy(fork,anchor+Vector2Int.right);check(Get<object>(director,"active")==null,"Normal fork completes after both choices");director.SetTutorialMode(true);
            check(bank.Inventory.Coins == coinsBefore + 6 && player.CurrentExperience == xpBefore + 4,
                "Normal fork keeps its original coin and XP rewards");

            var firstCargoWindow = typeof(RunEncounterDirector).GetMethod("IsFirstCargoWindow", BindingFlags.Static | BindingFlags.NonPublic);
            Func<float,bool> inCargoWindow = second => (bool)firstCargoWindow.Invoke(null, new object[] { second });
            check(!inCargoWindow(29.9f) && inCargoWindow(30f) && inCargoWindow(45f) && !inCargoWindow(45.1f),
                "First cargo placement runs inside the active 30 to 45 second window");

            var cargo=begin(1);var cargoView=Get<RunEncounterView>(cargo,"view");
            check((bool)Call(cargo,"Blocks",anchor),"Cargo blocks its center until locks are broken");
            destroy(cargo,anchor+Vector2Int.left);
            check(!Get<GameObject[]>(cargoView,"objectives")[1].activeSelf&&cargoView.StatusLabel.text.StartsWith("1/3"),"Cargo hides the correct lock and updates its authored counter");
            destroy(cargo,anchor+Vector2Int.right);destroy(cargo,anchor+Vector2Int.down);
            check(finished==1&&completed,"Cargo finishes after all three locks");

            var unstable=begin(2);var unstableView=Get<RunEncounterView>(unstable,"view");Set(unstable,"armed",true);Call(unstable,"Tick",1.2f);
            check(unstableView.StatusLabel.text=="2"&&unstableView.Cracks.enabled&&unstableView.Cracks.sprite==unstableView.CrackFrames[1],"Deposit uses the prefab countdown and crack frames");
            Call(unstable,"Tick",2f);check(finished==2&&completed,"Deposit detonates at the end of its countdown");
            unstable=begin(2);destroy(unstable,anchor);check(finished==2&&completed,"Drilling the deposit completes it immediately");

            var mechanism=begin(3);var mechanismView=Get<RunEncounterView>(mechanism,"view");Call(mechanism,"Tick",2f);
            var relayObjectives = Get<GameObject[]>(mechanismView, "objectives");
            check(relayObjectives[0].GetComponentInChildren<TMPro.TMP_Text>().text == "1" &&
                relayObjectives[1].GetComponentInChildren<TMPro.TMP_Text>().text == "2" &&
                relayObjectives[2].GetComponentInChildren<TMPro.TMP_Text>().text == "3",
                "Relay glyphs identify three objectives without relying on color");
            check(Get<float>(mechanism,"remaining")==10f,"Relay timer waits for the first hit");Call(mechanism,"Hit",anchor);Call(mechanism,"Tick",2f);
            check(mechanismView.StatusLabel.text.StartsWith("8s"),"Relay timer updates the authored label after the first hit");
            destroy(mechanism,anchor+Vector2Int.left);check(!Get<GameObject[]>(mechanismView,"objectives")[0].activeSelf,"Relay hides its completed objective group");
            check(mechanismView.StatusLabel.text.EndsWith("1/3"),"Relay timer retains completion progress after a hit");
            destroy(mechanism,anchor);destroy(mechanism,anchor+Vector2Int.right);check(finished==3&&completed,"All three relays complete the challenge");
            mechanism=begin(3);Call(mechanism,"Hit",anchor);Call(mechanism,"Tick",10.1f);check(Get<object>(director,"active")==null,"Relay timeout removes the prefab instance");

            bank.Inventory.Freeze();
            bank.Progression.Settle(bank.Inventory, 250f);
            object[] goal = { bank.Progression, null, 0 };
            check((bool)Call(director, "TryGetNextEncounterGoal", goal) && (int)goal[2] == 400,
                "Returning player gets the first unobserved configured encounter goal");
            Call(bank.Progression, "MarkFieldLesson", 1);
            check((bool)Call(director, "TryGetNextEncounterGoal", goal) && (int)goal[2] == 750,
                "A seen encounter is replaced by the next configured goal");

            // A temporary template proves that placement and text styling survive instantiation.
            var template=Object.Instantiate(Get<RunEncounterView>(director,"cargoPrefab"),root.transform);
            var icon=template.GetComponentInChildren<SpriteRenderer>();icon.transform.localPosition=new Vector3(.4f,.7f,-.2f);icon.color=Color.green;
            template.StatusLabel.fontSize=13;template.StatusLabel.rectTransform.anchoredPosition+=Vector2.up*.3f;
            Set(director,"cargoPrefab",template);cargo=begin(1);cargoView=Get<RunEncounterView>(cargo,"view");
            var actual=cargoView.GetComponentInChildren<SpriteRenderer>();
            check(actual.transform.localPosition==icon.transform.localPosition&&actual.color==icon.color&&cargoView.StatusLabel.fontSize==13&&cargoView.StatusLabel.rectTransform.anchoredPosition==template.StatusLabel.rectTransform.anchoredPosition,"Prefab edits to positions, colors and typography survive runtime creation");
            director.CancelTutorialEncounter();check(Get<object>(director,"active")==null,"Cancelling a lesson releases the prefab view");

            check(sprite!=null&&sprite.rect.size==new Vector2(32,48)&&sprite.texture.filterMode==FilterMode.Point,"Battery uses the new 32x48 pixel sprite with Point filtering");
            check(Get<SpriteRenderer>(power,"battery").sprite==sprite&&Get<SpriteRenderer>(power,"battery").sharedMaterial!=null,"Pickup renderer uses the new battery and a valid material");
            power.Activate();float seconds=power.Remaining;power.Advance(0);
            check(power.IsActive&&power.Remaining==seconds,"Battery activation and paused duration are preserved");
            power.Advance(power.Duration+.1f);check(!power.IsActive,"Battery expires after its configured duration");
        }
        finally{root.SetActive(false);Object.DestroyImmediate(root);}
        check(save==PlayerPrefs.GetString("Drill.RockEconomy.v1",""),"Verification preserves the real player profile");
        log.Add("RESULT: "+log.Count+" passed, 0 failed");Directory.CreateDirectory("Tests/EncounterPrefabs");
        File.WriteAllLines("Tests/EncounterPrefabs/verification.txt",log);return string.Join("\n",log);
    }
}
