using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using Random = UnityEngine.Random;


public class EndlessLevel : MonoBehaviour
{
    public static EndlessLevel Instance;
    [SerializeField] private int spriteType = 1;
    public int level;
    public int randomValue;
    public int score;
    public List<int> intQueue = new(5);
    [SerializeField] int life;
    [SerializeField] private float shakeItensity = 5f;
    [SerializeField] private float shakeTimer = 5f;
    [SerializeField]
    private bool isBomb = false;
    [SerializeField]
    private bool isUpgrade = false;
    [SerializeField] private List<CircleObject> _circles;
    public CircleObject main;
    [HideInInspector]
    public List<CircleObject> _Circles { get { return _circles; } }
    [HideInInspector]
    public bool IsBomb { get { return isBomb; } }
    [HideInInspector]
    public bool IsUpgrade { get { return isUpgrade; } }
    [HideInInspector]
    public int SpriteType { get { return spriteType; } set { spriteType = value; } }
    [HideInInspector]
    public int Life { get { return life; } }
    [HideInInspector]
    public int SetLife { set { life = value; } }

    [HideInInspector]
    public UnityEvent<bool> onTarget = new UnityEvent<bool>();

    [HideInInspector]
    public UnityEvent<bool> onCircleDropped = new UnityEvent<bool>();

    // 记录「当前绑在哪个事件对象上」，用来做去重。
    // 故意不用 UnityEvent<T>.RemoveListener：它内部会把 UnityAction<T> 强转成无参
    // UnityAction 再调基类，IL2CPP/WebGL 下这条转换会撞上
    // "null function or function signature mismatch" 把 wasm 直接打崩。
    private UnityEvent<bool> boundDropEvent;

    private void OnEnable()
    {
        onTarget.AddListener(TargetCircle);
        RebindDropEvent();
    }
    private void OnDisable()
    {
        onTarget.RemoveAllListeners();
    }
    private void OnDestroy()
    {
        // RemoveAllListeners 不涉及委托转换，是安全的；
        // Player.onCircleDropped 上本来就只挂这一个监听。
        if (boundDropEvent != null) boundDropEvent.RemoveAllListeners();
        boundDropEvent = null;
    }

