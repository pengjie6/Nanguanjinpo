using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 抖音（字节跳动小游戏）SDK 适配层。
///
/// 说明：
/// 1. 本工程只接抖音小游戏，广告统一走 AdManager（TikTokPlatform）。
/// 2. 原来这里是一个「多平台 SDK 抽象层」：zenPrefab 里挂 ZenSDKV1，
///    ZenSDKV1 里再分别判断 Android / iOS / 其它平台，还拖着 Firebase / Tracking /
///    AdsManager 三个空预制体。这些平台实现全部是空方法，且 Firebase 等预制体引用的
///    脚本早已不存在。现在这一层被裁剪成「抖音单一适配」，方法签名全部保留，
///    业务代码（皮肤解锁、每日奖励、复活、道具、插屏等）一行都不用改。
/// 3. 编辑器里没有真实广告，激励视频走「模拟看完」的分支，方便调试发奖流程。
/// </summary>
public class ZenSDK : MonoBehaviour
{
    public static ZenSDK instance;

    /// <summary>防止连点导致激励视频被重复请求</summary>
    private bool isPlayingReward;

    private void Start()
    {
        if (instance != null)
        {
            Destroy(this.gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(this.gameObject);

        Init();
    }

    public void Init()
    {
        // 原 ZenSDKV1.Init 里的唯一实际动作：锁 60 帧
        Application.targetFrameRate = 60;
        Debug.Log("[SDK] 抖音小游戏适配层已初始化（激励视频 / 插屏走 AdManager）");
    }

    #region 排行榜（抖音侧未接入，仅占位）

    public void ReportScore(string leaderboardId, long score)
    {
        Debug.Log($"[SDK] ReportScore 未接入抖音排行榜：{leaderboardId} / {score}");
    }

    public void ShowLeaderboard()
    {
        Debug.Log("[SDK] ShowLeaderboard 未接入抖音排行榜");
    }

    #endregion

    #region 埋点（抖音侧无第三方统计，仅打印）

    public void OnGameStart()
    {
        Debug.Log("[SDK] OnGameStart");
    }

    public void OnGameOver(string overValue)
    {
        Debug.Log($"[SDK] OnGameOver = {overValue}");
    }

    public void OnGameResume()
    {
        Debug.Log("[SDK] OnGameResume");
    }

    public void OnGamePause()
    {
        Debug.Log("[SDK] OnGamePause");
    }

    public void TrackLevelStart(int level)
    {
        Debug.Log($"[SDK] TrackLevelStart = {level}");
    }

    public void TrackLevelFailed(int level)
    {
        Debug.Log($"[SDK] TrackLevelFailed = {level}");
    }

    public void TrackLevelCompleted(int level, int score)
    {
        Debug.Log($"[SDK] TrackLevelCompleted = {level} / {score}");
    }

    #endregion

    #region 广告（抖音）

    /// <summary>
    /// 播放插屏广告（抖音）。没有 AdManager 时静默跳过，不抛异常。
    /// </summary>
    public void ShowFullScreen()
    {
        if (AdManager.Instance == null)
        {
            Debug.LogWarning("[广告] 场景里没有 AdManager，跳过插屏");
            return;
        }

        AdManager.Instance.ShowInterstitialAd();
    }

    /// <summary>
    /// 横幅广告：抖音侧本工程未接入，保持空实现（不影响任何界面）。
    /// </summary>
    public void ShowBanner(bool visible)
    {
        Debug.Log($"[广告] 抖音侧未接入 Banner，忽略请求 visible={visible}");
    }

    /// <summary>
    /// 播放激励视频。
    /// 只有完整看完才会回调 true；中途退出、加载失败回调 false。
    /// 编辑器里直接模拟看完（方便调发奖），与 AdConfirm 的编辑器分支保持一致。
    /// </summary>
    public void ShowVideoReward(Action<bool> callback)
    {
        if (isPlayingReward)
        {
            Debug.LogWarning("[广告] 上一个激励视频还没结束，忽略本次请求");
            return;
        }

#if UNITY_EDITOR
        StartCoroutine(SimulateRewardInEditor(callback));
#else
        if (AdManager.Instance == null)
        {
            Debug.LogError("[广告] 场景里没有 AdManager，无法播放激励视频");
            SafeInvoke(callback, false);
            return;
        }

        isPlayingReward = true;
        AdManager.Instance.ShowRewardedVideoAd(
            () =>
            {
                isPlayingReward = false;
                Debug.Log("[广告] 激励视频播放完成，发放奖励");
                SafeInvoke(callback, true);
            },
            (error) =>
            {
                isPlayingReward = false;
                Debug.LogWarning($"[广告] 激励视频播放失败：{error}");
                SafeInvoke(callback, false);
            });
#endif
    }

    /// <summary>
    /// 安全地回调业务逻辑。
    ///
    /// 广告回调是从 TTSDK 桥接（JS → SendMessage → 反射 → 托管方法）里进来的，
    /// 回调体里一旦抛托管异常，Unity 会把它当"引擎错误"打印 → console.error →
    /// 容器 __onerror__ → 同步 SendMessage 回灌 → PlayerLoop 递归 → 自激死循环。
    /// 所以在最外层兜住，异常只打 log（不会变成容器错误事件）。
    /// </summary>
    private static void SafeInvoke(Action<bool> callback, bool result)
    {
        if (callback == null) return;
        try
        {
            callback.Invoke(result);
        }
        catch (Exception e)
        {
            Debug.Log("[广告] 奖励回调里出现异常（已吞掉，避免触发容器错误回灌）：" + e);
        }
    }

    /// <summary>
    /// 激励视频是否可用。
    /// 抖音侧只要 AdManager 在场景里就算可用；编辑器恒为 true，方便调试广告解锁流程。
    /// </summary>
    public bool IsVideoRewardReady()
    {
#if UNITY_EDITOR
        return true;
#else
        return AdManager.Instance != null;
#endif
    }

    /// <summary>
    /// 插屏广告是否可用。
    /// 复活已经从激励改成插屏，判定条件与激励一致（都由 AdManager 提供），
    /// 单独留一个方法是为了让调用点的语义对得上，不再借用 IsVideoRewardReady。
    /// </summary>
    public bool IsInterstitialReady()
    {
#if UNITY_EDITOR
        return true;
#else
        return AdManager.Instance != null;
#endif
    }

    /// <summary>开屏广告：抖音侧不接，直接放行，保证启动流程不断</summary>
    public void ShowAppOpen(Action<bool> callback)
    {
        Debug.Log("[SDK] 跳过开屏广告");
        callback?.Invoke(true);
    }

#if UNITY_EDITOR
    private IEnumerator SimulateRewardInEditor(Action<bool> callback)
    {
        isPlayingReward = true;
        Debug.Log("[广告] 编辑器环境：模拟观看激励视频 0.6 秒");
        // 用 Realtime，避免游戏暂停（timeScale = 0）时卡住
        yield return new WaitForSecondsRealtime(0.6f);
        isPlayingReward = false;
        callback?.Invoke(true);
    }
#endif

    #endregion

    #region 评价 / 配置

    public void Rate()
    {
        Debug.Log("[SDK] Rate 未接入抖音评分");
    }

    /// <summary>读远端配置：抖音侧没有下发通道，直接返回默认值</summary>
    public int GetConfigInt(string name, int defaultValue)
    {
        return defaultValue;
    }

    public string GetConfigString(string name, string defaultValue)
    {
        return defaultValue;
    }

    #endregion
}
