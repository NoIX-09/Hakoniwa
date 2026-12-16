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
        public string key;
        public bool enabled = true;
    }

    public enum PlayMode
    {
        Sequence = 0,
        ListLoop = 1,
        SingleLoop = 2,
        Shuffle = 3
    }

    public static readonly string[] PlayModeLabels = { "顺序", "列表循环", "单曲循环", "随机" };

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
    private readonly List<TrackInfo> builtInTracks = new List<TrackInfo>();

    private static readonly string[] BuiltInTrackNames =
    {
        "Hakoniwa · 内置八音盒",
        "Hakoniwa · 午后微风",
        "Hakoniwa · 星夜",
        "Hakoniwa · 檐下细雨",
        "Hakoniwa · 暖炉"
    };
    private int currentIndex = -1;
    private bool playing;
    private Coroutine loadRoutine;
    private bool uiClicksRegistered;
    private int playMode = (int)PlayMode.ListLoop;
    private readonly HashSet<int> clickRegistered = new HashSet<int>();

    private const string PlayModePrefKey = "Hakoniwa.Audio.PlayMode";
    private const string PlaylistDisabledPrefKey = "Hakoniwa.Audio.Playlist.Disabled";
    private const string PlaylistOrderPrefKey = "Hakoniwa.Audio.Playlist.Order";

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

    public int CurrentPlayMode => playMode;
    public string CurrentPlayModeLabel => PlayModeLabels[Mathf.Clamp(playMode, 0, PlayModeLabels.Length - 1)];
    public int EnabledTrackCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < tracks.Count; i++) if (tracks[i].enabled) count++;
            return count;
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
        playMode = Mathf.Clamp(PlayerPrefs.GetInt(PlayModePrefKey, (int)PlayMode.ListLoop), 0, 3);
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
        if (builtInTracks.Count == 0)
        {
            int sampleRate = 22050;
            for (int i = 0; i < BuiltInTrackNames.Length; i++)
            {
                float[] samples = BuildBuiltInBgmSamples(sampleRate, i);
                AudioClip clip = AudioClip.Create("HakoniwaBuiltInBgm_" + i, samples.Length, 1, sampleRate, false);
                clip.SetData(samples, 0);
                builtInTracks.Add(new TrackInfo
                {
                    displayName = BuiltInTrackNames[i],
                    filePath = string.Empty,
                    clip = clip,
                    builtIn = true,
                    key = "B:" + BuiltInTrackNames[i]
                });
            }
            if (bgmClip == null && builtInTracks.Count > 0)
            {
                bgmClip = builtInTracks[0].clip;
            }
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
    private static readonly float[][] BuiltInScales =
    {
        new[] { 523.25f, 587.33f, 659.25f, 783.99f, 880f, 1046.5f },
        new[] { 349.23f, 392f, 440f, 523.25f, 587.33f, 698.46f },
        new[] { 440f, 493.88f, 523.25f, 587.33f, 659.25f, 783.99f },
        new[] { 392f, 440f, 493.88f, 587.33f, 659.25f, 783.99f },
        new[] { 293.66f, 329.63f, 369.99f, 440f, 493.88f, 587.33f }
    };

    private static readonly int[][] BuiltInPatterns =
    {
        new[] { 0, 2, 4, 2, 1, 3, 5, 3, 4, 2, 0, 2, 3, 1, 5, 3 },
        new[] { 0, 2, 4, 3, 2, 4, 5, 4, 3, 1, 2, 0, 2, 4, 3, 2, 4, 5, 4, 2, 3, 1, 2, 3, 0, 2, 4, 5, 4, 2, 3, 1 },
        new[] { 0, 2, 4, 2, 3, 1, 5, 3, 4, 2, 3, 1, 0, 2, 4, 0 },
        new[] { 0, 1, 2, 4, 3, 2, 4, 5, 4, 2, 1, 2, 3, 1, 0, 2, 4, 5, 4, 3, 2, 4, 3, 1, 2, 4, 3, 2, 1, 0, 1, 2 },
        new[] { 0, 2, 4, 3, 2, 4, 5, 4, 3, 1, 2, 0, 2, 4, 3, 2, 4, 2, 3, 1, 2, 0, 2, 3, 4, 5, 4, 3, 2, 1, 0, 2 }
    };

    private static readonly float[][] BuiltInChords =
    {
        new[] { 130.81f, 110f, 87.31f, 98f },
        new[] { 174.61f, 130.81f, 116.54f, 146.83f },
        new[] { 110f, 87.31f, 98f, 82.41f },
        new[] { 98f, 130.81f, 146.83f, 110f },
        new[] { 146.83f, 123.47f, 164.81f, 110f }
    };

    private static readonly float[] BuiltInSeconds = { 16f, 18f, 18f, 16f, 20f };
    private static readonly int[] BuiltInNoteCounts = { 64, 72, 40, 80, 48 };
    private static readonly float[] BuiltInDecay = { 3.2f, 2.8f, 1.8f, 4.2f, 2.4f };
    private static readonly float[] BuiltInPadGain = { 0.028f, 0.022f, 0.034f, 0.024f, 0.032f };

    private static float[] BuildBuiltInBgmSamples(int sampleRate)
    {
        return BuildBuiltInBgmSamples(sampleRate, 0);
    }

    private static float[] BuildBuiltInBgmSamples(int sampleRate, int trackIndex)
    {
        trackIndex = Mathf.Clamp(trackIndex, 0, BuiltInScales.Length - 1);
        int seconds = Mathf.RoundToInt(BuiltInSeconds[trackIndex]);
        float[] data = new float[sampleRate * seconds];

        float[] scale = BuiltInScales[trackIndex];
        int[] pattern = BuiltInPatterns[trackIndex];
        float[] chordRoots = BuiltInChords[trackIndex];
        int noteCount = BuiltInNoteCounts[trackIndex];
        float decay = BuiltInDecay[trackIndex];
        float padGain = BuiltInPadGain[trackIndex];
        float step = seconds / (float)noteCount;

        for (int n = 0; n < noteCount; n++)
        {
            float frequency = scale[pattern[n % pattern.Length]];
            AddTone(data, sampleRate, n * step, frequency, 0.085f, 1.0f, decay);
            if (trackIndex == 2 && n % 4 == 2)
            {
                AddTone(data, sampleRate, n * step + step * 0.5f, frequency * 2f, 0.020f, 1.4f, 1.6f);
            }
            if (n % 8 == 0)
            {
                AddTone(data, sampleRate, n * step, frequency * 0.5f, 0.03f, 1.6f, decay * 0.7f);
            }
        }

        int blockCount = 4;
        float blockLength = seconds / (float)blockCount;
        for (int block = 0; block < blockCount; block++)
        {
            float root = chordRoots[block % chordRoots.Length];
            int startSample = Mathf.RoundToInt(block * blockLength * sampleRate);
            int length = Mathf.RoundToInt(blockLength * sampleRate);
            for (int i = 0; i < length && startSample + i < data.Length; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / blockLength));
                env *= env * padGain;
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
                                float frequency, float amplitude, float duration, float decayRate = 3.2f)
    {
        int start = Mathf.RoundToInt(startSeconds * sampleRate);
        int length = Mathf.RoundToInt(duration * sampleRate);
        for (int i = 0; i < length && start + i < data.Length; i++)
        {
            float t = i / (float)sampleRate;
            float attack = 1f - Mathf.Exp(-t * 90f);
            float decay = Mathf.Exp(-t * decayRate);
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
            Advance(true);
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
        string playingKey = CurrentTrack != null ? CurrentTrack.key : null;
        if (CurrentTrack != null && string.IsNullOrEmpty(playingKey))
        {
            playingKey = TrackKey(CurrentTrack);
        }
        string playingPath = CurrentTrack != null ? CurrentTrack.filePath : null;
        bool wasPlaying = playing && bgmSource != null && bgmSource.clip != null;

        tracks.Clear();

        if (builtInTracks.Count > 0)
        {
            tracks.AddRange(builtInTracks);
        }
        else if (bgmClip != null)
        {
            tracks.Add(new TrackInfo
            {
                displayName = "Hakoniwa · 内置八音盒",
                filePath = string.Empty,
                clip = bgmClip,
                builtIn = true,
                key = "B:Hakoniwa · 内置八音盒"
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
                    builtIn = false,
                    key = "F:" + Path.GetFileName(file)
                });
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[AudioManager] 读取音乐文件夹失败：" + e.Message);
        }

        ApplyPlaylistPrefs();

        if (tracks.Count == 0)
        {
            currentIndex = -1;
        }
        else if (playingKey != null)
        {
            currentIndex = tracks.FindIndex(t => t.key == playingKey);
            if (currentIndex < 0)
            {
                currentIndex = Mathf.Max(0, FindFirstEnabled());
            }
        }
        else if (currentIndex < 0 || currentIndex >= tracks.Count)
        {
            currentIndex = Mathf.Max(0, FindFirstEnabled());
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

        Debug.Log("[AudioManager] 播放列表已刷新：" + tracks.Count + " 首（内置 " + builtInTracks.Count + " 首，启用 " + EnabledTrackCount + " 首，模式 " + CurrentPlayModeLabel + "）");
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
            currentIndex = Mathf.Max(0, FindFirstEnabled());
        }

        if (currentIndex < 0 || currentIndex >= tracks.Count) return;
        if (!tracks[currentIndex].enabled)
        {
            int nextEnabled = FindNextEnabled(currentIndex, true, false);
            if (nextEnabled < 0)
            {
                playing = false;
                if (bgmSource != null) bgmSource.Stop();
                PlayStateChanged?.Invoke();
                return;
            }
            currentIndex = nextEnabled;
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
        Advance(false);
    }

    public void Previous()
    {
        if (tracks.Count == 0) return;
        bool wrap = playMode != (int)PlayMode.Sequence;
        int prev = FindNextEnabled(currentIndex, wrap, true);
        if (prev >= 0)
        {
            currentIndex = prev;
            Play();
        }
    }

    public void PlayIndex(int index)
    {
        if (index < 0 || index >= tracks.Count) return;
        if (!tracks[index].enabled)
        {
            PlaylistChanged?.Invoke();
            return;
        }
        currentIndex = index;
        Play();
    }

    /// <summary>手动 / 自动切到下一首；auto 为 true 时按当前播放模式处理单曲循环与列表结尾。</summary>
    private void Advance(bool auto)
    {
        if (tracks.Count == 0) return;

        if (auto && playMode == (int)PlayMode.SingleLoop && CurrentTrack != null &&
            CurrentTrack.enabled && CurrentTrack.clip != null)
        {
            Play();
            return;
        }

        int next = -1;
        if (playMode == (int)PlayMode.Shuffle)
        {
            next = FindRandomEnabled();
        }
        else
        {
            bool wrap = playMode != (int)PlayMode.Sequence;
            next = FindNextEnabled(currentIndex, wrap, false);
        }

        if (next < 0)
        {
            playing = false;
            if (bgmSource != null) bgmSource.Stop();
            PlayStateChanged?.Invoke();
            return;
        }

        currentIndex = next;
        Play();
    }

    private int FindFirstEnabled()
    {
        for (int i = 0; i < tracks.Count; i++) if (tracks[i].enabled) return i;
        return -1;
    }

    private int FindNextEnabled(int from, bool wrap, bool backward)
    {
        int count = tracks.Count;
        if (count == 0) return -1;
        int step = backward ? -1 : 1;
        for (int n = 1; n <= count; n++)
        {
            int idx = from + step * n;
            if (idx < 0 || idx >= count)
            {
                if (!wrap) return -1;
                idx = ((idx % count) + count) % count;
            }
            if (tracks[idx].enabled) return idx;
        }
        return -1;
    }

    private int FindRandomEnabled()
    {
        int count = tracks.Count;
        if (count == 0) return -1;
        int enabled = 0;
        for (int i = 0; i < count; i++) if (tracks[i].enabled) enabled++;
        if (enabled == 0) return -1;
        if (enabled == 1) return FindFirstEnabled();
        for (int attempt = 0; attempt < 20; attempt++)
        {
            int idx = UnityEngine.Random.Range(0, count);
            if (tracks[idx].enabled && idx != currentIndex) return idx;
        }
        return FindNextEnabled(currentIndex, true, false);
    }

    /// <summary>切换曲目是否加入播放队列。</summary>
    public void ToggleTrackEnabled(int index)
    {
        if (index < 0 || index >= tracks.Count) return;
        SetTrackEnabled(index, !tracks[index].enabled);
    }

    public void SetTrackEnabled(int index, bool enabled)
    {
        if (index < 0 || index >= tracks.Count) return;
        if (tracks[index].enabled == enabled) return;
        tracks[index].enabled = enabled;
        SavePlaylistPrefs();

        if (!enabled && index == currentIndex && playing)
        {
            int next = FindNextEnabled(index, playMode != (int)PlayMode.Sequence, false);
            if (next >= 0)
            {
                currentIndex = next;
                Play();
                return;
            }
            playing = false;
            if (bgmSource != null) bgmSource.Stop();
            PlayStateChanged?.Invoke();
        }
        PlaylistChanged?.Invoke();
    }

    public void SetAllTracksEnabled(bool enabled)
    {
        for (int i = 0; i < tracks.Count; i++) tracks[i].enabled = enabled;
        SavePlaylistPrefs();
        if (!enabled && playing)
        {
            playing = false;
            if (bgmSource != null) bgmSource.Stop();
            PlayStateChanged?.Invoke();
        }
        PlaylistChanged?.Invoke();
    }

    /// <summary>调整曲目在播放列表中的位置（delta = -1 上移，+1 下移）。</summary>
    public void MoveTrack(int index, int delta)
    {
        int target = index + delta;
        if (index < 0 || index >= tracks.Count || target < 0 || target >= tracks.Count) return;
        TrackInfo current = CurrentTrack;
        TrackInfo temp = tracks[index];
        tracks[index] = tracks[target];
        tracks[target] = temp;
        if (current != null)
        {
            int newCurrent = tracks.IndexOf(current);
            if (newCurrent >= 0) currentIndex = newCurrent;
        }
        SavePlaylistPrefs();
        PlaylistChanged?.Invoke();
    }

    public void SetPlayMode(int mode)
    {
        mode = Mathf.Clamp(mode, 0, 3);
        if (playMode == mode) return;
        playMode = mode;
        PlayerPrefs.SetInt(PlayModePrefKey, playMode);
        PlayerPrefs.Save();
        PlaylistChanged?.Invoke();
    }

    private static string TrackKey(TrackInfo track)
    {
        if (!string.IsNullOrEmpty(track.key)) return track.key;
        return track.builtIn ? "B:" + track.displayName : "F:" + Path.GetFileName(track.filePath ?? track.displayName);
    }

    private void ApplyPlaylistPrefs()
    {
        HashSet<string> disabled = new HashSet<string>();
        string disabledRaw = PlayerPrefs.GetString(PlaylistDisabledPrefKey, string.Empty);
        if (!string.IsNullOrEmpty(disabledRaw))
        {
            foreach (string key in disabledRaw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
                disabled.Add(key);
        }

        for (int i = 0; i < tracks.Count; i++)
        {
            if (string.IsNullOrEmpty(tracks[i].key)) tracks[i].key = TrackKey(tracks[i]);
            tracks[i].enabled = !disabled.Contains(tracks[i].key);
        }

        string orderRaw = PlayerPrefs.GetString(PlaylistOrderPrefKey, string.Empty);
        if (!string.IsNullOrEmpty(orderRaw))
        {
            string[] order = orderRaw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            Dictionary<string, int> rank = new Dictionary<string, int>();
            for (int i = 0; i < order.Length; i++) if (!rank.ContainsKey(order[i])) rank[order[i]] = i;
            var indexed = new List<KeyValuePair<int, TrackInfo>>();
            for (int i = 0; i < tracks.Count; i++)
            {
                int r;
                if (!rank.TryGetValue(tracks[i].key, out r)) r = 10000 + i;
                indexed.Add(new KeyValuePair<int, TrackInfo>(r, tracks[i]));
            }
            indexed.Sort((a, b) => a.Key.CompareTo(b.Key));
            tracks.Clear();
            for (int i = 0; i < indexed.Count; i++) tracks.Add(indexed[i].Value);
        }
    }

    private void SavePlaylistPrefs()
    {
        string disabled = string.Empty;
        string order = string.Empty;
        for (int i = 0; i < tracks.Count; i++)
        {
            if (string.IsNullOrEmpty(tracks[i].key)) tracks[i].key = TrackKey(tracks[i]);
            if (!tracks[i].enabled)
            {
                if (disabled.Length > 0) disabled += "\n";
                disabled += tracks[i].key;
            }
            if (order.Length > 0) order += "\n";
            order += tracks[i].key;
        }
        PlayerPrefs.SetString(PlaylistDisabledPrefKey, disabled);
        PlayerPrefs.SetString(PlaylistOrderPrefKey, order);
        PlayerPrefs.Save();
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
