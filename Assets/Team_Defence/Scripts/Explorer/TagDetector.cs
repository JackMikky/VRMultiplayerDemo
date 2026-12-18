using UnityEngine;
using UnityEngine.UI;

public class TagDetector : MonoBehaviour
{
    //================================
    // Inspector Refernces
    //================================

    // 探査機ランプのRenderer
    [SerializeField]
    private Renderer sphereRenderer;

    //警告音再生用
    [SerializeField]
    private AudioSource audioSource;

    //危険物検知時のSE
    [SerializeField]
    private AudioClip weaponClip;

    //探査機のバッテリー表示
    [SerializeField]
    private Image[] Butterys;

    //SearchableObjectの内容を表示するパネル
    [SerializeField]
    private SearchableObjectPanelController panelController;

    //=================================
    // RunTime Variables
    //=================================

    //ランプ制御用マテリアル
    private Material sphereMaterial;

    //スキャンした回数(バッテリー消費可視化用)
    private int scanCounter = 0;


    /// <summary>
    /// 探査機の初期化
    /// </summary>
    private void Start()
    {
        sphereMaterial = sphereRenderer.material;

        SetNormalState();
    }

    /// <summary>
    /// 危険物を検知する
    /// </summary>
    /// <param name="other"></param>
    private void OnTriggerEnter(Collider other)
    {
        //SearchableItemタグ以外は無視
        if (!other.CompareTag("SearchableItem"))
        {
            return;
        }

        // 探索対象からSearchbleObjectを取得
        SearchableObject searchable =
            other.GetComponent<SearchableObject>();

        //searchbleObjectが無ければ何もしない
        if (searchable == null)
            return;

        //===========================
        //スキャン完了処理
        //===========================
        //スキャン済み状態へ変更
        searchable.SetScanned();

        //パネル表示を更新
        panelController.ShowItems(searchable);

        //===========================
        //アイテム情報取得
        //===========================

        //検出されたWeaponタグアイテム一覧を取得
        var weapons = searchable.GetAvailableWeapons();

        //格納されているアイテムの一覧を取得
        var items = searchable.RefernceItems();

        Debug.Log($"===== {other.name} のアイテム一覧 =====");


        foreach (ItemObject item in items)
        {
            if (item == null)
                continue;

            Debug.Log(
                $"Item : {item.Equipment.name}, " +
                $"Category : {item.ItemCategory}");
        }

        //====================================
        //危険物ログ表示
        //====================================

        foreach (ItemObject weapon in weapons)
        {
            Debug.Log(
                $"Weapon : {weapon.Equipment.name}, " +
                $"Category : {weapon.ItemCategory}");
        }

        //===================================
        //バッテリー消費処理
        //===================================

        //バッテリーを一つ減らす
        if (scanCounter < Butterys.Length)
        {
            Butterys[scanCounter].color = Color.black;
            scanCounter++;
        }

        //====================================
        //警告演出
        //===================================
        if (searchable.HasWeaponItems())
        {
            SetWeaponState();

            if (weaponClip != null)
            {
                audioSource.PlayOneShot(weaponClip);
            }
        }
        else
        {
            SetNormalState();
        }
    }

    /// <summary>
    /// SearchableObjectがスキャン範囲外へ出たときに呼ばれる
    /// </summary>
    /// <param name="other"></param>
    private void OnTriggerExit(Collider other)
    {
        //SearchableItemタグ以外は無視
        if (!other.CompareTag("SearchableItem"))
        {
            return;
        }

        //探索対象からsearchableObject取得
        SearchableObject searchable =
            other.GetComponent<SearchableObject>();

        //SearchableObjectがなければ無視
        if (searchable == null)
            return;

        panelController.ClearItems();

        SetNormalState();
    }

    public void UpdateDetectorState(SearchableObject searchable)
    {
        if (searchable.HasWeaponItems())
        {
            SetWeaponState();
        }
        else
        {
            SetNormalState();
        }
    }

    /// <summary>
    /// 探知対象が存在しない場合通常状態へ戻す
    /// ランプの色をグレーにし、発光を無効化
    /// </summary>
    private void SetNormalState()
    {
        sphereMaterial.SetColor("_BaseColor", Color.gray);

        sphereMaterial.SetColor(
            "_EmissionColor",
            Color.black);

        sphereMaterial.DisableKeyword("_EMISSION");
    }

    /// <summary>
    /// 危険物を検知した状態へ変更
    /// ランプを赤色にし、発光を有効化
    /// </summary>
    private void SetWeaponState()
    {
        sphereMaterial.SetColor("_BaseColor", Color.red);

        sphereMaterial.EnableKeyword("_EMISSION");

        sphereMaterial.SetColor(
            "_EmissionColor",
            Color.red * 5f);
    }
}