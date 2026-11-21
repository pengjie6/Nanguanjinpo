using System;
using UnityEngine;

/// <summary>
/// WebGL / 抖音小游戏：把 Unity 侧的 Warning、Error、Exception 全部降级成普通 Log。
///
/// 【为什么必须这么做】
/// 抖音容器（tmg-core.js）自己接管了 console.error / console.warn：
///     Unity 打一条 Warning/Error
///       → WebGLPrintfConsolev → console.error/warn
///       → 容器 __onerror__ / cp / up / _c.emit
///       → unityInstance.SendMessage("HandleMsgFromNative", {"api":"onError"})
///       → 此刻 wasm 还在 PlayerLoop 里，Unity 检测到重入
///       → 打印 "PlayerLoop internal function has been called recursively"
///       → 这条又是 Error → console.error → 回到第一步（自激死循环）
///
/// 也就是说：只要游戏里任何一处 Debug.LogError / Debug.LogWarning 被触发，
/// 或者任何一次未捕获异常被打印，抖音里就会滚成几百条 PlayerLoop 递归报错。
/// 这类日志本身不影响玩法，真正致命的是它触发的那条回灌链。
///
/// 【做法】
/// 换掉 Debug.unityLogger.logHandler：凡是 Error / Assert / Exception / Warning，
/// 一律以 LogType.Log 交给原处理器，于是只走 console.log，容器不会当成错误事件上报，
/// 循环从源头断掉。文字内容原样保留（前缀 [已降级] 便于检索），不影响排查。
///
/// 只在 WebGL 真机包生效，编辑器里一切照旧。
/// </summary>
public class WebGLLogGuard : ILogHandler
{
    private static ILogHandler s_default;
    private static bool s_installed;

    /// <summary>是否真的装了守卫（编辑器下为 false，方便其它地方判断）</summary>
    public static bool Installed => s_installed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (s_installed) return;

        s_default = Debug.unityLogger.logHandler;
        if (s_default == null) return;

        Debug.unityLogger.logHandler = new WebGLLogGuard();
        s_installed = true;
        Debug.Log("[日志守卫] 已接管 Error/Warning，统一降级为普通日志（避免容器错误回灌）");
#endif
    }

    public void LogFormat(LogType logType, UnityEngine.Object context, string format, params object[] args)
    {
        if (s_default == null)
        {
            return;
        }

        if (logType == LogType.Log)
        {
            s_default.LogFormat(logType, context, format, args);
            return;
        }

        // Warning / Error / Assert → 统一按 Log 输出，只走 console.log
        string tag = logType == LogType.Warning ? "[警告] " : "[错误] ";
        s_default.LogFormat(LogType.Log, context, tag + format, args);
    }

    public void LogException(Exception exception, UnityEngine.Object context)
    {
        if (s_default == null || exception == null)
        {
            return;
        }

        // 异常同样降级：console.log 一条完整堆栈，不触发容器上报
        s_default.LogFormat(LogType.Log, context, "[异常] {0}", exception.ToString());
    }
}
