using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

//#if TickTok
using TTSDK;
using TTSDK.UNBridgeLib.LitJson;

/*
 * 抖音平台广告
 *
 * 【重要：广告回调里禁止调用任何 TT 接口】
 * 抖音 SDK 的回调（OnClose / OnLoad / OnError）是由 JS 侧通过 SendMessage 打进 Unity 的，
 * 触发时函数栈还停在 BridgeCore.HandleMsgFromNative 里。此时如果再去调 TT.Destroy / TT.Create /
 * Load / Show，JS 会同步把事件再打回 Unity，Unity 就会判定 PlayerLoop 被递归调用并抛出：
 *     "An abnormal situation has occurred: the PlayerLoop internal function has been called recursively."
 * 客户端表现为卡死或直接退出，日志里还伴随 "There is No Api Named[onError]"。
 * 因此本类所有回调只做两件事：① 记录结果 / 派发业务回调；② 置一个待重建设记。
 * 真正的 Destroy / Create 统一交给 Tick()（由 AdManager.Update 每帧驱动）在下一帧执行。
 */
public class TikTokPlatform : IAdPlatform
{
    /// <summary>
    /// 是否向第三方（ecpm.xxhygames.com）上报 openid/机型等数据做 ECPM 与转化回传。
    /// 默认关闭：上面报会把用户信息发到外部服务器，抖音审核和隐私政策里必须申报，
    /// 确认是自己的后台、且已在上架材料里写明后再改成 true。
    /// </summary>
    public static bool EnableRemoteTracking = false;

    // 小游戏ID
    private readonly string miniAppid;

    // 激励视频
    private TTRewardedVideoAd rewardedVideoAd = null;
    private string videoAdId = "";
    private Action onRewardSuccess;
    private Action<string> onRewardFail;
    private float prevTimeScale = 1f;

    // 插屏广告
    private TTInterstitialAd interAdIns;
    private string interAdId = "";
    private float moduleStartTime;
    private float lastShowTime;

    // —— 延迟工作队列（见文件头注释）——
    private bool interCreatePending;
    private bool rewardCreatePending;
    private float nextInterCreateTime;
    private float nextRewardCreateTime;
    // 回调里不能直接 Destroy，先把实例挪到这里，下一帧在 Tick() 里销毁，避免 JS 对象泄漏
    private TTRewardedVideoAd rewardAdToDestroy;

    // 创建失败后的退避时间：避免「创建 -> 失败 -> 立刻重建 -> 再失败」每帧刷屏
    private const float CreateFailCooldown = 8f;

    // 埋点
    private readonly string ecpmURL = "https://ecpm.xxhygames.com/openid/openlog/insertlog";  // ECPM后台地址
    private readonly string conversionURL = "https://analytics.oceanengine.com/api/v2/conversion";   // 巨量引擎API接口

    private TTSystemInfo systemInfo;

    public TikTokPlatform(string appId, string videoAdId, string interAdId)
    {
        this.miniAppid = appId ?? "";
        this.videoAdId = videoAdId;
        this.interAdId = interAdId;
        if (string.IsNullOrEmpty(this.miniAppid))
        {
            // AppID 只用于 ECPM/转化回传，广告本身按广告位 ID 播放，不影响收益流程。
            Debug.Log("[抖音广告] 未填写小游戏 AppID，广告可正常播放，仅埋点上报不可用");
        }
        else if (EnableRemoteTracking && !this.miniAppid.EndsWith("07"))
        {
            // 只有开启回传时才需要 AppID 格式校验，否则这条警告纯属噪音
            Debug.LogWarning($"[抖音广告] AppID「{this.miniAppid}」格式可能不匹配回传接口，广告播放不受影响");
        }

        if (EnableRemoteTracking)
        {
            try
            {
                this.Login();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[抖音广告] 埋点初始化失败（不影响广告）：{e.Message}");
            }
        }

        // 广告实例不在这里创建：构造发生在 AdManager.Start()，虽然也在 PlayerLoop 内，
        // 但统一走 Tick() 可以保证「创建」永远只在一个确定的位置发生，出问题好定位。
        this.interCreatePending = true;
        this.rewardCreatePending = true;

        moduleStartTime = Time.realtimeSinceStartup;
        lastShowTime = -30f;
    }


    #region 延迟工作（每帧由 AdManager.Update 驱动）

