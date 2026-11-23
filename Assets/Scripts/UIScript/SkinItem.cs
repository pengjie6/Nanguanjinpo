using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class SkinItem : MonoBehaviour
{
    [SerializeField] public bool isDisable;
    [SerializeField] private bool isOwned;
    [SerializeField] private int skinID;
    [SerializeField] private int price;
    [SerializeField] private string skinName;
    public List<Image> fruitImages;
    public Text skinName_lb;
    public Image disableMask;
    public Image unOwn;
    public Image Onwed;
    public Image equipedBG;
    public Image unquipedBG;
    public ConfirmButton confirmBtnType;
    public int SkinID { get => skinID; set => skinID = value; }
    public bool IsOwned { get => isOwned; set => isOwned = value; }
    public int Price { get => price; set => price = value; }
    public  Image OwnedImg { get => Onwed; set => Onwed = value; }
    public UnityEvent<bool> onClickAction = new UnityEvent<bool>();
    public UnityEvent<SkinItem> onEquipAction = new UnityEvent<SkinItem>();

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
    public void InitSkin(int skinType, bool isOwned, bool isDisable,string skinname)
    {
        this.SkinID = skinType;
        this.isOwned = isOwned;
        this.isDisable = isDisable;
        this.skinName = skinname;
        skinName_lb.text = SkinNameToChinese(skinName);
        CheckSkinIsObtain(isOwned);
    }
    /// <summary>
    /// 皮肤名（配置表里的 spritename）转中文显示
    /// 注意：spriteName 同时充当贴图名（SpriteLibControl 用 "名字+Gray" 取灰图），
    /// 所以只在显示层翻译，不去改 ItemConfig.asset 里的原始值。
    /// </summary>
    private static string SkinNameToChinese(string name)
    {
        switch (name)
        {
            case "fruitskin": return "宝石皮肤";
            case "boxskin": return "箱子皮肤";
            case "gold": return "金币";
            case "hammer": return "锤子";
            case "rotate": return "旋转";
            case "change": return "交换";

            // 宝石皮肤主题（ItemConfig.asset 中 type=4 的 8 套）
            // 括号里是对应的宝石色系，换色换皮时对照 _Tools/gem_render.py 的 FAMILIES
            case "Default": return "紫水晶";      // amethyst
            case "Slice": return "红宝石";        // ruby
            case "Donut": return "祖母绿";        // emerald
            case "Cookie": return "珍珠晶";       // pearl
            case "Candy": return "蓝宝石";        // sapphire
            case "Fastfood": return "陨石晶";     // meteor
            case "Japanfood": return "黄金矿";    // gold
            case "Chinesefood": return "玫红晶";  // magenta

            default: return name;
        }
    }
    public void CheckSkinIsObtain(bool isObtain)
    {
        if (isObtain && !isDisable)
        {
            SetItemEquiped();
            //ADD BUY OR EQUIPCONDITION
        }
        else if (isObtain && isDisable)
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
        Debug.Log("Skin name" + skinName);
        Onwed.sprite = SpriteLibControl.Instance.GetSpriteByName(skinName);
        Onwed.gameObject.SetActive(true);
        disableMask.gameObject.SetActive(false);
        equipedBG.gameObject.SetActive(true);
        confirmBtnType.SwitchButtonType(ButtonType.Equiped);
    }
    public void SetItemUnquiped()
    {
        Debug.Log("SKIN UNQUIPED");
        disableMask.gameObject.SetActive(false);
        Onwed.gameObject.SetActive(true) ;
        unOwn.gameObject.SetActive(false);
        unquipedBG.gameObject.SetActive(true);
        equipedBG.gameObject.SetActive(false);
        Onwed.sprite = SpriteLibControl.Instance.GetSpriteByName(skinName);
        confirmBtnType.SwitchButtonType(ButtonType.Unquiped);

    }
    public void SetItemBuy()
    {
        Debug.Log($"Skin name {skinName}");

        unOwn.sprite = SpriteLibControl.Instance.GetSpriteByName(skinName + "Gray");
        disableMask.gameObject.SetActive(true);
        Onwed.gameObject.SetActive(false) ;
        unOwn.gameObject.SetActive(true);
        if(price > 0)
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
            SoundManager.Instance.PlaySFX(SoundManager.SFX.UIClickSFX);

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
                    onEquipAction?.Invoke(this);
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
    BuyConfirmDialogParam param = new BuyConfirmDialogParam();
    void BuyInvoke()
    {
        Debug.Log("ONLICKBUYBUTTON");
        int goldHave = DataAPIController.instance.GetGold();
        int intCost = param.cost = Convert.ToInt32(price.ToString());
        param.onConfirmAction = () =>
        {

            DataAPIController.instance.MinusGold(intCost);
            DataAPIController.instance.SaveFruitSkin(SkinID);
            IngameController.instance.GoldChanged();
            string skinname = ConfigFileManager.Instance.ItemConfig.GetRecordByKeySearch(SkinID).SpriteName;
            InitSkin(SkinID, isOwned, true, skinname);
            
            SetItemUnquiped();
        };

        // 弹窗中间那行大字显示皮肤名（广告领取时没有数量可写，写 +1000 会和实际奖励完全对不上）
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
public class SkinViewItemAction
{
    public Action onItemSelect;
    public Action onItemEquip;
}
