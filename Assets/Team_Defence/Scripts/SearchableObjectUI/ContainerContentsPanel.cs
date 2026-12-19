using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Scene-scoped singleton UI panel that displays the contents of a SearchableObject container
/// and refreshes automatically when the container is scanned or its items change.
/// </summary>
public class ContainerContentsPanel : MonoBehaviour
{
    public static ContainerContentsPanel Instance { get; private set; }

    [Header("References")]
    [SerializeField] private Transform content;
    [SerializeField] private GameObject itemRowPrefab;
    [SerializeField] private Button closeButton;
    [SerializeField] private TMP_Text titleText;

    private readonly List<GameObject> spawnedRows = new List<GameObject>();
    private SearchableObject currentSearchableObject;

    public SearchableObject CurrentTarget => currentSearchableObject;

    /// <summary>
    /// Returns the active singleton, or locates an initially inactive instance in the scene on first use.
    /// </summary>
    public static ContainerContentsPanel GetOrFindInstance()
    {
        if (Instance != null)
        {
            return Instance;
        }

        ContainerContentsPanel found = FindFirstObjectByType<ContainerContentsPanel>(FindObjectsInactive.Include);
        if (found != null)
        {
            found.RegisterSingleton();
        }

        return Instance;
    }

    private void Awake()
    {
        RegisterSingleton();
        ClearAllChildrenInContent();
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(Hide);
        }
    }

    private void Start()
    {
        if (currentSearchableObject == null)
        {
            gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(Hide);
        }

        UnsubscribeCurrentTarget();

        if (Instance == this)
        {
            Instance = null;
        }
    }

    public bool IsShowing(SearchableObject target)
    {
        return gameObject.activeSelf && target != null && currentSearchableObject == target;
    }

    /// <summary>
    /// Opens the panel for <paramref name="searchableObject"/> and subscribes to state changes (scans/item edits).
    /// </summary>
    public void Show(SearchableObject searchableObject)
    {
        if (searchableObject == null)
        {
            Hide();
            return;
        }

        if (currentSearchableObject != searchableObject)
        {
            UnsubscribeCurrentTarget();
            currentSearchableObject = searchableObject;
            currentSearchableObject.OnStateChanged += HandleSearchableStateChanged;
        }

        gameObject.SetActive(true);
        ShowItems(searchableObject);
    }

    public void Hide()
    {
        UnsubscribeCurrentTarget();
        ClearItems();
        gameObject.SetActive(false);
    }

    public void ShowItems(SearchableObject searchableObject)
    {
        ClearItems();

        if (searchableObject == null || itemRowPrefab == null || content == null)
        {
            return;
        }

        IReadOnlyList<ItemObject> items = searchableObject.RefernceItems();
        if (items == null)
        {
            return;
        }

        for (int i = 0; i < items.Count; i++)
        {
            ItemObject item = items[i];
            if (item == null)
            {
                continue;
            }

            GameObject row = Instantiate(itemRowPrefab, content);
            row.SetActive(true);
            spawnedRows.Add(row);

            ContainerItemRowUI rowController = row.GetComponent<ContainerItemRowUI>();
            if (rowController == null)
            {
                continue;
            }

            rowController.Setup(item, searchableObject, searchableObject.IsScanned);
        }

        if (content is RectTransform contentRect)
        {
            // Rebuild layout immediately so newly instantiated rows appear with valid heights in VR World Space UI.
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
        }
    }

    public void ClearItems()
    {
        for (int i = 0; i < spawnedRows.Count; i++)
        {
            GameObject row = spawnedRows[i];
            if (row == null)
            {
                continue;
            }

            if (Application.isPlaying)
            {
                Destroy(row);
            }
            else
            {
                DestroyImmediate(row);
            }
        }

        spawnedRows.Clear();
    }

    public void Refresh()
    {
        if (currentSearchableObject == null)
        {
            return;
        }

        ShowItems(currentSearchableObject);
    }

    private void RegisterSingleton()
    {
        if (Instance != null && Instance != this)
        {
            return;
        }

        Instance = this;
    }

    private void ClearAllChildrenInContent()
    {
        if (content == null)
        {
            return;
        }

        // Remove any placeholder rows left inside the prefab during Editor authoring.
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            GameObject child = content.GetChild(i).gameObject;
            if (Application.isPlaying)
            {
                Destroy(child);
            }
            else
            {
                DestroyImmediate(child);
            }
        }

        spawnedRows.Clear();
    }

    private void HandleSearchableStateChanged(SearchableObject changed)
    {
        if (changed == currentSearchableObject && gameObject.activeSelf)
        {
            Refresh();
        }
    }

    private void UnsubscribeCurrentTarget()
    {
        if (currentSearchableObject != null)
        {
            currentSearchableObject.OnStateChanged -= HandleSearchableStateChanged;
            currentSearchableObject = null;
        }
    }
}
