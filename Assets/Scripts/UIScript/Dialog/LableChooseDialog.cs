using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class LableChooseDialog : BaseDialog
{
    public TabShop tabShop;
    public TabSkin tabSkin;
    public TabPlay tabPlay;
    public TabLeaderBoard tabLeaderBoard;
    public Text gold_lb;

    [Header("jiliBtn 激励视频奖励")]
    [Tooltip("看完激励视频发放的金币数量，需与 AdConfirm 预制体里 value 文本显示的数值一致")]
    [SerializeField] private int jiliRewardGold = 1000;

    [HideInInspector]
    public UnityEvent<int> onGoldChanged = new UnityEvent<int>();
    private void OnEnable()
    {
        if (IngameController.instance.onGoldChanged != null)
        {
            onGoldChanged = IngameController.instance.onGoldChanged;
        }
        onGoldChanged.AddListener(GoldChange);
    }
    private void OnDisable()
    {
        onGoldChanged.RemoveListener(GoldChange);
    }
    public override void OnStartShowDialog()
    {
        base.OnStartShowDialog();
        gold_lb.text = DataAPIController.instance.GetGold().ToString();
        SelectPlayTab();
    }
    public void AddGoldButton()
    {
        SelectShopTab();
    }
    public void GoldChange(int gold)
    {
        gold_lb.text = gold.ToString();
    }
    public void SelectShopTab()
    {
        tabShop.OnClickTabOn();
        tabPlay.OnTabOff();
        tabLeaderBoard.OnTabOff();
        tabSkin.OnTabOff();
        PauseDialogOff();

    }
    public void SelectSkinTab()
    {
        tabSkin.OnClickTabOn();
        tabLeaderBoard.OnTabOff();
        tabPlay.OnTabOff();
        tabShop.OnTabOff();
        PauseDialogOff();

    }
    public void SelectPlayTab()
    {
        tabPlay.OnClickTabOn();
        tabShop.OnTabOff();
        tabLeaderBoard.OnTabOff();
        tabSkin.OnTabOff();
        PauseDialogOff();
    }
    public void SelectLeadBoardTab()
    {
        tabLeaderBoard.OnClickTabOn();
        tabPlay.OnTabOff();
        tabShop.OnTabOff();
        tabSkin.OnTabOff();
        PauseDialogOff();
    }
    public void SettingDialogButton()
    {
        SoundManager.Instance.PlaySFX(SoundManager.SFX.UIClickSFX);
        DialogManager.Instance.ShowDialog(DialogIndex.SettingDialog, null);
    }

    /// <summary>
    /// jiliBtn 的点击事件：弹出激励视频确认框，广告看完后发放金币。
    /// 在 LabelChooseDialog 预制体里，jiliBtn 的 Button.OnClick 绑定的就是本方法。
    /// </summary>
    public void JiliAdButton()
    {
        SoundManager.Instance.PlaySFX(SoundManager.SFX.UIClickSFX);
        Debug.Log("[激励广告] 点击 jiliBtn，弹出广告确认框");

        // AdConfirm.Show 内部：弹框 -> 点确认 -> 播激励视频 -> 看完回调 OnJiliAdCompleted
        // 编辑器下不会真的播放广告，直接回调，方便调试
        AdConfirm.Show(OnJiliAdCompleted);
    }

    /// <summary>
    /// 激励视频完整看完后的回调：发金币 + 刷新界面上的金币数
    /// </summary>
    private void OnJiliAdCompleted()
    {
        if (DataAPIController.instance == null)
        {
            Debug.LogError("[激励广告] DataAPIController 不存在，无法发放奖励");
            return;
        }

        DataAPIController.instance.AddGold(jiliRewardGold);
        Debug.Log($"[激励广告] 广告观看完成，发放金币 {jiliRewardGold}");

        // 刷新金币显示（LableChooseDialog / GamePlayView 都监听 onGoldChanged）
        if (IngameController.instance != null)
        {
            IngameController.instance.GoldChanged();
        }
        else if (gold_lb != null)
        {
            gold_lb.text = DataAPIController.instance.GetGold().ToString();
        }
    }
    public void DailyDialogButton()
    {
        SoundManager.Instance.PlaySFX(SoundManager.SFX.UIClickSFX);
        DialogManager.Instance.ShowDialog(DialogIndex.DailyRewardDialog, null);

    }
    public void PauseDialogOff()
    {
        DialogManager.Instance.HideDialog(DialogIndex.SettingDialog);
    }
}
