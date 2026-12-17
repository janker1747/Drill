using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>Frame-based Simulator checks for the authored super-upgrade Canvas.</summary>
public static class SuperCanvasDeviceVerification
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static IEnumerator routine;
    static string result;
    public static string Result=>result;
    public static string Start()
    {
        if(!Application.isPlaying||routine!=null)throw new InvalidOperationException("Play Mode in hub required.");
        result="RUNNING";routine=Verify();EditorApplication.update+=Tick;return result;
    }
    static void Tick()
    {
        try{if(routine.MoveNext())return;}
        catch(Exception e){result+="\nFAIL "+e;}
        (routine as IDisposable)?.Dispose();routine=null;EditorApplication.update-=Tick;Debug.Log("SUPER_CANVAS_TEST "+result);
    }
    static IEnumerator Wait(float seconds){double end=EditorApplication.timeSinceStartup+seconds;while(EditorApplication.timeSinceStartup<end)yield return null;}
    static IEnumerator Verify()
    {
        var menu=UnityEngine.Object.FindFirstObjectByType<MetaProgressionMenu>();var player=UnityEngine.Object.FindFirstObjectByType<PlayerSystem>();
        if(!player.CanUpgrade)throw new InvalidOperationException("Return to the hub first.");
        var type=AppDomain.CurrentDomain.GetAssemblies().First(a=>a.GetName().Name=="UnityEditor.DeviceSimulatorModule").GetType("UnityEditor.DeviceSimulation.SimulatorWindow");
        var window=EditorWindow.GetWindow(type);var main=type.GetProperty("main",Flags).GetValue(window);
        var device=main.GetType().GetProperty("deviceIndex",Flags);int previous=(int)device.GetValue(main);
        var screen=main.GetType().GetProperty("ScreenSimulation",Flags).GetValue(main);var orientation=screen.GetType().GetProperty("orientation",Flags);var oldOrientation=orientation.GetValue(screen);
        try
        {
            result="";window.Focus();menu.OpenMenu();yield return Wait(.5f);
            foreach(int index in new[]{0,10})
            {
                device.SetValue(main,index);window.Focus();yield return Wait(.4f);
                screen=main.GetType().GetProperty("ScreenSimulation",Flags).GetValue(main);orientation=screen.GetType().GetProperty("orientation",Flags);
                foreach(var direction in new[]{ScreenOrientation.Portrait,ScreenOrientation.LandscapeLeft})
                {
                    orientation.SetValue(screen,direction);window.Focus();yield return Wait(.4f);
                    var open=menu.transform.Find("Super upgrades button").GetComponent<UnityEngine.UI.Button>();open.onClick.Invoke();yield return Wait(.3f);
                    var panel=menu.GetComponentInParent<Canvas>().transform.Find("Super upgrades overlay");var safe=(RectTransform)panel.Find("Safe area");
                    var monitor=(RectTransform)safe.Find("Super upgrades monitor");var corners=new Vector3[4];monitor.GetWorldCorners(corners);Rect bounds=MenuViewport.SafeRect((RectTransform)panel);
                    bool fits=corners.All(p=>{var q=panel.InverseTransformPoint(p);return q.x>=bounds.xMin-.5f&&q.x<=bounds.xMax+.5f&&q.y>=bounds.yMin-.5f&&q.y<=bounds.yMax+.5f;});
                    bool active=panel.gameObject.activeInHierarchy;var labels=panel.GetComponentsInChildren<TMP_Text>();bool textOk=labels.Length>=10;
                    foreach(var label in labels){label.ForceMeshUpdate();if(label.isTextOverflowing||label.isTextTruncated)textOk=false;}
                    result+=(active&&fits&&textOk?"PASS ":"FAIL ")+index+" "+direction+" active="+active+" safe="+fits+" text="+textOk+"\n";
                    panel.gameObject.SetActive(false);
                }
            }
        }
        finally
        {
            device.SetValue(main,previous);screen=main.GetType().GetProperty("ScreenSimulation",Flags).GetValue(main);
            screen.GetType().GetProperty("orientation",Flags).SetValue(screen,oldOrientation);menu.CloseMenu();
        }
    }
}
