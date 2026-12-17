using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static class RockComboSetup
{
    public const string ComboDescription="Даёт +1 к комбо и обновляет его на 6 с. При сгорании: 1/3/6/10… монет за 1/2/3/4 заряда. При смерти комбо тоже выплачивается.";
    public const string ShieldDescription="Даёт щит на 6 с. Новый камень обновляет таймер. Запас — 1 удар; с «Буфером защиты» — 2.";
    public const string PuddleDescription="Оставляет лужу на 10 с. При наезде преследователь останавливается на 3 с. Каждая лужа срабатывает один раз.";
    public const string ScreamDescription="Сразу останавливает преследователя на 1 с, в том числе за экраном. Время остановок не складывается.";
    public const string StabilizerDescription="Продлевает ускорение на 2 с; запас бонусов опыта, монет и бесплатных шагов — на 1. Комбо и щит не продлевает.";
    [MenuItem("Tools/Drill/Apply Charged Combo and Pursuer Rocks")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var player=Object.FindFirstObjectByType<PlayerSystem>();var economy=Object.FindFirstObjectByType<RockEconomy>();
        if(player==null||economy==null)throw new InvalidOperationException("Open DrillGame first.");
        var catalog=economy.Catalog;
        Configure(catalog.Find(10),"Зарядник",ComboDescription,RockEffectKind.MoneyCombo,-1);
        Configure(catalog.Find(12),"Защитняк",ShieldDescription,RockEffectKind.Shield,-1);
        Configure(catalog.Find(8),"Лужняк",PuddleDescription,RockEffectKind.Puddle,80);
        Configure(catalog.Find(19),"Крикварц",ScreamDescription,RockEffectKind.Scream,90);
        Configure(catalog.Find(21),catalog.Find(21).DisplayName,StabilizerDescription,RockEffectKind.Stabilizer,-1);
        var effects=player.GetComponent<PlayerRockEffects>();var data=new SerializedObject(effects);
        data.FindProperty("economy").objectReferenceValue=economy;
        data.FindProperty("pursuer").objectReferenceValue=Object.FindFirstObjectByType<ChazerController>(FindObjectsInactive.Include);
        data.ApplyModifiedPropertiesWithoutUndo();
        var hud=Object.FindFirstObjectByType<RockEffectsHud>(FindObjectsInactive.Include);
        if(hud!=null)
        {
            var label=hud.GetComponent<TMP_Text>();
            if(label!=null){label.enableAutoSizing=true;label.fontSizeMax=23;label.fontSizeMin=16;label.textWrappingMode=TextWrappingModes.Normal;}
        }
        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);EditorSceneManager.SaveScene(player.gameObject.scene);AssetDatabase.SaveAssets();
        Debug.Log("Charger combo, timed shields and pursuer rocks 8/19 configured without resetting progression or selected scan slots.");
    }
    private static void Configure(RockTypeDefinition type,string name,string description,RockEffectKind effect,int newResearchPrice)
    {
        var s=new SerializedObject(type);
        foreach(string field in new[]{"displayName","researchSignature","scanLabel"})s.FindProperty(field).stringValue=name;
        s.FindProperty("effectDescription").stringValue=description;
        s.FindProperty("effect").intValue=(int)effect;
        s.FindProperty("effectsSetupVersion").intValue=2;
        if(newResearchPrice>=0)
        {
            s.FindProperty("purchasable").boolValue=true;
            if(type.UnlockPrice<=0)s.FindProperty("unlockPrice").intValue=newResearchPrice;
        }
        s.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(type);
    }
}
