using System;
using System.Collections;
using UnityEngine;

public class ConfigFileManager : MonoBehaviour
{
    public static ConfigFileManager Instance;
    public bool isDone;
    [Header("CSV configs")]
    [SerializeField] private CircleTypeConfig circleConfig;
    [SerializeField] private PriceConfig priceConfig;
    [SerializeField] private ShopConfig shopConfig;
    [SerializeField] private ItemConfig itemConfig;
    [SerializeField] private DailyRewardConfig dailyConfig;
    [SerializeField] private SpinConfig spinConfig;
    [Header("Factory")]
    [SerializeField] private SoundFactory soundFactory;


    public CircleTypeConfig CircleConfig { get => circleConfig; }
    public PriceConfig PriceConfig { get => priceConfig; }
    public ShopConfig ShopConfig { get => shopConfig; }
    public ItemConfig ItemConfig { get => itemConfig; }
    public DailyRewardConfig DailyRewardConfig { get => dailyConfig; }
    public SpinConfig SpinConfig { get => spinConfig; }
    public SoundFactory SoundFactory { get => soundFactory; }
    private void Awake()
    {
        Instance = this;
    }

    public void Init(Action callback)
    {
        Debug.Log("(BOOT) // INIT CONFIG");
        StartCoroutine(WaitInit(callback));
    }

    IEnumerator WaitInit(Action callback)
    {
        isDone = false;
        circleConfig = LoadAsset<CircleTypeConfig>("Config/CircleTypeConfig");
        yield return WaitLoaded(() => circleConfig != null, "Config/CircleTypeConfig");
        priceConfig = LoadAsset<PriceConfig>("Config/PriceConfig");
        yield return WaitLoaded(() => priceConfig != null, "Config/PriceConfig");
        shopConfig = LoadAsset<ShopConfig>("Config/ShopConfig");
        yield return WaitLoaded(() => shopConfig != null, "Config/ShopConfig");
        itemConfig = LoadAsset<ItemConfig>("Config/ItemConfig");
        yield return WaitLoaded(() => itemConfig != null, "Config/ItemConfig");
        dailyConfig = LoadAsset<DailyRewardConfig>("Config/DailyRewardConfig");
        yield return WaitLoaded(() => dailyConfig != null, "Config/DailyRewardConfig");
        spinConfig = LoadAsset<SpinConfig>("Config/SpinConfig");
        yield return WaitLoaded(() => spinConfig != null, "Config/SpinConfig");

        // SoundFactory 只作为「可选」的数值覆盖来源：它在 IL2CPP/WebGL 构建里读不出来，
        // 但音效已改为 Resources 按路径加载（见 SoundManager），所以这里不再等待、不再报错，
        // 也不会因为等它超时把启动流程拖住 5 秒。
        soundFactory = Resources.Load<SoundFactory>("Factory/SoundFactory");
        if (soundFactory != null)
        {
            Debug.Log("[Config] SoundFactory 已加载，将使用其中的音效时长配置");
        }
        else
        {
            Debug.Log("[Config] SoundFactory 未加载，音效使用内置表（正常现象，不影响播放）");
        }

        // 无论 factory 是否可用，音效系统都要初始化
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.Init();
        }
        Debug.Log("(BOOT) // INIT CONFIG DONE");
        yield return null;
        isDone = true;
        callback?.Invoke();
    }

    /// <summary>
    /// 用泛型版 Resources.Load 加载配置。
    /// 必须用 Resources.Load&lt;T&gt; 而不是 (Resources.Load(path) as T)：
    /// 泛型实例化会让 IL2CPP 在剥离阶段把该类型判定为"被引用"，
    /// 而 as 转换是运行时类型判断，链接器看不到，类型会被裁掉（本项目 SoundFactory 就栽在这）。
    /// </summary>
    private T LoadAsset<T>(string path) where T : ScriptableObject
    {
        T asset = Resources.Load<T>(path);
        if (asset == null)
        {
            // 用 Warning 而不是 Error：Error 会进 console.error，抖音容器会把它当作
            // JS 异常再回传一次，容易引出无谓的桥接噪音
            Debug.LogWarning($"[Config] 加载失败：{path}（资源不存在，或类型被代码剥离）");
        }
        return asset;
    }

    /// <summary>
    /// 等待资源加载，超时后放弃（原实现用 WaitUntil 无超时，一旦加载失败会永久卡在启动流程）
    /// </summary>
    private IEnumerator WaitLoaded(Func<bool> condition, string label)
    {
        const float timeout = 5f;
        float elapsed = 0f;
        while (!condition() && elapsed < timeout)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        if (!condition())
        {
            Debug.LogWarning($"[Config] 加载超时或失败：{label}");
        }
    }
}
