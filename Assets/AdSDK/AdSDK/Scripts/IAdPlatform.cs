using System;

public abstract class IAdPlatform
{
    /* 调起侧边栏 */
    public abstract void NavigateToScene(Action onSuccess, Action<string> onFail);

    /* 激励视频广告 */
    public abstract void ShowRewardedVideoAd(string adId, Action onSuccess, Action<string> onFail);

    /* 插屏广告 */
    public abstract void ShowInterstitialAd(string adId);

    /** 游戏分享 */
    public abstract void ShareGame(Action<bool> callBack);

    /// <summary>
    /// 每帧驱动。用于处理「不能在 SDK 回调栈里做」的延迟工作（销毁/重建广告实例）。
    /// 抖音 SDK 的回调是从 JS 侧 SendMessage 进来的，回调里再调 TT 接口会让 PlayerLoop 重入崩溃，
    /// 所以必须把这类操作挪到下一帧执行。由 AdManager.Update 调用。
    /// </summary>
    public virtual void Tick() { }
}