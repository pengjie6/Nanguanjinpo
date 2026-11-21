using System.Collections.Generic;
using UnityEngine;

public class SkinLibControl : MonoBehaviour
{
    public static SkinLibControl Instance;

    //[SerializeField]
    //private List<int> fruitSkinId = new List<int>();
    //[SerializeField]
    //private List<string> fruitSkins = new List<string>();
    [SerializeField]
    private List<int> boxSkinID = new List<int>();
    [SerializeField]
    private List<string> boxSkins = new List<string>();
    private Dictionary<int, string> fruitSkinDic = new Dictionary<int, string>();
    private Dictionary<int, string> boxSkinDic = new Dictionary<int, string>();

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        // 用索引器而不是 Add：配置表里万一同一个 id 出现两次，Add 会抛
        // ArgumentException: An item with the same key has already been added，整条启动链就断了
        for (int i = 0; i < boxSkins.Count && i < boxSkinID.Count; i++)
        {
            boxSkinDic[boxSkinID[i]] = boxSkins[i];
        }
    }

    public void InitFruitSkin()
    {
        Debug.Log("INIT FRUIT SKIN");
        var ownedSkins = DataAPIController.instance.GetAllFruitSkinOwned();
        var skinConfig = ConfigFileManager.Instance.ItemConfig.GetAllRecord();
        if (ownedSkins == null || skinConfig == null) return;

        // 每次初始化前先清空：本方法可能在存档变更后再次调用
        fruitSkinDic.Clear();
        foreach (var id in ownedSkins)
        {
            if (id < 0 || id >= skinConfig.Count)
            {
                Debug.LogWarning($"[皮肤] 存档里的皮肤 id={id} 超出配置表范围，跳过");
                continue;
            }
            string skinName = skinConfig[id].SpriteName;
            // 索引器赋值 = 天然去重。旧代码是 fruitSkinDic.Add(id, skinName)，
            // 存档里一旦有重复 id（看广告/转盘重复发同一个皮肤就会写重），
            // 这里就会抛 ArgumentException: An item with the same key has already been added. Key: 5
            fruitSkinDic[id] = skinName;
        }
        Debug.Log($"[皮肤] 已加载皮肤 {fruitSkinDic.Count} 个（存档条目 {ownedSkins.Count} 个）");
    }
    public string GetFruitSkinName(int id)
    {
        return fruitSkinDic[id];
    }

    public string GetDinoSkinById(int id)
    {
        return boxSkinDic[id];
    }
}
