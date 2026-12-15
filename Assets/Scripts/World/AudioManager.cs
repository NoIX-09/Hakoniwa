using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 音频 / BGM 系统：内置曲目 + 用户本地音乐文件夹（可自定义），支持播放、暂停、切歌、音量、静音。
/// 唱片机、音乐面板都通过这个管理器控制音乐。
/// </summary>
public class AudioManager : MonoBehaviour
{
    [Serializable]
    public class TrackInfo
    {
        public string displayName;
        public string filePath;
        public AudioClip clip;
        public bool builtIn;
    }

    public static AudioManager Instance { get; private set; }

    [Header("音源")]
    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private AudioSource sfxSource;

    [Header("音频文件")]
    [SerializeField] private AudioClip bgmClip;
    [SerializeField] private AudioClip defaultClickClip;

    [Header("音量")]
    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.6f;

    [Range(0f, 1f)]
    [SerializeField] private float ambientVolume = 0.85f;

    [SerializeField] private bool muted = false;
    [SerializeField] private bool persistAcrossScenes = false;

    private readonly List<TrackInfo> tracks = new List<TrackInfo>();
    private int currentIndex = -1;
    private bool playing;
    private Coroutine loadRoutine;
    private bool uiClicksRegistered;
    private readonly HashSet<int> clickRegistered = new HashSet<int>();

    public float Volume => volume;
    public float AmbientVolume => ambientVolume;
    public bool IsMuted => muted;
    public bool IsPlaying => playing;
    public int CurrentIndex => currentIndex;
    public IReadOnlyList<TrackInfo> Tracks => tracks;
    public string MusicFolder => Path.Combine(Application.persistentDataPath, "Music");

    public TrackInfo CurrentTrack
    {
        get
        {
            if (currentIndex >= 0 && currentIndex < tracks.Count)
            {
                return tracks[currentIndex];
            }
            return null;
        }
    }

    public event Action PlaylistChanged;
    public event Action TrackChanged;
    public event Action PlayStateChanged;
    public event Action VolumeChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (persistAcrossScenes)
        {
            DontDestroyOnLoad(gameObject);
        }

