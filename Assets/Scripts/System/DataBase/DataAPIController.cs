
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class DataAPIController : MonoBehaviour
{
    public static DataAPIController instance;

    [SerializeField]
    private DataModel dataModel;

    private void Awake()
    {
        instance = this;
    }

    public void InitData(Action callback)
    {
        Debug.Log("(BOOT) // INIT DATA");

        dataModel.InitData(() =>
        {
            // CheckDailyLogin();
            callback();
        });
        Debug.Log("==========> BOOT PROCESS SUCCESS <==========");
    }

    #region Get Data
    public void Level()
    {
        Debug.Log("DATA === LEVEL");

        dataModel.ReadData<string>(DataPath.NAME);
    }

    public int GetGold()
    {
        //Debug.LogWarning("GETTING GOLD .....");
        int gold = dataModel.ReadData<int>(DataPath.GOLD);
        //int gold = 0;
        return gold;
    }
    public void MinusGold(int minus)
    {
        int gold = dataModel.ReadData<int>(DataPath.GOLD);
        gold -= minus;
        SaveGold(gold, null);
    }
    public void AddGold(int add)
    {
        int gold = dataModel.ReadData<int>(DataPath.GOLD);
        gold += add;
        SaveGold(gold, null);
    }
    public int GetHighestLevel()
    {
        //Debug.Log("DATA === highestLevel");
        int level = dataModel.ReadData<int>(DataPath.HIGHESTLV);
        return level;
    }


    public int GetCurrentLevel()
    {
        int level = dataModel.ReadData<int>(DataPath.CURRENTLV);
        return level;
    }
    #endregion

    public void SaveHighestLevel(int level)
    {
        int highlevel = GetHighestLevel();
        if (highlevel < level)
        {
            dataModel.UpdateData(DataPath.HIGHESTLV, level);
            dataModel.UpdateData(DataPath.CURRENTLV, level);
        }
    }
    public void SaveCurrentLevel(int level)
    {
        dataModel.UpdateData(DataPath.CURRENTLV, level);
    }
    #region SKIN DATA
    public int GetFruitSkin(int id)
    {
        Debug.Log("DATA === FRUIT SKIN");
        int fruitSkin = dataModel.ReadData<int>(DataPath.FRUITSKIN);
        return fruitSkin;
    }
    public int GetCurrentFruitSkin()
    {
        int crFruitSkin = dataModel.ReadData<int>(DataPath.CURRENTFRUITSKIN); ;
        return crFruitSkin;
    }
    public void SetCurrenFruitSkin(int id, Action callback)
    {
        UnityAction<object> action = new UnityAction<object>((obj) => IngameController.instance.skinChanged?.Invoke((int)obj));
        DataTrigger.RegisterValueChange(DataPath.CURRENTFRUITSKIN,action);
        dataModel.UpdateData(DataPath.CURRENTFRUITSKIN, id, callback);
    }
    public int GetCurrentBoxSkin()
    {
        int crBoxSkin = dataModel.ReadData<int>(DataPath.CURRENTBOXSKIN);
        //Debug.Log("CR BOX SKIN " + crBoxSkin);
        return crBoxSkin;
    }
    public List<int> GetAllFruitSkinOwned()
    {
        List<int> ownedSkins = dataModel.ReadData<List<int>>(DataPath.FRUITSKIN);
        return ownedSkins;
    }
    public void SaveFruitSkin(int id)
    {
        var all = GetAllFruitSkinOwned();
        if (all == null)
        {
            all = new List<int>();
        }
        // 已有就不再写入。旧代码无条件 all.Add(id)，看广告买皮肤双击、
        // 转盘每天都发同一个皮肤，都会把同一个 id 写进存档多次，
        // 之后 SkinLibControl.InitFruitSkin 里字典 Add 就会抛
        // ArgumentException: An item with the same key has already been added. Key: 5
        if (all.Contains(id))
        {
            Debug.Log($"[皮肤] id={id} 已拥有，跳过重复写入");
            return;
        }
        all.Add(id);
        dataModel.UpdateData(DataPath.FRUITSKIN, all);
    }

    /// <summary>
    /// 修复历史存档：把重复的皮肤 id 去重后写回。
    /// 老版本没有去重，存档里可能已经躺着 [4,5,5,6]，不修的话衣柜里会出现重复格子。
    /// </summary>
    public int RepairFruitSkinOwned()
    {
        var all = GetAllFruitSkinOwned();
        if (all == null) return 0;
        var unique = new List<int>();
        foreach (var id in all)
        {
            if (!unique.Contains(id)) unique.Add(id);
        }
        if (unique.Count == all.Count) return all.Count;
        Debug.LogWarning($"[皮肤] 存档里有重复皮肤 id，已修复：{all.Count} → {unique.Count}");
        dataModel.UpdateData(DataPath.FRUITSKIN, unique);
        return unique.Count;
    }
    //public void GetAllFruitSkin()
    //{
    //    dataModel.ReadData<FruitSkin>(DataPath.FRUITSKIN);
    //}
    #endregion
    #region daytimedata
    public string GetDayTimeData()
    {
        string day = dataModel.ReadData<string>(DataPath.DAYCHECKED);
        //Debug.Log($"day {day}");
        return day;
    }
    public void SetDayTimeData(string day)
    {
        if (!string.IsNullOrEmpty(day))
        {
            dataModel.UpdateData(DataPath.DAYCHECKED, day, () =>
             {
                 Debug.Log("SAVE DAYTIME DATA SUCCESSFULL");
             });
        }
    }
    #endregion
    #region 每日礼物签到日期
    /// <summary>每日礼物统一用的日期格式，避免 ToString() 受设备区域设置影响。</summary>
    public const string DAILY_DATE_FORMAT = "yyyy-MM-dd";

    /// <summary>今天（本地日期）的 key。</summary>
    public static string TodayKey()
    {
        return System.DateTime.Today.ToString(DAILY_DATE_FORMAT);
    }

    /// <summary>最近一次签到日期，没签过返回 null/空串。</summary>
    public string GetLastDailyClaimDate()
    {
        string day = dataModel.ReadData<string>(DataPath.LASTDAILYCLAIM);
        return day;
    }

    /// <summary>记录"今天已经签过到了"。</summary>
    public void SetLastDailyClaimDate(string day)
    {
        if (string.IsNullOrEmpty(day)) return;
        dataModel.UpdateData(DataPath.LASTDAILYCLAIM, day, () =>
        {
            Debug.Log("[每日礼物] 签到日期已保存：" + day);
        });
    }

    /// <summary>今天是否已经签过到（一天只能签一次的唯一判据）。</summary>
    public bool HasClaimedDailyToday()
    {
        string last = GetLastDailyClaimDate();
        if (string.IsNullOrEmpty(last)) return false;
        return last == TodayKey();
    }

    /// <summary>标记今天已签到。</summary>
    public void MarkDailyClaimedToday()
    {
        SetLastDailyClaimDate(TodayKey());
    }
    #endregion
    #region Others
    public ItemData GetItemData(string type)
    {
        Debug.Log("DATA === ITEM DATA");
        ItemData itemData = dataModel.ReadDictionary<ItemData>(DataPath.ITEM, type);
        return itemData;
    }
    public int GetItemTotal(string type)
    {
        //Debug.Log("GetItemTotal");
        ItemData itemData = dataModel.ReadDictionary<ItemData>(DataPath.ITEM, type);
        // 关键修复：从未获得过的道具在存档字典里没有对应 key，ReadDictionary 会返回 null，
        // 旧代码直接取 itemData.total 会抛空引用 —— AddItemTotal 随之中断，
        // 每日奖励/购买的道具就"打进来了但没到账"（领取状态却已经写成已领取）。
        if (itemData == null) return 0;
        int total = itemData.total;
        //Debug.Log($"TOTAL ITEM{itemData.id} {total}");
        return total;
    }
    public void AddItemTotal(string type, int inTotal)
    {
        Debug.Log("DATA === ADD ITEMDATA");
        inTotal += GetItemTotal(type);
        SetItemTotal(type, inTotal);
    }
    public void SetItemTotal(string type, int inTotal)
    {
        Debug.Log("DATA === SAVE ITEMDATA");
        ItemData itemData = new()
        {
            id = type,
            total = inTotal,
        };
        dataModel.UpdateDataDictionary(DataPath.ITEM, type.ToString(), itemData);
    }

    public void SaveGold(int gold, Action callback)
    {
        dataModel.UpdateData(DataPath.GOLD, gold, () =>
         {
             callback?.Invoke();
         });
    }
    public Dictionary<string, DailyData> GetAllDailyData()
    {
        var dailyData = dataModel.ReadData<Dictionary<string, DailyData>>(DataPath.DAILYDATA);
        return dailyData;
    }
    public void SetNewDailyCircle()
    {
        for (int i = 1; i <= 7; i++)
        {
            DailyData dailyData = new();
            dailyData.day = i;
            dailyData.type = IEDailyType.Unavailable;
            dataModel.UpdateDataDictionary(DataPath.DAILYDATA, i.ToString(), dailyData);
        }
    }
    public DailyData GetDailyData(string key)
    {
        DailyData dailyData = dataModel.ReadDictionary<DailyData>(DataPath.DAILYDATA, key);
        if (dailyData == null)
        {
            // 老存档 / 新玩家可能没有这一天的记录，给一个安全默认值，
            // 避免上层直接访问 dailyData.type 时空引用（会让整个每日面板初始化中断）
            int day = 0;
            int.TryParse(key, out day);
            dailyData = new DailyData { day = day, type = IEDailyType.Unavailable };
        }
        return dailyData;
    }
    public void SetDailyData(string day, IEDailyType type)
    {
        DailyData dailyData = dataModel.ReadDictionary<DailyData>(DataPath.DAILYDATA, day);
        if (dailyData == null)
        {
            int d = 0;
            int.TryParse(day, out d);
            dailyData = new DailyData { day = d };
        }
        dailyData.type = type;
        dataModel.UpdateDataDictionary(DataPath.DAILYDATA, day, dailyData);
    }
    #endregion
}
