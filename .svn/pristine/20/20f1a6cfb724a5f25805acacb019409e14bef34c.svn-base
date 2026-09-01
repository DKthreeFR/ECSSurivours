using UnityEngine;

/// <summary>
/// 全局音频入口：管理一条背景音乐轨道和一条可同时叠加播放的音效轨道。
/// 将本组件放在任意启动场景的 GameObject 上即可；它会跨场景保留。
/// </summary>
public sealed class AudioManager : MonoBehaviour
{
    private const string MusicVolumeKey = "AudioManager.MusicVolume";
    private const string SfxVolumeKey = "AudioManager.SfxVolume";

    public static AudioManager Instance { get; private set; }

    [Header("音频轨道")]
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioSource sfxSource;

    [Header("启动音乐（可选）")]
    [SerializeField] private AudioClip defaultMusic;
    [SerializeField] private bool playDefaultMusicOnAwake = true;

    [Header("初始音量")]
    [Range(0f, 1f)] [SerializeField] private float defaultMusicVolume = 1f;
    [Range(0f, 1f)] [SerializeField] private float defaultSfxVolume = 1f;

    public float MusicVolume { get; private set; }
    public float SfxVolume { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        EnsureSources();

        MusicVolume = PlayerPrefs.GetFloat(MusicVolumeKey, defaultMusicVolume);
        SfxVolume = PlayerPrefs.GetFloat(SfxVolumeKey, defaultSfxVolume);
        ApplyVolumes();

        if (playDefaultMusicOnAwake && defaultMusic != null)
        {
            PlayMusic(defaultMusic);
        }
    }

    /// <summary>播放或切换循环背景音乐；同一首正在播放时不会从头开始。</summary>
    public void PlayMusic(AudioClip clip)
    {
        if (clip == null)
        {
            return;
        }

        EnsureSources();
        if (musicSource.clip == clip && musicSource.isPlaying)
        {
            return;
        }

        musicSource.clip = clip;
        musicSource.loop = true;
        musicSource.Play();
    }

    /// <summary>停止当前背景音乐，但保留 clip，方便需要时继续播放。</summary>
    public void StopMusic()
    {
        if (musicSource != null)
        {
            musicSource.Stop();
        }
    }

    /// <summary>
    /// 在音效轨道上叠加播放一次音效。
    /// 使用 PlayOneShot，因此连续命中时不会中断上一声。
    /// </summary>
    public void PlaySfx(AudioClip clip, float volumeScale = 1f)
    {
        if (clip == null)
        {
            return;
        }

        EnsureSources();
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
    }

    /// <summary>供设置面板的音乐滑条调用。数值范围为 0 到 1。</summary>
    public void SetMusicVolume(float volume)
    {
        MusicVolume = Mathf.Clamp01(volume);
        if (musicSource != null)
        {
            musicSource.volume = MusicVolume;
        }

        PlayerPrefs.SetFloat(MusicVolumeKey, MusicVolume);
        PlayerPrefs.Save();
    }

    /// <summary>供设置面板的音效滑条调用。数值范围为 0 到 1。</summary>
    public void SetSfxVolume(float volume)
    {
        SfxVolume = Mathf.Clamp01(volume);
        if (sfxSource != null)
        {
            sfxSource.volume = SfxVolume;
        }

        PlayerPrefs.SetFloat(SfxVolumeKey, SfxVolume);
        PlayerPrefs.Save();
    }

    private void EnsureSources()
    {
        if (musicSource == null)
        {
            musicSource = CreateSource("MusicSource", true);
        }

        if (sfxSource == null)
        {
            sfxSource = CreateSource("SfxSource", false);
        }
    }

    private AudioSource CreateSource(string sourceName, bool loop)
    {
        var sourceObject = new GameObject(sourceName, typeof(AudioSource));
        sourceObject.transform.SetParent(transform, false);

        var source = sourceObject.GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        return source;
    }

    private void ApplyVolumes()
    {
        musicSource.volume = MusicVolume;
        sfxSource.volume = SfxVolume;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
