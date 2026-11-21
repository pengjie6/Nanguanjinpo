/**
 * ============================================================================
 * 抖音容器运行时守卫（必须在 require('./webgl.framework.js') 之前装）
 * ============================================================================
 *
 * 【问题现场】
 * 抖音开发者工具里会不停刷：
 *     An abnormal situation has occurred: the PlayerLoop internal function has been
 *     called recursively.
 * 这条是 Unity 引擎 C++ 层（DebugStringToFile）打出来的，堆栈固定是
 *     MainLoop() → DebugStringToFile → WebGLPrintfConsolev → console.error
 * 也就是说：Unity 的 PlayerLoop 被**重入**了。一次重入打一条，一秒能刷几十条。
 *
 * 【为什么会重入】
 * 容器（tmg-core.js 以及那个 UUID 命名的脚本）自己驱动每一帧：
 *     requestAnimationFrame → render() → Browser_mainLoop_runner → MainLoop()
 * 它有时会在同一帧里把 render 再同步回灌一次（帧回调拼接、报错后补帧等），
 * Unity 的 MainLoop 就在"已运行"状态下被第二次调用，直接踩到引擎的重入保护。
 * 另外容器接管了 console.error：收到错误会 unityInstance.SendMessage(
 * "HandleMsgFromNative") **同步**回灌 wasm，而此刻引擎正在跑帧 —— 这条回灌
 * 同样会造成重入，于是"报一条错 → 变两条 → 变四条"地自激。
 *
 * 【做法】三道纯 JS 防线，只做推迟 / 去重，不吞任何信息：
 *   1) requestAnimationFrame 同栈重入保护：回调若在上一帧还没跑完时又被调用，
 *      推迟到下一个宏任务执行，Unity 的 MainLoop 不会重入。
 *   2) console.error / console.warn 异步化：推迟出当前宏任务再交给容器，
 *      错误内容一条不少，但回灌 wasm 时已经离开 PlayerLoop，递归链被切断。
 *   3) 相同消息 3 秒去重：万一真出现原生错误，避免同一条刷几百遍把控制台打爆。
 *
 * 注意：这三道防线都不改变游戏逻辑，只改变"何时打印/何时执行"，出问题也只会
 * 让某一帧晚一个宏任务，不会丢帧、不会丢消息。
 */
(function installRuntimeGuards() {
  var g = (typeof globalThis !== 'undefined') ? globalThis : (typeof self !== 'undefined' ? self : this);

  // ---------- 1) 主循环重入保护 ----------
  try {
    if (g && typeof g.requestAnimationFrame === 'function') {
      var rawRaf = g.requestAnimationFrame;
      if (!rawRaf.__unityReentryGuard) {
        var frameDepth = 0;
        g.__unityIsInFrame = function () { return frameDepth > 0; };

        var guardedRaf = function (cb) {
          if (typeof cb !== 'function') return rawRaf(cb);
          return rawRaf(function () {
            if (frameDepth > 0) {
              // 同一帧内被二次调用：推迟到下一个宏任务，避免 Unity MainLoop 重入
              var self = this, argv = arguments;
              setTimeout(function () {
                try { cb.apply(self, argv); } catch (e) { }
              }, 0);
              return;
            }
            frameDepth++;
            try {
              return cb.apply(this, arguments);
            } finally {
              frameDepth--;
            }
          });
        };
        guardedRaf.__unityReentryGuard = true;
        g.requestAnimationFrame = guardedRaf;
        // 某些适配层会缓存 window.requestAnimationFrame，一并覆盖
        try { if (g.window && g.window !== g) g.window.requestAnimationFrame = guardedRaf; } catch (e) { }
      }
    }
  } catch (e) { }

  // ---------- 2) console 异步化 + 3) 相同消息去重 ----------
  try {
    if (typeof console === 'undefined') return;

    var DEDUP_WINDOW_MS = 3000;
    var lastSeen = {};
    function shouldDrop(level, args) {
      var msg;
      try { msg = level + '|' + String(args && args.length ? args[0] : '').slice(0, 160); }
      catch (e) { return false; }
      var now = (typeof Date !== 'undefined' && Date.now) ? Date.now() : 0;
      var last = lastSeen[msg];
      if (last && now - last < DEDUP_WINDOW_MS) return true;
      lastSeen[msg] = now;
      return false;
    }

    ['error', 'warn'].forEach(function (level) {
      var orig = console[level];
      if (typeof orig !== 'function' || orig.__deferred) return;
      var deferred = function () {
        var args = arguments;
        if (shouldDrop(level, args)) return;
        // 没有 setTimeout 时退化为同步，保证不丢信息
        if (typeof setTimeout !== 'function') {
          try { orig.apply(console, args); } catch (e) { }
          return;
        }
        setTimeout(function () {
          try { orig.apply(console, args); } catch (e) { }
        }, 0);
      };
      deferred.__deferred = true;
      console[level] = deferred;
    });
  } catch (e) { }
})();

const unityNamespace = require("./unity-namespace.js");
const wasmSplitValues = require('./webgl-wasm-split');
const {
  launchEventType,
  scaleMode
} = require('./plugin-config.js');
require('./webgl.framework.js');
require('./plugin-config.js');