    /// <summary>
    /// 重新绑定「水果已掉落」事件（幂等，靠引用比较去重）。
    ///
    /// 背景：EndlessLevel 只在 OnEnable 里把 SpawnNewAfterDrop 挂到 Player.onCircleDropped 上，
    /// 而 Player 在死亡时会被 SetActive(false)。一旦这条链断掉，
    /// 水果掉落后不再补新的一颗，爪子上就会空着、游戏卡死。
    /// 复活时显式调用本方法重绑一次，保证事件一定在线。
    /// </summary>
    public void RebindDropEvent()
    {
        if (Player.instance == null) return;
        UnityEvent<bool> evt = Player.instance.onCircleDropped;
        if (evt == null) return;

        onCircleDropped = evt;
        if (boundDropEvent == evt) return;   // 已经绑过，直接返回

        evt.AddListener(SpawnNewAfterDrop);
        boundDropEvent = evt;
        Debug.Log("[复活] 掉落事件已绑定");
    }
    public void AddCircle(CircleObject item)
    {
        _Circles.Add(item);
    }
    public void RemoveCircle(CircleObject item)
    {
        var find = _Circles.Find(c => c == item);
        _circles.Remove(find);
    }
    // Start is called before the first frame update
    private void Awake()
    {
        if (Instance == null) Instance = this;
    }
    void Start()
    {
        life = 1;
        _circles = new List<CircleObject>();
        spriteType = DataAPIController.instance.GetCurrentFruitSkin();
    }
    void SpawnNewAfterDrop(bool isDropped)
    {
        if (!isDropped) return;
        Debug.Log("SpawnNewAfterDrop");
        if (intQueue == null) intQueue = new List<int>(6);
        if (intQueue.Count == 0)
        {
            Debug.LogWarning("[水果] 掉落时队列已空，重建队列");
            RandomCircle();
            if (intQueue.Count == 0) return;
        }
        int firstInQueue = intQueue[0];
        intQueue.Remove(firstInQueue);
        main = null;
        RandomCircle();
        IngameController.instance.FirstCircle();
    }
    void TargetCircle(bool isOnTarget)
    {
        if (isBomb == false)
        {
            DisableTargetCircles();
        }
        else
        {
            EnableTargetCircles();
        }
    }
    public void LoadLevel(Action callback)
    {
        level = 0;
        RandomCircle();
        callback?.Invoke();
    }
    public void RandomCircle()
    {
        while (intQueue.Count < 6)
        {

            if (intQueue.Count == 5)
            {
                StartCoroutine(SpawnFirstCircle());
            }
            if (level > 0 && level <= 3)
            {
                randomValue = GetRandomPositiveValue(level);
                intQueue.Add(randomValue);
            }
            else if (level > 3 && level <= 8)
            {
                randomValue = GetRandomPositiveValue(level - 2);
                intQueue.Add(randomValue);
            }
            else if (level > 8)
            {
                randomValue = GetRandomPositiveValue(level / 2);
                intQueue.Add(randomValue);
            }

        }

    }
    public int FirstInQueue()
    {
        return intQueue[0];
    }
    public IEnumerator SpawnFirstCircle()
    {
        //yield return new WaitForSeconds(spawnCooldown);
        yield return new WaitUntil(() => main == null);
        yield return new WaitUntil(() => IngameController.instance.isGameOver == false);
        int first = FirstInQueue();
        main = SpawnCircle(first);
        if (main == null)
        {
            Debug.LogError($"[水果] SpawnFirstCircle 生成失败 type={first}");
            yield break;
        }
        main.GotoState(main.Spawn);
        Debug.Log("SpawmFirtCicle");
    }
    public CircleObject SpawnCircle(int i)
    {
        switch (i)
        {
            case 1:
                //Debug.Log("IN CASE 1");
                CircleObject no1 = CirclePool.instance.pool.SpawnNonGravityNext();
                no1.SetTypeID(i);
                return no1;
            case 2:
                //Debug.Log("IN CASE 2");
                CircleObject no2 = CirclePool.instance.pool.SpawnNonGravityNext();
                no2.SetTypeID(i);
                return no2;
            case 3:
                //Debug.Log("IN CASE 3");
                CircleObject no3 = CirclePool.instance.pool.SpawnNonGravityNext();
                no3.SetTypeID(i);
                return no3;
            case 4:
                //Debug.Log("IN CASE 4");
                CircleObject no4 = CirclePool.instance.pool.SpawnNonGravityNext();
                no4.SetTypeID(i);
                return no4;
            case 5:
                //Debug.Log("IN CASE 4");
                CircleObject no5 = CirclePool.instance.pool.SpawnNonGravityNext();
                no5.SetTypeID(i);
                return no5;
            case 6:
                //Debug.Log("IN CASE 4");
                CircleObject no6 = CirclePool.instance.pool.SpawnNonGravityNext();
                no6.SetTypeID(i);
                return no6;
            default:
                // 类型超出对象池支持范围（1-6）时兜底成 1，
                // 否则返回 null 会让调用方 main.GotoState 直接空引用崩溃
                Debug.LogWarning($"[水果] 类型 {i} 超出范围，回退为 1");
                return SpawnCircle(1);
        }
    }
    public void FindLargestType(int typeID)
    {
        if (typeID > level)
        {
            level = typeID;
            //Debug.Log("Updated type " + level);
        }
    }

    int GetRandomPositiveValue(int max)
    {
        double randStdNormal;
        int result;

        do
        {
            double u1 = 1.0 - Random.value;
            double u2 = 1.0 - Random.value;
            randStdNormal = Mathf.Sqrt((float)(-2.0 * Mathf.Log((float)u1))) * Mathf.Sin((float)(2.0 * Mathf.PI * u2));
            result = (int)Mathf.Round((float)(level * randStdNormal));
        } while (result <= 0 || result > max);

        return result;
    }
    public void UsingChange()
    {
        Debug.Log("Using change");
        DespawnMainCircle();
    }
    public void DespawnMainCircle()
    {
        main.DeSpawnOnBomb(() =>
        {
            onCircleDropped?.Invoke(true);
            Player.instance.canDrop = true;
            IngameController.instance.CancelItem();

        });
    }
    public void SetActiveMainCircle(bool activate)
    {
        if (main == null) return;
        Debug.Log($"SetActiveMainCircle {activate}");
        main.gameObject.SetActive(activate);

    }

