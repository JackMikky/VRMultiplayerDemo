using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using XRMultiplayer;

/// <summary>
/// Scene-scoped coordinator for Defence round state, countdown timer,
/// stage scoring, result UI presentation, and post-round scene transitions.
/// </summary>
public class GameManager : MonoBehaviour
{
    private const string LobbyScene = "Lobby";

    [Header("Game UI")]
    [SerializeField] private GameObject gameStartUI;
    [SerializeField] private MissionResultView resultUI;

    [Header("Round Settings")]
    [SerializeField, Min(0f)] private float timeLimitSeconds = 180f;

    [Space(10)]
    [Header("Events")]
    public UnityEvent onGameStart;

    public UnityEvent onGameEnd;

    public UnityEvent onPlayerWin;

    public bool IsGameRunning { get; private set; } = false;

    /// <summary>
    /// True when the post-round result screen is currently displayed.
    /// </summary>
    public bool IsResultScreenVisible => resultUI != null && resultUI.IsVisible;

    /// <summary>
    /// True when result navigation buttons may trigger a scene change (offline or host, with no pending load).
    /// </summary>
    public bool CanUseResultNavigation
    {
        get
        {
            var network = NetworkManager.Singleton;
            return IsResultScreenVisible && !sceneChangePending
                && (network == null || !network.IsListening || network.IsHost);
        }
    }

    public double StageScore => score.Points;

    public double RemainingTimeSeconds => IsGameRunning ? Math.Max(0, roundEndTime - Time.timeAsDouble) : 0;

    public static GameManager Instance { get; private set; }

    private readonly StageScore score = new StageScore();
    private double roundEndTime;
    private bool sceneChangePending;
    private XRMultiplayer.NetworkSceneManager pendingSceneManager;
    private string pendingSceneName;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        ClearPendingSceneChange();
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        BeginRound();
        //if (gameStartUI != null)
        //{
        //    gameStartUI.SetActive(true);
        //}
    }

    private void LateUpdate()
    {
        if (IsGameRunning && Time.timeAsDouble >= roundEndTime)
        {
            PlayerWin();
        }
    }

    /// <summary>
    /// Starts or restarts a round, resetting score and timer.
    /// </summary>
    public void StartGame()
    {
        if (gameStartUI != null)
        {
            gameStartUI.SetActive(false);
        }
        onGameStart?.Invoke();
        BeginRound();
    }

    private void BeginRound()
    {
        score.Reset();
        roundEndTime = Time.timeAsDouble + timeLimitSeconds;
        IsGameRunning = true;
        if (resultUI != null) resultUI.Hide();
    }

    public void ScoreSuspectCapture(double elapsedSeconds)
    {
        if (IsGameRunning) score.AddSuspectCapture(elapsedSeconds);
    }

    public void ScoreBombDefuse(double remainingSeconds)
    {
        if (IsGameRunning) score.AddBombDefuse(remainingSeconds);
    }

    public void ScoreWeaponRecovery()
    {
        if (IsGameRunning) score.AddWeaponRecovery();
    }

    public void DeductStageScore(double points)
    {
        if (IsGameRunning) score.Deduct(points);
    }

    /// <summary>
    /// Ends the round as a loss, resets score, and shows the result screen.
    /// </summary>
    public void EndGame()
    {
        if (!TryFinishRound()) return;
        score.Reset();
        if (resultUI != null) resultUI.Show(score, won: false);
        onGameEnd?.Invoke();
    }

    /// <summary>
    /// Ends the round as a victory, awards VIP safety bonus, and shows the result screen.
    /// </summary>
    public void PlayerWin()
    {
        if (!TryFinishRound()) return;
        score.AwardVipSafety();
        if (resultUI != null) resultUI.Show(score, won: true);
        onPlayerWin?.Invoke();
    }

    private bool TryFinishRound()
    {
        if (!IsGameRunning) return false;

        IsGameRunning = false;
        //if (NPCManager.Instance != null) NPCManager.Instance.DespawnAllSuspects();
        return true;
    }

    /// <summary>
    /// Transitions back to the Lobby scene from the result screen.
    /// </summary>
    public void ReturnToLobby() => ChangeResultScene(LobbyScene);

    /// <summary>
    /// Reloads the active Defence scene from the result screen.
    /// </summary>
    public void RestartDefence() => ChangeResultScene(gameObject.scene.name);

    private void ChangeResultScene(string sceneName)
    {
        if (!CanUseResultNavigation) return;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"[Defence] Scene '{sceneName}' is not available in the build.", this);
            return;
        }

        var network = NetworkManager.Singleton;
        if (network == null || !network.IsListening)
        {
            sceneChangePending = true;
            if (SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single) == null)
            {
                ClearPendingSceneChange();
                Debug.LogError($"[Defence] Could not load scene '{sceneName}'.", this);
            }
            return;
        }

        var gameManager = XRINetworkGameManager.Instance;
        var sceneManager = gameManager != null ? gameManager.networkSceneManager : null;
        if (sceneManager == null || !sceneManager.IsSpawned || sceneManager.WarpController == null
            || !sceneManager.WarpController.isActiveAndEnabled)
        {
            Debug.LogError("[Defence] The network scene manager or warp controller is unavailable.", this);
            return;
        }

        sceneChangePending = true;
        pendingSceneManager = sceneManager;
        pendingSceneName = sceneName;
        sceneManager.onSceneLoadFailed.AddListener(OnResultSceneLoadFailed);
        sceneManager.LoadSceneByNameWithWarpFadeOut(sceneName);
    }

    private void OnResultSceneLoadFailed(string sceneName)
    {
        if (pendingSceneName == sceneName) ClearPendingSceneChange();
    }

    private void ClearPendingSceneChange()
    {
        if (pendingSceneManager != null) pendingSceneManager.onSceneLoadFailed.RemoveListener(OnResultSceneLoadFailed);
        pendingSceneManager = null;
        pendingSceneName = null;
        sceneChangePending = false;
    }

    public void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}