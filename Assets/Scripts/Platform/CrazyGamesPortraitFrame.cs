using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>Fits the actual WebGL canvas to a portrait viewport on wide screens.</summary>
public static class CrazyGamesPortraitFrame
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void DrillInstallPortraitFrame();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install() => DrillInstallPortraitFrame();
#endif
}
