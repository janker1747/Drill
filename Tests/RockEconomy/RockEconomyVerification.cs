using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

public sealed class RockEconomyVerification : MonoBehaviour
{
    private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    private static bool running;
    private readonly StringBuilder report=new();private int checks,failures;
    private sealed class Memory : IRockEconomyStorage {public string Json="";public int Saves;public string Load()=>Json;public void Save(string json){Json=json;Saves++;}}
    private static T Get<T>(object o,string field)=>(T)o.GetType().GetField(field,Flags).GetValue(o);
    private static void Set(object o,string field,object value)=>o.GetType().GetField(field,Flags).SetValue(o,value);
    private void Check(bool value,string label){checks++;if(!value)failures++;report.AppendLine((value?"PASS ":"FAIL ")+label);}
    private void VerifyModel(RockCatalog catalog)
    {
        Check(catalog.Count==21,"Catalog contains 18 stone families and three dash panel definitions");
        int pieces=0,unused=0;bool valid=true;
        for(int i=0;i<catalog.Count;i++) {var t=catalog.Get(i);if(t.Kind!=RockTypeDefinition.BlockKind.Rock)continue;pieces+=t.CrusherFragments?.Length??0;if(!t.CanSpawn)unused++;valid&=t.VariantCount==3&&t.CoinValue>=0&&t.CoinValue<=5;}
        Check(pieces==54&&unused==0&&valid,"All 54 native pieces remain available and clay now has a spawnable prefab");
        Check(catalog.Find(1).CoinValue==1&&catalog.Find(2).CoinValue==3&&catalog.Find(3).CoinValue==5,"Gray/gold/red coin values match 1/3/5");
        var store=new Memory();var p=new RockProgression(catalog,store);
        Check(p.Balance==0&&p.IsOwned(catalog.Find(1))&&p.IsOwned(catalog.Find(2))&&p.IsOwned(catalog.Find(3))&&!p.IsOwned(catalog.Find(7)),"New profile starts with the required gray, experience and strong families unlocked");
        var selection=new RockProgression(catalog,new Memory());selection.TrySetEnabled(1,false);selection.TrySetEnabled(2,false);Check(!selection.TrySetEnabled(3,false),"Required starting stones cannot be disabled");
        Check(!p.TryBuy(7)&&p.Balance==0,"Insufficient funds cannot buy a stone or create negative currency");
        var run=p.BeginRun();
        run.Record(1,0,1);run.Record(1,1,1);run.Record(1,2,1);run.Record(2,1,3);run.Record(3,2,5);run.Record(7,0,0);
        Check(run.TotalRocks==6&&run.Coins==11,"Inventory records variant counts and exact mixed 1/3/5/zero-value reward");
        Check(!run.Record(999,0,5)&&!run.Record(1,-1,5)&&!run.Record(1,9,5)&&!run.Record(4,0,5),"Unknown IDs, invalid variants and panels cannot enter stone inventory");
        Check(typeof(RunRockInventory.Entry).GetFields().All(f=>f.FieldType==typeof(int)||f.FieldType==typeof(long)),"Loot entries contain only numeric IDs, variants, counts and reward totals");
        Check(store.Saves==1&&!p.Settle(run),"Recording loot performs no saves and unfinished runs cannot be claimed");
        run.Freeze();Check(!run.Record(1,0,1)&&p.Settle(run)&&p.Balance==11&&store.Saves==2,"Death freezes the inventory and commits currency exactly once");
        Check(!p.Settle(run)&&p.Balance==11&&store.Saves==2,"Repeated death or animation callback cannot pay twice");
        var next=p.BeginRun();for(int i=0;i<50;i++)next.Record(1,i%3,1);next.Freeze();p.Settle(next);
        Check(p.Balance==61&&!p.Settle(run),"An older completed run cannot be replayed after a newer payout");
        Check(p.TryBuy(7)&&p.Balance==31&&p.IsOwned(catalog.Find(7)),"Researching charge stone spends its configured 30 coins and unlocks it");
        Check(!p.TryBuy(7)&&p.Balance==31,"Owned stone cannot be charged twice");
        Check(!p.TrySetEnabled(1,false)&&!p.TrySetEnabled(2,false)&&!p.TrySetEnabled(3,false)&&!p.TrySetEnabled(9,false)&&p.IsEnabled(catalog.Find(7))&&p.IsEnabled(catalog.Find(1)),"All four base rocks stay in the pool alongside purchased selections");
        Check(p.TrySetEnabled(7,false)&&!p.TrySetEnabled(10,true)&&!p.TryBuy(9),"Optional stones can all be disabled, locked stones stay unavailable and clay is free");
        var loaded=new RockProgression(catalog,store);
        Check(loaded.Balance==31&&loaded.IsOwned(catalog.Find(7))&&loaded.IsEnabled(catalog.Find(1))&&!loaded.IsEnabled(catalog.Find(7)),"Single saved record restores wallet, purchases and toggles");
        var empty=loaded.BeginRun();empty.Freeze();Check(loaded.Settle(empty)&&loaded.Balance==31,"Empty run settles safely with no currency change");
        var corrupt=new RockProgression(catalog,new Memory{Json="{\"balance\":-8,\"rocks\":[{\"id\":1,\"owned\":true,\"enabled\":false}]}"});
        Check(corrupt.Balance==0&&(corrupt.IsEnabled(catalog.Find(1))||corrupt.IsEnabled(catalog.Find(2))||corrupt.IsEnabled(catalog.Find(3))),"Invalid negative balance and empty saved selection recover to a playable profile");
        var limitedStore=new Memory{Json="{\"balance\":5000}"};var limited=new RockProgression(catalog,limitedStore);
        Check(new[]{7,10,11,12}.All(id=>limited.TryResearch(id))&&limited.EnabledOptionalCount==4,"Four optional research slots exclude all four base families");
        long cappedBalance=limited.Balance;Check(limited.TryResearch(13)&&limited.Balance==cappedBalance-catalog.Find(13).UnlockPrice&&limited.IsOwned(catalog.Find(13))&&!limited.IsEnabled(catalog.Find(13)),"Research remains purchasable at the cap without adding a fifth selected stone");
        int cappedSaves=limitedStore.Saves;Check(!limited.TrySetEnabled(13,true)&&limitedStore.Saves==cappedSaves,"A fifth inclusion is rejected without writing the profile");
        Check(limited.TrySetEnabled(7,false)&&limited.TrySetEnabled(13,true)&&limited.EnabledOptionalCount==4,"Removing an optional stone makes a slot available immediately");
        var limitedReloaded=new RockProgression(catalog,limitedStore);Check(limitedReloaded.EnabledOptionalCount==4&&limitedReloaded.IsOwned(catalog.Find(7))&&!limitedReloaded.IsEnabled(catalog.Find(7))&&limitedReloaded.IsEnabled(catalog.Find(13)),"Four-slot selections and disabled ownership survive a profile reload");
        var oversizedStore=new Memory{Json="{\"balance\":777,\"startingRocksVersion\":1,\"artifacts\":[\"tip\"],\"upgrades\":[{\"id\":\"Moves\",\"level\":2}],\"rocks\":["+string.Join(",",new[]{7,10,11,12,13,14}.Select(id=>"{\"id\":"+id+",\"owned\":true,\"enabled\":true}"))+"]}"};
        var migrated=new RockProgression(catalog,oversizedStore);Check(migrated.EnabledOptionalCount==4&&new[]{7,10,11,12,13,14}.All(id=>migrated.IsOwned(catalog.Find(id)))&&migrated.Balance==777&&migrated.IsArtifactOwned("tip")&&migrated.UpgradeLevel(PlayerUpgradeStat.Moves)==2,"Oversized legacy selections keep every unlock, wallet and upgrades while limiting active purchases");
        var stress=new RunRockInventory(catalog);stress.Record(1,0,99);stress.Record(1,0,-1);
        Check(stress.Coins==5&&stress.TotalRocks==2,"Reward values are clamped to the supported 0–5 range");
        for(int i=0;i<100;i++)stress.Record(1,i%3,1);
#if UNITY_EDITOR
        long before=GC.GetAllocatedBytesForCurrentThread();
#endif
        for(int i=0;i<10000;i++)stress.Record(1,i%3,1);
#if UNITY_EDITOR
        long bytes=GC.GetAllocatedBytesForCurrentThread()-before;Check(bytes==0,"10000 warmed inventory records allocate "+bytes+" managed bytes");
#endif
        Check(stress.EntryCount==54&&stress.TotalRocks==10102,"Long runs keep a fixed-size numeric inventory");
    }
    private void VerifySelection(RockCatalog catalog)
    {
        var root=new GameObject("Selection fixture");root.SetActive(false);
        var actor=new GameObject("Fixture player");actor.transform.SetParent(root.transform);var state=actor.AddComponent<PlayerSystem>();
        var terrain=new GameObject("Fixture grid");terrain.transform.SetParent(root.transform);var grid=terrain.AddComponent<RockGridSpawner>();
        var economy=terrain.AddComponent<RockEconomy>();economy.Initialize(catalog,new Memory{Json="{\"balance\":100}"});
        Set(economy,"player",state);Set(economy,"spawner",grid);Set(state,"rockSpawner",grid);Set(grid,"catalog",catalog);Set(grid,"economy",economy);Set(grid,"player",actor.transform);Set(grid,"useCameraBounds",false);Set(grid,"horizontalRadius",2);Set(grid,"rowsAhead",4);Set(grid,"maxRockObjects",64);
        root.SetActive(true);typeof(RockGridSpawner).GetMethod("Start",Flags).Invoke(grid,null);grid.enabled=false;state.enabled=false;
        bool Has(int id){for(int x=0;x<100;x++)if(grid.GetRockTypeIdAt(new Vector3(x*3,-30,0))==id)return true;return false;}
        Check(Has(1)&&!Has(10),"Unowned speedforce is absent from the actual spawner selection");
        economy.Progression.TryBuy(10);economy.Progression.TrySetEnabled(1,false);economy.Progression.TrySetEnabled(2,false);economy.Progression.TrySetEnabled(3,false);
        Check(Has(1)&&!Has(10),"Buying and toggling do not mutate the already prepared run");
        state.BeginRun();
        Check(Has(10)&&Has(1)&&Has(2)&&Has(3)&&Has(9),"Next run includes the selected purchase and all four required families");
        Vector3 target=Vector3.zero;for(int x=0;x<100;x++)if(grid.GetRockTypeIdAt(new Vector3(x*3,-30,0))==10){target=new Vector3(x*3,-30,0);break;}
        long before=economy.Inventory.TotalRocks;grid.HitRockAt(target,0);
        Check(economy.Inventory.TotalRocks==before,"A nonlethal or zero-damage hit grants no salvage or coins");
        grid.HitRockAt(target,5);grid.HitRockAt(target,5);
        Check(economy.Inventory.TotalRocks==before+1&&economy.Inventory.Coins==1,"Lethal speedforce hit records one variant and one coin");
        root.SetActive(false);Destroy(root);
    }
    private void VerifyResearchAndArtifacts(RockEconomy economy)
    {
        var artifacts=economy.Artifacts;
        Check(artifacts!=null&&artifacts.Count==8,"Artifact catalog contains the eight proposed items");
        var ids=new System.Collections.Generic.HashSet<string>();bool valid=true;
        for(int i=0;i<artifacts.Count;i++){var a=artifacts.Get(i);valid&=a!=null&&ids.Add(a.Id)&&a.Icon!=null&&a.Icon.texture.filterMode==FilterMode.Point&&a.UnlockPrice>0;}
        Check(valid,"Artifact IDs are unique and all native icons use point filtering");
        var store=new Memory{Json="{\"version\":1,\"balance\":300,\"runSequence\":12,\"paidRunNumber\":12,\"rocks\":[{\"id\":1,\"owned\":true,\"enabled\":false},{\"id\":2,\"owned\":true,\"enabled\":true}]}"};
        var p=new RockProgression(economy.Catalog,store,artifacts);
        Check(p.Balance==300&&p.IsOwned(economy.Catalog.Find(2))&&p.IsEnabled(economy.Catalog.Find(1))&&p.IsEnabled(economy.Catalog.Find(2)),"Legacy v1 save preserves wallet, stone research and scan selection without an artifacts field");
        Check(!p.TryResearch(2)&&store.Saves==0,"Previously purchased rock research cannot charge again");
        Check(p.TryResearch(11)&&p.Balance==210&&store.Saves==1,"Researching meteor spends its configured 90 coins exactly once");
        Check(p.TryUnlockArtifact("tip")&&p.Balance==130&&p.IsArtifactOwned("tip")&&store.Saves==2,"Artifact purchase atomically saves both wallet and permanent unlock");
        Check(!p.TryUnlockArtifact("tip")&&!p.TryUnlockArtifact("missing")&&!p.TryUnlockArtifact(null)&&store.Saves==2&&p.Balance==130,"Duplicate and unknown artifact purchases leave save and wallet untouched");
        var restored=new RockProgression(economy.Catalog,store,artifacts);
        var run=restored.BeginRun();run.Freeze();
        Check(run.RunNumber==13&&!restored.Settle(new RunRockInventory(economy.Catalog,12)),"Migrated profile keeps the run sequence and paid-run protection");
        Check(restored.Balance==130&&restored.IsArtifactOwned("tip")&&restored.IsOwned(economy.Catalog.Find(11)),"Saved profile restores research and artifact ownership together");
        var poor=new RockProgression(economy.Catalog,new Memory(),artifacts);
        Check(!poor.TryUnlockArtifact("tip")&&poor.Balance==0&&!poor.IsArtifactOwned("tip"),"Artifact purchase rejects insufficient funds");
        Check(economy.Catalog.Find(2).EffectDescription.Contains("базового опыта"),"Rock research exposes its configured geological signature");
    }
    private void VerifyShop(RockShopView shop,UIPlayer ui,RockEconomy economy)
    {
        Check(shop.Cards.Count==26&&shop.Cards.Count(c=>c.gameObject.activeSelf)==18&&shop.IsResearchTab,"Shop builds eighteen research cards and eight artifact cards once");
        var font=Get<TMP_Text>(shop,"description").font;
        Check(font.HasCharacter('%')&&font.HasCharacter('-')&&font.atlasPopulationMode==AtlasPopulationMode.Static&&font.name=="PixeloidSans-Bold SDF","Shop uses PixeloidSans-Bold SDF with baked percent and hyphen glyphs");
        var gold=shop.Cards.First(c=>c.IsRock&&c.Rock.TypeId==2);gold.Button.onClick.Invoke();
        Check(shop.Selected==gold&&Get<TMP_Text>(shop,"selectedName").text==gold.Rock.DisplayName,"Clicking a research card updates the selected sample details");
        int objects=ui.GetComponentsInChildren<Transform>(true).Length;
        for(int i=0;i<20;i++){shop.SelectTab(false);shop.Close();shop.Open();shop.SelectTab(true);}
        Check(ui.GetComponentsInChildren<Transform>(true).Length==objects,"Repeated shop opening and tab switching create no new GameObjects");
        shop.SelectTab(false);
        Check(shop.Cards.Count(c=>c.gameObject.activeSelf)==8&&!shop.IsResearchTab,"Artifact tab switches to eight native item icons");
        var last=shop.Cards.Last();last.Button.onClick.Invoke();
        var scroll=Get<ScrollRect>(shop,"scroll");Canvas.ForceUpdateCanvases();scroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();
        Check(shop.Selected==last&&scroll.content.rect.height>scroll.viewport.rect.height,"Artifact list scrolls beyond the viewport and last item remains selectable");
        Check(Get<TMP_Text>(shop,"source").text.Contains("позже")||Get<TMP_Text>(shop,"source").text.Contains("будущих"),"Artifact details explain that run acquisition is still a future system");
        // Exercise the real buttons with an in-memory wallet; never edit the player's profile.
        var original=economy.Progression;var memory=new Memory{Json="{\"balance\":500}"};
        var fixture=new RockProgression(economy.Catalog,memory,economy.Artifacts);
        Set(economy,"<Progression>k__BackingField",fixture);
        try
        {
            shop.SelectTab(true);var research=shop.Cards.First(c=>c.IsRock&&c.Rock.TypeId==7);shop.SelectCard(research);Get<Button>(shop,"purchaseButton").onClick.Invoke();
            Check(fixture.Balance==470&&fixture.IsOwned(research.Rock)&&Get<Toggle>(shop,"included").gameObject.activeSelf&&research.Status=="В СКАНЕ","Research button spends coins, marks the card and reveals its scan toggle");
            Get<Toggle>(shop,"included").isOn=false;
            Check(!fixture.IsEnabled(research.Rock)&&research.Status=="ИЗУЧЕНО","Scan checkbox updates the saved selection and research card status");
            shop.SelectTab(false);var tip=shop.Cards.First(c=>!c.IsRock&&c.Artifact.Id=="tip");shop.SelectCard(tip);
            var player=Get<PlayerSystem>(shop,"player");int damage=player.DrillDamage;float recovery=player.MoveRecoveryTime;
            Get<Button>(shop,"purchaseButton").onClick.Invoke();
            Check(fixture.Balance==390&&fixture.IsArtifactOwned("tip")&&tip.Status=="ОТКРЫТ"&&!Get<Button>(shop,"purchaseButton").interactable,"Artifact button spends from the shared wallet and blocks repeat purchases");
            Check(player.DrillDamage==damage&&player.MoveRecoveryTime==recovery,"Permanent artifact unlock does not prematurely apply a run effect");
            Check(Get<TMP_Text>(shop,"shopBalance").text.Contains("390"),"Shop wallet refreshes immediately after a purchase");
            shop.SelectTab(true);shop.SelectCard(shop.Cards.First(c=>c.IsRock&&c.Rock.TypeId==9));
            Check(Get<Toggle>(shop,"included").isOn&&!Get<Toggle>(shop,"included").interactable&&shop.Selected.Status=="БАЗОВАЯ","Required clay appears as a checked locked base-stone toggle");
            Get<Toggle>(shop,"included").onValueChanged.Invoke(false);Check(fixture.IsEnabled(economy.Catalog.Find(9)),"Direct UI callback cannot remove a required family");
            Check(ui.GetComponentsInChildren<TMP_Text>(true).All(t=>t.font.name=="PixeloidSans-Bold SDF"),"Every game UI label and cloned shop card uses the requested SDF asset");

#if UNITY_EDITOR
            shop.SelectTab(true);Capture(ui,"research-complete",540,960);
#endif
        }
        finally{Set(economy,"<Progression>k__BackingField",original);shop.SelectTab(false);shop.SelectCard(last);Canvas.ForceUpdateCanvases();scroll.verticalNormalizedPosition=0;}
#if UNITY_EDITOR
        Capture(ui,"artifacts-portrait",540,960);Capture(ui,"artifacts-landscape",960,540);
#endif
        shop.SelectTab(true);
    }
    private IEnumerator Start()
    {
        if(running){Destroy(gameObject);yield break;}running=true;
        yield return null;yield return null;
        var economy=FindFirstObjectByType<RockEconomy>();var player=FindFirstObjectByType<PlayerSystem>();var movement=FindFirstObjectByType<PlayerMovement>();var grid=FindFirstObjectByType<RockGridSpawner>();var ui=FindFirstObjectByType<UIPlayer>();
        movement.enabled=false;player.enabled=false;var chazer=FindFirstObjectByType<ChazerController>();if(chazer!=null)chazer.enabled=false;
        var menu=FindFirstObjectByType<MetaProgressionMenu>();if(menu!=null)menu.gameObject.SetActive(false);
        try{VerifyModel(economy.Catalog);VerifySelection(economy.Catalog);VerifyResearchAndArtifacts(economy);}catch(Exception e){Check(false,"Model exception: "+e);}
        var shop=FindFirstObjectByType<RockShopView>();shop.Open();
        Check(shop.IsOpen&&!movement.TryMove(Vector2Int.down),"Open shop blocks programmatic movement as well as UI input");
        yield return null;
        try{VerifyShop(shop,ui,economy);}catch(Exception e){Check(false,"Shop exception: "+e);}
#if UNITY_EDITOR
        Capture(ui,"shop-portrait",540,960);Capture(ui,"shop-landscape",960,540);
        Check(shopLayoutFits,"Shop fits portrait and landscape screens with separate list and action areas; artifact scrollbar is visible");
#endif
        shop.Close();
        long wallet=economy.Progression.Balance;int destroyed=0;
        Vector3 origin=Get<Vector3>(grid,"gridOrigin");
        for(int i=1;i<=45;i++)if(grid.TryDestroyRockAt(origin+Vector3.down*(i*3f)))destroyed++;
        Check(economy.Inventory.TotalRocks==destroyed&&destroyed>20,"Actual rock destruction events record every destroyed stone once");
        long coins=economy.Inventory.Coins;
        Check(!grid.TryDestroyRockAt(origin+Vector3.down*3f)&&economy.Inventory.Coins==coins,"Revisiting an open cell cannot mint coins twice");
        var view=Get<RockCrusherView>(ui,"crusherView");
        Check(view!=null&&Get<Image[]>(view,"rockSlots").Length==32&&Get<Image[]>(view,"coinSlots").Length==24,"Death effects prewarm a fixed 32-piece and 24-coin pool");
        Check(Get<RockCrusherView.FragmentSet[]>(view,"fragmentSets").Sum(s=>s.pieces.Length)==54,"Death screen exposes all 54 original pieces for manual editing");
        Check(view.GetComponentInChildren<CrusherMachineGraphic>(true).GetComponent<CanvasRenderer>()!=null,"Crusher body has a valid UI mesh renderer");
        var actions=view.GetComponentsInChildren<Button>(true);
        Check(actions.Length==1&&actions[0].GetComponentInChildren<TMP_Text>().text=="ПРОДОЛЖИТЬ","Death window contains only the Continue button");
        var pixelFont=Get<TMP_Text>(view,"earnedLabel").font;
        Check(pixelFont.faceInfo.familyName.Contains("Pixeloid")&&pixelFont.HasCharacter('В',true,true)&&pixelFont.HasCharacter('С',true,true)&&pixelFont.HasCharacter('Г',true,true),"Crusher preserves the chosen Pixeloid font and renders its Cyrillic wallet caption");
        var body=view.GetComponentInChildren<CrusherMachineGraphic>(true);
        var pieceSlots=Get<Image[]>(view,"rockSlots");var coinSlots=Get<Image[]>(view,"coinSlots");
        int machineOrder=Get<RectTransform>(view,"machine").GetSiblingIndex();
        Check(body.sprite!=null&&body.sprite.texture.filterMode==FilterMode.Point&&pieceSlots.All(p=>p.transform.GetSiblingIndex()<machineOrder)&&coinSlots.All(p=>p.transform.GetSiblingIndex()<machineOrder),"Opaque crusher sprite covers both particle pools and uses point filtering");
        int objects=ui.GetComponentsInChildren<Transform>(true).Length;
        player.TakeDamage(100);
        Check(economy.Inventory.Frozen&&economy.Progression.Balance==wallet+coins,"Real death saves the complete reward before starting its presentation");
        Check(view.gameObject.activeInHierarchy&&view.IsPlaying,"Death screen starts the crusher presentation");
        var advance=(Action<float>)Delegate.CreateDelegate(typeof(Action<float>),view,typeof(RockCrusherView).GetMethod("Advance",Flags));
        for(int frame=0;frame<30;frame++)advance(1f/60f);
        Check(view.ActiveParticleCount>0&&view.ActiveParticleCount<=56,"Falling stone pieces use the fixed particle pool");
#if UNITY_EDITOR
        Capture(ui,"crusher-portrait",540,960);Capture(ui,"crusher-landscape",960,540);
        Check(layoutFits,"Responsive portrait and landscape window stay inside the canvas without overlapping action and reward");
#endif
#if UNITY_EDITOR
        // Capture actual Unity frames, without resuming automatic Update between frames.
        for(int frame=0;frame<52;frame++){advance(1f/15f);Capture(ui,"Frames/frame-"+frame.ToString("D2"),270,480);}
#endif
        for(int frame=0;frame<600;frame++)advance(1f/60f);
        Check(!view.IsPlaying&&view.ActiveParticleCount==0&&view.DisplayedCoins==coins,"Crusher drains all batches and ends at the exact saved coin total");
        Check(ui.GetComponentsInChildren<Transform>(true).Length==objects,"Entire crushing sequence creates no additional GameObjects");
        economy.FinishRun();view.Complete();Check(economy.Progression.Balance==wallet+coins,"Repeating completion never changes an already saved payout");
        var death=Get<GameObject>(ui,"gameOverRoot");death.SetActive(false);death.SetActive(true);advance(0.6f);view.Complete();
        Check(view.ActiveParticleCount==0&&view.DisplayedCoins==coins&&economy.Progression.Balance==wallet+coins,"Reopening and completing the death animation neither loses nor duplicates currency");
#if UNITY_EDITOR
        Capture(ui,"crusher-complete",540,960);
        VerifyOcclusion(ui,view);
#endif
        death.SetActive(false);death.SetActive(true);advance(.4f);
        DontDestroyOnLoad(gameObject);actions[0].onClick.Invoke();
        for(int frame=0;frame<180&&ui!=null;frame++)yield return null;
        yield return null;yield return null;
        var nextEconomy=FindFirstObjectByType<RockEconomy>();var nextUI=FindFirstObjectByType<UIPlayer>();
        Check(ui==null&&nextUI!=null&&nextEconomy.Progression.Balance==wallet+coins&&nextEconomy.Inventory.TotalRocks==0&&!nextEconomy.Inventory.Frozen&&!Get<GameObject>(nextUI,"gameOverRoot").activeSelf,"Continue during processing reloads a fresh run and preserves exactly one saved payout");
        report.AppendLine("RESULT: "+(checks-failures)+"/"+checks+" passed");string result=report.ToString();Debug.Log("ROCK_ECONOMY_REPORT_BEGIN\n"+result+"ROCK_ECONOMY_REPORT_END");
#if UNITY_EDITOR
        File.WriteAllText(Path.GetFullPath("../../Tests/RockEconomy/PlayMode-results.txt"),result);EditorApplication.Exit(failures==0?0:1);
#endif
    }
#if UNITY_EDITOR
    private static bool layoutFits=true,shopLayoutFits=true;
    private void VerifyOcclusion(UIPlayer ui,RockCrusherView view)
    {
        // Compare actual rendered pixels, rather than only asserting hierarchy order.
        var image=Get<Image[]>(view,"coinSlots")[0];var rect=image.rectTransform;
        byte[] baseline=Capture(ui,"occlusion-baseline",540,960);
        rect.anchoredPosition=rect.parent.InverseTransformPoint(Get<RectTransform>(view,"outlet").position);
        rect.localScale=Vector3.one;image.gameObject.SetActive(true);
        byte[] hidden=Capture(ui,"occlusion-hidden",540,960);
        Check(baseline.SequenceEqual(hidden),"Coin emission inside the closed outlet is completely invisible in actual rendered pixels");
        rect.anchoredPosition+=Vector2.down*23;
        byte[] visible=Capture(ui,"occlusion-emerged",540,960);
        Check(!baseline.SequenceEqual(visible),"Coin becomes visible only after emerging below the outlet hood");
        image.gameObject.SetActive(false);
    }
    private static byte[] Capture(UIPlayer ui,string name,int width,int height)
    {
        string folder=Path.GetFullPath("../../Tests/RockEconomy/Previews");Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder,name+".png")));
        var camera=Camera.main;var canvas=ui.GetComponent<Canvas>();var oldMode=canvas.renderMode;var oldCamera=canvas.worldCamera;float oldDistance=canvas.planeDistance;float aspect=camera.aspect;var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;
        var target=new RenderTexture(width,height,24);target.Create();camera.targetTexture=target;camera.aspect=(float)width/height;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
        typeof(CanvasScaler).GetMethod("Handle",Flags).Invoke(ui.GetComponent<CanvasScaler>(),null);Canvas.ForceUpdateCanvases();
        var shopLayout=ui.GetComponentInChildren<ShopWindowLayout>();
        if(shopLayout!=null)
        {
            var shopScroll=ui.GetComponentInChildren<ScrollRect>();float position=shopScroll.verticalNormalizedPosition;
            shopLayout.Refresh();Canvas.ForceUpdateCanvases();shopScroll.Rebuild(CanvasUpdate.PostLayout);
            shopScroll.verticalNormalizedPosition=position;
            typeof(ScrollRect).GetMethod("LateUpdate",Flags).Invoke(shopScroll,null);Canvas.ForceUpdateCanvases();
            var design=Get<RectTransform>(shopLayout,"design");var corners=new Vector3[4];design.GetWorldCorners(corners);
            foreach(var corner in corners)shopLayoutFits&=((RectTransform)ui.transform).rect.Contains(ui.transform.InverseTransformPoint(corner));
            var viewport=Get<RectTransform>(shopLayout,"viewport");var detail=Get<RectTransform>(shopLayout,"detail");
            shopLayoutFits&=viewport.anchoredPosition.y-viewport.rect.height*.5f>detail.anchoredPosition.y+detail.rect.height*.5f;
            if(shopScroll.content.rect.height>shopScroll.viewport.rect.height+.1f)shopLayoutFits&=shopScroll.verticalScrollbar.gameObject.activeSelf;
        }
        var layout=ui.GetComponentInChildren<CrusherWindowLayout>();
        if(layout!=null)
        {
            layout.Refresh();Canvas.ForceUpdateCanvases();
            var design=Get<RectTransform>(layout,"design");var corners=new Vector3[4];design.GetWorldCorners(corners);
            var canvasRect=(RectTransform)ui.transform;
            foreach(var corner in corners){Vector2 local=canvasRect.InverseTransformPoint(corner);layoutFits&=canvasRect.rect.Contains(local);}
            var reward=Get<RectTransform>(layout,"reward");var button=Get<RectTransform>(layout,"continueButton");
            layoutFits&=button.anchoredPosition.y+button.rect.height*.5f<reward.anchoredPosition.y-reward.rect.height*.5f;
            var depth=Get<RectTransform>(layout,"depth");
            var crusher=ui.GetComponentInChildren<RockCrusherView>();
            foreach(var rock in Get<Image[]>(crusher,"rockSlots"))
            {
                if(!rock.gameObject.activeSelf)continue;
                rock.rectTransform.GetWorldCorners(corners);
                foreach(var corner in corners)layoutFits&=design.InverseTransformPoint(corner).y<depth.anchoredPosition.y-depth.rect.height*.5f;
            }
        }
        RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=target});RenderTexture.active=target;
        var pixels=new Texture2D(width,height,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,width,height),0,0);pixels.Apply();byte[] png=pixels.EncodeToPNG();File.WriteAllBytes(Path.Combine(folder,name+".png"),png);DestroyImmediate(pixels);
        RenderTexture.active=oldActive;camera.targetTexture=oldTarget;camera.aspect=aspect;canvas.renderMode=oldMode;canvas.worldCamera=oldCamera;canvas.planeDistance=oldDistance;
        typeof(CanvasScaler).GetMethod("Handle",Flags).Invoke(ui.GetComponent<CanvasScaler>(),null);Canvas.ForceUpdateCanvases();target.Release();DestroyImmediate(target);
        return png;
    }
#endif
}