    /// <summary>
    /// 每帧执行被延后的 Destroy / Create。这里是唯一允许调用 TT 接口的地方之一
    /// （另一处是 UI 触发的 ShowXxx，两者都不在 SDK 回调栈里）。
    /// </summary>
    public override void Tick()
    {
        float now = Time.realtimeSinceStartup;

        // 先回收上一支激励视频实例（回调里只标记，销毁放在这里做）
        if (this.rewardAdToDestroy != null)
        {
            try
            {
                this.rewardAdToDestroy.Destroy();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[抖音广告] 回收激励视频实例异常：{e.Message}");
            }
            this.rewardAdToDestroy = null;
        }

        if (this.interCreatePending && now >= this.nextInterCreateTime)
        {
            this.interCreatePending = false;
            this.CreateInterstitialAd();
        }

        if (this.rewardCreatePending && now >= this.nextRewardCreateTime)
        {
            this.rewardCreatePending = false;
            this.CreateRewardedVideoAd();
        }
    }

    #endregion


    #region 插屏广告

    /// 创建并播放插屏广告，在广告模块启动15s内不允许展示插屏广告，在任何地方调用API.GetStarkAdManager，就会启动广告模块
    /// 两个插屏广告展示间隔不能少于30s
    /// 插屏广告支持多实例。简单回调设置，插屏广告完成和错误的回调函数
    /// 插屏广告实例只支持展示一次，出现加载错误，或 展示成功，点击关闭按钮或视频广告外的其他地方，广告实例都会自动销毁。下一次需再次创建。
    /// 提供接口可以手动销毁
    /// 错误码由sdk传出，原因参考
    /// https://microapp.bytedance.com/docs/zh-CN/mini-game/develop/open-capacity/ads/tt-create-interstitial-ad
    public override void ShowInterstitialAd(string AdId)
    {
        Debug.Log("播放插屏广告");

        // 广告位变化时只记下来，等实例自然消耗完再按新广告位重建。
        // 原来这里会立刻 Destroy 旧实例：由 UI 每帧随机取广告位时，会造成频繁销毁 +
        // 重建，JS 侧还没清理干净就又发事件回来，正是 "No Api Named[onError]" 的来源之一。
        if (!string.IsNullOrEmpty(AdId) && this.interAdId != AdId)
        {
            this.interAdId = AdId;
        }

        float now = Time.realtimeSinceStartup;
        if (now - moduleStartTime < 15f)
        {
            Debug.LogWarning("广告模块启动15秒内不能展示插屏广告");
            return;
        }
        if (now - lastShowTime < 30f)
        {
            float remainingTime = 30f - (now - lastShowTime);
            Debug.LogWarning($"两次插屏广告展示间隔需大于30秒，剩余时间: {remainingTime:F1} 秒");
            return;
        }

        if (interAdIns == null)
        {
            // 不在 UI 点击这一帧创建，交给 Tick()，避免与 UI 动画/弹窗同帧操作广告实例
            this.interCreatePending = true;
            this.nextInterCreateTime = now + 0.5f;
            Debug.LogWarning("插屏广告尚未就绪，本次跳过，已安排下一帧重新加载");
            return;
        }

        bool loaded = false;
        try
        {
            loaded = interAdIns.IsLoaded();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[抖音广告] 查询插屏状态异常：{e.Message}");
        }

        if (!loaded)
        {
            Debug.LogWarning("插屏广告尚未加载完成，本次跳过");
            return;
        }

        try
        {
            interAdIns.Show();
            lastShowTime = now;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[抖音广告] 展示插屏异常：{e.Message}");
        }
    }

    private void CreateInterstitialAd()
    {
        if (interAdIns != null)
        {
            return;
        }

        try
        {
            var ins = TT.CreateInterstitialAd(new CreateInterstitialAdParam { InterstitialAdId = this.interAdId });
            if (ins == null)
            {
                throw new Exception("TT.CreateInterstitialAd 返回 null");
            }

            interAdIns = ins;

            ins.OnClose += () =>
            {
                // ⚠ 回调栈内：只置空 + 标记重建，不调用 Destroy / Create / Load
                Debug.Log("插屏广告关闭");
                // 关闭后 SDK 已自行销毁该实例，手动 Destroy 反而会打到一个失效对象上
                interAdIns = null;
                interCreatePending = true;
                nextInterCreateTime = Time.realtimeSinceStartup + 1f;
                this.SendGameAddiction();
            };
            ins.OnLoad += () => Debug.Log("插屏广告加载完成");
            ins.OnError += (code, message) =>
            {
                // ⚠ 回调栈内：同上，不销毁也不重建
                Debug.LogWarning($"插屏广告异常 ： {code}  {message}");
                interAdIns = null;
                interCreatePending = true;
                nextInterCreateTime = Time.realtimeSinceStartup + CreateFailCooldown;
            };

            ins.Load();
        }
        catch (Exception e)
        {
            interAdIns = null;
            // 创建/绑定失败：退避后重试，绝不在这里循环重试
            interCreatePending = true;
            nextInterCreateTime = Time.realtimeSinceStartup + CreateFailCooldown;
            Debug.LogWarning($"[抖音广告] 创建插屏失败，{CreateFailCooldown:0}秒后重试：{e.Message}");
        }
    }

