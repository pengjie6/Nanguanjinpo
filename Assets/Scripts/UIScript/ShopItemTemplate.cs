using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ShopItemTemplate : MonoBehaviour
{
    [SerializeField] private int id ;
    [SerializeField] private Image backGround;
    [SerializeField] private Image itemImg;
    [SerializeField] private ItemType type;
    [SerializeField] private Text name_lb;
    [SerializeField] private Image ContainBox;
    [SerializeField] private int  totalItem;
    [SerializeField] private Text total_lb;
    [SerializeField] private int intCost;
    [SerializeField] private Text cost_lb;
    [SerializeField] private bool enable;
    [SerializeField] List<GameObject> buttonType = new();

    public ItemType Type { get => type; set => type = value; }
    public int IntCost { get => intCost; set => intCost = value; }
    public int TotalItem { get => totalItem; set => totalItem = value; }
    public Image ItemImg { get => itemImg; set => itemImg = value; }
    public Text Name_lb { get => name_lb; set => name_lb = value; }
    public Image ContainBox1 { get => ContainBox; set => ContainBox = value; }
    public Text Total_lb { get => total_lb; set => total_lb = value; }
    public Text Cost_lb { get => cost_lb; set => cost_lb = value; }
    public bool Enable { get => enable; set => enable = value; }
    
   public virtual void Start()
    {
       cost_lb.text = intCost.ToString();
       total_lb.text = "x" + totalItem.ToString();
    }
    BuyConfirmDialogParam param = new BuyConfirmDialogParam();
    public void CheckPrice (int price)
    {
        if(price < 0)
        {
            buttonType[0].SetActive(true);
            buttonType[1].SetActive(false);
        }
        else
        {
            buttonType[1].SetActive(true);
            buttonType[0].SetActive(false);
        }
    }
    public void SetupItem(int id, int intCost,string spriteName,ItemType type, int total, bool enable)
    {
        this.id = id;
        this.intCost = intCost;
        //item.ItemImg.SetNativeSize();
        this.type = type;
        this.Name_lb.text = type.ToChineseName();
        this.totalItem =total;
        this.enable= enable;
        itemImg.sprite = SpriteLibControl.Instance.GetSpriteByName(spriteName);
        CheckPrice(intCost);
    }
    public void OnClickBuyButton()
    {
        // Debug.Log("ONLICKBUYBUTTON");
        SoundManager.Instance.PlaySFX(SoundManager.SFX.UIClickSFX);
        int goldHave = DataAPIController.instance.GetGold();
        // 直接用 SetupItem 传进来的数值，不再从 UI 文本反解析（广告卡片的价格文本是 -1 占位）
        int intCost = this.intCost;
        param.onConfirmAction = () =>
        {
            
            if (type == ItemType.GOLD)
            {
                // DataAPIController.instance.MinusGold(intCost);
                DataAPIController.instance.AddGold(totalItem);
                IngameController.instance.GoldChanged();
            }
            else if (type == ItemType.HAMMER || type == ItemType.ROTATE || type == ItemType.CHANGE)
            {
                // 广告解锁时 intCost 是负数占位（<0 走看视频分支），不能拿去扣金币，否则会反向加钱
                if (intCost > 0) DataAPIController.instance.MinusGold(intCost);
                DataAPIController.instance.AddItemTotal(type.ToString(), totalItem);
                IngameController.instance.GoldChanged();
            }
        };

        // 弹窗上的数值必须和卡片上写的一致，否则会出现「卡片写 x250、弹窗写 +1000」的错位
        param.amount_lb = total_lb.text;                     // 卡片上的 x250 / x16000
        param.cost_lb = intCost > 0 ? intCost.ToString() : null;
        // cost 决定弹窗显示「确认购买」还是「观看」，每次都写，避免复用 param 带上次的旧值
        param.cost = intCost;

        if (intCost < 0)
        {
            param.plaintext = "观看视频领取奖励";
            DialogManager.Instance.ShowDialog(DialogIndex.BuyConfirmDialog, param);
        }
        else if (enable == true)
        {
            param.plaintext = "确定购买这个礼包吗";
            DialogManager.Instance.ShowDialog(DialogIndex.BuyConfirmDialog  , param);
        }
    }
}
