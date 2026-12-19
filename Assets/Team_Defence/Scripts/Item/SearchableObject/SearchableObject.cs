using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

public enum SearchableHeightType
{
    [InspectorName("Low (Crouch - Garbage Bag / Ground Box)")]
    Low = 0,

    [InspectorName("Standing (Upright - Dumpster / Stacked Boxes)")]
    Standing = 1,

    [InspectorName("Auto By Collider/Mesh Height")]
    AutoByHeight = 2
}

public class SearchableObject : MonoBehaviour
{
    [Header("Container Pose & Interaction")]
    [Tooltip("Determines whether NPCs crouch (Low) or stand upright (Standing) when interacting with this container.")]
    [SerializeField] private SearchableHeightType heightType = SearchableHeightType.Low;

    [Tooltip("Used when Height Type is AutoByHeight: if container top is at least this height (meters) above its base, NPCs use Standing pose.")]
    [SerializeField, Min(0.1f)] private float standingHeightThreshold = 0.75f;

    [Tooltip("Optional extra interaction range added around oversized containers.")]
    [SerializeField, Min(0f)] private float extraInteractionDistance = 0f;

    [Header("Items")]
    [SerializeField] private List<ItemObject> itemPrefabs;

    public int InstantiatableCount = 3;

    [SerializeField] private List<ItemObject> searchableItems;
    [SerializeField] private bool allowDuplicateWeaponPrefabs;
    [SerializeField] private bool limitOneWeaponPerCategory;

    [Header("Scan State")]
    [SerializeField] private bool autoResetScannedState = true;
    [SerializeField, Min(0f)] private float scanResetDelaySeconds = 45f;

    // Tracks whether this container has been revealed by an explorer scan.
    private bool isScanned = false;
    private float scanResetRemainingSeconds;
    public bool IsScanned => isScanned;

    /// <summary>
    /// Remaining seconds before a scanned container reverts to unscanned (0 when unscanned or auto-reset is disabled).
    /// </summary>
    public float ScanResetRemainingSeconds => isScanned && autoResetScannedState && scanResetDelaySeconds > 0f
        ? scanResetRemainingSeconds
        : 0f;

    /// <summary>
    /// Raised when items change or the scanned state toggles so open UI panels can refresh automatically.
    /// </summary>
    public event System.Action<SearchableObject> OnStateChanged;
    private Collider[] containerColliders;
    private SearchableHeightType resolvedAutoHeightType = SearchableHeightType.Low;

    public SearchableHeightType HeightType => heightType;
    public SearchableHeightType ResolvedHeightType => heightType == SearchableHeightType.AutoByHeight ? resolvedAutoHeightType : heightType;
    public bool UsesStandingPose => ResolvedHeightType == SearchableHeightType.Standing;
    public int InteractionPoseIndex => UsesStandingPose ? 1 : 0;


    private void Awake()
    {
        if (searchableItems == null)
        {
            searchableItems = new List<ItemObject>();
        }

        CacheContainerGeometry();
    }

    private void Start()
    {
        if (itemPrefabs == null || itemPrefabs.Count == 0)
        {
            SceneItemManager.Instance?.RegisterSearchableObject(this);
            return;
        }

        HashSet<ItemObject> generatedWeaponPrefabs = new HashSet<ItemObject>();
        HashSet<EquipmentCategory> generatedWeaponCategories = new HashSet<EquipmentCategory>();

        for (int i = 0; i < InstantiatableCount; i++)
        {
            List<ItemObject> candidates = itemPrefabs
                .Where(prefab => prefab != null
                    && IsGenerationCandidateAllowed(prefab, generatedWeaponPrefabs, generatedWeaponCategories))
                .ToList();

            if (candidates.Count == 0)
            {
                break;
            }

            ItemObject selectedPrefab = candidates[Random.Range(0, candidates.Count)];
            var item = GameObject.Instantiate(selectedPrefab, transform.position, Quaternion.identity, transform);
            AddItem(item);
            item.SetEnabled(false); // Deactivate the item initially

            if (IsWeaponCategory(selectedPrefab.ItemCategory))
            {
                generatedWeaponPrefabs.Add(selectedPrefab);
                generatedWeaponCategories.Add(selectedPrefab.ItemCategory);
            }
        }

        SceneItemManager.Instance?.RegisterSearchableObject(this);
    }