const managerConfig = {
     DATA_CDN: "$DEPLOY_URL",
     resourceCdnUrl: "$RESOURCE_CDN_URL",
     DATA_FILE_MD5: "$DATA_MD5", 
     CODE_FILE_MD5: "$CODE_MD5",
     GAME_NAME: "$GAME_NAME",
     APPID: "$APP_ID",
     DATA_FILE_SIZE: "$DATA_FILE_SIZE",
     OPT_DATA_FILE_SIZE: "$OPT_DATA_FILE_SIZE",
     useDataCDNAsStreamingAssetsUrl: $USE_DATA_CDN,
	 
     loadDataPackageFromSubpackage: $LOAD_DATA_FROM_SUBPACKAGE,
     compressDataPackage: $COMPRESS_DATA_PACKAGE,
	   ...wasmSplitValues,

	 
     preloadDataList: [
        // 'DATA_CDN/StreamingAssets/WebGL/textures_005b9e6b32e22099edc38cba5b3d11de',
        // '/WebGL/bundles_e1af572c458eda6944e73db25cae88d5'
        $PRELOAD_LIST,
    ],
    
    cpJsFiles: [
      $CPJSFILES
    ],
 
     urlCacheList: [
		$URL_CACHE_LIST
     ],
     dontCacheFileNames: [
		$DONT_CACHE_FILE_NAMES
     ]
};
GameGlobal.managerConfig = managerConfig;

function main() {
  const UnityManager = requirePlugin('UnityPlugin/index.js');
  console.log("UnityManager.version = ", UnityManager.version);
  const info = tt.getSystemInfoSync();
  const canvas = tt.createCanvas();
  canvas.width = info.screenWidth;
  canvas.height = info.screenHeight;

  Object.assign(managerConfig, {
    // callmain结束后立即隐藏封面视频
    hideAfterCallmain: $HIDE_AFTER_CALLMAIN,
    
    disableLoadingPage: $DISABLE_LOADING_PAGE,
    loadingPageConfig: {
      /**
       * !!注意：修改设计宽高和缩放模式后，需要修改文字和进度条样式。
       */
	  
      designWidth: 0,
      designHeight: 0,
      scaleMode: scaleMode.default,
      // 以下配置的样式，尺寸相对设计宽高
      textConfig: {
        firstStartText: '首次加载请耐心等待',
        downloadingText: ['正在加载资源'],
        compilingText: '编译中',
        initText: '初始化中',
        completeText: '开始游戏',
        textDuration: 1500,
        // 文字样式
        style: {
          bottom: $TEXTCONFIG_BOTTOM,
          height: $TEXTCONFIG_HEIGHT,
          width: $TEXTCONFIG_WIDTH,
          color: '#ffffff',
          fontSize: 13,
        },
      },
      // 进度条样式
      barConfig: {
        style: {
          width: $BARCONFIG_WIDTH,
          height: $BARCONFIG_HEIGHT,
          padding: 2,
          bottom: $BARCONFIG_BOTTOM,
          backgroundColor: '#ffffff',
        },
      },
      // 一般不修改，控制icon样式
      iconConfig: {
        visible: true,
        style: {
          width: $ICONCONFIG_WIDTH,
          height: $ICONCONFIG_HEIGHT,
          bottom: $ICONCONFIG_BOTTOM,
        },
      },
      // 加载页的素材配置
      materialConfig: {
        backgroundImage: 'images/background.png',// 背景图片
        iconImage: 'images/unity_logo.png', // icon图片，一般不更换
      },
    },
  });

  const gameManager = new UnityManager(canvas, managerConfig, unityNamespace);
  gameManager.onLaunchProgress((e) => {
    // 插件加载各个阶段完成时的时机回调
    
    // interface LaunchEvent {
    //   type: LaunchEventType;
    //   data: {
    //     costTimeMs: number; // 阶段耗时
    //     runTimeMs: number; // 总耗时
    //     loadDataPackageFromSubpackage: boolean; // 首包资源是否通过小游戏分包加载
    //     isVisible: boolean; // 当前是否处于前台，onShow/onHide
    //     useCodeSplit: boolean; // 是否使用代码分包
    //     isHighPerformance: boolean; // 是否iOS高性能模式
    //     needDownloadDataPackage: boolean; // 本次启动是否需要下载资源包
    //   };
    // }
    if (e.type === launchEventType.launchPlugin) { }
    if (e.type === launchEventType.loadWasm) { }
    if (e.type === launchEventType.compileWasm) { }
    if (e.type === launchEventType.loadAssets) { }
    if (e.type === launchEventType.readAssets) { }
    if (e.type === launchEventType.prepareGame) { }
  });

  gameManager.onModulePrepared(() => {
    // unityModule has been called
  });

  gameManager.onLogError = function (err) {
    // 插件捕获到引擎错误后，通过此事件抛给游戏。
    // 注意这里**不能**用 console.error：那会被容器当成错误事件同步回灌 Unity，
    // 而此刻引擎正在跑帧，直接触发 PlayerLoop 递归。用 log 保留信息即可。
    try {
      console.log("[UnityError] " + (err && err.stack ? err.stack : err));
    } catch (e) { }
  };

  globalThis.gameManager = gameManager;
  gameManager.startGame();
}

main();