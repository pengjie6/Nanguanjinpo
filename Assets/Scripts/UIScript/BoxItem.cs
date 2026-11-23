 using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class BoxItem : MonoBehaviour
{
    [HideInInspector] public bool isDisableWall;
    [SerializeField] private bool isOwned;
    [SerializeField] private int skinID;
    [SerializeField] private int price;
    public Text skinName_lb;
    public GameObject disableMask;
    public GameObject equipedBG;
    public GameObject unquipedBG;
    public ConfirmButton confirmBtnType;
    public int SkinID { get => skinID; set => skinID = value; }
    public bool IsOwned { get => isOwned; set => isOwned = value; }
    public int Price { get => price; set => price = value; }
    private UnityEvent<bool> onClickAction = new UnityEvent<bool>();
    [HideInInspector] public UnityEvent<BoxItem> onEquipActionBox = new();
    public void OnEnable()
    {
        onClickAction = confirmBtnType.onClickAction;
        onClickAction.RemoveListener(ButtonEvent);
        onClickAction.AddListener(ButtonEvent);
    }
    public void OnDisable()
    {
        onClickAction?.RemoveListener(ButtonEvent);
    }
    public void InitSkin(int skinType, bool isOwned, bool isDisableWall)
    {
        this.SkinID = skinType;
        this.isOwned = isOwned;
        this.isDisableWall = isDisableWall;
        CheckSkinIsObtain(isOwned);
    }

    /// <summary>
    /// 带皮肤主题名的重载：箱子皮肤原来的名字一直是预制体里的占位文字（“厨房”），
    /// 这里按 ItemConfig 的 skinType 换成对应的中文名。
    /// </summary>
    public void InitSkin(int skinType, bool isOwned, bool isDisableWall, string skinTypeName)
    {
        if (skinName_lb != null)
            skinName_lb.text = BoxTypeToChinese(skinTypeName);
        InitSkin(skinType, isOwned, isDisableWall);
    }

    private static string BoxTypeToChinese(string skinType)
    {
        switch (skinType)
        {
            case "default": return "原木宝箱";
            case "spring": return "春樱宝箱";
            case "summer": return "夏海宝箱";
            case "autumm": return "秋叶宝箱";
            case "autumn": return "秋叶宝箱";
            case "winter": return "冬雪宝箱";
            case "halloween": return "万圣宝箱";
            case "space": return "星空宝箱";
            case "sky": return "晴空宝箱";
            case "Candy": return "糖果宝箱";
            default: return "宝石宝箱";
        }
    }
    public void CheckSkinIsObtain(bool isObtain)
    {
        if (isObtain && !isDisableWall)
        {
            SetItemEquiped();
            //ADD BUY OR EQUIPCONDITION
        }
        else if (isObtain && isDisableWall)
        {
            SetItemUnquiped();
        }
        else
        {
            SetItemBuy();
        }
    }
    public void SetItemEquiped()
    {
        disableMask.SetActive(false);
        equipedBG.SetActive(true);
        confirmBtnType.SwitchButtonType(ButtonType.Equiped);
    }
    public void SetItemUnquiped()
    {
        Debug.Log("SKIN UNQUIPED");
        disableMask.SetActive(false);
        unquipedBG.SetActive(true);
        equipedBG.SetActive(false);
        confirmBtnType.SwitchButtonType(ButtonType.Unquiped);

    }
    public void SetItemBuy()
    {
        disableMask.gameObject.SetActive(true);
        if (price > 0)
        {
            confirmBtnType.SwitchButtonType(ButtonType.Buy);
            confirmBtnType.UpdatePriceLb(price.ToString());
        }
        else
        {
            confirmBtnType.SwitchButtonType(ButtonType.Ads);
        }
    }
    public void ButtonEvent(bool isClicked)
    {
        if (isClicked)
        {
            switch (confirmBtnType.Btntype)
            {
                case ButtonType.Ads:
                    Debug.Log("WATCH ADS TO GET NEW SKIN");
                    BuyInvoke();
                    return;
                case ButtonType.Equiped:
                    Debug.Log("SKIN IS EQUIPPING");
                    //MAKE AN ACTION ON WARDROBE VIEW TO INVOKE THE ANIM FLOATING TEXT "EQUIPED SKIN"
                    return;
                case ButtonType.Unquiped: //SWITCH CURRENT SKIN FROM ANOTHER TO THIS
                    Debug.Log("SKIN EQUIPPED");
                    SetItemEquiped();
                    onEquipActionBox.Invoke(this);
                    return;
                case ButtonType.Buy:
                    Debug.Log("TRY TO BUY WITH AN AMOUNT OF GOLD");
                    BuyInvoke();
                    return;
                default:
                    return;
            }
        }
    }
    readonly BuyConfirmDialogParam param = new();
    void BuyInvoke()
    {
        Debug.Log("ONLICKBUYBUTTON");
        int goldHave = DataAPIController.instance.GetGold();
        int intCost = Convert.ToInt32(price.ToString());
        param.onConfirmAction = () =>
        {

            DataAPIController.instance.MinusGold(intCost);
            DataAPIController.instance.SaveFruitSkin(SkinID);
            IngameController.instance.GoldChanged();
            InitSkin(SkinID, isOwned, true);

            SetItemUnquiped();
        };

        // 与商店卡片/衣柜卡片保持同一套数值：广告领取显示皮肤名，购买显示价格
        param.cost = intCost;
        param.amount_lb = skinName_lb != null ? skinName_lb.text : null;
        param.cost_lb = intCost > 0 ? intCost.ToString() : null;

        if ((confirmBtnType.Btntype.Equals(ButtonType.Buy)) && goldHave >= intCost)
        {
            param.plaintext = "确定购买这个礼包吗";
            DialogManager.Instance.ShowDialog(DialogIndex.BuyConfirmDialog, param);
        }
        else if (confirmBtnType.Btntype.Equals(ButtonType.Ads))
        {
            param.plaintext = "观看视频领取奖励";
            DialogManager.Instance.ShowDialog(DialogIndex.BuyConfirmDialog, param);
        };
    }
}
