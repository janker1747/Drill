using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class SurveyorShopSetup
{
    const string Folder = "Assets/Art/Workstation/RockShop-Surveyor/";
    const string Atlas = Folder + "Shop-Atlas.png";
    [Serializable] sealed class Layer { public string name; public Rect uv, placement; }
    [Serializable] sealed class Manifest { public Layer[] layers; public WorkstationSpritePart[] actorParts; }

    [MenuItem("Tools/Drill/Apply Illustrated Surveyor Shop")]
    public static void Apply()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before applying artwork.");
        const string scenePath = "Assets/Scenes/DrillGame.unity";
        var scene = EditorSceneManager.GetActiveScene();
        if (Application.isBatchMode && scene.path != scenePath) scene = EditorSceneManager.OpenScene(scenePath);
        if (scene.path != scenePath) throw new InvalidOperationException("Open DrillGame first.");
        var shop = Object.FindFirstObjectByType<RockShopView>(FindObjectsInactive.Include);
        var loader = Object.FindFirstObjectByType<DeferredWorkstationArt>(FindObjectsInactive.Include);
        var layout = shop.GetComponentInChildren<ShopWindowLayout>(true);
        var data = new SerializedObject(layout);
        var stage = (RectTransform)data.FindProperty("workstationStage").objectReferenceValue;
        var design = (RectTransform)data.FindProperty("design").objectReferenceValue;
        var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(Folder+"Shop-Atlas.json"));
        var layers = manifest.layers;
        if(layers.Any(l => l.uv.width <= 0 || l.uv.height <= 0 || l.placement.width <= 0 || l.placement.height <= 0))
            throw new InvalidDataException("Invalid shop atlas layer bounds.");
        if(manifest.actorParts == null || manifest.actorParts.Length != 6 ||
            manifest.actorParts.Any(part => part.uv.width <= 0 || part.uv.height <= 0 || part.placement.width <= 0 || part.placement.height <= 0))
            throw new InvalidDataException("Invalid surveyor sprite parts.");
        var roomUv = layers.Single(l => l.name == "Room").uv;
        const float halfTexel=0.5f/2048f;
        roomUv=Rect.MinMaxRect(roomUv.xMin+halfTexel,roomUv.yMin+halfTexel,roomUv.xMax-halfTexel,roomUv.yMax-halfTexel);
        var importer = (TextureImporter)AssetImporter.GetAtPath(Atlas);
        importer.textureType = TextureImporterType.Default;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.maxTextureSize = 2048;
        importer.SaveAndReimport();

        var wall = layout.transform.Find("Unified Cabin Background");
        if (wall != null) Object.DestroyImmediate(wall.gameObject);
        data.FindProperty("cabinBackground").objectReferenceValue = null;
        data.FindProperty("cabinFloorExtension").objectReferenceValue = null;

        var surround = FullGraphic<WorkshopRoomSurround>(layout.transform,"Surveyor Room Surround",0);
        var room = FullGraphic<WorkstationArtLayer>(layout.transform,"Illustrated Surveyor Room",1);
        surround.Configure(roomUv,room);
        var sd = new SerializedObject(surround);
        sd.FindProperty("sourceSize").vector2Value = new Vector2(941,1672);
        sd.FindProperty("wallPatch").rectValue = new Rect(8,775,632,768);
        sd.FindProperty("floorPatch").rectValue = new Rect(1,1,160,119);
        sd.FindProperty("floorLine").floatValue = 162;
        sd.ApplyModifiedPropertiesWithoutUndo();
        data.FindProperty("illustratedRoom").objectReferenceValue = room;
        data.FindProperty("roomSurround").objectReferenceValue = surround;
        data.FindProperty("roomRegion").rectValue = roomUv;
        data.ApplyModifiedPropertiesWithoutUndo();

        var art = (RectTransform)stage.Find("Workstation Art");
        art.localScale = Vector3.one;
        art.offsetMin = art.offsetMax = Vector2.zero;
        var motion = new SerializedObject(stage.GetComponent<WorkstationMotion>());
        var parts = motion.FindProperty("parts");
        var targets = new System.Collections.Generic.List<Graphic> {surround,room};
        foreach (var layer in layers.Where(l => l.name != "Room"))
        {
            var node = art.Find(layer.name);
            if (node == null && layer.name == "Hand lens") node = art.Find("Mug");
            if (node == null) throw new InvalidOperationException("Missing moving layer " + layer.name);
            node.name = layer.name;
            var graphic = node.GetComponent<WorkstationArtLayer>();
            graphic.material = null;
            var uv = layer.uv;
            graphic.Configure(null, new[]{Vector2.zero, Vector2.up, Vector2.one, Vector2.right},
                new[]{uv.min, new Vector2(uv.xMin,uv.yMax), uv.max, new Vector2(uv.xMax,uv.yMin)}, new[]{0,1,2,0,2,3});
            Place(graphic.rectTransform,layer.placement);
            targets.Add(graphic);
            if (layer.name == "Geologist")
                SurveyorAnimationSetup.Configure(graphic,uv,manifest.actorParts,shop);
        }
        // The seated character moves through SpriteSkin. Keep the table props
        // on the separate ambient motion and leave the seat and feet planted.
        for(int i=parts.arraySize-1;i>=0;i--)
        {
            var part=parts.GetArrayElementAtIndex(i);
            if(part.FindPropertyRelative("target").objectReferenceValue==art.Find("Geologist"))
                parts.DeleteArrayElementAtIndex(i);
            else
                part.FindPropertyRelative("companion").objectReferenceValue=null;
        }
        motion.ApplyModifiedPropertiesWithoutUndo();
        foreach (var name in new[]{"Restored background under moving layers","Wall Monitor","Chair","Desk","Complete Desk","Static contact shadows"})
        {
            var old = art.Find(name);
            if(old != null) Object.DestroyImmediate(old.gameObject);
        }
        Place((RectTransform)art.Find("Monitor Screen - Animation Slot"),new Rect(418,1084,138,84));
        ApplyPalette(design);
        layout.GetComponent<Image>().color = new Color32(65,54,67,255);
        var settings = AddressableAssetSettingsDefaultObject.Settings;
        var group = settings.FindGroup("Drill Shop Art");
        foreach(var entry in group.entries.ToArray())
            if(AssetDatabase.GUIDToAssetPath(entry.guid).StartsWith("Assets/Art/Workstation/RockShop-v3/"))
                settings.RemoveAssetEntry(entry.guid);
        var guid = AssetDatabase.AssetPathToGUID(Atlas);
        settings.CreateOrMoveEntry(guid,group).address = guid;
        var bindings = new SerializedObject(loader);
        bindings.FindProperty("cutoutAddress").stringValue = "";
        var list = bindings.FindProperty("bindings");
        for (int i=list.arraySize-1;i>=0;i--)
            if(list.GetArrayElementAtIndex(i).FindPropertyRelative("group").stringValue == "shop")
                list.DeleteArrayElementAtIndex(i);
        foreach (var target in targets)
        {
            int index = list.arraySize++;
            var item = list.GetArrayElementAtIndex(index);
            item.FindPropertyRelative("group").stringValue = "shop";
            item.FindPropertyRelative("address").stringValue = guid;
            item.FindPropertyRelative("cutout").boolValue = false;
            item.FindPropertyRelative("target").objectReferenceValue = target;
        }
        bindings.ApplyModifiedPropertiesWithoutUndo();
        layout.Invalidate();
        EditorUtility.SetDirty(group);
        EditorUtility.SetDirty(settings);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save shop scene.");
        Debug.Log("Surveyor shop installed, atlas bindings: "+targets.Count);
    }

    static T FullGraphic<T>(Transform parent,string name,int order) where T:Graphic
    {
        var node = parent.Find(name) as RectTransform;
        if(node == null)
        {
            node = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            node.SetParent(parent,false);
            node.gameObject.layer=parent.gameObject.layer;
        }
        node.anchorMin=Vector2.zero; node.anchorMax=Vector2.one;
        node.offsetMin=node.offsetMax=Vector2.zero;
        node.SetSiblingIndex(order);
        var graphic=node.GetComponent<T>() ?? node.gameObject.AddComponent<T>();
        graphic.raycastTarget=false;
        return graphic;
    }

    static void Place(RectTransform node,Rect pixels)
    {
        const float width=ShopWindowLayout.RoomWidth, height=ShopWindowLayout.IllustratedStageHeight;
        node.anchorMin=new Vector2(pixels.xMin/width,(ShopWindowLayout.RoomHeight-pixels.yMax)/height);
        node.anchorMax=new Vector2(pixels.xMax/width,(ShopWindowLayout.RoomHeight-pixels.yMin)/height);
        node.offsetMin=node.offsetMax=Vector2.zero;
    }

    static void ApplyPalette(RectTransform design)
    {
        var cream=new Color32(241,231,201,255);
        var amber=new Color32(255,195,98,255);
        var ink=new Color32(32,27,32,255);
        var olive=new Color32(179,179,138,255);
        foreach(var panel in design.GetComponentsInChildren<CrusherPixelPanel>(true))
            panel.WorkshopTheme=true;
        foreach(var text in design.GetComponentsInChildren<TMP_Text>(true))
            text.color=cream;
        design.Find("Wallet").GetComponent<TMP_Text>().color=amber;
        var detail=design.Find("Selected Research");
        foreach(var name in new[]{"Opaque monitor screen","Physical monitor bezel","Action divider"})
            detail.Find(name).gameObject.SetActive(false);
        var frame=detail.GetComponent<CrusherPixelPanel>();
        frame.enabled=true;frame.Style=CrusherPixelPanel.PanelStyle.Frame;
        detail.Find("Research Explanation").GetComponent<TMP_Text>().color=olive;
        detail.Find("Status divider").GetComponent<Image>().color=olive;
        detail.Find("Research or Unlock/Label").GetComponent<TMP_Text>().color=ink;
        design.Find("Close Shop/Label").GetComponent<TMP_Text>().color=ink;
        foreach(var name in new[]{"Previous Specimen","Next Specimen"})
            design.Find(name).GetComponent<CrusherPixelPanel>().Style=CrusherPixelPanel.PanelStyle.Card;
        var pedestal=design.Find("Viewport/Content/Card Template/Specimen pedestal").GetComponent<Image>();
        pedestal.color=new Color32(195,160,115,255);
    }
}