    /// <summary>
    /// 复活用：强制把爪子上的水果重建出来，返回新的 main。
    ///
    /// 为什么不能只靠 UsingChange()：
    /// UsingChange → DespawnMainCircle → DeSpawnOnBomb 是一条 0.2 秒的 DOTween 异步链，
    /// 真正「补下一颗」靠的是它 OnComplete 里 Invoke 的 onCircleDropped 事件。
    /// 死亡时玩家被隐藏、事件监听被摘掉、main 也已 inactive，
    /// 这条链任意一环断掉，main 就停在「已回池的僵尸对象」上 —— 爪子看起来是空的，
    /// 而且之后再也掉不出水果，整局卡死。
    /// 这里不走那条链：作废旧引用 + 直接从队列里重新生成一颗，全部同步完成。
    /// </summary>
    public CircleObject ForceResetMainCircle()
    {
        if (Player.instance == null || CirclePool.instance == null || CirclePool.instance.pool == null)
        {
            Debug.LogWarning("[复活] Player 或对象池未就绪，无法重建手上水果");
            return null;
        }

        // ① 旧的手上水果一律作废（可能已经回池/inactive，也可能被 DOTween 缩成 0）
        CircleObject old = main;
        main = null;
        if (old != null)
        {
            old.transform.DOKill();
            RemoveCircle(old);
            old.transform.localScale = Vector3.one;
            old.gameObject.SetActive(false);
        }

        // ② 保证队列里还有可用的类型
        if (intQueue == null) intQueue = new List<int>(6);
        if (intQueue.Count == 0) RandomCircle();
        if (intQueue.Count == 0)
        {
            Debug.LogError("[复活] 水果队列为空，无法重建手上水果");
            return null;
        }

        int first = intQueue[0];
        CircleObject c = SpawnCircle(first);
        if (c == null)
        {
            Debug.LogError($"[复活] 无法为类型 {first} 生成水果");
            return null;
        }

        // ③ 复位缩放/位置，再走一次 Spawn 状态（内部会重新设 Sprite、缩放、碰撞半径）
        c.gameObject.SetActive(true);
        c.transform.DOKill();
        c.transform.localScale = Vector3.one;
        c.transform.SetPositionAndRotation(
            new Vector3(Player.instance.Pos.x, Player.instance.CircleSpawnPos.y), Quaternion.identity);
        c.GotoState(c.Spawn);
        main = c;

        // ④ 玩家手上的引用同步复位，避免第一次触摸操作到僵尸对象
        Player.instance.ClearMainCircleRef();

        Debug.Log($"[复活] 手上水果已重建 type={first}，active={c.gameObject.activeSelf}，scale={c.transform.localScale}");
        return c;
    }
    public void UsingHammer()
    {
        Player.instance.canDrop = false;
        isBomb = true;
        onTarget?.Invoke(IsBomb);
    }
    public void UsingShake()
    {
        Player.instance.canDrop = false;
        isUpgrade = true;
        AddForceForCircle();
        WallScript.Instance.SetTopWallActive(false);
        CinemachineShake.instance.gameObject.SetActive(true);
        CinemachineShake.instance.ShakeCamera(shakeItensity, shakeTimer);
        ShakeCouroutine();
    }
    public void ShakeCouroutine()
    {
        StartCoroutine(AfterUsingShake());
    }
    public IEnumerator AfterUsingShake()
    {
        var c = _circles.First();
        yield return new WaitForSeconds(c.ShakeDuration * 0.75f);
        //yield return new WaitUntil(() => _circles.All(circle => circle.GetCurrentState() == "GroundedState"));
        Player.instance.canDrop = true;
        IngameController.instance.CancelItem();
        WallScript.Instance.SetTopWallActive(true);
        CinemachineShake.instance.gameObject.SetActive(false);

    }
    public void AfterUsingBombItem()
    {
        Player.instance.canDrop = true;
        EnableTargetCircles();
        isBomb = false;
        IngameController.instance.CancelItem();
        onTarget?.Invoke(isBomb);
    }
    public void AfterUpgradeItem()
    {
        isUpgrade = false;
        DisableTargetCircles();
    }
    public void EnableTargetCircles()
    {

        if (_circles == null) return;
        foreach (var c in _circles)
        {
            c.EnableTarget();
        }
    }
    public void DisableTargetCircles()
    {
        //Debug.Log("DisableTargetCircles");
        if (_circles == null) return;
        for (int i = 0; i < _circles.Count; i++)
        {
            _circles[i].DisableTarget();
        }
    }
    public void AddForceForCircle()
    {

        for (int i = 0; i < _circles.Count; i++)
        {

            if (_circles[i].gameObject.activeSelf)
            {
                Debug.Log($"Add force for circle {i}");
                _circles[i].ApplyForceOverTime();
            }
        }
    }
    public void FreezeCircleDead()
    {
        foreach (var c in _circles)
        {
            c.GotoState(c.Dead);
        }
    }
    public void FreezeCircleRev()
    {
        foreach (var c in _circles)
        {
            c.SetRigidBodyToFreeze();
        }
    }
    public void UnfreezeCircles()
    {
        foreach (var c in _circles)
        {
            c.SetRigidBodyToNone();
        }
    }
    /// <summary>
    /// 复活清场：把堆到危险线附近的水果整片清掉（相当于「上面一半」），
    /// 每清一个按其等级给分，返回清除数量。
    ///
    /// 背景：原来的复活只做了「解冻 + 5 秒后重新启用顶墙」，
    /// 水果堆仍然压在死亡线以上，顶墙一启用就立刻再次判定 GameOver，
    /// 表现就是「看完广告复活 → 马上又死」。
    /// </summary>
    public int ReviveClearStack()
    {
        if (_circles == null || _circles.Count == 0)
        {
            Debug.Log("[复活] 场上没有水果，跳过清场");
            return 0;
        }

        // 1. 收集在场的水果（跳过手上待投放的 main，跳过已回收的）
        List<CircleObject> alive = new List<CircleObject>();
        for (int i = 0; i < _circles.Count; i++)
        {
            CircleObject c = _circles[i];
            if (c == null || !c.gameObject.activeSelf) continue;
            if (c == main) continue;
            alive.Add(c);
        }
        if (alive.Count == 0) return 0;

        // 2. 用「水果堆自身的高度」算中线，不依赖具体分辨率/机型
        float lowY = float.MaxValue;
        float highY = float.MinValue;
        for (int i = 0; i < alive.Count; i++)
        {
            float y = alive[i].transform.position.y;
            if (y < lowY) lowY = y;
            if (y > highY) highY = y;
        }
        float midY = (lowY + highY) * 0.5f;

        // 3. 死亡线 = 顶墙（Top）的世界坐标；找不到就用堆顶往上兜一个值
        float deathY = highY + 10f;
        if (WallScript.Instance != null)
        {
            GameObject top = WallScript.Instance.GetTopWall();
            if (top != null) deathY = top.transform.position.y;
        }
        float safeY = deathY - 1.5f;

        List<CircleObject> targets = new List<CircleObject>();
        for (int i = 0; i < alive.Count; i++)
        {
            if (alive[i].transform.position.y >= midY) targets.Add(alive[i]);
        }

        // 4. 兜底：按「上面一半」清完如果还贴着死亡线，继续从最高的往下清
        int guard = alive.Count + 1;
        while (guard-- > 0)
        {
            CircleObject highest = null;
            for (int i = 0; i < alive.Count; i++)
            {
                CircleObject c = alive[i];
                if (targets.Contains(c)) continue;
                if (highest == null || c.transform.position.y > highest.transform.position.y) highest = c;
            }
            if (highest == null || highest.transform.position.y < safeY) break;
            targets.Add(highest);
        }

        // 5. 结算：特效 + 回池 + 加分
        int totalScore = 0;
        for (int i = 0; i < targets.Count; i++)
        {
            CircleObject c = targets[i];
            if (c == null) continue;
            int type = Mathf.Max(1, c.TypeID);
            totalScore += type * 5;

            PlayClearVFX(c);
            RemoveCircle(c);        // 从 _circles 里摘掉
            c.RemoveCircle();       // Reset + 回对象池（SetActive false）
        }

        if (targets.Count > 0)
        {
            if (IngameController.instance != null && totalScore > 0)
            {
                IngameController.instance.AddScore(totalScore);
            }
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlaySFX(SoundManager.SFX.PopSFX);
            }
            Debug.Log($"[复活] 清掉 {targets.Count} 个水果，+{totalScore} 分，场上剩余 {_circles.Count} 个");
        }

        // 6. 清完先把顶墙关掉，交给 WallScript.TopWallCouroutine 延时重开
        if (WallScript.Instance != null)
        {
            WallScript.Instance.SetTopWallActive(false);
        }
        return targets.Count;
    }

    private void PlayClearVFX(CircleObject c)
    {
        if (MergeVFXPool.instance == null || MergeVFXPool.instance.pool == null) return;
        try
        {
            MergeVFX vfx = MergeVFXPool.instance.pool.SpawnNonGravity();
            if (vfx == null) return;
            vfx.SetTransform(c.transform.position);
            vfx.SetScale(c.transform.localScale + Vector3.one * 0.74f);
            vfx.PlayParticle();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[复活] 清场特效异常：{e.Message}");
        }
    }

    public void Clear()
    {
        level = 1;
        score = 0;
        main = null;
        CirclePool.instance.pool.DeSpawnAll();
        _circles.Clear();
        intQueue.Clear();
    }
}
