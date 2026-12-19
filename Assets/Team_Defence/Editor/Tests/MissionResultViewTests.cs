using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class MissionResultViewTests
{
    private const string ResultPrefabPath = "Assets/Team_Defence/Prefab/UI/Defence Result Canvas.prefab";
    private const string HudPrefabPath = "Assets/Team_Defence/Prefab/UI/Defence HUD.prefab";
    private const string NotoJpSdfPath = "Assets/Team_Defence/Font/NotoSansJP SDF.asset";

    private readonly List<Object> createdObjects = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        PropertyInfo prop = typeof(GameManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public);
        MethodInfo setter = prop?.GetSetMethod(true);
        setter?.Invoke(null, new object[] { null });

        for (int i = createdObjects.Count - 1; i >= 0; i--)
        {
            if (createdObjects[i] != null)
            {
                Object.DestroyImmediate(createdObjects[i]);
            }
        }

        createdObjects.Clear();
    }

    [Test]
    public void Show_WhenPlayerWins_PopulatesTmpFieldsRankAndMeterFillAmount()
    {
        MissionResultView view = CreateWiredView(out ViewRefs refs);

        var score = new StageScore();
        score.AddSuspectCapture(100); // +900
        score.AddWeaponRecovery();    // +300
        score.AddWeaponRecovery();    // +300 -> 600
        score.AddBombDefuse(45);      // +45
        score.AwardVipSafety();       // +3000 -> total 4545 (Rank A: >= 4500, < 6000)

        view.Show(score, won: true);

        Assert.IsTrue(view.IsVisible);
        Assert.AreEqual("Mission Completed", refs.OutcomeTitle.text);
        Assert.IsFalse(refs.OutcomeBannerBack.activeSelf);
        Assert.AreEqual("A", refs.Rank.text);
        Assert.AreEqual("4,545", refs.TotalScore.text);
        Assert.AreEqual("+900", refs.SuspectPoints.text);
        Assert.AreEqual("+600", refs.WeaponPoints.text);
        Assert.AreEqual("+45", refs.BombPoints.text);
        Assert.AreEqual("+3,000", refs.VipPoints.text);
        Assert.AreEqual(string.Empty, refs.Deductions.text);

        float expectedFill = Mathf.Clamp01(4545f / 6000f);
        Assert.AreEqual(expectedFill, refs.MeterFill.fillAmount, 0.001f);
    }

    [Test]
    public void Show_WhenPlayerLosesWithPenalty_DisplaysWastedDashRankAndDeduction()
    {
        MissionResultView view = CreateWiredView(out ViewRefs refs);

        var score = new StageScore();
        score.AddSuspectCapture(200); // +800
        score.Deduct(250);            // remaining 550

        view.Show(score, won: false);

        Assert.IsTrue(view.IsVisible);
        Assert.AreEqual("Wasted", refs.OutcomeTitle.text);
        Assert.IsTrue(refs.OutcomeBannerBack.activeSelf);
        Assert.AreEqual("-", refs.Rank.text);
        Assert.AreEqual("550", refs.TotalScore.text);
        Assert.AreEqual("+800", refs.SuspectPoints.text);
        Assert.AreEqual("0", refs.WeaponPoints.text);
        Assert.AreEqual("0", refs.BombPoints.text);
        Assert.AreEqual("0", refs.VipPoints.text);
        Assert.AreEqual("Penalty: -250", refs.Deductions.text);
    }

    [Test]
    public void Hide_TogglesContentRootAndUpdatesGameManagerResultVisibility()
    {
        MissionResultView view = CreateWiredView(out ViewRefs refs);

        var gmGo = new GameObject("TestGameManager");
        createdObjects.Add(gmGo);
        GameManager gm = gmGo.AddComponent<GameManager>();
        SetPrivateField(gm, "resultUI", view);

        view.Show(new StageScore(), won: true);
        Assert.IsTrue(view.IsVisible);
        Assert.IsTrue(gm.IsResultScreenVisible);

        view.Hide();
        Assert.IsTrue(view.gameObject.activeSelf, "Canvas root should remain active while contentRoot hides.");
        Assert.IsFalse(refs.ContentRoot.activeSelf);
        Assert.IsFalse(view.IsVisible);
        Assert.IsFalse(gm.IsResultScreenVisible);
    }

    [Test]
    public void DefenceResultCanvasPrefab_UsesTmpWithCompleteBindingsAndNoLegacyText()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ResultPrefabPath);
        Assert.IsNotNull(prefab, "Missing prefab at " + ResultPrefabPath);

        MissionResultView[] views = prefab.GetComponentsInChildren<MissionResultView>(true);
        Assert.AreEqual(1, views.Length, "Prefab should have exactly one unified MissionResultView.");
        MissionResultView view = prefab.GetComponent<MissionResultView>();
        Assert.IsNotNull(view, "MissionResultView should sit on Defence Result Canvas root.");

        Text[] legacyTexts = prefab.GetComponentsInChildren<Text>(true);
        Assert.AreEqual(0, legacyTexts.Length, "No legacy UnityEngine.UI.Text should remain in Defence Result Canvas.");

        string[] requiredObjectFields =
        {
            "contentRoot",
            "backgroundOverlay",
            "outcomeTitleText",
            "outcomeBannerBack",
            "rankText",
            "totalScoreText",
            "deductionsText",
            "suspectPointsText",
            "weaponPointsText",
            "bombPointsText",
            "vipPointsText",
            "meterFill",
            "lobbyButton",
            "restartButton"
        };

        var so = new SerializedObject(view);
        foreach (string fieldName in requiredObjectFields)
        {
            SerializedProperty prop = so.FindProperty(fieldName);
            Assert.IsNotNull(prop, $"Missing serialized field '{fieldName}' on MissionResultView.");
            Assert.IsNotNull(prop.objectReferenceValue, $"Serialized field '{fieldName}' is unassigned on prefab.");
        }

        var fillImage = so.FindProperty("meterFill").objectReferenceValue as Image;
        Assert.IsNotNull(fillImage, "meterFill must reference a UnityEngine.UI.Image.");
        Assert.AreEqual(Image.Type.Filled, fillImage.type, "meterFill Image must use Image.Type.Filled.");
        Assert.AreEqual(Image.FillMethod.Horizontal, fillImage.fillMethod);
        Assert.IsNotNull(fillImage.sprite, "Filled Image requires a non-null Sprite to clip by fillAmount.");

        TMP_Text[] tmpTexts = prefab.GetComponentsInChildren<TMP_Text>(true);
        Assert.GreaterOrEqual(tmpTexts.Length, 20, "Expected full TMP text hierarchy in result prefab.");
        foreach (TMP_Text tmp in tmpTexts)
        {
            Assert.IsNotNull(tmp.font, $"TMP_Text '{tmp.name}' is missing a TMP_FontAsset.");
        }

        TMP_FontAsset jpFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NotoJpSdfPath);
        Assert.IsNotNull(jpFont, "Missing NotoSansJP SDF font asset.");
        Assert.IsTrue(jpFont.HasCharacter('不', false, false));
        Assert.IsTrue(jpFont.HasCharacter('圧', false, false));
    }

    [Test]
    public void DefenceHudPrefab_UsesTmpWithoutAutoSizeOrLegacyText()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
        Assert.IsNotNull(prefab, "Missing prefab at " + HudPrefabPath);

        DefenceHUD hud = prefab.GetComponent<DefenceHUD>();
        Assert.IsNotNull(hud, "DefenceHUD missing on Defence HUD prefab.");

        Text[] legacyTexts = prefab.GetComponentsInChildren<Text>(true);
        Assert.AreEqual(0, legacyTexts.Length, "No legacy UnityEngine.UI.Text should remain in Defence HUD.");

        var so = new SerializedObject(hud);
        TMP_Text statusText = so.FindProperty("statusText").objectReferenceValue as TMP_Text;
        Assert.IsNotNull(statusText, "DefenceHUD.statusText must reference a TMP_Text.");
        Assert.IsNotNull(statusText.font, "DefenceHUD.statusText is missing a TMP_FontAsset.");
        Assert.IsFalse(statusText.enableAutoSizing, "DefenceHUD.statusText should keep AutoSize disabled for live counter updates.");
    }

    private sealed class ViewRefs
    {
        public GameObject ContentRoot;
        public Image BackgroundOverlay;
        public TMP_Text OutcomeTitle;
        public GameObject OutcomeBannerBack;
        public TMP_Text Rank;
        public TMP_Text TotalScore;
        public TMP_Text Deductions;
        public TMP_Text SuspectPoints;
        public TMP_Text WeaponPoints;
        public TMP_Text BombPoints;
        public TMP_Text VipPoints;
        public Image MeterFill;
        public Button LobbyButton;
        public Button RestartButton;
    }

    private MissionResultView CreateWiredView(out ViewRefs refs)
    {
        var root = new GameObject("ResultCanvasRoot", typeof(RectTransform), typeof(Canvas));
        createdObjects.Add(root);
        MissionResultView view = root.AddComponent<MissionResultView>();

        refs = new ViewRefs
        {
            ContentRoot = CreateChild(root.transform, "ContentRoot"),
        };

        Transform parent = refs.ContentRoot.transform;
        refs.BackgroundOverlay = CreateChild(parent, "Background").AddComponent<Image>();
        refs.OutcomeBannerBack = CreateChild(parent, "OutcomeBannerBack");
        refs.OutcomeTitle = CreateTmp(parent, "OutcomeTitle");
        refs.Rank = CreateTmp(parent, "Rank");
        refs.TotalScore = CreateTmp(parent, "TotalScore");
        refs.Deductions = CreateTmp(parent, "Deductions");
        refs.SuspectPoints = CreateTmp(parent, "SuspectPoints");
        refs.WeaponPoints = CreateTmp(parent, "WeaponPoints");
        refs.BombPoints = CreateTmp(parent, "BombPoints");
        refs.VipPoints = CreateTmp(parent, "VipPoints");

        GameObject fillGo = CreateChild(parent, "MeterFill");
        refs.MeterFill = fillGo.AddComponent<Image>();
        refs.MeterFill.type = Image.Type.Filled;
        refs.MeterFill.fillMethod = Image.FillMethod.Horizontal;

        refs.LobbyButton = CreateChild(parent, "LobbyButton").AddComponent<Button>();
        refs.RestartButton = CreateChild(parent, "RestartButton").AddComponent<Button>();

        SetPrivateField(view, "contentRoot", refs.ContentRoot);
        SetPrivateField(view, "backgroundOverlay", refs.BackgroundOverlay);
        SetPrivateField(view, "outcomeTitleText", refs.OutcomeTitle);
        SetPrivateField(view, "outcomeBannerBack", refs.OutcomeBannerBack);
        SetPrivateField(view, "rankText", refs.Rank);
        SetPrivateField(view, "totalScoreText", refs.TotalScore);
        SetPrivateField(view, "deductionsText", refs.Deductions);
        SetPrivateField(view, "suspectPointsText", refs.SuspectPoints);
        SetPrivateField(view, "weaponPointsText", refs.WeaponPoints);
        SetPrivateField(view, "bombPointsText", refs.BombPoints);
        SetPrivateField(view, "vipPointsText", refs.VipPoints);
        SetPrivateField(view, "meterFill", refs.MeterFill);
        SetPrivateField(view, "lobbyButton", refs.LobbyButton);
        SetPrivateField(view, "restartButton", refs.RestartButton);

        refs.ContentRoot.SetActive(false);
        return view;
    }

    private static GameObject CreateChild(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static TMP_Text CreateTmp(Transform parent, string name)
    {
        return CreateChild(parent, name).AddComponent<TextMeshProUGUI>();
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"Field '{fieldName}' not found on {target.GetType().Name}.");
        field.SetValue(target, value);
    }
}

