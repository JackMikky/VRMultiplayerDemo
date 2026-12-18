using UnityEngine;

/// <summary>
/// プレイヤー(MainCamera)とSearchableObjectの距離を計測し、
/// アイテム表示パネルの表示切替をする
/// </summary>
public class SearchableObjectBagDetector : MonoBehaviour
{
    //==============================
    //Inspector Referneces
    //=============================

    //Bagに紐づくSearchableObject
    [SerializeField]
    private SearchableObject searchableObject;

    //アイテム一覧を表示するUIパネル
    [SerializeField]
    private SearchableObjectPanelController panelController;

    //アイテムパネルを表示させるためのボタンを持つゲームオブジェクト
    [SerializeField]
    private GameObject showPanelButtonRoot;

    //距離判定対象(MainCamera)
    [SerializeField]
    private Transform playerCamera;

    //パネルを表示させるための位置を持つゲームオブジェクト
    [SerializeField]
    private Transform panelShowPonit;

    //==============================
    //Settings
    //==============================

    //パネルを表示させる距離
    [SerializeField]
    private float displayDistance = 2.0f;

    [SerializeField]
    private float buttonDistance = 0.2f;

    [SerializeField]
    private float buttonHeight = 0.3f;

    //==============================
    //Runtime Variables
    //==============================

    //プレイヤーが表示距離内にいるか
    private bool isPlayerNearby;

    //パネルが表示中か
    private bool isPanelOpen;

    private void Start()
    {
        showPanelButtonRoot.gameObject.SetActive(false);
    }

    /// <summary>
    /// プレイヤーとの距離を監視し、パネルを表示・非表示を切り替える
    /// </summary>
    private void Update()
    {
        float distance =
            Vector3.Distance(
                transform.position,
                playerCamera.position);

        //表示距離圏内に入った
        if (distance <= displayDistance)
        {
            if (!isPlayerNearby)
            {
                //ボタン位置更新
                UpdateButtonTransform();

                //アイテムパネル表示用ボタンを表示
                showPanelButtonRoot.gameObject.SetActive(true);

                //プレイヤー接近をTrueに
                isPlayerNearby = true;
            }
        }
        //表示距離圏外に出た
        if (distance > displayDistance)
        {
            if (isPlayerNearby)
            {
                //アイテムパネル表示用ボタンを非表示
                showPanelButtonRoot.gameObject.SetActive(false);

                panelController.Hide();

                isPlayerNearby = false;

                isPanelOpen = false;
            }
        }
    }

    //=================================
    // Panel Tranceform Control
    //=================================

    /// <summary>
    /// SearchableObjectの横へパネルを配置しプレイヤーの方向に向ける
    /// </summary>
    private void UpdatePanelTransform()
    {
        //Bagの上部へパネルを配置
        panelController.transform.position = panelShowPonit.position;

        Vector3 lookDirection =
            playerCamera.position - panelController.transform.position;

        lookDirection.y = 0f;

        panelController.transform.rotation = Quaternion.LookRotation(-lookDirection);

    }

    private void UpdateButtonTransform()
    {
        // ゴミ袋からプレイヤーへの方向
        Vector3 directionToPlayer =
             playerCamera.position - transform.position;

        // 高さは無視
        directionToPlayer.y = 0f;

        // 正規化
        directionToPlayer.Normalize();

        // プレイヤー側へ配置
        showPanelButtonRoot.transform.position =
            transform.position +
            (directionToPlayer * buttonDistance) +
            (Vector3.up * buttonHeight);

        // プレイヤー方向を向く
        Vector3 lookDirection =
            playerCamera.position -
            showPanelButtonRoot.transform.position;

        lookDirection.y = 0f;

        // ボタン正面をプレイヤーへ向ける
        showPanelButtonRoot.transform.rotation =
            Quaternion.LookRotation(lookDirection);
    }

    public void TogglePanel()
    {
        if (isPanelOpen)
        {
            panelController.Hide();

            isPanelOpen = false;
        }
        else
        {
            UpdatePanelTransform();

            panelController.Show(searchableObject);

            isPanelOpen = true;
        }
    }
}
