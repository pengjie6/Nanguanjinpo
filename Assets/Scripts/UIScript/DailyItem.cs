using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;


public class DailyItem : MonoBehaviour
{
    public List<GameObject> backgrounds = new List<GameObject>();
    public Image itemImg;
    public int intAmount;
    public int day;
    public string itemName;
    public Text day_lb;
    public Text Amount_lb;
    public IEDailyType currentType;
    public Button daily_btn;
    [SerializeField] public UnityEvent<bool> onClickDailyItem = new();
    [SerializeField ] public UnityEvent<bool> onItemClaim = new();

    private void OnEnable()
    {
       
    }
    private void OnDisable()
    {
        // 注意：onClickDailyItem / onItemClaim 指向的是 DailyRewardDialog 自己的 UnityEvent 实例
        // （Start 里是引用赋值，不是新建），在这里 RemoveAllListeners 会把弹窗上的
        // ClickDailyItem / ClickClaimReward 监听一起摘掉 —— 表现就是"点领取没反应、奖励拿不到"。
        // 这两个事件的生命周期归弹窗管理，子项不参与清理。
    }
    private DailyGrid grid;
    private DailyRewardDialog dialog;
    private void Start()
    {
        var parent = FindObjectOfType<DailyRewardDialog>();
        if (parent != null)
        {
            dialog = parent;
            onClickDailyItem = parent.onClickDailyItem;
            onItemClaim = parent.onClickClaim;
        }
        grid = GetComponentInParent<DailyGrid>();
        if (grid == null) grid = FindObjectOfType<DailyGrid>();
    }
    public void Init( IEDailyType type, int amount, int day,string spriteName,string itemName)
    {
        SwitchType(type);
        SetAmountLb(amount);
        SetDayLB(day);
        SetItemImg(spriteName);
        SetItemNameType(itemName);
    }
    public void SetItemImg(string spriteName)
    {
        // 原来整段是注释掉的：格子永远显示预制体里那张金币图，
        // 于是"第 1 天其实是旋转道具"也被画成金币，玩家自然以为金币没加。
        // 现在按配置的 spriteName 真实取图，取不到才保留预制体默认图。
        if (itemImg == null) return;
        if (string.IsNullOrEmpty(spriteName)) return;
        if (SpriteLibControl.Instance == null) return;
        var sprite = SpriteLibControl.Instance.GetSpriteByName(spriteName);
        if (sprite == null)
        {
            Debug.LogWarning($"[每日礼物] 找不到图标 \"{spriteName}\"，保留预制体默认图");
            return;
        }
        itemImg.sprite = sprite;
    }
    public void SetItemNameType(string itemName)
    {
        this.itemName = itemName;
    }
    public void SetDayLB(int day)
    {
        //Debug.Log($"Set day lb {day}");
        this.day = day;
        // day_lb.text += $"Day {day}";
    }
    public void SetAmountLb(int amount)
    {
        //Debug.Log($"Set amount lb {amount}");
        intAmount = amount;
        Amount_lb.text = amount.ToString();
    }
    public virtual void SwitchType(IEDailyType type)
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
                // 领过之后图标和数量会被隐藏，新一轮解锁时要恢复，否则格子是空的
                if (Amount_lb != null) Amount_lb.gameObject.SetActive(true);
                if (itemImg != null) itemImg.gameObject.SetActive(true);
                break;
            case IEDailyType.Unavailable:
                backgrounds[0].SetActive(false);
                backgrounds[2].SetActive(false);
                backgrounds[1].SetActive(true);
                //daily_btn.gameObject.SetActive(false);
                // 锁定的格子仍然要显示奖励内容，玩家才知道后面能拿什么
                if (Amount_lb != null) Amount_lb.gameObject.SetActive(true);
                if (itemImg != null) itemImg.gameObject.SetActive(true);
                break;
            case IEDailyType.Claimed:
                backgrounds[1].SetActive(false) ;
                backgrounds[0].SetActive(false);
                backgrounds[2].SetActive(true);
                daily_btn.enabled = false;
                Amount_lb.gameObject.SetActive(false);
                itemImg.gameObject.SetActive(false);
                break;
            default:
                break;
        }
    }
    /// <summary>
    /// 按配置里的 itemName 发放奖励。
    ///
    /// 修复要点：
    /// 1. 配置表里有 jackpot（第 7 天大礼包），旧代码没有对应分支，switch 直接落到 default 静默跳过
    ///    —— 玩家点领取后界面变成"已领取"，但实际什么都没到账，这就是审核反馈的"奖励实际未获得"。
    /// 2. 旧配置里第 7 天的 itemName 还被写成了美术名（11_Chinesefood），同样匹配不到任何分支。
    ///    现在 default 不再静默丢弃，而是按金币保底发放，保证"点了就一定有奖励"。
    /// 3. 发放完主动刷新金币显示，否则主界面金币数字不动，玩家会以为没发。
    /// </summary>
    public void SwitchItemType(string name)
    {
        int amount = intAmount > 0 ? intAmount : 1;   // 配置写 0 时至少给 1，避免"零奖励"
        string key = string.IsNullOrEmpty(name) ? string.Empty : name.Trim().ToLowerInvariant();

        switch (key)
        {
            case "gold":
            case "coin":
            case "jackpot":                            // 第 7 天大礼包：按金币发放
                DataAPIController.instance.AddGold(amount);
                Debug.Log($"[每日奖励] 第 {day} 天发放金币 {amount}（配置项 {name}）");
                break;
            case "shake":
                DataAPIController.instance.AddItemTotal(ItemType.ROTATE.ToString(), amount);
                Debug.Log($"[每日奖励] 第 {day} 天发放旋转 {amount}（配置项 {name}）");
                break;
            case "change":
                DataAPIController.instance.AddItemTotal(ItemType.CHANGE.ToString(), amount);
                Debug.Log($"[每日奖励] 第 {day} 天发放交换 {amount}（配置项 {name}）");
                break;
            case "burst":
                DataAPIController.instance.AddItemTotal(ItemType.HAMMER.ToString(), amount);
                Debug.Log($"[每日奖励] 第 {day} 天发放锤子 {amount}（配置项 {name}）");
                break;
            default:
                // 配置写了无法识别的名字（历史遗留的美术名等）：保底按金币发放，绝不静默丢弃
                DataAPIController.instance.AddGold(amount);
                Debug.LogWarning($"[每日奖励] 第 {day} 天配置项 \"{name}\" 无法识别，已按金币 {amount} 保底发放");
                break;
        }

        // 金币/道具变化后刷新界面上的数量（主界面与局内都监听 onGoldChanged）
        if (IngameController.instance != null)
        {
            IngameController.instance.GoldChanged();
        }
        else
        {
            // 兜底：万一局内控制器不在（纯主界面场景），直接改主界面那个金币文本，
            // 避免"奖励发了但数字没动"
            var labelDialog = FindObjectOfType<LableChooseDialog>();
            if (labelDialog != null && labelDialog.gold_lb != null)
            {
                labelDialog.gold_lb.text = DataAPIController.instance.GetGold().ToString();
            }
        }
        Debug.Log($"[每日礼物] 发放完成，当前金币 {DataAPIController.instance.GetGold()}");
    }
    public void ItemClaim(bool isClaim)
    {
        if (!isClaim) return;

        // 入口异常隔离：ItemClaim 会被两条件路径调用 —— Button.onClick 的 UnityEvent、
        // 以及激励视频回调（原生反射 Invoke）。这两条路径上只要抛一个托管异常，
        // Unity 就会走**原生** DebugStringToFile 打错误，而那条错误又会回灌容器，
        // 直接引发 "PlayerLoop called recursively" 刷屏。发奖流程必须自包含。
        try
        {
            ItemClaimInternal();
        }
        catch (System.Exception e)
        {
            Debug.LogError("[每日礼物] 领取时发生异常（已拦截，不影响其它流程）：" + e);
        }
    }

    private void ItemClaimInternal()
    {

        // ① 只有"今天解锁出来的那一格"能领。锁定(Unavailable)/已领取(Claimed)一律拒绝，
        //    否则点一下后面的格子就能把整个 7 天的奖励提前领完。
        if (currentType != IEDailyType.Available)
        {
            Debug.LogWarning($"[每日礼物] 第 {day} 天状态是 {currentType}，不是今天的可领取格子，拒绝发奖");
            return;
        }

        // ② 一天只能签一次：日期存档说了算
        if (DataAPIController.instance.HasClaimedDailyToday())
        {
            Debug.LogWarning("[每日礼物] 今天已经签到过了，拒绝重复领取");
            return;
        }

        // 0) 兜底：itemName 为空（例如 Init 时配置缺失/被覆盖）时，按 day 回查配置，
        //    否则 SwitchItemType 收到空串会落到 default，奖励类型就错了。
        if (string.IsNullOrEmpty(itemName))
        {
            var cfg = ConfigFileManager.Instance.DailyRewardConfig.GetRecordByKeySearch(day - 1);
            if (cfg != null)
            {
                itemName = cfg.ItemName;
                if (intAmount <= 0) intAmount = cfg.TotalItem;
                Debug.LogWarning($"[每日礼物] 第 {day} 天 itemName 为空，已按配置回填 {itemName} x{intAmount}");
            }
        }

        // ③ 先把"今天已签到"落档，再做发奖/切 UI。
        //    顺序很重要：先发奖后落档的话，一旦发奖过程中途异常（广告回调里很常见），
        //    存档还是"没签"，玩家就能反复领。
        DataAPIController.instance.MarkDailyClaimedToday();

        // ④ 真正发奖
        SwitchItemType(itemName);
        // ⑤ 存"已领取"
        DataAPIController.instance.SetDailyData(day.ToString(), IEDailyType.Claimed);
        // ⑥ 最后切 UI 状态
        SwitchType(IEDailyType.Claimed);
        // ⑦ 注意：这里**不要**调用 PlayerPrefs.Save()。
        //    WebGL/抖音环境里它是走 JS 的 IndexedDB 同步的，indexedDB 不可用时会直接抛在
        //    JS 侧，异常穿透 wasm 变成未捕获异常 —— 而 ItemClaim 是从广告回调（native 反射调用）
        //    里进来的，这种异常会直接引发 "PlayerLoop called recursively" 的风暴。
        //    Unity 自己会在合适时机落盘，够用了。

        Debug.Log($"[每日礼物] 第 {day} 天领取完成：{itemName} x{intAmount}，当前金币 {DataAPIController.instance.GetGold()}");

        if (grid == null) grid = GetComponentInParent<DailyGrid>();
        if (grid != null)
        {
            grid.OnItemClaimed(this);
            // 领完之后立刻收敛状态：今天剩下的格子全部收回锁定
            grid.RefreshDailyState();
        }
    }
    public void CheckItemAvailable()
    {
        Debug.Log("On Click Daily Item");
        // 记下本次点击的格子，领奖时以它为准（不依赖可能为空/过期的 currentDaily）
        if (grid == null) grid = GetComponentInParent<DailyGrid>();
        if (grid != null) grid.SelectItem(this);

        if (currentType == IEDailyType.Claimed)
        {
            // 已领取的格子点了不该弹出"领取/看广告"按钮，更不该再发一次奖
            Debug.Log($"[每日礼物] 第 {day} 天已领取，忽略本次点击");
            if (dialog != null) dialog.HideClaimButton();
            return;
        }

        if (currentType == IEDailyType.Available)
        {
            if (DataAPIController.instance.HasClaimedDailyToday())
            {
                // 今天已经签过到（例如同一存档换了界面重新进来），把按钮收起来
                Debug.Log("[每日礼物] 今天已经签到过，收起领取按钮");
                if (dialog != null) dialog.HideClaimButton();
                return;
            }
            Debug.Log("On Click Daily Item" + IEDailyType.Available);
            onClickDailyItem?.Invoke(true);
            return;
        }

        // Unavailable：没解锁的格子不能提前签。
        // 旧逻辑在这里弹"看广告领取"，等于只要肯看广告就能把 7 天全部签完 —— 这就是
        // "想怎么签就怎么签"的来源。现在统一改成：未解锁点了没反应，等下一个自然日。
        Debug.Log($"[每日礼物] 第 {day} 天还没解锁（不是今天的签到格子），忽略本次点击");
        if (dialog != null) dialog.HideClaimButton();
    }
    public virtual void OnClickDailyItem()
    {
        CheckItemAvailable();
    }
}