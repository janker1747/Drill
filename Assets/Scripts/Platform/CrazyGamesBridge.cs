using System;
using CrazyGames;
using UnityEngine;

/// <summary>Connects run state and platform audio settings without taking ownership of game time.</summary>
public sealed class CrazyGamesBridge : MonoBehaviour
{
    // The installed SDK submits the plain score as a float.
    private const int MaxExactLeaderboardDepth = 1 << 24;
    private PlayerSystem player;
    private RunPauseController pauseController;
    private bool initialized;
    private bool gameplayReported;
    private bool platformMuted;
    private float volumeBeforeMute = 1f;
    private float nextPlayerSearch;
    private string leaderboardKey;
    private int pendingDepth;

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
        leaderboardKey = LoadLeaderboardKey();
        BindPlayer();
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
        SubmitPendingDepth();
    }

    private void Update()
    {
        if (player == null && Time.unscaledTime >= nextPlayerSearch)
        {
            nextPlayerSearch = Time.unscaledTime + 1f;
            BindPlayer();
        }
        if (!initialized) return;
        UpdateGameplayState();
    }

    private void BindPlayer()
    {
        if (player != null) return;
        player = FindFirstObjectByType<PlayerSystem>();
        pauseController = player != null ? player.GetComponent<RunPauseController>() : null;
        if (player != null) player.RunPhaseChanged += OnRunPhaseChanged;
    }

    private void OnRunPhaseChanged(RunPhase phase)
    {
        if (phase != RunPhase.Finished || player == null || string.IsNullOrEmpty(leaderboardKey)) return;
        int meters = LeaderboardMeters(player.MaximumDepth);
        if (meters == 0) return;
        pendingDepth = Mathf.Max(pendingDepth, meters);
        SubmitPendingDepth();
    }

    private static int LeaderboardMeters(float depth) =>
        depth >= 1f && depth <= MaxExactLeaderboardDepth ? Mathf.FloorToInt(depth) : 0;

    private static string LoadLeaderboardKey()
    {
        var asset = Resources.Load<TextAsset>("CrazyGamesLeaderboardKey");
        if (asset == null || string.IsNullOrWhiteSpace(asset.text)) return null;
        string key = asset.text.Trim();
        try
        {
            if (Convert.FromBase64String(key).Length == 32) return key;
        }
        catch (FormatException) { }
        Debug.LogWarning("CrazyGames leaderboard encryption key must be 32 bytes encoded as Base64.");
        return null;
    }

    private void SubmitPendingDepth()
    {
        if (!initialized || CrazySDK.IsShutDown || pendingDepth == 0) return;
        int meters = pendingDepth;
        pendingDepth = 0;
        try
        {
            CrazySDK.User.SubmitScore(ScoreEncryption.EncryptScore(meters, leaderboardKey), meters);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("CrazyGames could not submit run depth: " + exception.GetType().Name);
        }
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
        if (player != null) player.RunPhaseChanged -= OnRunPhaseChanged;
        if (initialized && !CrazySDK.IsShutDown)
        {
            if (gameplayReported) CrazySDK.Game.GameplayStop();
            CrazySDK.Game.RemoveSettingsChangeListener(OnSettingsChanged);
        }
        if (platformMuted) AudioListener.volume = volumeBeforeMute;
    }
}
