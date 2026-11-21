using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public enum Music
    {
        NULL,
        MainScreenMusic,
        GamplayMusic
    }

    public enum SFX
    {
        NULL,
        DropCircleSFX,
        LandedSFX,
        PopSFX,
        PopSFX_2,
        PopSFX_3,
        PopSFX_4,
        UIClickSFX,
        UIClickSFX_2,
        UIClickSFX_3,
        UIPopSFX,
        SpinSFX,
    }

    // 仍然保留字段（ConfigFileManager 会赋值），但音效系统不再依赖它。
    [SerializeField] public SoundFactory soundFactory;

    private Dictionary<SFX, float> sfxTimerDictionary;

    public Dictionary<SFX, float> sfxTimerDespawnDictionary;

    public MusicGameObject musicObject;

    public bool musicSetting;
    public bool sfxSetting;

    // ——————————————————————————————————————————————
    // 音频改为「Resources 按路径加载」。
    // 原因：SoundFactory.asset 在 IL2CPP / WebGL 构建里始终读不出来
    // （referenced script missing + Read 44 bytes but expected 348 bytes），
    // 即使 link.xml preserve=all、managedStripping=0 也无效，
    // 于是整套音效（含背景音乐）全部失效。
    // 这里改成枚举 -> Resources 路径的硬编码表，完全绕开 ScriptableObject 反序列化。
    // 换音效只需改下面两张表的路径（音频放在 Assets/Resources/Sounds/）。
    // ——————————————————————————————————————————————
    private static readonly Dictionary<SFX, string> SFXResPath = new Dictionary<SFX, string>()
    {
        { SFX.DropCircleSFX, "Sounds/yay-6120" },
        { SFX.LandedSFX,     "Sounds/drop03-82909" },
        { SFX.PopSFX,        "Sounds/happy-pop-1-185286" },
        { SFX.PopSFX_2,      "Sounds/happy-pop-2-185287" },
        { SFX.PopSFX_3,      "Sounds/happy-pop-3-185288" },
        { SFX.PopSFX_4,      "Sounds/pop-39222" },
        { SFX.UIClickSFX,    "Sounds/SFX_UI_Click_Designed_Pop_Open_1" },
        { SFX.UIClickSFX_2,  "Sounds/SFX_UI_Click_Organic_Pop_Thin_Generic_1" },
        { SFX.UIClickSFX_3,  "Sounds/SFX_UI_Click_Designed_Pop_Negative_Close_1" },
        { SFX.UIPopSFX,      "Sounds/SFX_UI_Click_Designed_Pop_Movement_Open_1" },
        { SFX.SpinSFX,       "Sounds/spinSFX" },
    };

    // 原配置里 MainScreenMusic 指向的音频文件在工程里已丢失（GUID 悬空），
    // 这里两首都用现有唯一的一首 BGM，后续换文件只改路径即可。
    private static readonly Dictionary<Music, string> MusicResPath = new Dictionary<Music, string>()
    {
        { Music.MainScreenMusic, "Sounds/lovely-days-with-you-167702" },
        { Music.GamplayMusic,    "Sounds/lovely-days-with-you-167702" },
    };

    private readonly Dictionary<SFX, AudioClip> sfxClipCache = new Dictionary<SFX, AudioClip>();
    private readonly Dictionary<Music, AudioClip> musicClipCache = new Dictionary<Music, AudioClip>();
    private bool sfxResMissingLogged;
    private bool musicResMissingLogged;

    public void Init()
    {
        soundFactory = ConfigFileManager.Instance != null ? ConfigFileManager.Instance.SoundFactory : null;

        sfxTimerDictionary = new Dictionary<SFX, float>();
        sfxTimerDespawnDictionary = new Dictionary<SFX, float>();
        musicSetting = true;
        sfxSetting = true;

        // 内置默认值：即使 SoundFactory 为空，音效系统也能完整工作
        foreach (KeyValuePair<SFX, string> kv in SFXResPath)
        {
            sfxTimerDictionary[kv.Key] = 0f;
            sfxTimerDespawnDictionary[kv.Key] = kv.Key == SFX.SpinSFX ? 6.2f : 1f;
        }

        // 若 SoundFactory 恰好能读出来，用配置表里的数值覆盖默认值（可选，不作依赖）
        if (soundFactory != null && soundFactory.sfxList != null)
        {
            for (int i = 0; i < soundFactory.sfxList.Count; i++)
            {
                SoundFactory.Sound_SFX item = soundFactory.sfxList[i];
                if (item == null) continue;
                sfxTimerDictionary[item.sfx] = item.timer;
                sfxTimerDespawnDictionary[item.sfx] = item.timeToDespawn;
            }
        }
        else
        {
            Debug.Log("[Sound] 使用内置音效表（SoundFactory 未加载，不影响播放）");
        }

        // 预热一次，避免第一次点击时才解码造成明显延迟
        GetMusicAudioClip(Music.MainScreenMusic);
    }

    // WebGL / 抖音容器有音频自动播放限制：首次用户交互前 AudioContext 处于挂起状态。
    // 这里在第一次点击/触摸时补一次播放，保证背景音乐一定能响（只执行一次）。
    private bool resumeTried;

    private void Update()
    {
        if (resumeTried)
        {
            return;
        }
        if (!Input.GetMouseButtonDown(0) && Input.touchCount == 0 && !Input.anyKeyDown)
        {
            return;
        }

        resumeTried = true;
        if (musicObject == null)
        {
            return;
        }
        AudioSource src = musicObject.GetComponent<AudioSource>();
        if (src == null || src.isPlaying)
        {
            return;
        }
        AudioClip clip = GetMusicAudioClip(musicObject.music);
        if (clip == null)
        {
            clip = GetMusicAudioClip(Music.MainScreenMusic);
        }
        if (clip != null && musicSetting)
        {
            src.clip = clip;
            src.loop = true;
            src.volume = 1f;
            src.Play();
        }
    }

    public void VolumeSetting(bool musicSetting, bool sfxSetting)    {
        this.musicSetting = musicSetting;
        this.sfxSetting = sfxSetting;
        SettingMusicVolume(this.musicSetting);
        SettingSFXVolume(this.sfxSetting);
    }

    private bool CanPlaySFX(SFX sfx)
    {
        switch (sfx)
        {
            case SFX.DropCircleSFX:
                if (sfxTimerDictionary.ContainsKey(sfx))
                {
                    float lastTimePlayed = sfxTimerDictionary[sfx];
                    float mainBackgroundMaxTimer = 0.5f;

                    if (lastTimePlayed + mainBackgroundMaxTimer < Time.time)
                    {
                        sfxTimerDictionary[sfx] = Time.time;
                        return true;
                    }
                    else
                    {
                        return false;
                    }
                }
                else
                {
                    return true;
                }
            case SFX.LandedSFX:
                if (sfxTimerDictionary.ContainsKey(sfx))
                {
                    float lastTimePlayed = sfxTimerDictionary[sfx];
                    float mainBackgroundMaxTimer = 0.5f;

                    if (lastTimePlayed + mainBackgroundMaxTimer < Time.time)
                    {
                        sfxTimerDictionary[sfx] = Time.time;
                        return true;
                    }
                    else
                    {
                        return false;
                    }
                }
                else
                {
                    return true;
                }
            case SFX.PopSFX:
                if (sfxTimerDictionary.ContainsKey(sfx))
                {
                    float lastTimePlayed = sfxTimerDictionary[sfx];
                    float mainBackgroundMaxTimer = 0.1f;

                    if (lastTimePlayed + mainBackgroundMaxTimer < Time.time)
                    {
                        sfxTimerDictionary[sfx] = Time.time;
                        return true;
                    }
                    else
                    {
                        return false;
                    }
                }
                else
                {
                    return true;
                }
            case SFX.PopSFX_2:
                if (sfxTimerDictionary.ContainsKey(sfx))
                {
                    float lastTimePlayed = sfxTimerDictionary[sfx];
                    float mainBackgroundMaxTimer = 0.1f;

                    if (lastTimePlayed + mainBackgroundMaxTimer < Time.time)
                    {
                        //Debug.Log("case SFX.PopSFX_2:");
                        sfxTimerDictionary[sfx] = Time.time;
                        return true;
                    }
                    else
                    {
                        return false;
                    }
                }
                else
                {
                    return true;
                }
            default:
                return true;
        }
    }

    public void PlayMusic(Music music)
    {
        if (musicObject == null)
        {
            return;
        }

        musicObject.music = music;
        AudioSource audioSource = musicObject.GetComponent<AudioSource>();
        if (audioSource == null)
        {
            return;
        }

        SettingMusicVolume(musicSetting);
        AudioClip clip = GetMusicAudioClip(music);
        if (clip == null)
        {
            // 没有 clip 就静默跳过，避免 "Trying to get length of sound which is not loaded"
            audioSource.Stop();
            return;
        }

        if (audioSource.clip == clip && audioSource.isPlaying)
        {
            return;
        }

        audioSource.clip = clip;
        audioSource.loop = true;
        audioSource.Play();
    }

    public void PlaySFX(SFX sfx)
    {
        AudioClip clip = GetSFXAudioClip(sfx);
        if (clip == null)
        {
            // 没有 clip 就不要去对象池取 AudioSource —— 否则 PlayOneShot(null)
            // 会刷屏 "Trying to get length of sound which is not loaded"
            return;
        }

        if (CanPlaySFX(sfx))
        {
            SFXGameObj soundGameObj = SoundGameObjPool.instance.pool.SpawnNonGravity();
            soundGameObj.AutoDespawnSFX(sfx);
            soundGameObj.sfx = sfx;
            AudioSource audioSource = soundGameObj.gameObject.GetComponent<AudioSource>();
            //Debug.Log(soundGameObj.name.ToString());
            SettingSFXVolume(sfxSetting);
            audioSource.PlayOneShot(clip);
            //Debug.Log("SFX " + sfx + " played!");
        }
    }

    public void PlaySFXWithVolume(SFX sfx, float value)
    {
        AudioClip clip = GetSFXAudioClip(sfx);
        if (clip == null)
        {
            return;
        }

        if (CanPlaySFX(sfx))
        {
            SFXGameObj soundGameObj = SoundGameObjPool.instance.pool.SpawnNonGravity();
            soundGameObj.sfx = sfx;
            AudioSource audioSource = soundGameObj.gameObject.GetComponent<AudioSource>();
            //Debug.Log(soundGameObj.name.ToString());
            SettingSFXVolumeWithValue(sfxSetting, value);
            audioSource.PlayOneShot(clip);
            //Debug.Log("SFX " + sfx + " played!");
        }
    }

    public void StopMusic()
    {
        if (musicObject == null)
        {
            return;
        }
        AudioSource audioSource = musicObject.GetComponent<AudioSource>();
        if (audioSource != null)
        {
            audioSource.Stop();
        }
    }

    public void StopSFX(SFX sfx)
    {
        if (SoundGameObjPool.instance == null || SoundGameObjPool.instance.pool == null)
        {
            return;
        }
        foreach (SFXGameObj obj in SoundGameObjPool.instance.pool.list)
        {
            if (obj.sfx == sfx && obj.gameObject.activeSelf)
            {
                //Debug.Log("Stop " + sfx + " sfx");
                SoundGameObjPool.instance.pool.DeSpawnNonGravity(obj);
            }
        }
    }

    public void SettingMusicVolume(bool valid)
    {
        if (musicObject == null)
        {
            return;
        }
        AudioSource audioSource = musicObject.GetComponent<AudioSource>();
        if (audioSource == null)
        {
            return;
        }

        if (valid)
        {
            Debug.Log("UnMute music");
            audioSource.mute = false;
            audioSource.volume = 1f;
        }
        else
        {
            Debug.Log("mute music");
            audioSource.volume = 0f;
        }
    }

    public void SettingSFXVolume(bool valid)
    {
        if (SoundGameObjPool.instance == null || SoundGameObjPool.instance.pool == null)
        {
            return;
        }
        foreach (SFXGameObj obj in SoundGameObjPool.instance.pool.list)
        {
            if (obj.sfx != SFX.NULL && obj.gameObject.activeSelf)
            {
                if (valid)
                {
                    //Debug.Log("UnMute SFX");
                    obj.GetComponent<AudioSource>().volume = 1f;
                }
                else
                {
                    //Debug.Log("Mute SFX");
                    obj.GetComponent<AudioSource>().volume = 0f;
                }
            }
        }
    }

    public void SettingSFXVolumeWithValue(bool valid, float value)
    {
        if (SoundGameObjPool.instance == null || SoundGameObjPool.instance.pool == null)
        {
            return;
        }
        foreach (SFXGameObj obj in SoundGameObjPool.instance.pool.list)
        {
            if (obj.sfx != SFX.NULL && obj.gameObject.activeSelf)
            {
                if (valid)
                {
                    //Debug.Log("UnMute SFX");
                    obj.GetComponent<AudioSource>().volume = value;
                }
                else
                {
                    //Debug.Log("Mute SFX");
                    obj.GetComponent<AudioSource>().volume = 0f;
                }
            }
        }
    }

    public AudioClip GetMusicAudioClip(Music music)
    {
        if (music == Music.NULL)
        {
            return null;
        }

        AudioClip cached;
        if (musicClipCache.TryGetValue(music, out cached) && cached != null)
        {
            return cached;
        }

        AudioClip clip = null;

        // 优先配置表（若它碰巧加载成功）；否则走 Resources 路径
        if (soundFactory != null && soundFactory.musicList != null)
        {
            for (int i = 0; i < soundFactory.musicList.Count; i++)
            {
                SoundFactory.Music_SFX item = soundFactory.musicList[i];
                if (item != null && item.music == music && item.audioClip != null)
                {
                    clip = item.audioClip;
                    break;
                }
            }
        }

        if (clip == null)
        {
            string path;
            if (MusicResPath.TryGetValue(music, out path))
            {
                clip = Resources.Load<AudioClip>(path);
            }
        }

        if (clip == null)
        {
            if (!musicResMissingLogged)
            {
                musicResMissingLogged = true;
                Debug.LogWarning("[Sound] 背景音乐加载失败：" + music);
            }
            return null;
        }

        musicClipCache[music] = clip;
        return clip;
    }

    public AudioClip GetSFXAudioClip(SFX sfx)
    {
        if (sfx == SFX.NULL)
        {
            return null;
        }

        AudioClip cached;
        if (sfxClipCache.TryGetValue(sfx, out cached) && cached != null)
        {
            return cached;
        }

        AudioClip clip = null;

        // 优先配置表（若它碰巧加载成功）；否则走 Resources 路径
        if (soundFactory != null && soundFactory.sfxList != null)
        {
            for (int i = 0; i < soundFactory.sfxList.Count; i++)
            {
                SoundFactory.Sound_SFX item = soundFactory.sfxList[i];
                if (item != null && item.sfx == sfx && item.audioClip != null)
                {
                    clip = item.audioClip;
                    break;
                }
            }
        }

        if (clip == null)
        {
            string path;
            if (SFXResPath.TryGetValue(sfx, out path))
            {
                clip = Resources.Load<AudioClip>(path);
            }
        }

        if (clip == null)
        {
            if (!sfxResMissingLogged)
            {
                sfxResMissingLogged = true;
                Debug.LogWarning("[Sound] 音效加载失败：" + sfx);
            }
            return null;
        }

        sfxClipCache[sfx] = clip;
        return clip;
    }
}