    private void Update()
    {
        TickScanReset(Time.deltaTime);
    }

    private void OnDestroy()
    {
        SceneItemManager.Instance?.UnregisterSearchableObject(this);
    }

    public ItemObject GetItemRandomly()
    {
        if (searchableItems == null || searchableItems.Count == 0)
        {
            Debug.LogWarning("No items available in the searchable object.");
            return null;
        }
        int randomIndex = Random.Range(0, searchableItems.Count);
        ItemObject selectedItem = searchableItems[randomIndex];
        if (selectedItem != null)
        {
            RemoveItem(selectedItem);
            return selectedItem;
        }
        else
        {
            Debug.LogWarning("Selected item is null.");
            return null;
        }
    }

    public void AddItem(ItemObject item)
    {
        if (searchableItems == null)
        {
            searchableItems = new List<ItemObject>();
        }

        if (item != null && !searchableItems.Contains(item))
        {
            // Set the item as a child of this SearchableObject
            item.SetEnabled(false);
            item.transform.SetParent(transform);
            item.transform.localPosition = Vector3.zero;
            item.transform.localRotation = Quaternion.identity;

            searchableItems.Add(item);
            OnStateChanged?.Invoke(this);
        }
    }

    public void RemoveItem(ItemObject item)
    {
        if (searchableItems != null && item != null && searchableItems.Remove(item))
        {
            OnStateChanged?.Invoke(this);
        }
    }

    /// <summary>
    /// Removes an item from this SearchableObject (cancelling its fuse if planted) and destroys it from the scene.
    /// </summary>
    /// <param name="item">The contained item to remove and destroy.</param>
    public void DeleteItem(ItemObject item)
    {
        if (item == null)
        {
            return;
        }

        if (item is BombItemObject bombItem && bombItem.IsPlanted)
        {
            bombItem.CancelFuse();
        }

        RemoveItem(item);
        item.DestroyItem();
    }

    /// <summary>
    /// Returns a read-only view of the stored items without removing them from the container.
    /// </summary>
    public IReadOnlyList<ItemObject> RefernceItems()
    {
        return searchableItems;
    }

    public bool HasWeaponItems()
    {
        if (searchableItems == null)
        {
            return false;
        }

        return searchableItems.Any(IsAvailableWeaponItem);
    }

    public bool HasNormalItems()
    {
        if (searchableItems == null)
        {
            return false;
        }

        return searchableItems.Any(item => item != null && item.ItemCategory == EquipmentCategory.Normal);
    }

    public IReadOnlyList<ItemObject> GetAllItems()
    {
        if (searchableItems == null)
        {
            Debug.LogWarning("Searchable items list is null.");
            return new List<ItemObject>();
        }
        var items = searchableItems;
        searchableItems = new List<ItemObject>();
        if (items.Count > 0)
        {
            OnStateChanged?.Invoke(this);
        }
        return items;
    }

    public ItemObject GetItemByType(EquipmentCategory category)
    {
        foreach (var item in searchableItems)
        {
            if (item != null && item.ItemCategory == category)
            {
                RemoveItem(item);
                return item;
            }
        }
        Debug.LogWarning($"No item found of category: {category}");
        return null;
    }

    public List<ItemObject> GetItemsByType(EquipmentCategory category)
    {
        var items = searchableItems.Where(item => item != null && item.ItemCategory == category).ToList();
        foreach (var item in items)
        {
            RemoveItem(item);
        }
        return items;
    }

    public ItemObject GetNormalItem()
    {
        return GetItemByType(EquipmentCategory.Normal);
    }

    public IReadOnlyList<ItemObject> GetAvailableNormalItems()
    {
        if (searchableItems == null)
        {
            return new List<ItemObject>();
        }

        return searchableItems
            .Where(item => item != null && item.ItemCategory == EquipmentCategory.Normal)
            .ToList();
    }

