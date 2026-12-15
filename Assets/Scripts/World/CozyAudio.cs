using System;
using UnityEngine;

/// <summary>
/// 环境声与生活音效：全部运行时程序化生成，不随仓库分发任何音频文件。
/// 风声/细雨/落雪随天气切换，电视和唱片机有 3D 空间底噪，脚步/衣物/蒸笼/茶/风铃为轻量反馈。
/// </summary>
public class CozyAudio : MonoBehaviour
{
    public static CozyAudio Instance { get; private set; }

    [SerializeField] private Vector3 tvWorldPosition = new Vector3(-0.76f, 1.46f, 2.05f);
    [SerializeField] private Vector3 turntableWorldPosition = new Vector3(-0.49f, 0.60f, 1.86f);

    private AudioSource windSource;
    private AudioSource rainSource;
    private AudioSource snowSource;
    private AudioSource tvSource;
    private AudioSource vinylSource;
    private AudioSource oneShotSource;

    private AudioClip[] chimeClips;
    private AudioClip footstepClip;
    private AudioClip clothClip;
    private AudioClip steamClip;
    private AudioClip sipClip;

    private RainController rain;
    private DayNightController dayNight;
    private float rainLevel;
    private float snowLevel;
    private float windLevel = 0.24f;
    private float vinylLevel;
    private float environmentTimer;

    public float MasterGain
    {
        get
        {
            if (AudioManager.Instance == null) return 0.7f;
            return AudioManager.Instance.IsMuted ? 0f : AudioManager.Instance.Volume;
        }
    }

    public float AmbientGain
    {
        get
        {
            if (AudioManager.Instance == null) return 0.6f;
            if (AudioManager.Instance.IsMuted) return 0f;
            return AudioManager.Instance.Volume * AudioManager.Instance.AmbientVolume;
        }
    }

    public void SetupWorldPoints(Vector3 tv, Vector3 turntable)
    {
        tvWorldPosition = tv;
        turntableWorldPosition = turntable;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        CreateClips();
        CreateSources();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void CreateClips()
    {
        const int sr = 22050;
        chimeClips = new[]
        {
            BuildChime(sr, new[] { 1568f, 2093f, 2637f }, 0.0f, 1.9f, 11),
            BuildChime(sr, new[] { 1760f, 2349f, 3136f }, 0.07f, 2.1f, 23),
            BuildChime(sr, new[] { 1318.5f, 1975.5f, 2637f }, 0.04f, 1.8f, 37),
            BuildChime(sr, new[] { 1568f, 1975.5f, 2349f }, 0.11f, 2.2f, 51)
        };
        footstepClip = BuildFootstep(sr, 71);
        clothClip = BuildCloth(sr, 89);
        steamClip = BuildSteam(sr, 97);
        sipClip = BuildSip(sr, 113);
    }

    private void CreateSources()
    {
        windSource = MakeLoop("WindLoop", BuildWind(22050, 8f, 3), 0f);
        rainSource = MakeLoop("RainLoop", BuildRain(22050, 7f, 5), 0f);
        snowSource = MakeLoop("SnowLoop", BuildSnow(22050, 9f, 7), 0f);
        tvSource = MakeLoop("TVHumLoop", BuildTvHum(22050, 4f), 0.015f, true, tvWorldPosition, 0.9f, 4.2f);
        vinylSource = MakeLoop("VinylLoop", BuildVinyl(22050, 5f, 13), 0.0f, true, turntableWorldPosition, 0.8f, 4.0f);
        oneShotSource = gameObject.AddComponent<AudioSource>();
        oneShotSource.playOnAwake = false;
        oneShotSource.loop = false;
        oneShotSource.spatialBlend = 0f;

        windSource.Play();
        rainSource.Play();
        snowSource.Play();
        tvSource.Play();
        vinylSource.Play();
    }

    private AudioSource MakeLoop(string name, AudioClip clip, float baseVolume,
                                 bool spatial = false, Vector3 position = default, float minDist = 1f, float maxDist = 8f)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        if (spatial) go.transform.position = position;
        AudioSource source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.volume = baseVolume;
        source.spatialBlend = spatial ? 1f : 0f;
        if (spatial)
        {
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDist;
            source.maxDistance = maxDist;
            source.dopplerLevel = 0f;
        }
        if (clip != null) source.Play();
        return source;
    }

