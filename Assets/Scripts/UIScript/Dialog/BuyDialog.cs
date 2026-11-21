using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 通用确认弹窗（购买 / 看广告领取）。
///
/// 显示规则（本次修正的核心）：
///   explain_lb  标题，例如「观看视频领取奖励」
///   amount_lb   主数值，必须是「当前这次操作真实会给到的东西」，例如 x250 / 水果皮肤名
///   total_lb    副文本，原来是写死的 (+10%)，游戏里根本没有任何加成，
///               广告分支直接隐藏；金币购买分支改装真实价格
///
/// 旧版本 Setup 完全不写这三行文字，玩家看到的是 prefab 里写死的「+1000 (+10%)」，
/// 而商店卡片上写的是 x250 —— 点击前后对不上，就是"显示问题不统一"的来源。
/// </summary>
public class BuyDialog : BaseDialog
{
    [SerializeField] private int cost;
    [SerializeField] private Text total_lb;     // prefab 里原文本是 (+10%)
    [SerializeField] private Text amount_lb;    // prefab 里原文本是 +1000
    [SerializeField] private Text cost_lb;      // 序列化时与 amount_lb 指向同一个 Text，保留字段但不再写入，避免互相覆盖
    [SerializeField] Button buyButton;
    [SerializeField] Button AdsButton;

    [SerializeField] private Text explain_lb;
    private Action onConfirm;
    private Action onCancel;

    private string amountText;
    private string priceText;
    private bool isAdsWatch;

    private void OnEnable()
    {
        // 弹窗是常驻实例、每次 Show 都会触发 OnEnable，先清再挂，避免重复注册导致一次点击播两次广告
        buyButton.onClick.RemoveListener(ConfirmBuy);
        AdsButton.onClick.RemoveListener(ConfirmWatch);
        buyButton.onClick.AddListener(ConfirmBuy);
        AdsButton.onClick.AddListener(ConfirmWatch);
    }
    private void OnDisable()
    {
        buyButton.onClick.RemoveListener(ConfirmBuy);
        AdsButton.onClick.RemoveListener(ConfirmWatch);
    }

    public override void Setup(DialogParam dialogParam)
    {
        base.Setup(dialogParam);

        // 每次打开都先复位，弹窗是复用实例，不清会把上一次的奖励数值留在这里
        onConfirm = null;
        onCancel = null;
        amountText = null;
        priceText = null;

        if (dialogParam != null)
        {
            BuyConfirmDialogParam param = (BuyConfirmDialogParam)dialogParam;
            onConfirm = param.onConfirmAction;
            onCancel = param.onCancleAction;
            cost = param.cost;
            amountText = param.amount_lb;
            priceText = param.cost_lb;
            explain_lb.text = param.plaintext;
        }

        isAdsWatch = cost <= 0;
        RefreshLabels();
    }

    /// <summary>
    /// 把弹窗上的数值刷成这次操作的真实数据，放在 Setup 里做（比 OnStartShowDialog 早），
    /// 避免动画播放前先闪一帧写死的 +1000。
    /// </summary>
    private void RefreshLabels()
    {
        bool showPrice = !isAdsWatch && !string.IsNullOrEmpty(priceText);

        // 主数值：广告领取显示卡面上的数量（x250），购买显示礼包数量（x16000）
        bool hasAmount = !string.IsNullOrEmpty(amountText);
        if (amount_lb != null)
        {
            amount_lb.text = hasAmount ? amountText : string.Empty;
            amount_lb.gameObject.SetActive(hasAmount);

            // prefab 里 Amount_lb 只占左边一半，右边一半留给 (+10%)。
            // 没有价格行时把它拉满整行，否则单独一个 +250 会明显偏左。
            RectTransform rt = amount_lb.rectTransform;
            rt.anchorMin = new Vector2(0.27885187f, 0.446f);
            rt.anchorMax = new Vector2(showPrice ? 0.53355545f : 0.83f, 0.50989574f);
            rt.anchoredPosition = new Vector2(0.5f, -1.344101f);
        }

        // 副文本：广告分支没有任何加成，隐藏；金币购买分支显示真实价格
        if (total_lb != null)
        {
            total_lb.text = showPrice ? priceText + " 金币" : string.Empty;
            total_lb.gameObject.SetActive(showPrice);
        }
    }

    public override void OnStartShowDialog()
    {
        base.OnStartShowDialog();
        if (cost > 0)
        {
            buyButton.gameObject.SetActive(true);
            AdsButton.gameObject.SetActive(false);
        }
        else
        {
            AdsButton.gameObject.SetActive(true);
            buyButton.gameObject.SetActive(false);
        }
    }

    public void HideConfirmDialog()
    {
        DialogManager.Instance.HideDialog(dialogIndex);
    }

    public void ConfirmWatch()
    {
        ZenSDK.instance.ShowVideoReward((isWatched) =>
        {
            if (isWatched) ConfirmBuy();
            else
            {
                Debug.Log("NO ADS TO WATCH");
                HideConfirmDialog();
            }
        });
    }

    public void ConfirmBuy()
    {
        SoundManager.Instance.PlaySFX(SoundManager.SFX.UIClickSFX);
        onConfirm?.Invoke();
        HideConfirmDialog();
    }

    public void CancleBuy()
    {
        SoundManager.Instance.PlaySFX(SoundManager.SFX.UIClickSFX);
        onCancel?.Invoke();
        HideConfirmDialog();
    }
}
