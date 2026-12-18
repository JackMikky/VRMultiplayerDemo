using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SearchableObjectの内容をUIへ表示する
/// </summary>
public class SearchableObjectPanelController : MonoBehaviour
{
    //================================
    // Inspector Refernces
    //================================

    //追加されるItemRowPanelの生成先
    [SerializeField]
    private Transform content;

    //アイテムの名前と回収ボタンを持つUIパネルプレハブ
    [SerializeField]
    private GameObject itemRowPrefab;

    //探査機状態更新用
    private TagDetector tagDetector;

    //================================
    // Runtime Variables
    //================================

    //生成されている行UI
    private readonly List<GameObject> spawnedRows = new List<GameObject>();

    //現在表示対象となっているSearchableObject
    private SearchableObject currentSearchableObject;

    /// <summary>
    /// 開始時にパネルを非表示にする
    /// </summary>
    private void Start()
    {
        gameObject.SetActive(false);
    }

    private void Awake()
    {
        tagDetector = FindFirstObjectByType<TagDetector>();
    }

    //=====================
    //Panel Visibility
    //=====================

    /// <summary>
    /// パネルを可視化し、指定したSearchableObjectの内容を表示する
    /// </summary>
    public void Show(SearchableObject searchableObject)
    {
        currentSearchableObject = searchableObject;

        gameObject.SetActive(true);

        ShowItems(searchableObject);
    }

    /// <summary>
    /// パネルを非表示にする
    /// </summary>
    public void Hide()
    {
        currentSearchableObject = null;

        ClearItems();

        gameObject.SetActive(false);
    }

    //========================================
    // Item Row Management
    //========================================

    /// <summary>
    /// SearchableObject内のアイテムをItemRowPanelとして生成・表示する
    /// </summary>
    /// <param name="searchableObject"></param>
    public void ShowItems(SearchableObject searchableObject)
    {
        //表示中の行を一度削除
        ClearItems();

        var items = searchableObject.RefernceItems();

        foreach (ItemObject item in items)
        {
            //ItemRowPanel生成
            GameObject row = Instantiate(itemRowPrefab, content);

            spawnedRows.Add(row);

            ItemRowPanelController rowController =
                row.GetComponent<ItemRowPanelController>();

            //スキャン済みならアイテム名表示
            if (searchableObject.IsScanned)
            {
                rowController.Setup(
                    item,
                    searchableObject,
                    this);
            }
            //未スキャンなら???表示
            else
            {
                rowController.SetUnknown();
            }
        }
    }

    public void UpdateDetectorState(SearchableObject searchableObject)
    {
        if (tagDetector == null)
        {
            return;
        }

        tagDetector.UpdateDetectorState(searchableObject);
    }

    /// <summary>
    /// 現在生成されているItemRowPanelを全て削除する
    /// </summary>
    public void ClearItems()
    {
        foreach (GameObject row in spawnedRows)
        {
            Destroy(row);
        }

        spawnedRows.Clear();
    }

    /// <summary>
    /// 表示中のSearchableObjectの内容を再描画する
    /// 回収後のUI更新に使用する
    /// </summary>
    public void Refresh()
    {
        if (currentSearchableObject == null)
        {
            return;
        }

        ShowItems(currentSearchableObject);
    }
}
