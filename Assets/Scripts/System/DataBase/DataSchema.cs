using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class UserData
{
    [SerializeField]
    public UserInfo userInfo;
    [SerializeField]
    public ItemData itemData;
    [SerializeField]
    public UserInventory inventory;
    [SerializeField]
    public UserLevelData levelData;
}
[Serializable]
public class UserInfo
{
    public int ID;
    public string name;
}
[Serializable]
public class UserInventory
{
    public int currentFruitSkinID;
    public int currentBoxSkinID;
    [SerializeField]
    public Dictionary<string, DailyData> dailyData = new Dictionary<string, DailyData>();
    [SerializeField]
    public Dictionary<string, ItemData> itemInventory = new Dictionary<string, ItemData>();
    public List<int> fruitskinOwned = new();
    public List<int> boxSkinOwned = new();
    public int gold;
    public string lastCheckedData;
    /// <summary>
    /// 最近一次领取"每日礼物"的日期（yyyy-MM-dd）。
    /// 用来保证一天只能签一次：只有它不等于今天时才允许签到。
    /// 老存档没有这个字段，反序列化后为 null，由 DailyGrid 做一次迁移。
    /// </summary>
    public string lastDailyClaimData;
}
[Serializable]
public class DailyData
{
    public int day;
    public IEDailyType type;
}
[Serializable]
public class ItemData
{
    public string id;
    public int total;
}
[Serializable]
public class UserLevelData
{
    public int highestScore;
    public int currentRank;
    public int highestRank;
}