    public ItemObject GetBestWeapon()
    {
        var item = searchableItems
            .Where(IsAvailableWeaponItem)
            .OrderByDescending(item => GetWeaponScore(item.ItemCategory))
            .FirstOrDefault();
        RemoveItem(item);
        return item;
    }

    public IReadOnlyList<ItemObject> GetAvailableWeapons()
    {
        return searchableItems
            .Where(IsAvailableWeaponItem)
            .ToList();
    }

    private static bool IsAvailableWeaponItem(ItemObject item)
    {
        return item != null
            && (item.ItemCategory == EquipmentCategory.Bomb
                || item.ItemCategory == EquipmentCategory.Gun
                || item.ItemCategory == EquipmentCategory.Melee)
            && !(item is BombItemObject bombItem && bombItem.IsPlanted);
    }

    public ItemObject GetBombItem()
    {
        return GetItemByType(EquipmentCategory.Bomb);
    }

    public ItemObject GetMeleeItem()
    {
        return GetItemByType(EquipmentCategory.Melee);
    }

    public ItemObject GetGunItem()
    {
        return GetItemByType(EquipmentCategory.Gun);
    }

    private int GetWeaponScore(EquipmentCategory type)
    {
        switch (type)
        {
            case EquipmentCategory.Bomb:
                return 100;

            case EquipmentCategory.Gun:
                return 80;

            case EquipmentCategory.Melee:
                return 50;

            default:
                return 0;
        }
    }

    private bool IsWeaponCategory(EquipmentCategory category)
    {
        return category == EquipmentCategory.Bomb
            || category == EquipmentCategory.Gun
            || category == EquipmentCategory.Melee;
    }

    private bool IsGenerationCandidateAllowed(ItemObject prefab, HashSet<ItemObject> generatedWeaponPrefabs, HashSet<EquipmentCategory> generatedWeaponCategories)
    {
        if (!IsWeaponCategory(prefab.ItemCategory))
        {
            return true;
        }

        if (allowDuplicateWeaponPrefabs)
        {
            return true;
        }

        if (limitOneWeaponPerCategory)
        {
            return !generatedWeaponCategories.Contains(prefab.ItemCategory);
        }

        return !generatedWeaponPrefabs.Contains(prefab);
    }

    /// <summary>
    /// Marks the container as scanned and starts or refreshes the auto-reset countdown.
    /// </summary>
    public void SetScanned()
    {
        // Always refresh the countdown on rescan, even if already scanned.
        scanResetRemainingSeconds = autoResetScannedState && scanResetDelaySeconds > 0f
            ? scanResetDelaySeconds
            : 0f;

        if (!isScanned)
        {
            isScanned = true;
            OnStateChanged?.Invoke(this);
        }
    }

    /// <summary>
    /// Resets the container back to the unscanned state and notifies subscribed UI panels.
    /// </summary>
    public void ResetScanned()
    {
        scanResetRemainingSeconds = 0f;

        if (isScanned)
        {
            isScanned = false;
            OnStateChanged?.Invoke(this);
        }
    }

    /// <summary>
    /// Advances the auto-reset timer; pauses while the player is inspecting this container's UI panel.
    /// </summary>
    public void TickScanReset(float deltaTime)
    {
        if (!isScanned || !autoResetScannedState || scanResetDelaySeconds <= 0f || deltaTime <= 0f)
        {
            return;
        }

        // Pause expiration so items do not snap back to "???" while the player is reading them.
        if (IsContentsPanelCurrentlyOpen())
        {
            return;
        }

        scanResetRemainingSeconds -= deltaTime;
        if (scanResetRemainingSeconds <= 0f)
        {
            ResetScanned();
        }
    }

    /// <summary>
    /// Returns true if the scene singleton contents panel is actively showing this container.
    /// </summary>
    private bool IsContentsPanelCurrentlyOpen()
    {
        ContainerContentsPanel panel = ContainerContentsPanel.Instance;
        return panel != null && panel.IsShowing(this);
    }

