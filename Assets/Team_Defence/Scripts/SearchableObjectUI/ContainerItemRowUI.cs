using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Single item row inside ContainerContentsPanel.
/// Shows ??? when the container is unscanned and name/icon once scanned;
/// collectButton remains active in both states so any item can be removed.
/// </summary>
public class ContainerItemRowUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TMP_Text itemNameText;
    [SerializeField] private Image itemIconImage;
    [SerializeField] private Button collectButton;

    [Header("Unknown State")]
    [SerializeField] private Sprite unknownIcon;

    private ItemObject itemObject;
    private SearchableObject searchableObject;

    /// <summary>
    /// Populates the row for an item in <paramref name="searchable"/>.
    /// Shows ??? and <see cref="unknownIcon"/> while unscanned, or name/icon once scanned,
    /// while keeping <see cref="collectButton"/> active in both states so players can always remove items.
    /// </summary>
    public void Setup(ItemObject item, SearchableObject searchable, bool isScanned = true)
    {
        itemObject = item;
        searchableObject = searchable;

        if (itemNameText != null)
        {
            if (!isScanned)
            {
                itemNameText.text = "???";
            }
            else if (item != null && item.Equipment != null)
            {
                itemNameText.text = item.Equipment.DisplayName;
            }
            else
            {
                itemNameText.text = item != null ? item.name : string.Empty;
            }
        }

        if (itemIconImage != null)
        {
            Sprite icon = isScanned
                ? (item != null && item.Equipment != null ? item.Equipment.Icon : null)
                : unknownIcon;
            itemIconImage.sprite = icon;
            itemIconImage.enabled = icon != null;
        }

        if (collectButton != null)
        {
            bool canCollect = item != null && searchable != null;
            collectButton.gameObject.SetActive(canCollect);
            collectButton.onClick.RemoveAllListeners();
            if (canCollect)
            {
                collectButton.onClick.AddListener(OnCollectClicked);
            }
        }
    }

    public void SetUnknown(ItemObject item = null, SearchableObject searchable = null)
    {
        Setup(item, searchable, isScanned: false);
    }

    /// <summary>
    /// Removes the item from its container and destroys it; <see cref="ContainerContentsPanel"/> refreshes via OnStateChanged.
    /// </summary>
    private void OnCollectClicked()
    {
        if (searchableObject == null || itemObject == null)
        {
            return;
        }

        searchableObject.DeleteItem(itemObject);
    }
}
