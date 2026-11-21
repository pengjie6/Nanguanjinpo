using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SFXGameObj : MonoBehaviour
{
    public SoundManager.SFX sfx;
    private void Update()
    {
    }

    public void AutoDespawnSFX(SoundManager.SFX sfx)
    {
        // 关键：这里原来是 sfxTimerDespawnDictionary[sfx] 直接索引。
        // SoundFactory.asset 一旦没加载起来，Init() 会提前返回，字典是空的，
        // 于是每次 PlaySFX 都会抛 KeyNotFoundException；IL2CPP 下这个未捕获异常
        // 直接表现为 wasm 崩溃：
        //     [UnityPlugin] error: quit: status: 1, message: null function or function signature mismatch
        // 所以必须用 TryGetValue 兜底，默认存活 1 秒。
        float time = 1f;

        if (SoundManager.Instance != null && SoundManager.Instance.sfxTimerDespawnDictionary != null)
        {
            if (!SoundManager.Instance.sfxTimerDespawnDictionary.TryGetValue(sfx, out time) || time <= 0f)
            {
                time = 1f;
            }
        }

        StartCoroutine(DespawnSFX(time));
    }

    IEnumerator DespawnSFX(float time)
    {
        yield return new WaitForSeconds(time);
        SoundGameObjPool.instance.pool.DeSpawnNonGravity(this);
    }
}
