using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public static class RockEffectsSetup
{
    private const string Root="Assets/Prefabs/DrillGame/";
    private static void Set(Object o,string name,Object value){var s=new SerializedObject(o);s.FindProperty(name).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
    private static void Array(Object o,string field,Object[] values){var s=new SerializedObject(o);var p=s.FindProperty(field);p.arraySize=values.Length;for(int i=0;i<values.Length;i++)p.GetArrayElementAtIndex(i).objectReferenceValue=values[i];s.ApplyModifiedPropertiesWithoutUndo();}
    [MenuItem("Tools/Drill/Set Up Rock Effects")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        if(EditorSceneManager.GetActiveScene().path!="Assets/Scenes/DrillGame.unity")EditorSceneManager.OpenScene("Assets/Scenes/DrillGame.unity");
        var catalog=AssetDatabase.LoadAssetAtPath<RockCatalog>(Root+"Rock Catalog.asset");
        Configure(catalog.Find(2),"Опытняк","Даёт 1 базового опыта. Доступен с первого забега.",RockEffectKind.None,1,3,0,catalog.Find(2).MaxHealth,Mathf.Max(.01f,catalog.Find(2).SpawnWeight),true,true);
        Configure(catalog.Find(3),"Крепняк","Прочный камень: 5 здоровья, 5 монет. Доступен с первого забега.",RockEffectKind.None,0,5,0,5,Mathf.Max(.01f,catalog.Find(3).SpawnWeight),true,true);
        string[] names={"Ходолит","Лужняк","Глинямень","Зарядник","Ударит","Защитняк","Гранитро","Фартцит","Бурзальт","Бабахальт","Наживняк","Халявняк","Крикварц","Маячкомень","Долгомит"};
        string[] descriptions={"Восстанавливает 1 ход, не превышая максимум.","Оставляет лужу. Остановка преследователя будет добавлена позже.","Эффект ещё не определён.","Каждые 3 заряда включают скорость спидфорса на 60 секунд.","Следующий удар по камню наносит 10 урона. Пустые клетки не расходуют заряд.","Щит поглощает один удар. Повторный камень обновляет единственный заряд.","Скорость движения +30% на 3 секунды. Восстановление ходов не меняется.","Следующие 5 разрушенных камней дают +1 базового опыта, включая серые.","Наносит 2 урона в следующих трёх клетках по направлению удара.","Наносит 2 урона четырём соседним камням. Игроку взрыв не вредит.","Следующие 5 камней дают на 1 монету больше. Ценность не выше 5.","Следующие два обычных шага бесплатны, даже если запас ходов пуст.","Остановку преследователя подключим на следующем этапе.","Даёт 5 базового опыта. Реакция преследователя появится позже.","Продлевает активные бонусы на 2 секунды, запасы опыта, монет и бесплатных шагов на 1."};
        descriptions[1]=RockComboSetup.PuddleDescription;descriptions[3]=RockComboSetup.ComboDescription;
        descriptions[5]=RockComboSetup.ShieldDescription;descriptions[12]=RockComboSetup.ScreamDescription;descriptions[14]=RockComboSetup.StabilizerDescription;
        RockEffectKind[] kinds={RockEffectKind.Charge,RockEffectKind.Puddle,RockEffectKind.None,RockEffectKind.MoneyCombo,RockEffectKind.Meteor,RockEffectKind.Shield,RockEffectKind.Speed,RockEffectKind.Luck,RockEffectKind.Beam,RockEffectKind.Explosion,RockEffectKind.Gold,RockEffectKind.FreeSteps,RockEffectKind.Scream,RockEffectKind.Beacon,RockEffectKind.Stabilizer};
        int[] prices={30,80,0,100,90,100,60,80,110,110,100,75,90,125,120},hp={1,1,1,2,2,2,2,2,3,3,3,1,2,3,2},coins={0,0,0,1,1,1,1,1,2,2,2,0,1,0,1};
        for(int i=0;i<names.Length;i++)Configure(catalog.Find(i+7),names[i],descriptions[i],kinds[i],i==13?5:0,coins[i],prices[i],hp[i],i==2?0:.06f,false,i!=2);
        RockPoolRulesSetup.Configure(catalog);
        var player=Object.FindFirstObjectByType<PlayerSystem>();var grid=Object.FindFirstObjectByType<RockGridSpawner>();var ui=Object.FindFirstObjectByType<UIPlayer>();
        var effects=player.GetComponent<PlayerRockEffects>();if(effects==null)effects=player.gameObject.AddComponent<PlayerRockEffects>();Set(effects,"player",player);Set(effects,"grid",grid);Set(effects,"catalog",catalog);
        var old=grid.transform.Find("Rock Effect Visuals");if(old!=null)Object.DestroyImmediate(old.gameObject);
        var vroot=new GameObject("Rock Effect Visuals");vroot.transform.SetParent(grid.transform,false);var visuals=vroot.AddComponent<RockEffectVisuals>();
        var material=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"SimpleRock.prefab").GetComponent<SpriteRenderer>().sharedMaterial;
        Sprite puddle=PixelSprite("RockPuddle",false),ring=PixelSprite("RockEffectRing",true);
        var puddles=new SpriteRenderer[16];var pulses=new SpriteRenderer[12];
        for(int i=0;i<puddles.Length;i++)puddles[i]=Renderer("Puddle "+i,vroot.transform,puddle,material,new(3,1.5f,1));
        for(int i=0;i<pulses.Length;i++)pulses[i]=Renderer("Pulse "+i,vroot.transform,ring,material,new(2.8f,2.8f,1));
        Array(visuals,"puddles",puddles);Array(visuals,"pulses",pulses);Set(effects,"visuals",visuals);
        var oldShield=player.transform.Find("Rock Shield Aura");if(oldShield!=null)Object.DestroyImmediate(oldShield.gameObject);
        var body=player.GetComponentsInChildren<SpriteRenderer>(true).Where(r=>r.sprite!=null&&r.bounds.size.x>.01f&&r.bounds.size.y>.01f).ToArray();Bounds bodyBounds=body[0].bounds;
        float diameter=Mathf.Max(bodyBounds.size.x,bodyBounds.size.y)+.5f;Vector3 scale=player.transform.lossyScale;
        var aura=Renderer("Rock Shield Aura",player.transform,ring,material,new(diameter/Mathf.Max(.01f,Mathf.Abs(scale.x)),diameter/Mathf.Max(.01f,Mathf.Abs(scale.y)),1));
        aura.sharedMaterial=body[0].sharedMaterial;aura.transform.position=bodyBounds.center;aura.sortingLayerID=body[0].sortingLayerID;aura.color=new Color32(124,216,255,220);aura.sortingOrder=body.Max(r=>r.sortingOrder)+1;aura.gameObject.SetActive(true);aura.enabled=false;Set(effects,"shieldAura",aura);
        var oldHud=ui.transform.Find("Rock Effects HUD");if(oldHud!=null)Object.DestroyImmediate(oldHud.gameObject);
        var hr=new GameObject("Rock Effects HUD",typeof(RectTransform));var rect=hr.GetComponent<RectTransform>();rect.SetParent(ui.transform,false);rect.anchorMin=new(0,1);rect.anchorMax=Vector2.one;rect.pivot=new(.5f,1);rect.anchoredPosition=new(0,-270);rect.sizeDelta=new(-40,100);
        var label=hr.AddComponent<TextMeshProUGUI>();label.font=DrillUiFont.Load();label.fontSize=23;label.alignment=TextAlignmentOptions.TopLeft;label.color=new Color32(254,174,52,255);label.raycastTarget=false;
        var hud=hr.AddComponent<RockEffectsHud>();Set(hud,"effects",effects);Set(hud,"label",label);hr.transform.SetAsFirstSibling();
        DrillUiFont.ApplyToScene(player.gameObject.scene);
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(player.gameObject.scene);EditorSceneManager.SaveScene(player.gameObject.scene);
        if(Object.FindFirstObjectByType<HubController>()!=null)HubSetup.Run();
        File.WriteAllText("RockEffectsSetup-complete.txt","Rock effects, default pool, prefabs and HUD saved.");
    }
    private static void Configure(RockTypeDefinition type,string name,string description,RockEffectKind effect,int xp,int coins,int price,int hp,float weight,bool starter,bool purchasable)
    {
        var s=new SerializedObject(type);if(s.FindProperty("effectsSetupVersion").intValue>=1)return;
        var prefab=type.Prefab;
        if(prefab==null)
        {
            string path=Root+"EffectRock"+type.TypeId+".prefab";prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(prefab==null)
            {
                var go=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"SimpleRock.prefab"));go.name=name;
                go.GetComponent<SpriteRenderer>().sprite=type.RockSprites[0];Array(go.GetComponent<RockSpriteRandomizer>(),"sprites",type.RockSprites);
                prefab=PrefabUtility.SaveAsPrefabAsset(go,path);Object.DestroyImmediate(go);
            }
        }
        s.FindProperty("prefab").objectReferenceValue=prefab;s.FindProperty("displayName").stringValue=name;s.FindProperty("effectDescription").stringValue=description;s.FindProperty("effect").enumValueIndex=(int)effect;
        s.FindProperty("baseExperience").intValue=xp;s.FindProperty("useDefinitionExperience").boolValue=true;s.FindProperty("coinValue").intValue=coins;s.FindProperty("unlockPrice").intValue=price;
        s.FindProperty("maxHealth").intValue=hp;s.FindProperty("spawnWeight").floatValue=weight;s.FindProperty("unlockedByDefault").boolValue=starter;s.FindProperty("enabledByDefault").boolValue=starter;s.FindProperty("purchasable").boolValue=purchasable&&!starter;
        s.FindProperty("researchSignature").stringValue=name;s.FindProperty("scanLabel").stringValue=name;s.FindProperty("effectsSetupVersion").intValue=1;s.ApplyModifiedPropertiesWithoutUndo();
        if(type.CrusherFragments!=null&&type.CrusherFragments.Length>0)Array(type,"destructionFragments",type.CrusherFragments);
    }
    private static SpriteRenderer Renderer(string name,Transform parent,Sprite sprite,Material material,Vector3 scale)
    {var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localScale=scale;var r=go.AddComponent<SpriteRenderer>();r.sprite=sprite;r.sharedMaterial=material;r.sortingOrder=0;go.SetActive(false);return r;}
    private static Sprite PixelSprite(string name,bool ring)
    {
        string path="Assets/Art/Economy/"+name+".png";
        if(!File.Exists(path))
        {
            var texture=new Texture2D(16,16,TextureFormat.RGBA32,false);var pixels=new Color32[256];
            for(int y=0;y<16;y++)for(int x=0;x<16;x++)
            {
                if(ring){bool edge=((x==1||x==14)&&y>=3&&y<=12)||((y==1||y==14)&&x>=3&&x<=12)||((x==2||x==13)&&(y==2||y==13));if(edge)pixels[y*16+x]=Color.white;}
                else if(y>=2&&y<=13&&x>=1+Mathf.Abs(y-8)/3&&x<=14-Mathf.Abs(y-8)/3)pixels[y*16+x]=y==3?new Color32(124,216,255,220):new Color32(38,92,155,200);
            }
            texture.SetPixels32(pixels);texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());Object.DestroyImmediate(texture);AssetDatabase.ImportAsset(path);
        }
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spritePixelsPerUnit=16;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
