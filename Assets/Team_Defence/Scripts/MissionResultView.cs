using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Prefab-driven mission result screen displaying win/lose outcome, rank meter,
/// category point breakdowns, and post-round scene navigation controls.
/// </summary>
public sealed class MissionResultView : MonoBehaviour
{
    [Header("Visibility & Overlay")]
    [SerializeField] private GameObject contentRoot;
    [SerializeField] private Image backgroundOverlay;
    [SerializeField] private Color winOverlayColor = new Color32(24, 24, 24, 63);
    [SerializeField] private Color loseOverlayColor = new Color32(24, 24, 24, 226);

    [Header("Outcome Banner")]
    [SerializeField] private TMP_Text outcomeTitleText;
    [SerializeField] private GameObject outcomeBannerBack;
    [SerializeField] private string winTitle = "Mission Completed";
    [SerializeField] private string loseTitle = "Wasted";
    [SerializeField] private Color winTitleColor = new Color32(255, 213, 0, 255);
    [SerializeField] private Color loseTitleColor = new Color32(180, 0, 0, 255);

    [Header("Score Summary")]
    [SerializeField] private TMP_Text rankText;
    [SerializeField] private TMP_Text totalScoreText;
    [SerializeField] private TMP_Text deductionsText;

    [Header("Category Breakdown Points")]
    [SerializeField] private TMP_Text suspectPointsText;
    [SerializeField] private TMP_Text weaponPointsText;
    [SerializeField] private TMP_Text bombPointsText;
    [SerializeField] private TMP_Text vipPointsText;

    [Header("Rank Meter")]
    [SerializeField] private Image meterFill;
    [SerializeField, Min(1)] private int rankBThreshold = 3500;
    [SerializeField, Min(1)] private int rankAThreshold = 4500;
    [SerializeField, Min(1)] private int rankSThreshold = 6000;

    [Header("Navigation")]
    [SerializeField] private Button lobbyButton;
    [SerializeField] private Button restartButton;

    /// <summary>
    /// True while the result panel content is currently visible to the player.
    /// </summary>
    public bool IsVisible => TargetRoot.activeInHierarchy;

    // Toggle contentRoot rather than the Canvas root when assigned so the Canvas component stays reachable.
    private GameObject TargetRoot => contentRoot != null ? contentRoot : gameObject;

    private void Awake()
    {
        if (lobbyButton != null) lobbyButton.onClick.AddListener(HandleReturnToLobby);
        if (restartButton != null) restartButton.onClick.AddListener(HandleRestart);
    }

    private void OnDestroy()
    {
        if (lobbyButton != null) lobbyButton.onClick.RemoveListener(HandleReturnToLobby);
        if (restartButton != null) restartButton.onClick.RemoveListener(HandleRestart);
    }

    private void Update()
    {
        if (IsVisible) RefreshNavigationInteractable();
    }

    /// <summary>
    /// Populates all result fields from <paramref name="score"/> and reveals the panel for the given outcome.
    /// </summary>
    public void Show(StageScore score, bool won)
    {
        if (score == null) throw new ArgumentNullException(nameof(score));

        ApplyOutcomeVisuals(won);
        ApplyScoreTexts(score, won);
        ApplyMeterFill(score.Points);
        TargetRoot.SetActive(true);
        RefreshNavigationInteractable();
    }

    /// <summary>
    /// Hides the result panel content.
    /// </summary>
    public void Hide()
    {
        TargetRoot.SetActive(false);
    }

    private void ApplyOutcomeVisuals(bool won)
    {
        if (backgroundOverlay != null)
        {
            backgroundOverlay.color = won ? winOverlayColor : loseOverlayColor;
        }

        if (outcomeBannerBack != null)
        {
            outcomeBannerBack.SetActive(!won);
        }

        if (outcomeTitleText != null)
        {
            outcomeTitleText.text = won ? winTitle : loseTitle;
            outcomeTitleText.color = won ? winTitleColor : loseTitleColor;
        }
    }

    private void ApplyScoreTexts(StageScore score, bool won)
    {
        SetText(rankText, won ? GetRank(score.Points) : "-");
        SetText(totalScoreText, $"{score.Points:#,0.##}");
        SetText(suspectPointsText, FormatAward(score.SuspectPoints));
        SetText(weaponPointsText, FormatAward(score.WeaponPoints));
        SetText(bombPointsText, FormatAward(score.BombPoints));
        SetText(vipPointsText, FormatAward(score.VipPoints));
        SetText(deductionsText, score.DeductedPoints > 0 ? $"Penalty: -{score.DeductedPoints:#,0.##}" : string.Empty);
    }

    private void ApplyMeterFill(double points)
    {
        if (meterFill == null) return;

        meterFill.fillAmount = rankSThreshold > 0
            ? Mathf.Clamp01((float)(points / rankSThreshold))
            : 0f;
    }

    private void RefreshNavigationInteractable()
    {
        // Only the host (or offline player) may trigger scene transitions while no transition is in flight.
        GameManager game = GameManager.Instance;
        bool canNavigate = game != null && game.CanUseResultNavigation;
        if (lobbyButton != null) lobbyButton.interactable = canNavigate;
        if (restartButton != null) restartButton.interactable = canNavigate;
    }

    private string GetRank(double points)
    {
        if (points >= rankSThreshold) return "S";
        if (points >= rankAThreshold) return "A";
        return points >= rankBThreshold ? "B" : "C";
    }

    private static string FormatAward(double points) => points > 0 ? $"+{points:#,0.##}" : "0";

    private static void SetText(TMP_Text target, string value)
    {
        if (target != null) target.text = value;
    }

    private static void HandleReturnToLobby()
    {
        if (GameManager.Instance != null) GameManager.Instance.ReturnToLobby();
    }

    private static void HandleRestart()
    {
        if (GameManager.Instance != null) GameManager.Instance.RestartDefence();
    }
}