    #endregion


    #region 侧边栏

    public override void NavigateToScene(Action onSuccess, Action<string> onFail)
    {
        var data = new JsonData { ["scene"] = "sidebar" };
        TT.NavigateToScene(data,
            () =>
            {
                Debug.Log("侧边栏唤起成功");
                onSuccess?.Invoke();
            },
            () => { },
            (errCode, errMsg) =>
            {
                onFail?.Invoke(errMsg);
                Debug.LogError($"侧边栏显示异常:{errCode}, {errMsg}");
            });
    }

    #endregion

    #region 激励视频
    public override void ShowRewardedVideoAd(string videoAdId, Action onSuccess, Action<string> onFail)
    {
        Debug.Log("播放激励视频广告");
        this.prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0; // 看广告需要暂停游戏

        // 广告位发生变化时必须重建实例，否则会继续播旧的广告位
        // 这里由 UI 点击进入，不在 SDK 回调栈里，可以安全销毁
        bool needRecreate = rewardedVideoAd != null && this.videoAdId != videoAdId;
        this.videoAdId = videoAdId;
        onRewardSuccess = onSuccess;
        onRewardFail = onFail;

        if (needRecreate)
        {
            this.DelRewardedVideoAd();
        }

        if (rewardedVideoAd == null)
        {
            // 实例还没建好（首帧或刚被重建）：先算失败，避免 UI 卡在“正在播放”
            // 同时把创建排到下一帧，下次点击就能正常播
            this.rewardCreatePending = true;
            this.nextRewardCreateTime = Time.realtimeSinceStartup + 0.5f;

            var fail = onRewardFail;
            this.RestoreTimeScale();
            Debug.LogWarning("[抖音广告] 激励视频尚未就绪，本次跳过");
            fail?.Invoke("激励视频正在准备，请稍后再点");
            return;
        }

        try
        {
            rewardedVideoAd.Show();
        }
        catch (Exception e)
        {
            Debug.LogError($"[抖音广告] 展示激励视频异常：{e.Message}");
            var fail = onRewardFail;
            this.RestoreTimeScale();
            rewardCreatePending = true;
            nextRewardCreateTime = Time.realtimeSinceStartup + CreateFailCooldown;
            fail?.Invoke("激励视频展示失败");
        }
    }

    private void RestoreTimeScale()
    {
        onRewardSuccess = null;
        onRewardFail = null;
        Time.timeScale = prevTimeScale <= 0f ? 1f : prevTimeScale;
    }

    private void CreateRewardedVideoAd()
    {
        if (rewardedVideoAd != null)
        {
            return;
        }

        try
        {
            var ad = TT.CreateRewardedVideoAd(new CreateRewardedVideoAdParam() { AdUnitId = videoAdId });
            if (ad == null)
            {
                throw new Exception("TT.CreateRewardedVideoAd 返回 null");
            }

            rewardedVideoAd = ad;

            ad.OnClose += (ended, count) =>
            {
                // ⚠ 回调栈内：只派发结果 + 标记重建，不 Destroy / 不 Create
                Debug.Log($"是否看完广告:{ended} 次数:{count}");
                var success = onRewardSuccess;
                var fail = onRewardFail;
                this.RestoreTimeScale();

                // 播完/关闭后实例已失效：移交回收队列，销毁和重建都留给 Tick()
                rewardAdToDestroy = rewardedVideoAd;
                rewardedVideoAd = null;
                rewardCreatePending = true;
                nextRewardCreateTime = Time.realtimeSinceStartup + 1f;

                if (ended)
                {
                    success?.Invoke();
                    this.SendGameAddiction();
                }
                else
                {
                    Debug.Log("广告未看完，不发放奖励");
                    fail?.Invoke("广告未看完");
                }
            };
            ad.OnError += (errorCode, errorMessage) =>
            {
                // ⚠ 回调栈内：同上
                rewardAdToDestroy = rewardedVideoAd;
                rewardedVideoAd = null;
                rewardCreatePending = true;
                nextRewardCreateTime = Time.realtimeSinceStartup + CreateFailCooldown;

                var fail = onRewardFail;
                this.RestoreTimeScale();
                Debug.LogError($"激励视频错误 errorCode: {errorCode}, message: {errorMessage}");
                fail?.Invoke(string.IsNullOrEmpty(errorMessage) ? $"广告加载失败（{errorCode}）" : errorMessage);
            };
        }
        catch (Exception e)
        {
            rewardedVideoAd = null;
            rewardCreatePending = true;
            nextRewardCreateTime = Time.realtimeSinceStartup + CreateFailCooldown;
            Debug.LogError($"[抖音广告] 创建激励视频异常：{e.Message}");
        }
    }

