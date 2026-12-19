using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Monitors player distance to a SearchableObject container and controls
/// the search prompt button and contents panel visibility.
/// UI rotation is handled by Billboard components on the button and panel prefabs.
/// </summary>
public class ContainerSearchTrigger : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SearchableObject searchableObject;
    [SerializeField] private GameObject showPanelButtonRoot;

    [SerializeField, FormerlySerializedAs("panelShowPonit")]
    private Transform panelShowPoint;

    [Header("Proximity Settings")]
    [SerializeField, Min(0.1f)] private float displayDistance = 2.0f;
    [SerializeField, Min(0f)] private float buttonDistance = 0.2f;
    [SerializeField] private float buttonHeight = 0.3f;

    private bool isPlayerNearby;

    private void Awake()
    {
        if (searchableObject == null)
        {
            searchableObject = GetComponent<SearchableObject>();
        }
    }

    private void Start()
    {
        if (showPanelButtonRoot != null)
        {
            showPanelButtonRoot.SetActive(false);
        }
    }

    private void Update()
    {
        Camera mainCam = Camera.main;
        if (mainCam == null)
        {
            return;
        }

        Vector3 cameraPos = mainCam.transform.position;
        float distance = Vector3.Distance(transform.position, cameraPos);

        if (distance <= displayDistance)
        {
            UpdateButtonPosition(cameraPos);

            if (!isPlayerNearby)
            {
                if (showPanelButtonRoot != null)
                {
                    showPanelButtonRoot.SetActive(true);
                }

                isPlayerNearby = true;
            }
        }
        else if (isPlayerNearby)
        {
            if (showPanelButtonRoot != null)
            {
                showPanelButtonRoot.SetActive(false);
            }

            // Close the shared contents panel only if this container currently owns it.
            ContainerContentsPanel panel = ContainerContentsPanel.Instance;
            if (panel != null && panel.IsShowing(searchableObject))
            {
                panel.Hide();
            }

            isPlayerNearby = false;
        }
    }

    /// <summary>
    /// Wired to the proximity prompt button's onClick event; opens or closes the shared panel for this container.
    /// </summary>
    public void TogglePanel()
    {
        ContainerContentsPanel panel = ContainerContentsPanel.GetOrFindInstance();
        if (panel == null || searchableObject == null)
        {
            return;
        }

        if (panel.IsShowing(searchableObject))
        {
            panel.Hide();
            return;
        }

        UpdatePanelPosition(panel);
        panel.Show(searchableObject);
    }

    private void UpdatePanelPosition(ContainerContentsPanel panel)
    {
        Vector3 targetPos = panelShowPoint != null
            ? panelShowPoint.position
            : transform.position + Vector3.up * 0.5f;
        panel.transform.position = targetPos;
    }

    /// <summary>
    /// Places the prompt button horizontally between the container and the player camera so it stays reachable.
    /// </summary>
    private void UpdateButtonPosition(Vector3 cameraPosition)
    {
        if (showPanelButtonRoot == null)
        {
            return;
        }

        Vector3 directionToPlayer = cameraPosition - transform.position;
        directionToPlayer.y = 0f;
        if (directionToPlayer.sqrMagnitude > 0.0001f)
        {
            directionToPlayer.Normalize();
        }
        else
        {
            directionToPlayer = Vector3.forward;
        }

        showPanelButtonRoot.transform.position =
            transform.position +
            (directionToPlayer * buttonDistance) +
            (Vector3.up * buttonHeight);
    }
}
