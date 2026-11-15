using CrazyGames;
using UnityEngine;

/// <summary>Connects run state and platform audio settings without taking ownership of game time.</summary>
public sealed class CrazyGamesBridge : MonoBehaviour
{
    private PlayerSystem player;
    private RunPauseController pauseController;
    private bool initialized;
    private bool gameplayReported;
    private bool platformMuted;
    private float volumeBeforeMute = 1f;
    private float nextPlayerSearch;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (!CrazySDK.IsAvailable) return;
        var bridge = new GameObject("CrazyGamesBridge");
        DontDestroyOnLoad(bridge);
        bridge.AddComponent<CrazyGamesBridge>();
#endif
    }

    private void Start()
    {
        CrazySDK.Init(OnInitialized);
    }

    private void OnInitialized()
    {
        if (this == null || !isActiveAndEnabled) return;
        initialized = true;
        try
        {
            var info = CrazySDK.User.SystemInfo;
            DrillLanguage.UsePlatformLocale(info != null ? info.locale : null);
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning("CrazyGames locale unavailable: " + exception.Message);
        }
        CrazySDK.Game.AddSettingsChangeListener(OnSettingsChanged);
        OnSettingsChanged(CrazySDK.Game.Settings);
        UpdateGameplayState();
    }

    private void Update()
    {
        if (!initialized) return;
        if (player == null && Time.unscaledTime >= nextPlayerSearch)
        {
            nextPlayerSearch = Time.unscaledTime + 1f;
            player = FindFirstObjectByType<PlayerSystem>();
            pauseController = player != null ? player.GetComponent<RunPauseController>() : null;
        }
        UpdateGameplayState();
    }

    private void UpdateGameplayState()
    {
        // Focus changes are managed by CrazyGames itself; reporting them causes duplicate events.
        var pauses = pauseController != null ? pauseController.Reasons : RunPauseReason.None;
        bool playing = player != null && ShouldReportGameplay(player.IsPlaying, player.IsDead, pauses);
        if (playing == gameplayReported) return;
        gameplayReported = playing;
        if (playing) CrazySDK.Game.GameplayStart();
        else CrazySDK.Game.GameplayStop();
    }

    private static bool ShouldReportGameplay(bool playing, bool dead, RunPauseReason pauses)
    {
        return playing && !dead && (pauses & ~RunPauseReason.Focus) == RunPauseReason.None;
    }

    private void OnSettingsChanged(GameSettings settings)
    {
        bool mute = settings != null && settings.muteAudio;
        if (mute == platformMuted) return;
        platformMuted = mute;
        if (mute)
        {
            volumeBeforeMute = AudioListener.volume;
            AudioListener.volume = 0f;
        }
        else AudioListener.volume = volumeBeforeMute;
    }

    private void OnDestroy()
    {
        if (initialized && !CrazySDK.IsShutDown)
        {
            if (gameplayReported) CrazySDK.Game.GameplayStop();
            CrazySDK.Game.RemoveSettingsChangeListener(OnSettingsChanged);
        }
        if (platformMuted) AudioListener.volume = volumeBeforeMute;
    }
}
