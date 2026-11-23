using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum ItemType
{
    GOLD = 0,
    HAMMER = 1,
    ROTATE = 2,
    CHANGE = 3,
    FRUITSKIN = 4,
    BOXSKIN = 5,
}

/// <summary>
/// 道具类型的中文显示名（界面展示用，避免直接 ToString() 输出英文枚举名）
/// </summary>
public static class ItemTypeExtension
{
    public static string ToChineseName(this ItemType type)
    {
        switch (type)
        {
            case ItemType.GOLD: return "金币";
            case ItemType.HAMMER: return "锤子";
            case ItemType.ROTATE: return "旋转";
            case ItemType.CHANGE: return "交换";
            case ItemType.FRUITSKIN: return "宝石皮肤";
            case ItemType.BOXSKIN: return "箱子皮肤";
            default: return type.ToString();
        }
    }
}
[Serializable]
public class ItemConfigRecord
{
    [SerializeField]    
    private int id;
    [SerializeField]
    private string spriteName;
    [SerializeField]
    private ItemType type;
    [SerializeField]
    private string skinType;
    public int ID { get { return id; } }
    public string SpriteName { get { return spriteName; } }
    public ItemType Type { get { return type; } }
    public string SkinType { get { return skinType; } }
}
public class ItemConfig : BYDataTable<ItemConfigRecord>
{
    public override ConfigCompare<ItemConfigRecord> DefineConfigCompare()
    {
        configCompare = new ConfigCompare<ItemConfigRecord>("id");
        return configCompare;
    }
}
