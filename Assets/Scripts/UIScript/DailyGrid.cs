using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class DailyGrid : MonoBehaviour
{
    public Dictionary<int, DailyItem> DailyItems;
    [SerializeField] private List<DailyItem> _items;
    [SerializeField] private GridLayoutGroup _content;
    public DailyItem currentDaily;
    /// <summary>
    /// 玩家最近一次点击的格子。领奖一律以它为准 —— 原来只认 currentDaily，
    /// 而 currentDaily 只在 SetupGrid 遇到 Available 时才被赋值，
    /// 一旦当天没有 Available（或已领过），它就是 null 或指向已领取的旧格子，
    /// 点击其它格子看完广告后 ItemClaim 直接空转，表现就是"奖励没发"。
    /// </summary>
    [HideInInspector] public DailyItem selectedItem;
    public bool isNewDay;
    [HideInInspector] public UnityEvent<bool> newDateEvent = new UnityEvent<bool>();
    [HideInInspector] public UnityEvent<bool> resetDailyEvent = new UnityEvent<bool>();
    [HideInInspector] public UnityEvent<bool> lastItemClaimEvent = new UnityEvent<bool>();
    private float _dayCheckTimer;
    private string _todayCache;
    private void OnEnable()
    {
        newDateEvent.AddListener(NewDayRewardRemain);
    }
    private void OnDisable()
    {
        newDateEvent.RemoveListener(NewDayRewardRemain);
    }
    // Start is called before the first frame update
    void Start()
    {
        //DayTimeController.instance.CheckNewDay();
        isNewDay = DayTimeController.instance != null && DayTimeController.instance.isNewDay;
        DailyItems = new Dictionary<int, DailyItem>();
        SetupGrid();
        CheckFullDailyClaim();
        // 状态收敛：保证"今天最多只有一个可领取格子"，今天签过就一个都不给领。
        // 注意：这里**不再**做"老存档有已领取记录就补一条今天已签到"的迁移。
        // 那条迁移会让所有更新过的玩家当天一个奖励都领不到（界面全锁），看起来就是
        // "改了还不如不改"。而 RefreshDailyState 本身已经保证一天只能领一格，
        // 旧存档最多也就是今天补领一格，明天照常，不存在一次领完的可能。
        RefreshDailyState();
        _todayCache = DataAPIController.TodayKey();

        // 新的一天：把"今天可领"的领取按钮直接亮出来（只触发一次，isNewDay 会被置回 false）
        if (isNewDay) newDateEvent?.Invoke(true);
    }

    // Update is called once per frame
    void Update()
    {
        // 跨天刷新：玩家挂着游戏过 0 点，第二天进来也能正常签到
        _dayCheckTimer += Time.unscaledDeltaTime;
        if (_dayCheckTimer < 1f) return;
        _dayCheckTimer = 0f;

        string today = DataAPIController.TodayKey();
        if (today == _todayCache) return;
        _todayCache = today;
        Debug.Log("[每日礼物] 日期已变化，刷新签到状态");
        RefreshDailyState();
    }
    public void SetupGrid()
    {
        if (DailyItems.Count != 0)
        {
            Debug.Log("SETUP GRID " + DailyItems.Count);
            return;
        }
        for (int i = 0; i < 7; i++)
        {
            if (i < 6)
            {
                var gridChildren = GetComponentInChildren<GridLayoutGroup>().gameObject;
                if (gridChildren == null) Debug.LogError("GRID CHILDREN NULL");
                var dailyItem = Instantiate(Resources.Load("Prefab/UIPrefab/DailyItem", typeof(GameObject)), gridChildren.transform) as GameObject;
                if (dailyItem == null)
                {
                    Debug.LogError(" item == null");
                }
                else
                {
                    DailyItems[i] = dailyItem.GetComponent<DailyItem>();
                    var dailyConfig = ConfigFileManager.Instance.DailyRewardConfig.GetRecordByKeySearch(i);
                    SetupDailyRewardItem(dailyItem.GetComponent<DailyItem>(), dailyConfig);
                    _items.Add(dailyItem.GetComponent<DailyItem>());
                }
            }
            else
            {
                var gridChildren = GetComponentInChildren<GridLayoutGroup>().gameObject;
                var dailyItem = Instantiate(Resources.Load("Prefab/UIPrefab/LastDailyItem", typeof(GameObject)), gridChildren.transform) as GameObject;
                if (dailyItem == null)
                {
                    Debug.LogError(" item == null");
                }
                else
                {
                    DailyItems[i] = dailyItem.GetComponent<DailyItem>();
                    var dailyConfig = ConfigFileManager.Instance.DailyRewardConfig.GetRecordByKeySearch(i);
                    SetupDailyRewardItem(dailyItem.GetComponent<DailyItem>(), dailyConfig);
                    _items.Add(dailyItem.GetComponent<DailyItem>());
                }
            }
        }
    }
    public void InvokeWhenHaveCurrentDaily()
    {
        if (currentDaily != null && currentDaily.currentType == IEDailyType.Available) currentDaily.CheckItemAvailable();
        else
        {
            // 原来用 First 且没判空：7 格全部领完时会抛 InvalidOperationException
            RefreshDailyState();
            if (currentDaily != null) currentDaily.CheckItemAvailable();
        }
    }

    /// <summary>格子被点击时调用，记下"这一次要领哪一格"。</summary>
    public void SelectItem(DailyItem item)
    {
        if (item == null) return;
        selectedItem = item;
        if (item.currentType == IEDailyType.Available) currentDaily = item;
        Debug.Log($"[每日奖励] 选中第 {item.day} 天，状态 {item.currentType}，奖励 {item.itemName} x{item.intAmount}");
    }

    /// <summary>
    /// 取本次要领奖的格子：只认"可领取(Available)"的格子。
    /// 锁定/已领取的格子一律不返回 —— 否则点一下锁住的格子就能把后面几天的奖励提前领掉。
    /// </summary>
    public DailyItem GetClaimTarget()
    {
        if (selectedItem != null && selectedItem.currentType == IEDailyType.Available) return selectedItem;
        if (currentDaily != null && currentDaily.currentType == IEDailyType.Available) return currentDaily;
        if (_items == null) return null;
        return _items.FirstOrDefault(d => d != null && d.currentType == IEDailyType.Available);
    }

    /// <summary>某一格领完之后收尾：清掉指针，currentDaily 顺延到下一个可领的格子。</summary>
    public void OnItemClaimed(DailyItem item)
    {
        if (item != null)
        {
            if (currentDaily == item) currentDaily = null;
            if (selectedItem == item) selectedItem = null;
        }
        if (currentDaily == null && _items != null)
        {
            currentDaily = _items.FirstOrDefault(d => d != null && d.currentType == IEDailyType.Available);
        }
        Debug.Log($"[每日奖励] 领取收尾，currentDaily = {(currentDaily == null ? "null" : currentDaily.day.ToString())}");
    }

    /// <summary>
    /// 签到状态收敛，保证"一天最多签一次"：
    /// 1) 今天已签过 → 把所有残留的可领取格子收回成锁定，一个都不给领；
    /// 2) 今天还没签 → 只保留一个可领取格子，多余的收回；
    /// 3) 今天还没签又没有可领取格子 → 解锁下一个未领取的格子（含第 7 天领完后的新一轮第 1 天）。
    /// </summary>
    public void RefreshDailyState()
    {
        if (_items == null || _items.Count == 0) return;

        if (DataAPIController.instance.HasClaimedDailyToday())
        {
            LockAvailableItems();
            currentDaily = null;
            selectedItem = null;
            Debug.Log("[每日礼物] 今天已经签到过，本次不再开放领取");
            return;
        }

        // 历史脏数据可能同时开着多个格子，只保留第一个，其余收回
        var availables = _items.Where(d => d != null && d.currentType == IEDailyType.Available).ToList();
        for (int i = 1; i < availables.Count; i++)
        {
            availables[i].SwitchType(IEDailyType.Unavailable);
            DataAPIController.instance.SetDailyData(availables[i].day.ToString(), IEDailyType.Unavailable);
            Debug.Log($"[每日礼物] 收回多余的待领取格子：第 {availables[i].day} 天");
        }
        if (availables.Count > 0)
        {
            currentDaily = availables[0];
            return;
        }

        var next = _items.FirstOrDefault(d => d != null && d.currentType == IEDailyType.Unavailable);
        if (next == null)
        {
            // 7 天全领完且还没到重置条件，等下一个自然日
            currentDaily = null;
            return;
        }
        next.SwitchType(IEDailyType.Available);
        DataAPIController.instance.SetDailyData(next.day.ToString(), IEDailyType.Available);
        currentDaily = next;
        Debug.Log($"[每日礼物] 解锁第 {next.day} 天（{next.itemName} x{next.intAmount}）");
    }

    /// <summary>把所有可领取格子收回成锁定状态（今天已签到时用）。</summary>
    private void LockAvailableItems()
    {
        for (int i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            if (item == null || item.currentType != IEDailyType.Available) continue;
            item.SwitchType(IEDailyType.Unavailable);
            DataAPIController.instance.SetDailyData(item.day.ToString(), IEDailyType.Unavailable);
            Debug.Log($"[每日礼物] 今天已签到，收回第 {item.day} 天的可领取状态");
        }
    }
    public void UpdateDailyReward(DailyItem item)
    {
        if (item == null)
        {
            Debug.Log(" Daily item == null");
            return;
        }
        // 旧实现把 item.day-1（就是刚领完的那一格）重新设为 Available，
        // 只要有人调它，当天就能无限重复领同一天。现在统一交给状态收敛处理：
        // 领完之后应该解锁"下一天"，而且必须等到新的自然日。
        Debug.Log($"[每日礼物] 刷新签到状态（来源：第 {item.day} 天）");
        RefreshDailyState();
    }
    private void CheckFullDailyClaim()
    {
        //check daily in day seven is claimed;
        var lastDailyData = DataAPIController.instance.GetDailyData("7");
        if (lastDailyData.type == IEDailyType.Claimed)
        {
            DataAPIController.instance.SetNewDailyCircle();
        }
    }
    private void SetupDailyRewardItem(DailyItem dailyItem, DailyRewardConfigRecord dailyRewardConfig)
    {
        if (dailyRewardConfig == null) return;
        int day = dailyRewardConfig.ID + 1;
        DailyData dailyData = DataAPIController.instance.GetDailyData(day.ToString());
        if (dailyData.type == IEDailyType.Available)
        {
            Debug.Log("AVAILABLE TO CLAIM");
            dailyItem.Init(IEDailyType.Available, dailyRewardConfig.TotalItem, dailyRewardConfig.ID + 1, dailyRewardConfig.SpriteName, dailyRewardConfig.ItemName);
            currentDaily = dailyItem;
        }
        else
        {
            Debug.Log("ELSE UNAVAILABLE TO CLAIM " + dailyData.type);
            dailyItem.Init(dailyData.type, dailyRewardConfig.TotalItem, dailyRewardConfig.ID + 1, dailyRewardConfig.SpriteName, dailyRewardConfig.ItemName);
        }
    }
    bool Predicate(KeyValuePair<int, DailyItem> kvp)
    {
        // Define your custom search criteria here
        return kvp.Value.currentType == IEDailyType.Unavailable;
    }
    public DailyItem NewDayItemAvailable()
    {
        KeyValuePair<int, DailyItem> foundItem = DailyItems.FirstOrDefault(Predicate);
        if (!foundItem.Equals(default(KeyValuePair<int, DailyItem>)))
        {
            int key = foundItem.Key;
            DailyItem item = foundItem.Value;
            // Do something with 'key' and 'item'
            return item;
        }
        else
        {
            // Item not found based on the predicate
            Debug.Log("Item not found based on the search criteria.");
            return null;
        }
    }
    public void NewDayRewardRemain(bool isNewDay)
    {
        if (!isNewDay) return;
        this.isNewDay = false;
        Debug.Log("[每日礼物] 新的一天，刷新签到状态");
        // 只在这里把"下一个未领取的格子"解锁出来，且被 RefreshDailyState 里的
        // "今天是否已签到"再挡一层，避免一天之内被连续解锁
        RefreshDailyState();
        if (currentDaily != null) currentDaily.CheckItemAvailable();
    }
}
