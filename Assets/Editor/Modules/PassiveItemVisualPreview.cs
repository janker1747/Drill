using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PassiveItemVisualPreview
{
    public static void Capture()
    {
        Directory.CreateDirectory("Tests/PassiveItems");
        Render("Tests/PassiveItems/items.png",false,0);
        Render("Tests/PassiveItems/combined.png",true,0);
        Render("Tests/PassiveItems/combined-active.png",true,1);
    }
    private static void Render(string path,bool combinations,float activity)
    {
        var player=UnityEngine.Object.FindFirstObjectByType<PlayerSystem>();
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture rt=null;Camera cam=null;Texture2D image=null;
        try
        {
            int count=combinations?3:12,cols=combinations?3:4,rows=combinations?1:3;
            for(int index=0;index<count;index++)
            {
                var root=new GameObject("Preview "+index);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
                root.transform.position=new Vector3((index%cols-(cols-1)*.5f)*4.8f,((rows-1)*.5f-index/cols)*4.5f);
                foreach(var name in new[]{"body","Face","Drill","LeftWheel","RightWheel"})
                {
                    var source=player.GetComponentsInChildren<SpriteRenderer>(true).First(x=>x.name==name);
                    var part=new GameObject(name);part.transform.SetParent(root.transform,false);
                    part.transform.localPosition=player.transform.InverseTransformPoint(source.transform.position);
                    part.transform.localRotation=Quaternion.Inverse(player.transform.rotation)*source.transform.rotation;
                    part.transform.localScale=source.transform.lossyScale;
                    var sr=part.AddComponent<SpriteRenderer>();sr.sprite=source.sprite;sr.sortingOrder=source.sortingOrder;
                }
                int[] selected=combinations?(index==0?new[]{0,1,5,6}:index==1?new[]{2,3,8,9}:new[]{0,4,5,7}):index==0?new int[0]:index==11?Enumerable.Range(0,10).ToArray():new[]{index-1};
                foreach(int item in selected)
                {
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PassiveItemMountsSetup.Folder+"/"+PassiveItemMountsSetup.Names[item]+".prefab");
                    var instance=UnityEngine.Object.Instantiate(prefab,root.transform,false);
                    var v=instance.GetComponent<PassiveItemVisual>();v.Initialize();
                    for(int frame=0;frame<60;frame++)v.Animate(Time.time+frame/30f,activity);
                }
                if(combinations)
                {
                    var modules=index==3?new[]{"Module-Launch","Module-Double-1","Module-Freeze-1"}:new[]{index==0?"Module-Launch":index==1?"Module-Double-1":"Module-Freeze-1"};
                    foreach(string module in modules)
                    {
                        var t=new GameObject(module).transform;t.SetParent(root.transform,false);var r=t.gameObject.AddComponent<SpriteRenderer>();
                        r.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/SuperUpgrades/"+module+".png");r.sortingOrder=3;
                    }
                }
            }
            var go=new GameObject("Camera");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
            cam=go.AddComponent<Camera>();cam.scene=scene;cam.orthographic=true;cam.orthographicSize=combinations?2.6f:7.6f;
            cam.transform.position=new Vector3(0,combinations?-.3f:0,-10);cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.12f,.14f,.18f);
            int width=combinations?1200:1600,height=combinations?440:1200;
            rt=new RenderTexture(width,height,24);cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
            image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());
        }
        finally
        {
            if(cam!=null)cam.targetTexture=null;RenderTexture.active=null;if(rt!=null){rt.Release();UnityEngine.Object.DestroyImmediate(rt);}if(image!=null)UnityEngine.Object.DestroyImmediate(image);EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