    private void DelRewardedVideoAd()
    {
        try
        {
            rewardedVideoAd?.Destroy();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[抖音广告] 销毁激励视频实例异常：{e.Message}");
        }
        rewardedVideoAd = null;
    }

    #endregion


    #region 埋点

    private void Login()
    {
        // 1.获取系统信息
        systemInfo = TT.GetSystemInfo();
        if (systemInfo?.system == null)
            return;

        // 2.登录-获取临时登录凭证 
        TT.Login(this.onLoginSuccess, (errMsg) =>
        {
            Debug.LogError("登录失败:" + errMsg);
        }, true);
        // 3.初始化埋点
        this.InitMaidian();
    }

    private void onLoginSuccess(string code, string anonymousCode, bool isLogin)
    {
        // 2.1获取用户的基本信息
        TT.GetUserInfo((ref TTUserInfo scUserInfo) => this.onGetUserInfo(ref scUserInfo, code, anonymousCode),
            (msg) =>
            {
                Debug.LogError($"用户信息获取失败: {msg}");
            });
    }

    private void onGetUserInfo(ref TTUserInfo scUserInfo, string code, string anonymousCode)
    {
        // 2.2向ECPM后台上传设备信息
        Debug.Log(scUserInfo);
        AdManager.Instance.StartCoroutine(this.SendOpenIdLog(
            miniAppid, scUserInfo.nickName, code, anonymousCode, systemInfo, (success, res) =>
            {
                if (success && res.d != null && res.d.user != null && !string.IsNullOrEmpty(res.d.user.openid))
                {
                    string useropenid = res.d.user.openid;
                    Debug.Log("openidlog==succ== " + res);
                    string currentDate = DateTime.UtcNow.ToString("o");
                    PlayerPrefs.SetString(miniAppid + TT.GetSystemInfo().model, currentDate);
                }
                else
                {
                    Debug.Log("openidlog==fail== " + res);
                }
            }));
    }

    private IEnumerator SendOpenIdLog(string appid, string nickName, string code, string anonymousCode, TTSystemInfo sysinfores, Action<bool, OpenIdResponse> callback)
    {
        var query = $"?appid={Uri.EscapeDataString(appid)}" +
                    $"&nickName={Uri.EscapeDataString(nickName)}" +
                    $"&code={Uri.EscapeDataString(code)}" +
                    $"&anonymousCode={Uri.EscapeDataString(anonymousCode)}" +
                    $"&system={Uri.EscapeDataString(sysinfores.system)}" +
                    $"&platform={Uri.EscapeDataString(sysinfores.platform)}" +
                    $"&brand={Uri.EscapeDataString(sysinfores.brand)}" +
                    $"&modelx={Uri.EscapeDataString(sysinfores.model)}" +
                    $"&version={Uri.EscapeDataString(sysinfores.ttVersion)}" +
                    $"&SDKVersion={Uri.EscapeDataString(sysinfores.sdkVersion)}" +
                    $"&appName={Uri.EscapeDataString(sysinfores.hostName)}";

        var www = UnityWebRequest.Get(this.ecpmURL + query);
        yield return www.SendWebRequest();
        if (www.result == UnityWebRequest.Result.ConnectionError || www.result == UnityWebRequest.Result.ProtocolError)
        {
            Debug.Log("openidlog==fail== " + www.error);
            callback(false, null);
        }
        else
        {
            try
            {
                var response = JsonUtility.FromJson<OpenIdResponse>(www.downloadHandler.text);
                callback(true, response);
            }
            catch (Exception ex)
            {
                Debug.LogError("SendOpenIdLog ERROR：" + ex.Message);
                callback(false, null);
            }
        }
    }

