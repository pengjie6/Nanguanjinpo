using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DataPath
{
    public const string NAME = "userInfo/name";
    public const string LEVEL = "levelData/level";
    public const string SCORE = "levelData/level/highestScore";
    public const string HIGHESTLV = "levelData/highestLevel";
    public const string CURRENTLV = "levelData/currentLevel";
    public const string ITEM = "inventory/itemInventory";
    public const string GOLD = "inventory/gold";
    public const string DAILYDATA = "inventory/dailyData";
    public const string DAYCHECKED = "inventory/lastCheckedData"; 
    /// <summary>每日礼物最近一次领取日期（yyyy-MM-dd）</summary>
    public const string LASTDAILYCLAIM = "inventory/lastDailyClaimData";
    public const string CURRENTFRUITSKIN = "inventory/currentFruitSkinID";
    public const string CURRENTBOXSKIN = "inventory/currentBoxSkinID";
    public const string FRUITSKIN = "inventory/fruitskinOwned";
    public const string BOXSKIN = "inventory/boxSkinOwned";
}
