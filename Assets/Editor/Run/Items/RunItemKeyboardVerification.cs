using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public static class RunItemKeyboardVerification
{
    private const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static void Set(object o,string field,object value)=>o.GetType().GetField(field,F).SetValue(o,value);
    private static void Call(object o,string method)=>o.GetType().GetMethod(method,F).Invoke(o,null);
    public static string Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode first.");
        var report=new List<string>();Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidOperationException(name);report.Add("PASS "+name);};
        string profile=PlayerPrefs.GetString("Drill.RockEconomy.v1","");float scale=Time.timeScale;
        var source=Object.FindFirstObjectByType<RunItemView>(FindObjectsInactive.Include);
        var events=EventSystem.current;var previous=events.currentSelectedGameObject;
        var realKeyboard=Keyboard.current;Keyboard keyboard=null;
        try
        {
            using(var fixture=new KatokBonusesVerification.Fixture())
            {
                var canvas=new GameObject("Keyboard fixture canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));canvas.transform.SetParent(fixture.Root.transform,false);canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
                var view=Object.Instantiate(source,canvas.transform,false);
                var data=new SerializedObject(view);var array=data.FindProperty("cards");
                var cards=Enumerable.Range(0,3).Select(i=>(Button)array.GetArrayElementAtIndex(i).FindPropertyRelative("button").objectReferenceValue).ToArray();
                var reroll=(Button)data.FindProperty("reroll").objectReferenceValue;var skip=(Button)data.FindProperty("skip").objectReferenceValue;
                var prior=new GameObject("Prior keyboard focus",typeof(RectTransform),typeof(Button));prior.transform.SetParent(canvas.transform,false);prior.GetComponent<Button>().Select();
                var draft=fixture.Actor.AddComponent<RunItemDraft>();Set(draft,"items",fixture.Items);Set(draft,"movement",fixture.M);Set(draft,"pause",fixture.Pause);Set(draft,"view",view);Call(draft,"Start");
                Set(draft,"pendingRewards",2);check(draft.TryOpenPending(),"Open a real paused reward draft");
                check(events.currentSelectedGameObject==null,"Opening clears focus from the underlying menu");
                cards[0].Select();ExecuteEvents.Execute(cards[0].gameObject,new BaseEventData(events),ExecuteEvents.submitHandler);
                check(fixture.Items.Inventory.Count==0&&draft.IsOpen,"Submit during the reveal delay cannot choose an item");
                Action ready=()=>{Set(draft,"inputReadyAt",0f);Set(view,"revealTime",2f);Call(view,"AnimateReveal");Call(view,"LateUpdate");};ready();
                check(events.currentSelectedGameObject==cards[0].gameObject&&view.KeyboardReady,"First card receives keyboard focus after reveal");
                Action<MoveDirection> move=direction=>ExecuteEvents.Execute(events.currentSelectedGameObject,new AxisEventData(events){moveDir=direction},ExecuteEvents.moveHandler);
                move(MoveDirection.Down);check(events.currentSelectedGameObject==cards[1].gameObject,"Down arrow moves to the second card");
                move(MoveDirection.Right);check(events.currentSelectedGameObject==cards[2].gameObject,"Right arrow moves to the third card");
                move(MoveDirection.Left);check(events.currentSelectedGameObject==cards[1].gameObject,"Left arrow returns to the second card");
                move(MoveDirection.Up);check(events.currentSelectedGameObject==cards[0].gameObject,"Up arrow returns to the first card");
                cards[2].Select();move(MoveDirection.Down);check(events.currentSelectedGameObject==reroll.gameObject,"Arrow navigation reaches the reroll button");
                move(MoveDirection.Right);check(events.currentSelectedGameObject==skip.gameObject,"Arrow navigation reaches the skip button");
                view.SelectNextControl(true);check(events.currentSelectedGameObject==reroll.gameObject,"Shift-Tab cycles backward through controls");
                cards[1].Select();int chosen=draft.Service.Offers[1].ItemNumber;
                ExecuteEvents.Execute(cards[1].gameObject,new BaseEventData(events),ExecuteEvents.submitHandler);
                check(fixture.Items.Has(chosen)&&fixture.Items.Inventory.Count==1&&draft.PendingRewards==1,"Submit grants exactly the focused card and consumes one reward");
                ExecuteEvents.Execute(cards[1].gameObject,new BaseEventData(events),ExecuteEvents.submitHandler);
                check(fixture.Items.Inventory.Count==1&&draft.PendingRewards==1,"A repeated submit cannot consume the next reward during its delay");
                ready();keyboard=InputSystem.AddDevice<Keyboard>("Item choice test keyboard");
                int number=draft.Service.Offers[2].ItemNumber;InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Digit3));InputSystem.Update();Call(draft,"Update");
                check(fixture.Items.Has(number)&&!draft.IsOpen&&fixture.Items.Inventory.Count==2,"Digit shortcut goes through the same guarded choice path");
                check(events.currentSelectedGameObject==prior,"Closing restores the previous focus");
                check((int)typeof(PlayerMovement).GetField("discardedInputFrame",F).GetValue(fixture.M)==Time.frameCount,"Choice confirmation discards movement input for the current frame");
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();
                fixture.Bank.Progression.TrySpend(fixture.Bank.Progression.Balance);
                Set(draft,"pendingRewards",1);draft.TryOpenPending();ready();cards[2].Select();move(MoveDirection.Down);
                check(!reroll.IsInteractable()&&events.currentSelectedGameObject==skip.gameObject,"Navigation skips an unaffordable reroll");
                typeof(ItemDraftService).GetProperty("OfferCount",F).SetValue(draft.Service,2);view.Refresh();ready();
                int count=fixture.Items.Inventory.Count;InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Numpad3));InputSystem.Update();Call(draft,"Update");
                check(draft.IsOpen&&fixture.Items.Inventory.Count==count&&!cards[2].gameObject.activeSelf,"A shortcut cannot select a missing third offer");
                ready();InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();
                number=draft.Service.Offers[0].ItemNumber;InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Numpad1));InputSystem.Update();Call(draft,"Update");
                check(fixture.Items.Has(number)&&!draft.IsOpen,"Numpad selection confirms an available offer");
                check(profile==PlayerPrefs.GetString("Drill.RockEconomy.v1",""),"Keyboard verification leaves the real profile unchanged");
            }
            report.Add("RESULT: "+report.Count+" passed, 0 failed");
        }
        catch(Exception e){report.Add("FAIL "+e);throw;}
        finally
        {
            if(keyboard!=null)InputSystem.RemoveDevice(keyboard);if(realKeyboard!=null)realKeyboard.MakeCurrent();
            if(events!=null)events.SetSelectedGameObject(previous!=null&&previous.activeInHierarchy?previous:null);
            Time.timeScale=scale;Directory.CreateDirectory("Tests/PassiveItems");File.WriteAllLines("Tests/PassiveItems/keyboard-verification.txt",report);
        }
        return report.Last();
    }
}