    public Vector3 GetClosestInteractionPoint(Vector3 fromPosition)
    {
        if (containerColliders != null && containerColliders.Length > 0)
        {
            Vector3 bestPoint = transform.position;
            float bestSqrDistance = float.MaxValue;
            bool found = false;

            for (int i = 0; i < containerColliders.Length; i++)
            {
                Collider col = containerColliders[i];
                if (col == null || !col.enabled || col.isTrigger)
                {
                    continue;
                }

                Vector3 candidate = col.ClosestPoint(fromPosition);
                Vector3 horizontal = candidate - fromPosition;
                horizontal.y = 0f;
                float sqrDist = horizontal.sqrMagnitude;
                if (sqrDist < bestSqrDistance)
                {
                    bestSqrDistance = sqrDist;
                    bestPoint = candidate;
                    found = true;
                }
            }

            if (found)
            {
                bestPoint.y = transform.position.y;
                return bestPoint;
            }
        }

        return transform.position;
    }

    public bool TryGetInteractionNavMeshPosition(Vector3 fromPosition, int areaMask, float sampleDistance, out Vector3 navPosition)
    {
        Vector3 targetPoint = GetClosestInteractionPoint(fromPosition);
        float effectiveSampleDistance = Mathf.Max(sampleDistance, 2.5f);

        if (NavMesh.SamplePosition(targetPoint, out NavMeshHit navHit, effectiveSampleDistance, areaMask))
        {
            navPosition = navHit.position;
            return true;
        }

        if (NavMesh.SamplePosition(transform.position, out navHit, effectiveSampleDistance, areaMask))
        {
            navPosition = navHit.position;
            return true;
        }

        navPosition = transform.position;
        return false;
    }

    public bool IsWithinInteractionRange(Vector3 npcPosition, float baseInteractDistance)
    {
        float allowedDistance = Mathf.Max(0.1f, baseInteractDistance + extraInteractionDistance);

        Vector3 centerOffset = transform.position - npcPosition;
        centerOffset.y = 0f;
        float centerDistance = centerOffset.magnitude;

        Vector3 surfacePoint = GetClosestInteractionPoint(npcPosition);
        Vector3 surfaceOffset = surfacePoint - npcPosition;
        surfaceOffset.y = 0f;
        float surfaceAdjustedDistance = surfaceOffset.magnitude + 0.25f;

        float effectiveDistance = Mathf.Min(centerDistance, surfaceAdjustedDistance);
        return effectiveDistance <= allowedDistance;
    }

    private void CacheContainerGeometry()
    {
        containerColliders = GetComponentsInChildren<Collider>(false)
            .Where(col => col != null && !col.isTrigger && col.GetComponentInParent<ItemObject>() == null)
            .ToArray();

        Bounds combinedBounds = default;
        bool hasBounds = false;

        for (int i = 0; i < containerColliders.Length; i++)
        {
            Collider col = containerColliders[i];
            if (!col.enabled)
            {
                continue;
            }

            if (!hasBounds)
            {
                combinedBounds = col.bounds;
                hasBounds = true;
            }
            else
            {
                combinedBounds.Encapsulate(col.bounds);
            }
        }

        if (!hasBounds)
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(false)
                .Where(rend => rend != null && rend.enabled && rend.GetComponentInParent<ItemObject>() == null)
                .ToArray();

            for (int i = 0; i < renderers.Length; i++)
            {
                if (!hasBounds)
                {
                    combinedBounds = renderers[i].bounds;
                    hasBounds = true;
                }
                else
                {
                    combinedBounds.Encapsulate(renderers[i].bounds);
                }
            }
        }

        if (hasBounds)
        {
            float baseHeight = Mathf.Min(transform.position.y, combinedBounds.min.y);
            float containerHeight = combinedBounds.max.y - baseHeight;
            resolvedAutoHeightType = containerHeight >= standingHeightThreshold
                ? SearchableHeightType.Standing
                : SearchableHeightType.Low;
        }
        else
        {
            resolvedAutoHeightType = SearchableHeightType.Low;
        }
    }
}