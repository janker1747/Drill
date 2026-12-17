using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PassiveModulesSetup
{
    public static void ConfigureCatalog(ArtifactCatalog catalog)
    {
        for(int index=0;index<PassiveModuleCatalog.Numbers.Length;index++)
        {
            int number=PassiveModuleCatalog.Numbers[index];
            var item=catalog.Find(RunItemsSetup.Id(number));if(item==null)throw new InvalidOperationException("Missing stable item "+number);
            string path=PassiveItemMountsSetup.Folder+"/"+PassiveItemMountsSetup.Names[index]+".prefab";
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var so=new SerializedObject(item);
            if(so.FindProperty("runItemsSetupVersion").intValue<3)
            {
                so.FindProperty("displayName").stringValue=PassiveModuleCatalog.Names[index];
                so.FindProperty("unlockPrice").intValue=PassiveModuleCatalog.Prices[index];
                so.FindProperty("unlockedByDefault").boolValue=false;so.FindProperty("purchasable").boolValue=true;
                so.FindProperty("category").intValue=(int)(number==28?ItemCategory.Conditional:ItemCategory.Stats);
                var ranks=so.FindProperty("ranks");ranks.arraySize=3;
                for(int rank=1;rank<=3;rank++)
                {
                    var settings=PassiveModuleCatalog.Rank(index,rank);var r=ranks.GetArrayElementAtIndex(rank-1);
                    r.FindPropertyRelative("amount").floatValue=settings.amount;r.FindPropertyRelative("auxiliary").floatValue=settings.auxiliary;
                    r.FindPropertyRelative("every").intValue=settings.every;r.FindPropertyRelative("duration").floatValue=settings.duration;r.FindPropertyRelative("cooldown").floatValue=settings.cooldown;
                }
                so.FindProperty("runItemsSetupVersion").intValue=3;
            }
            if(so.FindProperty("runItemsSetupVersion").intValue<4)
            {
                bool starter=PassiveModuleCatalog.IsStarter(number);
                so.FindProperty("unlockedByDefault").boolValue=starter;
                if(starter)
                {
                    so.FindProperty("unlockPrice").intValue=0;so.FindProperty("purchasable").boolValue=false;
                    for(int rank=1;rank<=3;rank++)so.FindProperty("ranks").GetArrayElementAtIndex(rank-1).FindPropertyRelative("amount").floatValue=PassiveModuleCatalog.Rank(index,rank).amount;
                }
                so.FindProperty("runItemsSetupVersion").intValue=4;
            }
            if(prefab!=null)
            {
                so.FindProperty("visualPrefab").objectReferenceValue=prefab;
                var renderers=prefab.GetComponentsInChildren<SpriteRenderer>(true);
                var icon=renderers.Where(x=>x.sprite!=null&&x.name!="Nozzle exhaust"&&x.sprite.name!="Mount-Bracket").OrderByDescending(x=>x.sprite.rect.width*x.sprite.rect.height*x.transform.lossyScale.x*x.transform.lossyScale.x).FirstOrDefault();
                if(icon!=null)so.FindProperty("icon").objectReferenceValue=icon.sprite;
                var v=prefab.GetComponent<PassiveItemVisual>();var visualData=new SerializedObject(v);visualData.FindProperty("itemNumber").intValue=number;visualData.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(v);
            }
            so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(item);
        }
    }
    [MenuItem("Drill/Passive items/Connect gameplay and shop")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var catalog=RunItemsSetup.PrepareCatalog();ConfigureCatalog(catalog);
        var player=UnityEngine.Object.FindFirstObjectByType<PlayerSystem>();var root=player.transform.Find("PassiveItem");
        if(root.Find(PassiveItemMountsSetup.Names[10])==null)
        {
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(JammerAntennaSetup.PrefabPath),root);
            instance.SetActive(false);Undo.RegisterCreatedObjectUndo(instance,"Mount jammer antenna");
        }
        var controller=player.GetComponent<RunItemController>();var controllerData=new SerializedObject(controller);
        controllerData.FindProperty("opponent").objectReferenceValue=UnityEngine.Object.FindObjectsByType<KatokRunBonuses>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(x=>x.Player==player);controllerData.ApplyModifiedPropertiesWithoutUndo();
        if(root.GetComponent<PassiveItemLoadout>()==null)Undo.AddComponent<PassiveItemLoadout>(root.gameObject);
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(player.gameObject.scene);EditorSceneManager.SaveScene(player.gameObject.scene);
    }
}
