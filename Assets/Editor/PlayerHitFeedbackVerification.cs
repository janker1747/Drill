using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Tests an isolated player; no real health, progression or save is modified.
public static class PlayerHitFeedbackVerification
{
    private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static void Set(object o,string name,object value)=>o.GetType().GetField(name,Flags).SetValue(o,value);
    private static T Get<T>(object o,string name)=>(T)o.GetType().GetField(name,Flags).GetValue(o);
    private static Action<float> Tick(object o,string name)=>(Action<float>)Delegate.CreateDelegate(typeof(Action<float>),o,o.GetType().GetMethod(name,Flags));
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode in the hub first.");
        var log=new List<string>();Action<bool,string> check=(ok,label)=>log.Add((ok?"PASS ":"FAIL ")+label);
        var real=Object.FindFirstObjectByType<PlayerSystem>();
        string save=PlayerPrefs.GetString("Drill.RockEconomy.v1","");int realHealth=real.CurrentHealth;
        float originalScale=Time.timeScale;
        var root=new GameObject("Hit feedback fixture");root.SetActive(false);root.transform.position=new Vector3(40000,40000,0);
        var cameraObject=new GameObject("Hit feedback preview camera");var camera=cameraObject.AddComponent<Camera>();camera.enabled=false;
        var renderTarget=new RenderTexture(192,192,24);renderTarget.Create();
        var previousTarget=RenderTexture.active;
        var texture=new Texture2D(192,192,TextureFormat.RGB24,false);
        try
        {
            Time.timeScale=1;
            var player=root.AddComponent<PlayerSystem>();Set(player,"maxHealth",2);
            var pause=root.AddComponent<RunPauseController>();
            var rocks=root.AddComponent<PlayerRockEffects>();Set(rocks,"player",player);
            var items=root.AddComponent<RunItemController>();Set(items,"player",player);Set(items,"rockEffects",rocks);
            var feedback=root.AddComponent<PlayerHitFeedback>();
            var material=AssetDatabase.LoadAssetAtPath<Material>(PlayerHitFeedbackSetup.MaterialPath);
            var sourceRenderers=real.GetComponentsInChildren<SpriteRenderer>(true).Where(r=>r.name=="body"||r.name=="Face"||r.name=="Drill"||r.name=="LeftWheel"||r.name=="RightWheel").ToArray();
            var parts=new PlayerHitFeedback.Part[sourceRenderers.Length];
            for(int i=0;i<parts.Length;i++)
            {
                var original=sourceRenderers[i];var go=new GameObject(original.name);go.transform.SetParent(root.transform,false);
                go.transform.localPosition=original.transform.localPosition;go.transform.localRotation=original.transform.localRotation;go.transform.localScale=original.transform.localScale;
                var source=go.AddComponent<SpriteRenderer>();source.sprite=original.sprite;source.sharedMaterial=original.sharedMaterial;source.sortingOrder=original.sortingOrder;
                var overlayObject=new GameObject("Damage Flash");overlayObject.transform.SetParent(go.transform,false);
                var overlay=overlayObject.AddComponent<SpriteRenderer>();overlay.sprite=source.sprite;overlay.sharedMaterial=material;overlay.sortingOrder=source.sortingOrder+10;overlay.enabled=false;
                parts[i]=new PlayerHitFeedback.Part{source=source,overlay=overlay};
            }
            Set(feedback,"player",player);Set(feedback,"pause",pause);Set(feedback,"parts",parts);
            root.SetActive(true);player.enabled=false;Set(player,"rockSpawner",null);
            typeof(PlayerSystem).GetMethod("BeginRun",Flags).Invoke(player,null);
            typeof(PlayerSystem).GetMethod("CompleteRunStart",Flags).Invoke(player,new object[]{false});
            var flashTick=Tick(feedback,"Advance");var timeTick=Tick(pause,"AdvanceHitSlowdown");
            int damaged=0;player.Damaged+=()=>damaged++;
            var originalMaterials=parts.Select(p=>p.source.sharedMaterial).ToArray();var originalColors=parts.Select(p=>p.source.color).ToArray();
            var pose=root.transform.position;
            camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().SetRenderer(
                new SerializedObject(Camera.main.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>()).FindProperty("m_RendererIndex").intValue);
            camera.transform.position=root.transform.position+Vector3.back*10;camera.orthographic=true;camera.orthographicSize=2;camera.aspect=1;
            camera.backgroundColor=new Color32(8,17,31,255);camera.clearFlags=CameraClearFlags.SolidColor;camera.targetTexture=renderTarget;camera.enabled=true;
            Directory.CreateDirectory("Docs/Previews/HitFeedback");
            Func<string,Color32[]> capture=name=>
            {
                RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=renderTarget});
                RenderTexture.active=renderTarget;texture.ReadPixels(new Rect(0,0,192,192),0,0);texture.Apply();
                File.WriteAllBytes("Docs/Previews/HitFeedback/"+name+".png",texture.EncodeToPNG());return texture.GetPixels32();
            };
            var normal=capture("normal");
            check(!feedback.IsFlashing&&parts.All(p=>!p.overlay.enabled),"Normal gameplay draws no flash overlays");
            player.RestoreHealth();player.Heal(1);player.TakeDamage(0);player.TakeDamage(-1);
            check(damaged==0&&!feedback.IsFlashing&&Time.timeScale==1,"Healing, zero and negative damage do not trigger feedback");
            rocks.ApplyEffect(RockEffectKind.Shield,root.transform.position,Vector2Int.down);player.TakeDamage(1);
            check(damaged==0&&player.CurrentHealth==2&&!feedback.IsFlashing&&Time.timeScale==1,"Shield absorption does not fake health damage or slowdown");
            typeof(RunItemController).GetProperty("Invulnerability").SetValue(items,1f);player.TakeDamage(1);
            check(damaged==0&&!feedback.IsFlashing&&Time.timeScale==1,"Invulnerability does not trigger feedback");
            typeof(RunItemController).GetProperty("Invulnerability").SetValue(items,0f);
            player.TakeDamage(1);
            check(damaged==1&&player.CurrentHealth==1&&feedback.FlashStrength==1&&parts.All(p=>p.overlay.enabled),"An accepted health hit triggers one full white flash on all five vehicle parts");
            check(pause.HitSlowdownActive&&Mathf.Abs(Time.timeScale-.25f)<.0001f,"Hit immediately slows time to 25 percent");
            typeof(PlayerHitFeedback).GetMethod("LateUpdate",Flags).Invoke(feedback,null);
            check(feedback.FlashStrength==1,"The hit frame remains completely white before fading, including at low FPS");
            var white=capture("white-flash");
            int center=96*192+96;
            check(white[center].r>245&&white[center].g>245&&white[center].b>245,"Rendered player center is white, not just a brighter tint");
            check(white[0].Equals(normal[0])&&white[191].Equals(normal[191]),"Rendered flash respects sprite transparency instead of drawing rectangles");
            flashTick(.04f);timeTick(.04f);capture("fading");
            check(feedback.FlashStrength>0&&feedback.FlashStrength<1&&Time.timeScale>=.25f&&Time.timeScale<1,"Flash and slow motion ease out using real time");
            flashTick(.04f);check(!feedback.IsFlashing&&parts.All(p=>!p.overlay.enabled),"White flash finishes after 75ms");
            timeTick(.111f);check(!pause.HitSlowdownActive&&Mathf.Abs(Time.timeScale-1)<.0001f,"Slow motion restores normal speed after 150ms");
            var restored=capture("restored");
            check(normal.SequenceEqual(restored),"Final rendered appearance exactly matches the pre-hit image");
            check(parts.Select((p,i)=>p.source.sharedMaterial==originalMaterials[i]&&p.source.color==originalColors[i]).All(x=>x),"Original sprite materials and colors never change");
            check(root.transform.position==pose&&root.transform.rotation==Quaternion.identity,"Feedback never moves or rotates the gameplay root");

            flashTick(.3f);player.RestoreHealth();player.TakeDamage(1);
            var sourceSprite=parts[0].source.sprite;parts[0].source.sprite=parts[1].source.sprite;flashTick(.001f);
            check(parts[0].overlay.sprite==parts[0].source.sprite,"Flash follows changing animation sprites");parts[0].source.sprite=sourceSprite;
            parts[0].source.enabled=false;flashTick(.001f);check(!parts[0].overlay.enabled,"A hidden body part cannot become visible through its overlay");parts[0].source.enabled=true;
            pause.Set(RunPauseReason.ItemChoice,true);
            check(Time.timeScale==0&&!pause.HitSlowdownActive,"Item choice immediately cancels the slowdown and pauses");
            pause.Set(RunPauseReason.Focus,true);pause.Set(RunPauseReason.ItemChoice,false);
            timeTick(2);check(Time.timeScale==0,"Nested focus pause remains active after closing item choice");
            pause.Set(RunPauseReason.Focus,false);
            check(Time.timeScale==1,"Closing all pauses restores full speed, not a captured slowed rate");
            Time.timeScale=.8f;pause.PulseHitSlowdown(.55f,.035f,.085f);timeTick(.13f);
            check(Mathf.Abs(Time.timeScale-.8f)<.0001f,"A non-default original time scale is restored correctly");Time.timeScale=1;
            pause.PulseHitSlowdown(.55f,.035f,.085f);timeTick(.08f);pause.PulseHitSlowdown(.1f,1,1);timeTick(.05f);
            check(Time.timeScale==1&&!pause.HitSlowdownActive,"Repeated pulses cannot extend or stack the slowdown");
            pause.PulseHitSlowdown(.55f,.035f,.085f);Time.timeScale=0;timeTick(.13f);
            check(Time.timeScale==0&&!pause.HitSlowdownActive,"An external pause is never accidentally released by the effect");Time.timeScale=1;
            flashTick(.3f);player.RestoreHealth();player.TakeDamage(1);feedback.enabled=false;
            check(Time.timeScale==1&&parts.All(p=>!p.overlay.enabled),"Disabling feedback clears both effects without leaving white sprites or slow time");
            feedback.enabled=true;feedback.enabled=false;feedback.enabled=true;
            var subscribers=(Delegate)typeof(PlayerSystem).GetField("Damaged",Flags).GetValue(player);
            check(subscribers.GetInvocationList().Count(d=>d.Target==feedback)==1,"Re-enabling creates no duplicate hit subscriptions");
            flashTick(.3f);player.RestoreHealth();player.TakeDamage(1);
            for(int i=0;i<100;i++)flashTick(.000001f);
            long before=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<10000;i++)flashTick(.000001f);
            long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
            check(allocated==0,"10000 active flash updates allocate "+allocated+" managed bytes");
            player.TakeDamage(1);
            check(player.IsDead&&Time.timeScale==1&&!pause.HitSlowdownActive&&feedback.IsFlashing,"Fatal damage still flashes but does not delay death with slow motion");
            flashTick(.1f);check(parts.All(p=>!p.overlay.enabled),"A fatal hit cannot leave the sprite permanently white");
        }
        finally
        {
            Object.DestroyImmediate(root);Object.DestroyImmediate(cameraObject);RenderTexture.active=previousTarget;
            renderTarget.Release();Object.DestroyImmediate(renderTarget);Object.DestroyImmediate(texture);Time.timeScale=originalScale;
            check(save==PlayerPrefs.GetString("Drill.RockEconomy.v1","")&&realHealth==real.CurrentHealth,"Live health and player save remain unchanged");
        }
        log.Add("RESULT: "+log.Count(x=>x.StartsWith("PASS"))+" passed, "+log.Count(x=>x.StartsWith("FAIL"))+" failed");
        File.WriteAllLines("Docs/Previews/HitFeedback/verification.txt",log);return string.Join("\n",log);
    }
}
