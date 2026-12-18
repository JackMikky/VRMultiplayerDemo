using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class MissionResultView : MonoBehaviour
{
    [SerializeField] private Font displayFont;
    [SerializeField] private Font japaneseFont;

    private const float Width = 580f;
    private const float Height = 554f;
    private const int RankB = 3500;
    private const int RankA = 4500;
    private const int RankS = 6000;
    private const float MeterWidth = 504f;
    private static readonly Color32 Ink = new Color32(234, 244, 255, 255);
    private static readonly Color32 Gold = new Color32(255, 215, 116, 255);

    private RectTransform panel;
    private Text rank;
    private Text total;
    private Text deductions;
    private readonly Text[] breakdown = new Text[4];
    private RectTransform meterFill;
    private Button lobbyButton;
    private Button restartButton;

    public void Show(StageScore score, bool won)
    {
        if (panel == null) BuildPanel();

        rank.text = won ? GetRank(score.Points) : "-";
        total.text = $"{score.Points:#,0.##}";
        breakdown[0].text = FormatAward(score.SuspectPoints);
        breakdown[1].text = FormatAward(score.WeaponPoints);
        breakdown[2].text = FormatAward(score.BombPoints);
        breakdown[3].text = FormatAward(score.VipPoints);
        deductions.text = score.DeductedPoints > 0 ? $"Penalty: -{score.DeductedPoints:#,0.##}" : "";
        meterFill.sizeDelta = new Vector2(MeterWidth * Mathf.Clamp01((float)(score.Points / RankS)), 10);
        gameObject.SetActive(true);
        Update();
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (lobbyButton == null || restartButton == null) return;

        var game = GameManager.Instance;
        bool canNavigate = game != null && game.CanUseResultNavigation;
        lobbyButton.interactable = canNavigate;
        restartButton.interactable = canNavigate;
    }

    private static string GetRank(double points)
    {
        if (points >= RankS) return "S";
        if (points >= RankA) return "A";
        return points >= RankB ? "B" : "C";
    }

    private static string FormatAward(double points) => points > 0 ? $"+{points:#,0.##}" : "0";

    private void BuildPanel()
    {
        panel = CreateRect("Score Details", transform, 0, 0, Width, Height);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = new Vector2(0, 8);

        Paint(panel, new Color32(54, 112, 166, 230));
        AddBar(panel, "Panel background", 2, 2, Width - 4, Height - 4, new Color32(10, 29, 49, 242));
        AddBar(panel, "Header", 2, 2, Width - 4, 58, new Color32(25, 65, 103, 255));
        AddText(panel, "Heading", "SCORE DETAILS", 20, 6, 540, 48, 30, TextAnchor.MiddleCenter);

        rank = AddText(panel, "Rank", "", 61, 93, 150, 100, 84, TextAnchor.MiddleCenter);
        rank.color = Gold;
        AddText(panel, "Score label", "SCORE", 268, 102, 232, 29, 22, TextAnchor.MiddleCenter);
        total = AddText(panel, "Total", "", 240, 128, 288, 62, 54, TextAnchor.MiddleCenter);
        total.resizeTextForBestFit = true;
        total.resizeTextMinSize = 24;
        total.resizeTextMaxSize = 54;

        string[] labels = { "不審者を制圧", "武器の発見、回収", "爆弾を発見、解除", "要人の安全を確保" };
        for (int i = 0; i < labels.Length; i++)
        {
            float y = 204 + i * 58;
            RectTransform row = AddBar(panel, $"Score row {i + 1}", 26, y, 528, 50, new Color32(24, 58, 88, 247));
            AddBar(row, "Accent", 0, 0, 4, 50, new Color32(87, 167, 224, 255));
            AddText(row, "Index", $"0{i + 1}", 15, 0, 40, 50, 20, TextAnchor.MiddleLeft);
            AddText(row, "Category", labels[i], 66, 0, 302, 50, 23, TextAnchor.MiddleLeft, japaneseFont);
            breakdown[i] = AddText(row, "Points", "", 362, 0, 148, 50, 24, TextAnchor.MiddleRight);
        }

        deductions = AddText(panel, "Deductions", "", 26, 431, 510, 26, 18, TextAnchor.MiddleRight);
        AddText(panel, "Meter label", "RANK", 38, 457, 504, 24, 18, TextAnchor.MiddleLeft);
        AddBar(panel, "Meter track", 38, 489, MeterWidth, 10, new Color32(51, 91, 126, 255));
        meterFill = AddBar(panel, "Meter fill", 38, 489, 0, 10, new Color32(83, 199, 222, 255));
        AddRankMarker("C", 0);
        AddRankMarker("B", RankB);
        AddRankMarker("A", RankA);
        AddRankMarker("S", RankS);

        lobbyButton = AddButton("Return to Lobby", 26, () => GameManager.Instance.ReturnToLobby());
        restartButton = AddButton("Restart", 302, () => GameManager.Instance.RestartDefence());
    }

    private Button AddButton(string label, float x, UnityAction onClick)
    {
        const float buttonWidth = 252;
        const float buttonHeight = 54;
        RectTransform rect = AddBar(panel, label, x, Height + 12, buttonWidth, buttonHeight,
            new Color32(55, 121, 177, 255));
        Image image = rect.GetComponent<Image>();
        image.raycastTarget = true;

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);
        AddText(rect, "Label", label, 0, 0, buttonWidth, buttonHeight, 24, TextAnchor.MiddleCenter);
        return button;
    }

    private void AddRankMarker(string label, int threshold)
    {
        float x = 38 + MeterWidth * threshold / RankS;
        AddBar(panel, $"{label} tick", x - 1, 485, 2, 18, Ink);
        AddText(panel, $"{label} label", label, x - 19, 506, 38, 28, 20, TextAnchor.MiddleCenter);
    }

    private Text AddText(Transform parent, string name, string value, float x, float y, float width, float height,
        int size, TextAnchor alignment, Font font = null)
    {
        Text text = CreateRect(name, parent, x, y, width, height).gameObject.AddComponent<Text>();
        text.font = font != null ? font : displayFont;
        text.text = value;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = Ink;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform AddBar(Transform parent, string name, float x, float y, float width, float height, Color32 color)
    {
        RectTransform rect = CreateRect(name, parent, x, y, width, height);
        Paint(rect, color);
        return rect;
    }

    private static void Paint(RectTransform rect, Color32 color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private static RectTransform CreateRect(string name, Transform parent, float x, float y, float width, float height)
    {
        var element = new GameObject(name, typeof(RectTransform));
        element.layer = parent.gameObject.layer;
        var rect = (RectTransform)element.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }
}
