using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

public class ExplorerAndContainerTests
{
    private readonly List<Object> createdObjects = new List<Object>();

    private sealed class TestEquipmentSO : ScriptableEquipmentBase
    {
        public override void UseEquipment(Transform user, Transform target, ItemObject weaponContext)
        {
        }
    }

    private sealed class TestNpc : NPCBase
    {
        public void SetHeldEquipment(ItemObject item)
        {
            currentEquipment = item;
        }

        protected override void OnSetupBehavior()
        {
        }
    }

    private sealed class SpyBatteryView : DetectorBatteryViewBase
    {
        public int LastCurrentCells { get; private set; }
        public int LastMaxCells { get; private set; }
        public float LastRechargeProgress { get; private set; }
        public bool LastIsDepleted { get; private set; }
        public int CallCount { get; private set; }

        public override void UpdateBattery(int currentCells, int maxCells, float rechargeProgress, bool isDepleted)
        {
            LastCurrentCells = currentCells;
            LastMaxCells = maxCells;
            LastRechargeProgress = rechargeProgress;
            LastIsDepleted = isDepleted;
            CallCount++;
        }
    }

    [TearDown]
    public void TearDown()
    {
        SetStaticProperty(typeof(SceneItemManager), "Instance", null);
        SetStaticProperty(typeof(ContainerContentsPanel), "Instance", null);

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
    public void BatteryTracker_ConsumesAndAutoRechargesByPercentPerSecondAcrossTicks()
    {
        // 4 cells, 25% per second -> 1 cell per second
        var tracker = new DetectorBatteryTracker(4, 25f);
        int changeEvents = 0;
        tracker.OnBatteryChanged += (_, _, _) => changeEvents++;

        Assert.AreEqual(4, tracker.CurrentCells);
        Assert.IsFalse(tracker.IsDepleted);

        Assert.IsTrue(tracker.TryConsume());
        Assert.IsTrue(tracker.TryConsume());
        Assert.IsTrue(tracker.TryConsume());
        Assert.IsTrue(tracker.TryConsume());
        Assert.AreEqual(0, tracker.CurrentCells);
        Assert.IsTrue(tracker.IsDepleted);
        Assert.IsFalse(tracker.TryConsume());

        // 0.5s at 25%/s (= 12.5% of 4 cells = 0.5 cell), still 0 whole cells
        tracker.Tick(0.5f);
        Assert.AreEqual(0, tracker.CurrentCells);
        Assert.AreEqual(0.5f, tracker.CurrentCellRechargeProgress, 0.001f);

        // +0.6s -> 1.1s total -> 1 cell recovered with 0.1 remainder toward next cell
        tracker.Tick(0.6f);
        Assert.AreEqual(1, tracker.CurrentCells);
        Assert.IsFalse(tracker.IsDepleted);
        Assert.AreEqual(0.1f, tracker.CurrentCellRechargeProgress, 0.001f);

        // +4.0s -> recovers remaining 3 cells and caps at MaxCells with 0 progress
        tracker.Tick(4.0f);
        Assert.AreEqual(4, tracker.CurrentCells);
        Assert.IsTrue(tracker.IsFull);
        Assert.AreEqual(0f, tracker.CurrentCellRechargeProgress, 0.001f);
        Assert.GreaterOrEqual(changeEvents, 6);
    }

    [Test]
    public void ScanDangerEvaluator_ClassifiesSafeDangerousAndMixedTargets()
    {
        SearchableObject safeBag = CreateContainer("SafeBag", new Vector3(10f, 0f, 0f));
        safeBag.AddItem(CreateItem("Apple", EquipmentCategory.Normal, ItemDangerLevel.Safe));

        SearchableObject weaponBag = CreateContainer("WeaponBag", new Vector3(20f, 0f, 0f));
        weaponBag.AddItem(CreateItem("Knife", EquipmentCategory.Melee, ItemDangerLevel.Dangerous));

        SearchableObject mixedBag = CreateContainer("MixedBag", new Vector3(30f, 0f, 0f));
        mixedBag.AddItem(CreateItem("Water", EquipmentCategory.Normal, ItemDangerLevel.Safe));
        mixedBag.AddItem(CreateItem("Pistol", EquipmentCategory.Gun, ItemDangerLevel.Dangerous));

        SearchableObject suspiciousBag = CreateContainer("SuspiciousBag", new Vector3(40f, 0f, 0f));
        suspiciousBag.AddItem(CreateItem("BatteryPack", EquipmentCategory.Normal, ItemDangerLevel.Suspicious));

        Assert.AreEqual(ScanDangerResult.None, ScanDangerEvaluator.EvaluateColliders(System.Array.Empty<Collider>(), null));
        Assert.AreEqual(ScanDangerResult.Safe, ScanDangerEvaluator.EvaluateColliders(new[] { safeBag.GetComponent<Collider>() }, null));
        Assert.IsTrue(safeBag.IsScanned);

        Assert.AreEqual(ScanDangerResult.Dangerous, ScanDangerEvaluator.EvaluateColliders(new[] { weaponBag.GetComponent<Collider>() }, null));
        Assert.AreEqual(ScanDangerResult.Mixed, ScanDangerEvaluator.EvaluateColliders(new[] { mixedBag.GetComponent<Collider>() }, null));
        Assert.AreEqual(ScanDangerResult.Mixed, ScanDangerEvaluator.EvaluateColliders(new[] { suspiciousBag.GetComponent<Collider>() }, null));

        // Multiple separate objects in same scan: Safe bag + Weapon bag -> Mixed (Yellow)
        Assert.AreEqual(
            ScanDangerResult.Mixed,
            ScanDangerEvaluator.EvaluateColliders(
                new[] { safeBag.GetComponent<Collider>(), weaponBag.GetComponent<Collider>() },
                null));
    }

    [Test]
    public void ScanDangerEvaluator_DetectsNpcEquipmentAndIgnoresDeadOrOwnColliders()
    {
        TestNpc citizen = CreateNpc("Citizen", new Vector3(50f, 0f, 0f));
        citizen.SetHeldEquipment(CreateItem("Snack", EquipmentCategory.Normal, ItemDangerLevel.Safe));

        TestNpc assassin = CreateNpc("Assassin", new Vector3(60f, 0f, 0f));
        ItemObject gun = CreateItem("Gun", EquipmentCategory.Gun, ItemDangerLevel.Dangerous);
        gun.PickUp(assassin.transform);
        assassin.SetHeldEquipment(gun);

        TestNpc deadAssassin = CreateNpc("DeadAssassin", new Vector3(70f, 0f, 0f));
        deadAssassin.SetHeldEquipment(CreateItem("Knife", EquipmentCategory.Melee, ItemDangerLevel.Dangerous));
        deadAssassin.TakeDamage(999f, null);

        Assert.AreEqual(ScanDangerResult.Safe, ScanDangerEvaluator.EvaluateColliders(new[] { citizen.GetComponent<Collider>() }, null));
        Assert.AreEqual(ScanDangerResult.Dangerous, ScanDangerEvaluator.EvaluateColliders(new[] { assassin.GetComponent<Collider>() }, null));
        Assert.AreEqual(ScanDangerResult.Mixed, ScanDangerEvaluator.EvaluateColliders(new[] { citizen.GetComponent<Collider>(), assassin.GetComponent<Collider>() }, null));
        Assert.AreEqual(ScanDangerResult.None, ScanDangerEvaluator.EvaluateColliders(new[] { deadAssassin.GetComponent<Collider>() }, null));

        // Loose dangerous item on ground
        ItemObject looseBomb = CreateItem("LooseBomb", EquipmentCategory.Bomb, ItemDangerLevel.Dangerous);
        var bombCollider = looseBomb.gameObject.AddComponent<SphereCollider>();
        Assert.AreEqual(ScanDangerResult.Dangerous, ScanDangerEvaluator.EvaluateColliders(new[] { bombCollider }, null));
    }

    [Test]
    public void ExplorerController_RequiresHoldToScan_ConsumesOnRescan_AndBlocksWhenDepleted()
    {
        GameObject explorerRoot = CreateTrackedObject("ExplorerRoot");
        explorerRoot.transform.position = new Vector3(100f, 0f, 100f);

        GameObject lampGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        lampGo.transform.SetParent(explorerRoot.transform, false);
        Object.DestroyImmediate(lampGo.GetComponent<Collider>());

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material indicatorMat = new Material(urpLit);
        Color originalBaseColor = Color.white;
        indicatorMat.SetColor("_BaseColor", originalBaseColor);
        indicatorMat.SetColor("_EmissionColor", Color.cyan);
        createdObjects.Add(indicatorMat);

        GameObject scanArea = new GameObject("ScanArea");
        scanArea.transform.SetParent(explorerRoot.transform, false);
        SphereCollider trigger = scanArea.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 2f;

        SpyBatteryView spyView = explorerRoot.AddComponent<SpyBatteryView>();
        ExplorerController controller = scanArea.AddComponent<ExplorerController>();

        SetPrivateField(controller, "indicatorMaterial", indicatorMat);
        SetPrivateField(controller, "scanTriggerCollider", trigger);
        SetPrivateField(controller, "batteryView", spyView);
        SetPrivateField(controller, "maxBatteryCells", 2);
        SetPrivateField(controller, "rechargePercentPerSecond", 12.5f);
        SetPrivateField(controller, "holdToScanSeconds", 0.5f);
        SetPrivateField(controller, "resultDisplaySeconds", 1.0f);

        InvokeUnityLifecycle(controller, "Awake");
        InvokeUnityLifecycle(controller, "Start");

        Assert.AreEqual(originalBaseColor, indicatorMat.GetColor("_BaseColor"));
        Assert.AreEqual(Color.black, indicatorMat.GetColor("_EmissionColor"));

        SearchableObject bag = CreateContainer("BagInRange", new Vector3(100.5f, 0f, 100f));
        bag.AddItem(CreateItem("Bomb", EquipmentCategory.Bomb, ItemDangerLevel.Dangerous));
        Physics.SyncTransforms();

        // Short tap (< 0.5s) must cancel without consuming battery
        controller.BeginTriggerHold();
        controller.TickController(0.2f);
        controller.EndTriggerHold();
        Assert.AreEqual(2, controller.Battery.CurrentCells);
        Assert.IsFalse(bag.IsScanned);
        Assert.AreEqual(Color.black, indicatorMat.GetColor("_EmissionColor"));

        // Full hold (>= 0.5s) scans, marks bag, consumes 1 battery, lights Red emission without touching _BaseColor
        controller.BeginTriggerHold();
        controller.TickController(0.6f);
        controller.EndTriggerHold();
        Assert.AreEqual(1, controller.Battery.CurrentCells);
        Assert.IsTrue(bag.IsScanned);
        Assert.AreEqual(ScanDangerResult.Dangerous, controller.LastScanResult);
        Assert.AreEqual(ScanDangerResult.Dangerous, controller.CurrentLampState);
        Assert.AreEqual(originalBaseColor, indicatorMat.GetColor("_BaseColor"));
        Assert.Greater(indicatorMat.GetColor("_EmissionColor").r, 0.5f);

        // Result lamp returns to off after resultDisplaySeconds
        controller.TickController(1.1f);
        Assert.AreEqual(ScanDangerResult.None, controller.CurrentLampState);
        Assert.AreEqual(Color.black, indicatorMat.GetColor("_EmissionColor"));

        // Rescanning the already-scanned container still consumes 1 battery
        controller.BeginTriggerHold();
        controller.TickController(0.6f);
        controller.EndTriggerHold();
        Assert.AreEqual(0, controller.Battery.CurrentCells);
        Assert.IsTrue(controller.Battery.IsDepleted);
        Assert.Greater(spyView.CallCount, 0);

        // Wait enough time for result lamp to turn off before depleted check
        controller.TickController(1.1f);

        // While depleted, holding trigger does NOT scan (remaining ticks keep battery recovering)
        controller.BeginTriggerHold();
        controller.TickController(0.6f);
        controller.EndTriggerHold();
        Assert.AreEqual(ScanDangerResult.None, controller.CurrentLampState);

        // After enough recharge time (total > 4s since depletion), 1 cell is back and scan works again
        controller.TickController(3.0f);
        Assert.AreEqual(1, controller.Battery.CurrentCells);
    }

    [Test]
    public void ContainerContentsPanel_RefreshesFromUnknownToScanned_AndDeletesItemCleanly()
    {
        GameObject managerGo = CreateTrackedObject("SceneItemManager");
        SceneItemManager sceneManager = managerGo.AddComponent<SceneItemManager>();
        InvokeUnityLifecycle(sceneManager, "Awake");

        SearchableObject bag = CreateContainer("TestBag", Vector3.zero);
        Sprite dummySprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
        createdObjects.Add(dummySprite);

        ItemObject knife = CreateItem("Combat Knife", EquipmentCategory.Melee, ItemDangerLevel.Dangerous, dummySprite);
        bag.AddItem(knife);
        sceneManager.RegisterWeapon(knife);
        Assert.AreEqual(1, sceneManager.SceneWeapons.Count);

        ContainerContentsPanel panel = CreateContentsPanel(out ContainerItemRowUI rowPrefab);
        panel.Show(bag);

        // Before scan: shows ???, icon disabled, collect button remains active
        ContainerItemRowUI row = panel.GetComponentInChildren<ContainerItemRowUI>(true);
        Assert.IsNotNull(row);
        TMP_Text nameText = GetPrivateField<TMP_Text>(row, "itemNameText");
        Image iconImage = GetPrivateField<Image>(row, "itemIconImage");
        Button collectButton = GetPrivateField<Button>(row, "collectButton");

        Assert.AreEqual("???", nameText.text);
        Assert.IsFalse(iconImage.enabled);
        Assert.IsTrue(collectButton.gameObject.activeSelf);

        // Scanning the container notifies the open panel automatically
        bag.SetScanned();

        row = panel.GetComponentInChildren<ContainerItemRowUI>(true);
        nameText = GetPrivateField<TMP_Text>(row, "itemNameText");
        iconImage = GetPrivateField<Image>(row, "itemIconImage");
        collectButton = GetPrivateField<Button>(row, "collectButton");

        Assert.AreEqual("Combat Knife", nameText.text);
        Assert.AreSame(dummySprite, iconImage.sprite);
        Assert.IsTrue(iconImage.enabled);
        Assert.IsTrue(collectButton.gameObject.activeSelf);

        // Clicking collect removes item from container, destroys it, unregisters from SceneItemManager, and clears rows
        collectButton.onClick.Invoke();

        Assert.AreEqual(0, bag.RefernceItems().Count);
        Assert.AreEqual(0, sceneManager.SceneWeapons.Count);
        Assert.AreEqual(0, panel.GetComponentsInChildren<ContainerItemRowUI>(true).Length);

        // Unscanned container items can also be collected directly via the collect button
        ItemObject unscannedWater = CreateItem("Water", EquipmentCategory.Normal, ItemDangerLevel.Safe);
        SearchableObject unscannedBag = CreateContainer("UnscannedBag", Vector3.right * 3f);
        unscannedBag.AddItem(unscannedWater);
        panel.Show(unscannedBag);

        ContainerItemRowUI unscannedRow = panel.GetComponentInChildren<ContainerItemRowUI>(true);
        Assert.IsNotNull(unscannedRow);
        Assert.AreEqual("???", GetPrivateField<TMP_Text>(unscannedRow, "itemNameText").text);
        Button unscannedCollect = GetPrivateField<Button>(unscannedRow, "collectButton");
        Assert.IsTrue(unscannedCollect.gameObject.activeSelf);
        unscannedCollect.onClick.Invoke();

        Assert.AreEqual(0, unscannedBag.RefernceItems().Count);
        Assert.AreEqual(0, panel.GetComponentsInChildren<ContainerItemRowUI>(true).Length);

        Object.DestroyImmediate(rowPrefab.gameObject);
    }

    [Test]
    public void DetectorBatteryGaugeView_UpdatesFillAmountTextAndLowBatteryColor()
    {
        GameObject root = CreateTrackedObject("GaugeRoot");
        Image maskFill = root.AddComponent<Image>();
        GameObject barGo = new GameObject("FillBar");
        barGo.transform.SetParent(root.transform, false);
        Image barColorImage = barGo.AddComponent<Image>();
        GameObject textGo = new GameObject("PercentText");
        textGo.transform.SetParent(root.transform, false);
        TextMeshProUGUI percentText = textGo.AddComponent<TextMeshProUGUI>();

        DetectorBatteryGaugeView view = root.AddComponent<DetectorBatteryGaugeView>();
        Color normal = new Color(0f, 1f, 0.555f, 1f);
        Color medium = Color.yellow;
        Color low = Color.red;
        Color depleted = new Color(0.4f, 0f, 0f, 1f);

        SetPrivateField(view, "fillImage", maskFill);
        SetPrivateField(view, "colorTargetImage", barColorImage);
        SetPrivateField(view, "percentageText", percentText);
        SetPrivateField(view, "showSmoothRecovery", false);
        SetPrivateField(view, "normalColor", normal);
        SetPrivateField(view, "mediumColor", medium);
        SetPrivateField(view, "lowColor", low);
        SetPrivateField(view, "depletedColor", depleted);

        view.UpdateBattery(5, 5, 0f, false);
        Assert.AreEqual(1f, maskFill.fillAmount, 0.001f);
        Assert.AreEqual("100%", percentText.text);
        Assert.AreEqual(normal, barColorImage.color);

        view.UpdateBattery(3, 5, 0f, false);
        Assert.AreEqual(0.6f, maskFill.fillAmount, 0.001f);
        Assert.AreEqual("60%", percentText.text);
        Assert.AreEqual(medium, barColorImage.color);

        view.UpdateBattery(1, 5, 0f, false);
        Assert.AreEqual(0.2f, maskFill.fillAmount, 0.001f);
        Assert.AreEqual("20%", percentText.text);
        Assert.AreEqual(low, barColorImage.color);
        Assert.AreEqual(low, percentText.color);

        view.UpdateBattery(0, 5, 0f, true);
        Assert.AreEqual(0f, maskFill.fillAmount, 0.001f);
        Assert.AreEqual("0%", percentText.text);
        Assert.AreEqual(depleted, barColorImage.color);
    }

    [Test]
    public void ContainerSearchTrigger_UsesSingletonPanel_AndCloseButtonHidesPanel()
    {
        ContainerContentsPanel panel = CreateContentsPanel(out ContainerItemRowUI rowPrefab);
        GameObject staleChild = new GameObject("DesignTimePreviewRow");
        Transform contentTransform = GetPrivateField<Transform>(panel, "content");
        staleChild.transform.SetParent(contentTransform, false);

        GameObject closeBtnGo = new GameObject("CloseButton");
        closeBtnGo.transform.SetParent(panel.transform, false);
        Button closeButton = closeBtnGo.AddComponent<Button>();
        SetPrivateField(panel, "closeButton", closeButton);
        InvokeUnityLifecycle(panel, "Awake");
        panel.gameObject.SetActive(false);

        Assert.AreEqual(0, contentTransform.childCount);
        Assert.AreSame(panel, ContainerContentsPanel.Instance);

        SearchableObject bag = CreateContainer("SingletonTestBag", new Vector3(1f, 0f, 0f));
        ContainerSearchTrigger trigger = bag.gameObject.AddComponent<ContainerSearchTrigger>();
        InvokeUnityLifecycle(trigger, "Awake");

        trigger.TogglePanel();
        Assert.IsTrue(panel.gameObject.activeSelf);
        Assert.IsTrue(panel.IsShowing(bag));

        closeButton.onClick.Invoke();
        Assert.IsFalse(panel.gameObject.activeSelf);
        Assert.IsFalse(panel.IsShowing(bag));

        Object.DestroyImmediate(rowPrefab.gameObject);
    }

    [Test]
    public void ExplorerController_BoxColliderScanArea_DetectsTargetsInsideOrientedBoxOnly()
    {
        GameObject explorerRoot = CreateTrackedObject("BoxExplorerRoot");
        explorerRoot.transform.position = new Vector3(200f, 0f, 200f);
        explorerRoot.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

        GameObject scanArea = new GameObject("ScaneArea");
        scanArea.transform.SetParent(explorerRoot.transform, false);
        scanArea.transform.localPosition = new Vector3(0f, 0f, 1.5f);
        BoxCollider box = scanArea.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(1f, 1f, 2f);

        ExplorerController controller = explorerRoot.AddComponent<ExplorerController>();
        SetPrivateField(controller, "scanTriggerCollider", box);
        SetPrivateField(controller, "maxBatteryCells", 5);

        // Target placed outside rotated box (along local -Z behind explorer)
        SearchableObject behindBag = CreateContainer("BehindBag", new Vector3(198.5f, 0f, 200f));
        behindBag.AddItem(CreateItem("KnifeBehind", EquipmentCategory.Melee, ItemDangerLevel.Dangerous));
        Physics.SyncTransforms();

        Assert.AreEqual(ScanDangerResult.None, controller.ExecuteScan());
        Assert.IsFalse(behindBag.IsScanned);

        // Target placed inside rotated box (local +Z rotated 90 deg around Y -> world +X)
        SearchableObject frontBag = CreateContainer("FrontBag", new Vector3(201.5f, 0f, 200f));
        frontBag.AddItem(CreateItem("FoodFront", EquipmentCategory.Normal, ItemDangerLevel.Safe));
        Physics.SyncTransforms();

        Assert.AreEqual(ScanDangerResult.Safe, controller.ExecuteScan());
        Assert.IsTrue(frontBag.IsScanned);
        Assert.IsFalse(behindBag.IsScanned);
    }

    [Test]
    public void ExplorerController_CustomScanBatteryCost_ConsumesAndBlocksWhenBelowCost()
    {
        GameObject explorerRoot = CreateTrackedObject("CostExplorerRoot");
        explorerRoot.transform.position = new Vector3(250f, 0f, 250f);

        GameObject scanArea = new GameObject("ScaneArea");
        scanArea.transform.SetParent(explorerRoot.transform, false);
        SphereCollider trigger = scanArea.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 2f;

        ExplorerController controller = explorerRoot.AddComponent<ExplorerController>();
        SetPrivateField(controller, "scanTriggerCollider", trigger);
        SetPrivateField(controller, "maxBatteryCells", 100);
        SetPrivateField(controller, "scanBatteryCost", 35);
        SetPrivateField(controller, "holdToScanSeconds", 0.2f);

        SearchableObject bag = CreateContainer("CostBag", new Vector3(250.5f, 0f, 250f));
        bag.AddItem(CreateItem("Water", EquipmentCategory.Normal, ItemDangerLevel.Safe));
        Physics.SyncTransforms();

        // First two scans consume 35 each (100 -> 65 -> 30)
        Assert.AreEqual(ScanDangerResult.Safe, controller.ExecuteScan());
        Assert.AreEqual(65, controller.Battery.CurrentCells);
        Assert.AreEqual(ScanDangerResult.Safe, controller.ExecuteScan());
        Assert.AreEqual(30, controller.Battery.CurrentCells);

        // Remaining 30 < cost 35: trigger hold must be blocked immediately
        controller.BeginTriggerHold();
        Assert.IsFalse(controller.IsHoldingTrigger);
        Assert.AreEqual(ScanDangerResult.None, controller.ExecuteScan());
        Assert.AreEqual(30, controller.Battery.CurrentCells);
    }

    [Test]
    public void ScanDangerEvaluator_ResolvesByWeightedDangerRatioAndThresholds()
    {
        // High dangerous weight dominates small safe item: 3 / (3 + 1) = 0.75 >= 0.6 -> Dangerous
        SearchableObject heavyBombBag = CreateContainer("HeavyBombBag", new Vector3(300f, 0f, 0f));
        heavyBombBag.AddItem(CreateItem("Water", EquipmentCategory.Normal, ItemDangerLevel.Safe, scanWeight: 1f));
        heavyBombBag.AddItem(CreateItem("TimedBomb", EquipmentCategory.Bomb, ItemDangerLevel.Dangerous, scanWeight: 3f));
        Assert.AreEqual(
            ScanDangerResult.Dangerous,
            ScanDangerEvaluator.EvaluateColliders(new[] { heavyBombBag.GetComponent<Collider>() }, null));

        // High safe weight dilutes small knife below mixed threshold (0.2): 1 / (5 + 1) = 0.167 < 0.2 -> Safe
        SearchableObject mostlySafeBag = CreateContainer("MostlySafeBag", new Vector3(310f, 0f, 0f));
        mostlySafeBag.AddItem(CreateItem("BulkFood", EquipmentCategory.Normal, ItemDangerLevel.Safe, scanWeight: 5f));
        mostlySafeBag.AddItem(CreateItem("PocketKnife", EquipmentCategory.Melee, ItemDangerLevel.Dangerous, scanWeight: 1f));
        Assert.AreEqual(
            ScanDangerResult.Safe,
            ScanDangerEvaluator.EvaluateColliders(new[] { mostlySafeBag.GetComponent<Collider>() }, null));

        // Balanced weights (2 / (2 + 2) = 0.5) fall between 0.2 and 0.6 -> Mixed
        SearchableObject balancedBag = CreateContainer("BalancedBag", new Vector3(320f, 0f, 0f));
        balancedBag.AddItem(CreateItem("Water2", EquipmentCategory.Normal, ItemDangerLevel.Safe, scanWeight: 2f));
        balancedBag.AddItem(CreateItem("Pistol", EquipmentCategory.Gun, ItemDangerLevel.Dangerous, scanWeight: 2f));
        Assert.AreEqual(
            ScanDangerResult.Mixed,
            ScanDangerEvaluator.EvaluateColliders(new[] { balancedBag.GetComponent<Collider>() }, null));
    }

    [Test]
    public void SearchableObject_AutoResetsScannedStateAfterDelay_PausesWhilePanelOpen_AndRefreshesOnRescan()
    {
        SearchableObject bag = CreateContainer("TimedResetBag", Vector3.zero);
        ItemObject water = CreateItem("Water", EquipmentCategory.Normal, ItemDangerLevel.Safe);
        bag.AddItem(water);

        ContainerContentsPanel panel = CreateContentsPanel(out ContainerItemRowUI rowPrefab);
        InvokeUnityLifecycle(panel, "Awake");

        int stateChangeCount = 0;
        bag.OnStateChanged += _ => stateChangeCount++;

        // Scanning starts the default 45s countdown
        bag.SetScanned();
        Assert.IsTrue(bag.IsScanned);
        Assert.AreEqual(45f, bag.ScanResetRemainingSeconds, 0.001f);
        Assert.AreEqual(1, stateChangeCount);

        // Partial elapsed time while panel is closed decreases remaining countdown
        bag.TickScanReset(20f);
        Assert.IsTrue(bag.IsScanned);
        Assert.AreEqual(25f, bag.ScanResetRemainingSeconds, 0.001f);

        // Opening the panel pauses the countdown
        panel.Show(bag);
        ContainerItemRowUI openRow = panel.GetComponentInChildren<ContainerItemRowUI>(true);
        Assert.AreEqual("Water", GetPrivateField<TMP_Text>(openRow, "itemNameText").text);

        bag.TickScanReset(60f);
        Assert.IsTrue(bag.IsScanned);
        Assert.AreEqual(25f, bag.ScanResetRemainingSeconds, 0.001f);

        // Closing the panel resumes countdown
        panel.Hide();
        bag.TickScanReset(10f);
        Assert.IsTrue(bag.IsScanned);
        Assert.AreEqual(15f, bag.ScanResetRemainingSeconds, 0.001f);

        // Rescanning while still scanned refreshes countdown back to 45s without redundant event
        bag.SetScanned();
        Assert.IsTrue(bag.IsScanned);
        Assert.AreEqual(45f, bag.ScanResetRemainingSeconds, 0.001f);
        Assert.AreEqual(1, stateChangeCount);

        // Full 45s elapsing resets to unscanned and notifies listeners
        bag.TickScanReset(45f);
        Assert.IsFalse(bag.IsScanned);
        Assert.AreEqual(0f, bag.ScanResetRemainingSeconds, 0.001f);
        Assert.AreEqual(2, stateChangeCount);

        // Opening panel after timeout displays ??? again
        panel.Show(bag);
        ContainerItemRowUI resetRow = panel.GetComponentInChildren<ContainerItemRowUI>(true);
        Assert.AreEqual("???", GetPrivateField<TMP_Text>(resetRow, "itemNameText").text);

        // Disabling autoResetScannedState prevents countdown expiry
        panel.Hide();
        SetPrivateField(bag, "autoResetScannedState", false);
        bag.SetScanned();
        bag.TickScanReset(120f);
        Assert.IsTrue(bag.IsScanned);

        Object.DestroyImmediate(rowPrefab.gameObject);
    }

    private GameObject CreateTrackedObject(string name)
    {
        GameObject go = new GameObject(name);
        createdObjects.Add(go);
        return go;
    }

    private SearchableObject CreateContainer(string name, Vector3 position)
    {
        GameObject go = CreateTrackedObject(name);
        go.tag = "SearchableObject";
        go.transform.position = position;
        go.AddComponent<BoxCollider>();
        SearchableObject searchable = go.AddComponent<SearchableObject>();
        InvokeUnityLifecycle(searchable, "Awake");
        return searchable;
    }

    private TestNpc CreateNpc(string name, Vector3 position)
    {
        GameObject go = CreateTrackedObject(name);
        go.transform.position = position;
        go.AddComponent<CapsuleCollider>();
        go.AddComponent<NavMeshAgent>();
        go.AddComponent<NavMeshObstacle>();
        TestNpc npc = go.AddComponent<TestNpc>();
        InvokeUnityLifecycle(npc, "Awake");
        return npc;
    }

    private ItemObject CreateItem(
        string displayName,
        EquipmentCategory category,
        ItemDangerLevel dangerLevel,
        Sprite icon = null,
        float scanWeight = 1f)
    {
        TestEquipmentSO equipment = ScriptableObject.CreateInstance<TestEquipmentSO>();
        equipment.name = displayName + "_Asset";
        equipment.Name = displayName;
        equipment.Category = category;
        SetPrivateField(equipment, "dangerLevel", dangerLevel);
        SetPrivateField(equipment, "scanWeight", scanWeight);
        SetPrivateField(equipment, "icon", icon);
        createdObjects.Add(equipment);

        GameObject go = CreateTrackedObject(displayName);
        ItemObject item = go.AddComponent<ItemObject>();
        SetPrivateField(item, "equipmentAsset", equipment);
        InvokeUnityLifecycle(item, "Awake");
        return item;
    }

    private ContainerContentsPanel CreateContentsPanel(out ContainerItemRowUI rowPrefab)
    {
        GameObject rowGo = new GameObject("RowPrefab");
        rowGo.SetActive(false);
        ContainerItemRowUI row = rowGo.AddComponent<ContainerItemRowUI>();

        GameObject textGo = new GameObject("NameText");
        textGo.transform.SetParent(rowGo.transform, false);
        TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();

        GameObject iconGo = new GameObject("Icon");
        iconGo.transform.SetParent(rowGo.transform, false);
        Image iconImage = iconGo.AddComponent<Image>();

        GameObject btnGo = new GameObject("CollectButton");
        btnGo.transform.SetParent(rowGo.transform, false);
        Button button = btnGo.AddComponent<Button>();

        SetPrivateField(row, "itemNameText", tmp);
        SetPrivateField(row, "itemIconImage", iconImage);
        SetPrivateField(row, "collectButton", button);
        rowPrefab = row;

        GameObject panelGo = CreateTrackedObject("ContentsPanel");
        GameObject contentGo = new GameObject("Content");
        contentGo.transform.SetParent(panelGo.transform, false);

        ContainerContentsPanel panel = panelGo.AddComponent<ContainerContentsPanel>();
        SetPrivateField(panel, "content", contentGo.transform);
        SetPrivateField(panel, "itemRowPrefab", rowGo);
        return panel;
    }

    private static void InvokeUnityLifecycle(object target, string methodName)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        method?.Invoke(target, null);
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        System.Type type = target.GetType();
        while (type != null)
        {
            FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field != null)
            {
                field.SetValue(target, value);
                return;
            }

            type = type.BaseType;
        }

        Assert.Fail($"Field '{fieldName}' not found on {target.GetType().Name}.");
    }

    private static T GetPrivateField<T>(object target, string fieldName) where T : class
    {
        System.Type type = target.GetType();
        while (type != null)
        {
            FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field != null)
            {
                return field.GetValue(target) as T;
            }

            type = type.BaseType;
        }

        Assert.Fail($"Field '{fieldName}' not found on {target.GetType().Name}.");
        return null;
    }

    private static void SetStaticProperty(System.Type type, string propertyName, object value)
    {
        PropertyInfo prop = type.GetProperty(propertyName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        prop?.SetValue(null, value);
    }
}

