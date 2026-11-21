using System;
using UnityEngine;

public class DailyMainScreen : MonoBehaviour
{
    [SerializeField] private Animator anim;
    Action callback;
    // Start is called before the first frame update
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {
        DaiylRemainIcon();
    }
    public void DailyRemainAnim(Action callback)
    {
        this.callback = callback;
        anim.Play("DailyPlay");
    }
    public void DailyClaimAnim(Action callback)
    {
        this.callback = callback;
        anim.Play("DailyHide");
    }
    public void DailyShow()
    {
        callback?.Invoke();
    }
    public void DailyHide()
    {
        callback?.Invoke();
    }
    private bool? _lastCanClaim;
    public void DaiylRemainIcon()
    {
        if (anim == null) return;
        if (DayTimeController.instance == null) return;
        // 原来只看 DayTimeController.isNewDay：它一旦为 true 就再也不会被重置，
        // 领完奖励后主界面的"有礼物"图标还一直亮着，看不出今天到底签没签。
        // 现在直接以"今天是否已签到"为准，与弹窗里的签到状态完全一致。
        bool canClaimToday = DataAPIController.instance != null && !DataAPIController.instance.HasClaimedDailyToday();
        // 每帧只在状态变化时播一次动画，避免 anim.Play 被反复重入导致动画卡在第一帧
        if (_lastCanClaim.HasValue && _lastCanClaim.Value == canClaimToday) return;
        _lastCanClaim = canClaimToday;

        if (canClaimToday)
        {
            DailyRemainAnim(null);
        }
        else
        {
            DailyClaimAnim(null);
        }
    }
}