    private void InitMaidian()
    {
        // 3.1获取小游戏启动时的参数
        var launchOptions = TT.GetLaunchOptionsSync();
        Debug.Log($"小游戏启动参数: {launchOptions}");
        if (launchOptions == null || launchOptions.Query == null || !launchOptions.Query.ContainsKey("ad_params"))
        {
            Debug.LogWarning($"小游戏:{miniAppid}没添加埋点参数");
            return;
        }

        string decodedString = Uri.UnescapeDataString(launchOptions.Query["ad_params"]);
        AdParamsData jsonval = JsonUtility.FromJson<AdParamsData>(decodedString);
        string clickid = jsonval?.log_extra?.clickid;
        if (string.IsNullOrEmpty(clickid))
        {
            Debug.LogWarning($"小游戏:{miniAppid}没点击事件埋点");
            return;
        }

        Debug.Log($"clickid: {clickid}");
        PlayerPrefs.SetString(miniAppid + "ClickId", clickid);
        if (!CanClaimReward(miniAppid + "Active"))
        {
            Debug.LogWarning($"小游戏:{miniAppid}奖励已领取，无法重复领取");
            return;
        }

        // 3.2 API上报激活数据
        long timenow = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        AdManager.Instance.StartCoroutine(SendConversionRequest(
            "active", clickid, timenow,
            (success, response) =>
            {
                Debug.Log($"激活埋点事件==={(success ? "success" : "fail")}");
                Debug.Log($"激活结果={response}");
            }
        ));
        string currentDate = DateTime.UtcNow.ToString("o");
        PlayerPrefs.SetString(miniAppid + "Active", currentDate);
    }

    /*是否允许领取奖励*/
    private bool CanClaimReward(string key)
    {
        string lastClaimDateStr = PlayerPrefs.GetString(miniAppid + key);
        if (string.IsNullOrEmpty(lastClaimDateStr))
        {
            return true;
        }

        if (!DateTime.TryParse(lastClaimDateStr, out DateTime lastClaimDate))
        {
            return true;
        }
        DateTime oneMonthAgo = DateTime.Now.AddMonths(-1);
        return lastClaimDate < oneMonthAgo;
    }

    /// <summary>
    /// API上报关键行为
    /// </summary>
    private void SendGameAddiction()
    {
        string clickid = PlayerPrefs.GetString(miniAppid + "ClickId");
        if (string.IsNullOrEmpty(clickid))
        {
            Debug.LogWarning($"小游戏:{miniAppid}没点击事件埋点");
            return;
        }

        long timenow = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        AdManager.Instance.StartCoroutine(SendConversionRequest(
                "game_addiction", clickid, timenow,
                (success, response) =>
                {
                    Debug.Log($"埋点事件===={(success ? "success" : "fail")}");
                    Debug.Log($"关键行为结果={response}");
                }
            ));
        Debug.Log("已触发激活埋点");
    }

    /// <summary>
    /// 转化回传 API
    /// </summary>
    /// <param name="eventType">回传的事件：</param>
    /// <param name="clickid">clickid 参数</param>
    /// <param name="timestamp">事件发生的毫秒级时间戳</param>
    /// <param name="callback"></param>
    /// https://event-manager.oceanengine.com/docs/8650/app_api_docs
    /// <returns></returns>
    public IEnumerator SendConversionRequest(string eventType, string clickid, long timestamp, Action<bool, string> callback)
    {
        var data = new ConversionData
        {
            event_type = eventType,
            context = new Context { ad = new Ad { callback = clickid } },
            timestamp = timestamp
        };

        string json = JsonUtility.ToJson(data);
        byte[] postData = System.Text.Encoding.UTF8.GetBytes(json);

        Dictionary<string, string> headers = new Dictionary<string, string>();
        headers.Add("Content-Type", "application/json");

        using var www = new UnityWebRequest(conversionURL, "POST");
        www.uploadHandler = new UploadHandlerRaw(postData);
        www.downloadHandler = new DownloadHandlerBuffer();
        foreach (var header in headers)
        {
            www.SetRequestHeader(header.Key, header.Value);
        }
        yield return www.SendWebRequest();
        if (www.result == UnityWebRequest.Result.ConnectionError || www.result == UnityWebRequest.Result.ProtocolError)
        {
            callback(false, www.error);
        }
        else
        {
            callback(true, www.downloadHandler.text);
        }
    }
    public override void ShareGame(Action<bool> callBack)
    {
        // 通用分享
        JsonData shareJson = new JsonData();
        shareJson["channel"] = "video";
        shareJson["title"] = "Some Title";
        shareJson["extra"] = new JsonData();
        shareJson["extra"]["videoPath"] = "/xxx/xxx.mp4";//录屏分享的话，路径是 OnRecordComplete 拿到的路径
        JsonData videoTopics = new JsonData();
        videoTopics.SetJsonType(JsonType.Array);
        videoTopics.Add("Some Topic1");
        videoTopics.Add("Some Topic2");
        shareJson["extra"]["videoTopics"] = videoTopics;
        shareJson["extra"]["hashtag_list"] = videoTopics;

        Debug.Log($"ShareAppMessageBtnClicked jsonData: {videoTopics.ToJson()}");
        TT.ShareAppMessage(videoTopics, (data) =>
        {
            callBack?.Invoke(true);
            Debug.Log($"ShareAppMessage success: {videoTopics.ToJson()}");//
        },
            (errMsg) =>
            {
                callBack?.Invoke(false);
                Debug.Log($"ShareAppMessage failed: {errMsg}");
            },
            () =>
            {
                callBack?.Invoke(false);
                Debug.Log($"ShareAppMessage cancel");
            });
    }

