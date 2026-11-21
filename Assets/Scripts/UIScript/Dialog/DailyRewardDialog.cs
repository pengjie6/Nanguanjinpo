using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Events;

public class DailyRewardDialog : BaseDialog
{
    public DailyClaimBtn claimBtn;
    public DailyGrid dailyGrid;

    [HideInInspector] public UnityEvent<bool> onClickDailyItem = new();
    [HideInInspector] public UnityEvent<bool> onClickClaim = new();
    [HideInInspector] public UnityEvent<bool> onClickAds = new();
    private void OnEnable()
    {

        onClickDailyItem.AddListener(ClickDailyItem);
        onClickClaim.AddListener(ClickClaimReward);
        onClickAds.AddListener(OnClickAdsReward);
        claimBtn.SetButtonEvent(onClickClaim, onClickAds);
    }
    private void OnDisable()
    {
        onClickDailyItem.RemoveListener(ClickDailyItem);
        onClickClaim.RemoveListener(ClickClaimReward);
        onClickAds.RemoveListener(OnClickAdsReward);
    }
    public override void OnStartShowDialog()
    {
        base.OnStartShowDialog();
    }

    public void ClickDailyItem(bool isEnable)
    {
        Debug.Log("ClickDailyItem");
        if (claimBtn == null) return;

        claimBtn.enabled = true;
        bool showAds = !isEnable && ZenSDK.instance.IsVideoRewardReady();

        // 关键修复：原来只切了 claim / ads 两个子按钮，从来没有把 claimBtn 根节点打开。
        // 一旦上一次领取把根节点 SetActive(false)，之后点任何格子，广告按钮虽然被设为
        // active 也显示不出来 —— 玩家看到的就是"点了没反应、奖励拿不到"。
        claimBtn.gameObject.SetActive(isEnable || showAds);
        if (claimBtn.claim != null) claimBtn.claim.gameObject.SetActive(isEnable);
        if (claimBtn.ads != null) claimBtn.ads.gameObject.SetActive(showAds);

        Debug.Log($"[每日奖励] 按钮状态：领取={isEnable} 广告={showAds}");
    }

    /// <summary>把领取/广告按钮整体收起来（点击已领取的格子时用）。</summary>
    public void HideClaimButton()
    {
        if (claimBtn != null) claimBtn.gameObject.SetActive(false);
    }

    private DailyItem GetClaimTarget()
    {
        if (dailyGrid == null) return null;
        return dailyGrid.GetClaimTarget();
    }

    public void ClickClaimReward(bool isClaim)
    {
        if (!isClaim) return;

        // 一天只能签一次：存档里今天已有签到日期就直接拒绝
        if (DataAPIController.instance.HasClaimedDailyToday())
        {
            Debug.LogWarning("[每日礼物] 今天已经签到过了，忽略本次领取");
            HideClaimButton();
            return;
        }

        Debug.Log("claim reward successful");
        HideClaimButton();

        var target = GetClaimTarget();
        if (target == null)
        {
            Debug.LogWarning("[每日礼物] 没有任何可领取的格子，本次不发奖（今天的那一格已领或还没解锁）");
            if (dailyGrid != null) dailyGrid.RefreshDailyState();
            return;
        }
        Debug.Log($"[每日礼物] 开始发放第 {target.day} 天奖励：{target.itemName} x{target.intAmount}");
        // 兜底：领取链路里任何 UI 异常都不能抛回 Button.onClick（会走原生 Invoke 报错）
        try
        {
            target.ItemClaim(true);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[每日礼物] 发放异常（已拦截）：" + e);
        }
    }
    public void OnClickAdsReward(bool isAds)
    {
        if (!isAds || !ZenSDK.instance.IsVideoRewardReady()) return;

        // 一天只能签一次：今天签过就不允许再用广告"补领"
        if (DataAPIController.instance.HasClaimedDailyToday())
        {
            Debug.LogWarning("[每日礼物] 今天已经签到过了，忽略本次广告领取");
            HideClaimButton();
            return;
        }

        // 在播广告之前就把目标格子固定下来。
        // 旧代码在回调里再取 dailyGrid.currentDaily：一是可能为 null（点了锁住的格子必然如此），
        // 二是广告播放期间 currentDaily 可能被改动，导致"看完广告发的是别的奖励/什么都不发"。
        // 另外 GetClaimTarget 现在只返回今天解锁出来的那一格，锁定/已领取的格子不会被选中。
        var target = GetClaimTarget();
        if (target == null)
        {
            Debug.LogWarning("[每日奖励] 没有可领取的格子，广告看完也无奖励可发");
            HideClaimButton();
            return;
        }
        if (target.currentType == IEDailyType.Claimed)
        {
            Debug.LogWarning($"[每日奖励] 第 {target.day} 天已领取，忽略本次广告");
            HideClaimButton();
            return;
        }

        Debug.Log($"Ads reward showing：目标第 {target.day} 天 {target.itemName} x{target.intAmount}");
        ZenSDK.instance.ShowVideoReward((isWatched) =>
        {
            if (!isWatched)
            {
                Debug.Log("Cant take item form video reward");
                return;
            }
            target.ItemClaim(true);
        });
    }
    public void QuitButton()
    {
        DialogManager.Instance.HideDialog(dialogIndex, () =>
        {

            Debug.Log("quit button callback");
        });
    }
}