    private void Start()
    {
        FindEnvironment();
    }

    private void FindEnvironment()
    {
        if (rain == null) rain = FindFirstObjectByType<RainController>();
        if (dayNight == null) dayNight = FindFirstObjectByType<DayNightController>();
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float master = AmbientGain;
        environmentTimer -= dt;
        if (environmentTimer <= 0f)
        {
            environmentTimer = 1f;
            FindEnvironment();
        }

        float targetRain = 0f;
        float targetSnow = 0f;
        float weatherAmount = 0f;
        if (rain != null)
        {
            targetRain = rain.Weather == WeatherKind.Drizzle ? 1f : 0f;
            targetSnow = rain.Weather == WeatherKind.Snow ? 1f : 0f;
            weatherAmount = rain.CurrentAmount;
        }
        if (rain != null && rain.IsRaining && rain.CurrentAmount > 0.01f) targetRain = Mathf.Max(targetRain, rain.CurrentAmount);
        if (rain != null && rain.IsSnowing && rain.CurrentAmount > 0.01f) targetSnow = Mathf.Max(targetSnow, rain.CurrentAmount);

        rainLevel = Mathf.MoveTowards(rainLevel, targetRain, dt * 0.6f);
        snowLevel = Mathf.MoveTowards(snowLevel, targetSnow, dt * 0.5f);
        float night = dayNight != null ? dayNight.NightAmount : 0f;
        float targetWind = 0.19f + weatherAmount * 0.22f + night * 0.035f;
        windLevel = Mathf.MoveTowards(windLevel, targetWind, dt * 0.12f);

        if (windSource != null) windSource.volume = windLevel * master;
        if (rainSource != null) rainSource.volume = rainLevel * 0.55f * master;
        if (snowSource != null) snowSource.volume = snowLevel * 0.42f * master;
        if (tvSource != null) tvSource.volume = 0.10f * master;
        bool musicPlaying = AudioManager.Instance != null && AudioManager.Instance.IsPlaying;
        vinylLevel = Mathf.MoveTowards(vinylLevel, musicPlaying ? 1f : 0f, dt * 2.5f);
        if (vinylSource != null) vinylSource.volume = vinylLevel * 0.16f * master;
        if (oneShotSource != null) oneShotSource.volume = master;
    }

    public AudioClip GetRandomChimeClip()
    {
        if (chimeClips == null || chimeClips.Length == 0) return null;
        return chimeClips[UnityEngine.Random.Range(0, chimeClips.Length)];
    }

    public void PlayFootstep(float intensity)
    {
        if (oneShotSource == null || footstepClip == null) return;
        oneShotSource.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
        oneShotSource.PlayOneShot(footstepClip, Mathf.Clamp(intensity, 0.3f, 1.2f) * 0.28f);
    }

    public void PlayCloth()
    {
        if (oneShotSource == null || clothClip == null) return;
        oneShotSource.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
        oneShotSource.PlayOneShot(clothClip, 0.26f);
    }

    public void PlaySteam()
    {
        if (oneShotSource == null || steamClip == null) return;
        oneShotSource.pitch = 1f;
        oneShotSource.PlayOneShot(steamClip, 0.32f);
    }

    public void PlaySip()
    {
        if (oneShotSource == null || sipClip == null) return;
        oneShotSource.pitch = UnityEngine.Random.Range(0.97f, 1.04f);
        oneShotSource.PlayOneShot(sipClip, 0.28f);
    }

    // ------------------------------------------------------------
    // 程序化音频生成
    // ------------------------------------------------------------

    private static float NextNoise(ref uint state)
    {
        state = state * 1664525u + 1013904223u;
        return ((state >> 8) & 0xFFFFFF) / 8388607.5f - 1f;
    }