        volume = PlayerPrefs.GetFloat("Hakoniwa.Audio.Volume", volume);
        ambientVolume = PlayerPrefs.GetFloat("Hakoniwa.Audio.Ambient", ambientVolume);
        muted = PlayerPrefs.GetInt("Hakoniwa.Audio.Muted", 0) != 0;
        ApplyVolume();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RegisterUiClickSounds();
    }

    private void Start()
    {
        EnsureGeneratedClips();
        RegisterUiClickSounds();
        RefreshLibrary();
    }

    private void EnsureGeneratedClips()
    {
        if (bgmClip == null)
        {
            int sampleRate = 22050;
            float[] samples = BuildBuiltInBgmSamples(sampleRate);
            bgmClip = AudioClip.Create("HakoniwaBuiltInBgm", samples.Length, 1, sampleRate, false);
            bgmClip.SetData(samples, 0);
        }

        if (defaultClickClip == null)
        {
            int sampleRate = 22050;
            float[] samples = BuildChimeSamples(sampleRate);
            defaultClickClip = AudioClip.Create("HakoniwaChime", samples.Length, 1, sampleRate, false);
            defaultClickClip.SetData(samples, 0);
        }
    }

    private void RegisterUiClickSounds()
    {
        if (uiClicksRegistered)
        {
            return;
        }
        uiClicksRegistered = true;

        Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < buttons.Length; i++)
        {
            RegisterButtonClick(buttons[i]);
        }
    }

    /// <summary>新创建或当前场景的按钮注册点击提示音（重复注册会自动忽略）。</summary>
    public void RegisterButtonClick(Button button)
    {
        if (button == null)
        {
            return;
        }

        int id = button.GetInstanceID();
        if (clickRegistered.Contains(id))
        {
            return;
        }

        clickRegistered.Add(id);
        button.onClick.AddListener(PlayUiClick);
    }

    private void PlayUiClick()
    {
        PlaySfx(defaultClickClip);
    }

    // 运行时程序化生成八音盒 BGM 与提示音，不随仓库分发任何音频文件。
    private static float[] BuildBuiltInBgmSamples(int sampleRate)
    {
        int seconds = 16;
        float[] data = new float[sampleRate * seconds];

        float[] scale = { 523.25f, 587.33f, 659.25f, 783.99f, 880f, 1046.5f };
        int[] pattern = { 0, 2, 4, 2, 1, 3, 5, 3, 4, 2, 0, 2, 3, 1, 5, 3 };
        float[] chordRoots = { 130.81f, 110f, 87.31f, 98f };
        int noteCount = 64;
        float step = seconds / (float)noteCount;

        for (int n = 0; n < noteCount; n++)
        {
            float frequency = scale[pattern[n % pattern.Length]];
            AddTone(data, sampleRate, n * step, frequency, 0.085f, 1.0f);
            if (n % 8 == 0)
            {
                AddTone(data, sampleRate, n * step, frequency * 0.5f, 0.03f, 1.6f);
            }
        }

        for (int block = 0; block < 4; block++)
        {
            float root = chordRoots[block];
            int startSample = Mathf.RoundToInt(block * 4f * sampleRate);
            int length = 4 * sampleRate;
            for (int i = 0; i < length && startSample + i < data.Length; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 4f));
                env *= env * 0.028f;
                data[startSample + i] += Mathf.Sin(2f * Mathf.PI * root * t) * env;
                data[startSample + i] += Mathf.Sin(2f * Mathf.PI * root * 1.26f * t) * env * 0.65f;
                data[startSample + i] += Mathf.Sin(2f * Mathf.PI * root * 1.5f * t) * env * 0.55f;
            }
        }

        float peak = 0.0001f;
        for (int i = 0; i < data.Length; i++)
        {
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        }
        float normalize = 0.5f / peak;
        for (int i = 0; i < data.Length; i++)
        {
            data[i] *= normalize;
        }
        FadeEdges(data, sampleRate, 0.05f, 0.35f);
        return data;
    }

    private static float[] BuildChimeSamples(int sampleRate)
    {
        float[] data = new float[Mathf.RoundToInt(sampleRate * 0.7f)];
        AddTone(data, sampleRate, 0f, 1046.5f, 0.34f, 0.65f);
        AddTone(data, sampleRate, 0.075f, 1318.5f, 0.26f, 0.75f);
        AddTone(data, sampleRate, 0.02f, 2093f, 0.06f, 0.4f);

        float peak = 0.0001f;
        for (int i = 0; i < data.Length; i++)
        {
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        }
        float normalize = 0.55f / peak;
        for (int i = 0; i < data.Length; i++)
        {
            data[i] *= normalize;
        }
        FadeEdges(data, sampleRate, 0.004f, 0.12f);
        return data;
    }

    private static void AddTone(float[] data, int sampleRate, float startSeconds,
                                float frequency, float amplitude, float duration)
    {
        int start = Mathf.RoundToInt(startSeconds * sampleRate);
        int length = Mathf.RoundToInt(duration * sampleRate);
        for (int i = 0; i < length && start + i < data.Length; i++)
        {
            float t = i / (float)sampleRate;
            float attack = 1f - Mathf.Exp(-t * 90f);
            float decay = Mathf.Exp(-t * 3.2f);
            float env = attack * decay * amplitude;
            data[start + i] += Mathf.Sin(2f * Mathf.PI * frequency * t) * env;
            data[start + i] += Mathf.Sin(4f * Mathf.PI * frequency * t) * env * 0.32f;
            data[start + i] += Mathf.Sin(6f * Mathf.PI * frequency * t) * env * 0.12f;
        }
    }

    private static void FadeEdges(float[] data, int sampleRate, float fadeIn, float fadeOut)
    {
        int inSamples = Mathf.Min(data.Length, Mathf.RoundToInt(fadeIn * sampleRate));
        int outSamples = Mathf.Min(data.Length, Mathf.RoundToInt(fadeOut * sampleRate));
        for (int i = 0; i < inSamples; i++)
        {
            data[i] *= i / (float)inSamples;
        }
        for (int i = 0; i < outSamples; i++)
        {
            data[data.Length - 1 - i] *= i / (float)outSamples;
        }
    }

    private void Update()
    {
        if (playing && bgmSource != null && bgmSource.clip != null && !bgmSource.isPlaying)
        {
            Next();
        }
    }

    /// <summary>编辑器构建脚本用。</summary>
    public void Setup(AudioSource bgm, AudioSource sfx, AudioClip backgroundMusic)
    {
        bgmSource = bgm;
        sfxSource = sfx;
        bgmClip = backgroundMusic;

        if (bgmSource != null)
        {
            bgmSource.playOnAwake = false;
            bgmSource.loop = false;
        }
    }

    /// <summary>编辑器构建脚本用：主菜单场景切换时保留同一个 AudioManager。</summary>
    public void SetPersistAcrossScenes(bool value)
    {
        persistAcrossScenes = value;
    }

    public void PlaySfx(AudioClip clip)
    {
        PlaySfx(clip, 1f);
    }

    public void PlaySfx(AudioClip clip, float volumeScale)
    {
        if (clip == null)
        {
            clip = defaultClickClip;
        }

        if (sfxSource == null || clip == null || muted)
        {
            return;
        }

        sfxSource.pitch = UnityEngine.Random.Range(0.97f, 1.03f);
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume * volumeScale));
    }

    /// <summary>扫描内置曲目和本地 Music 文件夹，重建播放列表。</summary>
    public void RefreshLibrary()
    {
        string playingPath = CurrentTrack != null ? CurrentTrack.filePath : null;
        bool wasPlaying = playing && bgmSource != null && bgmSource.clip != null;

        tracks.Clear();

        if (bgmClip != null)
        {
            tracks.Add(new TrackInfo
            {
                displayName = "Hakoniwa · 内置八音盒",
                filePath = string.Empty,
                clip = bgmClip,
                builtIn = true
            });
        }

        try
        {
            Directory.CreateDirectory(MusicFolder);
            string[] extensions = { "*.mp3", "*.ogg", "*.wav" };
            List<string> files = new List<string>();
            foreach (string pattern in extensions)
            {
                files.AddRange(Directory.GetFiles(MusicFolder, pattern));
            }
            files.Sort(StringComparer.OrdinalIgnoreCase);

            foreach (string file in files)
            {
                tracks.Add(new TrackInfo
                {
                    displayName = Path.GetFileNameWithoutExtension(file),
                    filePath = file,
                    clip = null,
                    builtIn = false
                });
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[AudioManager] 读取音乐文件夹失败：" + e.Message);
        }

        if (tracks.Count == 0)
        {
            currentIndex = -1;
        }
        else if (playingPath != null)
        {
            currentIndex = tracks.FindIndex(t => t.filePath == playingPath);
            if (currentIndex < 0)
            {
                currentIndex = 0;
            }
        }
        else if (currentIndex < 0 || currentIndex >= tracks.Count)
        {
            currentIndex = 0;
        }

        if (wasPlaying)
        {
            Play();
        }
        else
        {
            playing = false;
            PlayStateChanged?.Invoke();
        }

        PlaylistChanged?.Invoke();
    }

    public void Play()
    {
        if (tracks.Count == 0)
        {
            return;
        }

        if (currentIndex < 0 || currentIndex >= tracks.Count)
        {
            currentIndex = 0;
        }

        TrackInfo track = tracks[currentIndex];

        if (track.clip != null)
        {
            PlayClip(track);
            return;
        }

        if (string.IsNullOrEmpty(track.filePath))
        {
            return;
        }

        if (loadRoutine != null)
        {
            StopCoroutine(loadRoutine);
        }
        loadRoutine = StartCoroutine(LoadTrackAndPlay(track));
    }

    public void Pause()
    {
        if (bgmSource != null && bgmSource.isPlaying)
        {
            bgmSource.Pause();
        }
        playing = false;
        PlayStateChanged?.Invoke();
    }

    public void TogglePlay()
    {
        if (playing)
        {
            Pause();
            return;
        }

        if (bgmSource != null && currentIndex >= 0 && currentIndex < tracks.Count &&
            bgmSource.clip != null && bgmSource.clip == tracks[currentIndex].clip &&
            !bgmSource.isPlaying)
        {
            bgmSource.UnPause();
            playing = true;
            PlayStateChanged?.Invoke();
            return;
        }

        Play();
    }

    public void Next()
    {
        if (tracks.Count == 0)
        {
            return;
        }

        currentIndex = (currentIndex + 1) % tracks.Count;
        Play();
    }

    public void Previous()
    {
        if (tracks.Count == 0)
        {
            return;
        }

        currentIndex = (currentIndex - 1 + tracks.Count) % tracks.Count;
        Play();
    }

    public void PlayIndex(int index)
    {
        if (index < 0 || index >= tracks.Count)
        {
            return;
        }

        currentIndex = index;
        Play();
    }

    private IEnumerator LoadTrackAndPlay(TrackInfo track)
    {
        string uri = new Uri(track.filePath).AbsoluteUri;
        AudioType type = GetAudioType(track.filePath);
        using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(uri, type))
        {
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("[AudioManager] 载入音乐失败：" + track.filePath + " " + request.error);
                loadRoutine = null;
                yield break;
            }

            AudioClip clip = DownloadHandlerAudioClip.GetContent(request);
            if (clip == null)
            {
                loadRoutine = null;
                yield break;
            }

            track.clip = clip;
            if (CurrentTrack == track)
            {
                PlayClip(track);
            }
        }
        loadRoutine = null;
    }

    private static AudioType GetAudioType(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        switch (ext)
        {
            case ".ogg": return AudioType.OGGVORBIS;
            case ".wav": return AudioType.WAV;
            default: return AudioType.MPEG;
        }
    }

    private void PlayClip(TrackInfo track)
    {
        if (bgmSource == null || track == null || track.clip == null)
        {
            return;
        }

        bgmSource.clip = track.clip;
        bgmSource.loop = false;
        bgmSource.Play();
        playing = true;
        TrackChanged?.Invoke();
        PlayStateChanged?.Invoke();
    }

    public void OpenMusicFolder()
    {
        try
        {
            Directory.CreateDirectory(MusicFolder);
            Application.OpenURL(new Uri(MusicFolder).AbsoluteUri);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[AudioManager] 打开音乐文件夹失败：" + e.Message);
        }
    }

    /// <summary>设置总音量。</summary>
    public void SetVolume(float newVolume)
    {
        volume = Mathf.Clamp01(newVolume);
        PlayerPrefs.SetFloat("Hakoniwa.Audio.Volume", volume);
        ApplyVolume();
        VolumeChanged?.Invoke();
    }

    /// <summary>设置环境音（风、雨、雪、风铃、脚步与生活音效）音量。</summary>
    public void SetAmbientVolume(float newVolume)
    {
        ambientVolume = Mathf.Clamp01(newVolume);
        PlayerPrefs.SetFloat("Hakoniwa.Audio.Ambient", ambientVolume);
        VolumeChanged?.Invoke();
    }

    public void ToggleMute()
    {
        muted = !muted;
        PlayerPrefs.SetInt("Hakoniwa.Audio.Muted", muted ? 1 : 0);
        ApplyVolume();
        VolumeChanged?.Invoke();
    }

    public void SetMuted(bool value)
    {
        muted = value;
        PlayerPrefs.SetInt("Hakoniwa.Audio.Muted", muted ? 1 : 0);
        ApplyVolume();
        VolumeChanged?.Invoke();
    }

    private void ApplyVolume()
    {
        float applied = muted ? 0f : volume;

        if (bgmSource != null)
        {
            bgmSource.volume = applied;
        }

        if (sfxSource != null)
        {
            sfxSource.volume = applied;
        }
    }

    private void OnValidate()
    {
        volume = Mathf.Clamp01(volume);
        ambientVolume = Mathf.Clamp01(ambientVolume);
        ApplyVolume();
    }
}