    #endregion
}


/// <summary>
/// 兜底：接管抖音容器向 Unity 上报的 onError 通道。
///
/// 【为什么需要它】
/// 容器（tmg-core.js / index.js）会把页面里的 JS 异常通过
///     unityInstance.SendMessage(go, "HandleMsgFromNative", {"api":"onError", ...})
/// 打进 Unity，最终落到 TTSDK 的 BridgeCore.HandleNativeCall 里按 api 名查表。
/// 而 TTSDK 的桥接表里**根本没有注册 onError 这个 api**，于是每次都打印：
///     There is No Api Named[onError],Are you had registered?
/// 这条 warning 又会进 console，被容器的错误钩子再当成一次错误上报回来 —— 自激循环。
/// 循环几轮后 Unity 会检测到重入并抛：
///     An abnormal situation has occurred: the PlayerLoop internal function has been called recursively.
///
/// 【做法】
/// 用 TTSDK 公开的 UNBridge.RegisterAPI 在桥接表里补一个 onError 的空实现，
/// 让 HandleNativeCall 能查到这个 api，警告就不会再打印，循环被掐断。
/// 注意：OnCall 里绝对不能打 LogWarning/LogError（那会再次进 console 触发上报），
/// 只能完全静默，最多用 Debug.Log 留一次痕。
/// </summary>
internal class ContainerOnErrorBridge : TTSDK.UNBridgeLib.IBridgeAPI
{
    private static int s_hit;
    private static bool s_installed;

    /// <summary>
    /// 尽早安装：放在 RuntimeInitializeOnLoadMethod 里，比 BootLoader / AdManager.Start 都早。
    /// 晚装的话启动阶段（加载配置、建 UI）里任何一条 JS 异常都还会走一遍
    /// "No Api Named[onError]" 自激循环，一旦循环起来就再也停不下来了。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInstall()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        Install();
#endif
    }

    public static void Install()
    {
        if (s_installed) return;
        try
        {
            global::UNBridge.RegisterAPI("onError", new ContainerOnErrorBridge());
            s_installed = true;
            Debug.Log("[抖音广告] 已接管容器 onError 通道");
        }
        catch (Exception e)
        {
            // 用 Log 而不是 LogWarning：这一步在启动阶段，万一失败也不能反过来给容器送一次上报
            Debug.Log("[抖音广告] 接管 onError 通道失败（忽略）：" + e.Message);
        }
    }

    public void OnCall(TTSDK.UNBridgeLib.UNBridgeContext context, TTSDK.UNBridgeLib.LitJson.JsonData data)
    {
        // 本方法是从 JS 侧同步回调进来的：一旦抛异常会直接冒泡到 JS 的 __onerror__，
        // 再 SendMessage 打回 Unity，立刻变成 PlayerLoop 递归。所以整体包一层 try。
        try
        {
            // 只留一次痕，之后彻底静默
            if (System.Threading.Interlocked.Increment(ref s_hit) == 1)
            {
                Debug.Log("[抖音容器] onError 通道已接管，后续同类上报静默处理");
            }
        }
        catch
        {
            // 绝不能在这里再打日志
        }
    }
}

//#endif