    private static AudioClip BuildWind(int srw, float seconds, uint seed)
    {
        int sr = 22050;
        int count = Mathf.RoundToInt(seconds * sr);
        float[] data = new float[count];
        float lp1 = 0f, lp2 = 0f;
        uint state = seed * 9781u + 1u;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sr;
            float noise = NextNoise(ref state);
            lp1 += 0.014f * (noise - lp1);
            lp2 += 0.045f * (lp1 - lp2);
            float gust = 0.55f + 0.28f * Mathf.Sin(2f * Mathf.PI * 0.11f * t + 0.7f)
                                 + 0.17f * Mathf.Sin(2f * Mathf.PI * 0.27f * t + 2.1f);
            data[i] = (lp1 * 2.4f + lp2 * 0.9f) * gust * 2.2f;
        }
        return FinishClip("CozyWind", data, sr, 0.45f, 0.35f, 0.45f);
    }

    private static AudioClip BuildSnow(int sr, float seconds, uint seed)
    {
        int count = Mathf.RoundToInt(seconds * sr);
        float[] data = new float[count];
        float lp = 0f;
        uint state = seed * 3571u + 9u;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sr;
            float n = NextNoise(ref state);
            lp += 0.01f * (n - lp);
            float swell = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 0.08f * t);
            data[i] = (lp * 3.2f + n * 0.012f) * swell;
        }
        return FinishClip("CozySnow", data, sr, 0.25f, 0.4f, 0.5f);
    }

    private static AudioClip BuildRain(int sr, float seconds, uint seed)
    {
        int count = Mathf.RoundToInt(seconds * sr);
        float[] data = new float[count];
        float lp = 0f;
        uint state = seed * 7919u + 5u;
        for (int i = 0; i < count; i++)
        {
            float n = NextNoise(ref state);
            lp += 0.16f * (n - lp);
            data[i] = n * 0.16f + lp * 0.35f;
            if (Mathf.Abs(NextNoise(ref state)) > 0.9965f)
            {
                int len = Mathf.Min(count - i, sr / 35);
                for (int j = 0; j < len; j++)
                {
                    float e = 1f - j / (float)len;
                    data[i + j] += Mathf.Sin(j * 0.16f) * e * e * 0.25f;
                }
            }
        }
        return FinishClip("CozyRain", data, sr, 0.42f, 0.18f, 0.28f);
    }

    private static AudioClip BuildTvHum(int sr, float seconds)
    {
        int count = Mathf.RoundToInt(seconds * sr);
        float[] data = new float[count];
        uint state = 331u;
        float lp = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sr;
            float n = NextNoise(ref state);
            lp += 0.02f * (n - lp);
            data[i] = Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.25f
                      + Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.12f
                      + Mathf.Sin(2f * Mathf.PI * 180f * t) * 0.04f
                      + lp * 0.6f;
        }
        return FinishClip("CozyTvHum", data, sr, 0.2f, 0.2f, 0.2f);
    }

    private static AudioClip BuildVinyl(int sr, float seconds, uint seed)
    {
        int count = Mathf.RoundToInt(seconds * sr);
        float[] data = new float[count];
        uint state = seed * 6151u + 3u;
        float lp = 0f;
        for (int i = 0; i < count; i++)
        {
            float n = NextNoise(ref state);
            lp += 0.08f * (n - lp);
            data[i] = lp * 0.10f + n * 0.015f;
            if (Mathf.Abs(NextNoise(ref state)) > 0.989f)
            {
                float amp = 0.12f + 0.18f * Mathf.Abs(NextNoise(ref state));
                int len = Mathf.Min(count - i, sr / 400);
                for (int j = 0; j < len; j++)
                {
                    float e = 1f - j / (float)len;
                    data[i + j] += (j % 2 == 0 ? 1f : -1f) * amp * e * e;
                }
            }
        }
        return FinishClip("CozyVinyl", data, sr, 0.35f, 0.15f, 0.15f);
    }

    private static AudioClip BuildChime(int sr, float[] notes, float stagger, float duration, uint seed)
    {
        int count = Mathf.RoundToInt(duration * sr);
        float[] data = new float[count];
        for (int n = 0; n < notes.Length; n++)
        {
            float start = n * stagger + (seed % 5) * 0.008f;
            AddBell(data, sr, start, notes[n], 0.55f - n * 0.1f, 2.2f);
        }
        return FinishClip("CozyChime" + seed, data, sr, 0.5f, 0.004f, 0.25f);
    }

    private static void AddBell(float[] data, int sr, float start, float freq, float amp, float decay)
    {
        int s = Mathf.RoundToInt(start * sr);
        for (int i = s; i < data.Length; i++)
        {
            float t = (i - s) / (float)sr;
            float attack = 1f - Mathf.Exp(-t * 160f);
            float env = attack * Mathf.Exp(-t * decay);
            if (env < 0.0003f) break;
            float v = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.62f
                      + Mathf.Sin(2f * Mathf.PI * freq * 2.76f * t) * 0.18f * Mathf.Exp(-t * 1.3f)
                      + Mathf.Sin(2f * Mathf.PI * freq * 5.4f * t) * 0.08f * Mathf.Exp(-t * 2.2f);
            data[i] += v * env * amp;
        }
    }

    private static AudioClip BuildFootstep(int sr, uint seed)
    {
        int count = Mathf.RoundToInt(0.16f * sr);
        float[] data = new float[count];
        uint state = seed * 131u + 7u;
        float lp = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 34f);
            float n = NextNoise(ref state);
            lp += 0.05f * (n - lp);
            data[i] = Mathf.Sin(2f * Mathf.PI * (88f - 25f * t) * t) * env * 0.55f
                      + lp * env * 0.8f;
        }
        return FinishClip("CozyStep", data, sr, 0.45f, 0.003f, 0.04f);
    }

    private static AudioClip BuildCloth(int sr, uint seed)
    {
        int count = Mathf.RoundToInt(0.32f * sr);
        float[] data = new float[count];
        uint state = seed * 223u + 3u;
        float lp = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.32f));
            env *= env;
            float n = NextNoise(ref state);
            lp += 0.12f * (n - lp);
            data[i] = lp * env * 0.6f;
        }
        return FinishClip("CozyCloth", data, sr, 0.32f, 0.02f, 0.08f);
    }

    private static AudioClip BuildSteam(int sr, uint seed)
    {
        int count = Mathf.RoundToInt(0.85f * sr);
        float[] data = new float[count];
        uint state = seed * 419u + 11u;
        float lp = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 4.2f) * (1f - Mathf.Exp(-t * 45f));
            float n = NextNoise(ref state);
            lp += 0.35f * (n - lp);
            data[i] = (lp - n * 0.22f) * env * 0.55f;
        }
        return FinishClip("CozySteam", data, sr, 0.35f, 0.008f, 0.15f);
    }

    private static AudioClip BuildSip(int sr, uint seed)
    {
        int count = Mathf.RoundToInt(0.34f * sr);
        float[] data = new float[count];
        uint state = seed * 557u + 2u;
        float lp = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.34f));
            float n = NextNoise(ref state);
            lp += 0.25f * (n - lp);
            float tone = Mathf.Sin(2f * Mathf.PI * (420f + 260f * t) * t) * 0.16f;
            data[i] = (lp * 0.4f + tone) * env;
        }
        return FinishClip("CozySip", data, sr, 0.32f, 0.01f, 0.1f);
    }

    private static AudioClip FinishClip(string name, float[] data, int sr, float peakTarget, float fadeIn, float fadeOut)
    {
        float peak = 0.0001f;
        for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        float scale = peakTarget / peak;
        for (int i = 0; i < data.Length; i++) data[i] *= scale;

        int inN = Mathf.Min(data.Length, Mathf.RoundToInt(fadeIn * sr));
        int outN = Mathf.Min(data.Length, Mathf.RoundToInt(fadeOut * sr));
        for (int i = 0; i < inN; i++) data[i] *= i / (float)inN;
        for (int i = 0; i < outN; i++) data[data.Length - 1 - i] *= i / (float)outN;

        AudioClip clip = AudioClip.Create(name, data.Length, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
