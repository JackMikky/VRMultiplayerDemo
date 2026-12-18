using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ItemRowPanel1行分の表示管理クラス
/// </summary>
public class ItemRowPanelController : MonoBehaviour
{
    //===========================
    // Inspector References
    //===========================

    //アイテム名表示用テキスト
    [SerializeField]
    private TMP_Text itemNameText;

    //アイテム回収ボタン
    [SerializeField]
    private Button collectButton;


    //===============================
    // Runtime Variables
    //===============================

    //各クラスのインスタンス化

    //この行に対応するアイテム
    private ItemObject itemObject;

    //このアイテムを管理しているSearchableObject
    private SearchableObject searchableObject;

    //UI更新用の親パネル
    private SearchableObjectPanelController searchableObjectPanelController;

    //========================
    // Item Display Setup
    //========================

    /// <summary>
    /// スキャン済みアイテムの表示設定
    /// </summary>
    /// <param name="item"></param>
    /// <param name="searchable"></param>
    /// <param name="panel"></param>
    public void Setup(
        ItemObject item,
        SearchableObject searchable,
        SearchableObjectPanelController panel)
    {
        itemObject = item;
        searchableObject = searchable;
        searchableObjectPanelController = panel;

        //アイテム名表示
        itemNameText.text = item.Equipment.name;

        //回収ボタン表示
        collectButton.gameObject.SetActive(true);

        //イベント多重登録防止
        collectButton.onClick.RemoveAllListeners();

        //回収処理登録
        collectButton.onClick.AddListener(OnCollectClicked);
    }

    /// <summary>
    /// 未スキャン時の表示設定
    /// </summary>
    public void SetUnknown()
    {
        itemNameText.text = "???";

        collectButton.gameObject.SetActive(false);
    }

    //===============================
    // Button Events
    //===============================

    /// <summary>
    /// 回収ボタン押下時の処理
    /// SearchableObjectから削除、シーン上から削除、UI表示更新
    /// </summary>
    private void OnCollectClicked()
    {
        //アイテム削除
        searchableObject.DeleteItem(itemObject);

        //探査機状態更新
        searchableObjectPanelController.UpdateDetectorState(searchableObject);

        //表示内容更新
        searchableObjectPanelController.Refresh();
    }
}
