using UnityEngine;

public class LastDailyItem : DailyItem
{

    // Start is called before the first frame update
    private void OnEnable()
    {
        var parent = FindObjectOfType<DailyRewardDialog>();
        if (parent != null)
        {
            onClickDailyItem = parent.onClickDailyItem;
            onItemClaim = parent.onClickClaim;
        }
    }
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
    public void DebugButton()
    {
        Debug.Log("On Click Daily Item");
    }
    public override void SwitchType(IEDailyType type)
    {
        currentType = type;
        daily_btn.enabled = true;
        switch (type)
        {
            case IEDailyType.Available:
                backgrounds[0].SetActive(true);
                backgrounds[1].SetActive(false);
                backgrounds[2].SetActive(false);
                daily_btn.enabled = true;
                // 大礼包格子也要能在新一轮解锁时恢复奖励内容显示
                if (Amount_lb != null) Amount_lb.gameObject.SetActive(true);
                if (itemImg != null) itemImg.gameObject.SetActive(true);
                break;
            case IEDailyType.Unavailable:
                // 原来只开 backgrounds[1]，从 Available 收回时会和 backgrounds[0] 叠在一起
                backgrounds[0].SetActive(false);
                backgrounds[2].SetActive(false);
                backgrounds[1].SetActive(true);
                if (Amount_lb != null) Amount_lb.gameObject.SetActive(true);
                if (itemImg != null) itemImg.gameObject.SetActive(true);
                //daily_btn.gameObject.SetActive(false);
                break;
            case IEDailyType.Claimed:
                backgrounds[1].SetActive(false);
                backgrounds[0].SetActive(false);
                backgrounds[2].SetActive(true);
                daily_btn.enabled = false;
                Amount_lb.gameObject.SetActive(false);
                break;
            default:
                break;
        }
    }
    public override void OnClickDailyItem()
    {
        // 旧实现单独判 Available/其它，其它状态会走"看广告提前领"分支 —— 大礼包那一格
        // 就绕过了"一天一签"的限制。统一走基类的完整判定：
        // 已领取/未解锁都不弹按钮，只有今天解锁出来的那一格才能领。
        base.OnClickDailyItem();
    }
}
