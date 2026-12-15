using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public enum WeatherKind
{
    Clear = 0,
    Drizzle = 1,
    Snow = 2,
    Cloudy = 3,
    Fog = 4
}

/// <summary>
/// 天气效果：默认跟随 WeatherService 的真实天气；按 Y 可进入手动演示（晴/细雨/雪/多云/雾/回到实时）。
/// 细雨 = 稀疏雨丝 + 小水花 + 轻雾 + 檐口滴水；雪 = 缓慢飘落的雪花粒子。
/// 降水只生成在屋顶覆盖范围之外，避免直接落进室内。
/// </summary>
public class RainController : MonoBehaviour
{
    [Header("引用")]
    [SerializeField] private DayNightController dayNight;

    [Header("参数")]
    [SerializeField] private float fadeInDuration = 2.0f;
    [SerializeField] private float fadeOutDuration = 1.2f;
    [SerializeField] private float drizzleDropsPerSquareMeter = 2.4f;
    [SerializeField] private float snowFlakesPerSquareMeter = 1.5f;
    [SerializeField] private float interiorHalfExtent = 2.51f;

    private struct Emitter
    {
        public ParticleSystem system;
        public float baseRate;
        public int baseMaxParticles;
        public WeatherKind kind;
    }

    private readonly List<Emitter> emitters = new List<Emitter>();
    private Material rainMaterial;
    private Material splashMaterial;
    private Material mistMaterial;
    private Material snowMaterial;
    private Texture2D rainTexture;
    private Texture2D splashTexture;
    private Texture2D mistTexture;
    private Texture2D snowTexture;
    private Transform weatherRoot;

    private WeatherKind weather = WeatherKind.Clear;
    private float drizzleAmount;
    private float snowAmount;
    private float cloudyAmount;
    private float fogAmount;
    private float nightAmount;
    private bool manualOverride;

    public WeatherKind Weather
    {
        get { return weather; }
    }

    public bool IsRaining
    {
        get { return weather == WeatherKind.Drizzle; }
    }

    public bool IsSnowing
    {
        get { return weather == WeatherKind.Snow; }
    }

    public bool IsClear
    {
        get { return weather == WeatherKind.Clear; }
    }

    public bool IsManualOverride
    {
        get { return manualOverride; }
    }

    public float CurrentAmount
    {
        get { return Mathf.Max(Mathf.Max(drizzleAmount, snowAmount), Mathf.Max(cloudyAmount, fogAmount)); }
    }

    public void Setup(DayNightController environment)
    {
        dayNight = environment;
    }

    public void Setup(DayNightController environment, float interiorHalfSize)
    {
        dayNight = environment;
        interiorHalfExtent = Mathf.Max(0.5f, interiorHalfSize);
    }

    private void Awake()
    {
        if (dayNight == null)
        {
            dayNight = FindFirstObjectByType<DayNightController>();
        }
    }

    public void SetWeather(WeatherKind kind)
    {
        manualOverride = true;
        weather = kind;
    }

    /// <summary>真实天气服务调用：手动演示天气时不覆盖。</summary>
    public void ApplyLiveWeather(WeatherKind kind)
    {
        if (manualOverride)
        {
            return;
        }
        weather = kind;
    }

    /// <summary>退出手动演示，回到 WeatherService 的实时天气。</summary>
    public void ClearManualOverride()
    {
        manualOverride = false;
        if (WeatherService.Instance != null)
        {
            WeatherService.Instance.ApplyLatestWeather();
        }
        else
        {
            weather = WeatherKind.Clear;
        }
    }

    private static readonly WeatherKind[] ManualCycle =
    {
        WeatherKind.Clear, WeatherKind.Drizzle, WeatherKind.Snow,
        WeatherKind.Cloudy, WeatherKind.Fog
    };

    public void CycleWeather()
    {
        if (!manualOverride)
        {
            manualOverride = true;
            weather = WeatherKind.Clear;
            return;
        }

        int index = System.Array.IndexOf(ManualCycle, weather);
        index = index + 1;
        if (index >= ManualCycle.Length)
        {
            // 回到实时天气
            manualOverride = false;
            if (WeatherService.Instance != null)
            {
                WeatherService.Instance.ApplyLatestWeather();
            }
            else
            {
                weather = WeatherKind.Clear;
            }
            return;
        }

        weather = ManualCycle[index];
    }

    public void SetRaining(bool value)
    {
        if (value)
        {
            SetWeather(WeatherKind.Drizzle);
        }
        else if (weather == WeatherKind.Drizzle)
        {
            SetWeather(WeatherKind.Clear);
        }
    }

    /// <summary>画面档位改变粒子密度时调用：同步各发射器的最大粒子数与发射率缩放。</summary>
    public void RefreshParticleDensity()
    {
        float mult = VisualQualityController.ParticleMultiplier;
        for (int i = 0; i < emitters.Count; i++)
        {
            Emitter emitter = emitters[i];
            if (emitter.system == null) continue;
            ParticleSystem.MainModule main = emitter.system.main;
            main.maxParticles = Mathf.Max(1, Mathf.CeilToInt(emitter.baseMaxParticles * mult));
        }
        ApplyWeather();
    }

    public void ToggleRain()
    {
        if (weather == WeatherKind.Clear)
        {
            SetWeather(WeatherKind.Drizzle);
        }
        else
        {
            SetWeather(WeatherKind.Clear);
        }
    }

    private void Start()
    {
        BuildWeather();
        ApplyWeather();
    }

    private void Update()
    {
        if (!GameInput.ModalUiOpen && GameInput.WeatherTogglePressed)
        {
            CycleWeather();
        }

        float dt = Time.unscaledDeltaTime;
        float drizzleTarget = weather == WeatherKind.Drizzle ? 1f : 0f;
        float snowTarget = weather == WeatherKind.Snow ? 1f : 0f;
        float cloudyTarget = weather == WeatherKind.Cloudy ? 1f : 0f;
        float fogTarget = weather == WeatherKind.Fog ? 1f : 0f;

        float drizzleDuration = drizzleTarget > drizzleAmount ? fadeInDuration : fadeOutDuration;
        float snowDuration = snowTarget > snowAmount ? fadeInDuration : fadeOutDuration;
        drizzleAmount = Mathf.MoveTowards(drizzleAmount, drizzleTarget,
            dt / Mathf.Max(0.01f, drizzleDuration));
        snowAmount = Mathf.MoveTowards(snowAmount, snowTarget,
            dt / Mathf.Max(0.01f, snowDuration));
        cloudyAmount = Mathf.MoveTowards(cloudyAmount, cloudyTarget,
            dt / Mathf.Max(0.01f, cloudyTarget > cloudyAmount ? fadeInDuration : fadeOutDuration));
        fogAmount = Mathf.MoveTowards(fogAmount, fogTarget,
            dt / Mathf.Max(0.01f, fogTarget > fogAmount ? fadeInDuration : fadeOutDuration));

        if (dayNight != null)
        {
            dayNight.RainAmount = Mathf.Max(
                Mathf.Max(drizzleAmount * 0.78f, snowAmount * 0.55f),
                Mathf.Max(cloudyAmount * 0.38f, fogAmount * 0.45f));
            nightAmount = dayNight.NightAmount;
        }

        ApplyWeather();
    }

    private void ApplyWeather()
    {
        float drizzleSmooth = Mathf.SmoothStep(0f, 1f, drizzleAmount);
        float snowSmooth = Mathf.SmoothStep(0f, 1f, snowAmount);
        float fogSmooth = Mathf.SmoothStep(0f, 1f, fogAmount);

        for (int i = 0; i < emitters.Count; i++)
        {
            Emitter emitter = emitters[i];
            if (emitter.system == null)
            {
                continue;
            }

            float amount = emitter.kind == WeatherKind.Snow ? snowSmooth : drizzleSmooth;
            ParticleSystem.EmissionModule emission = emitter.system.emission;
            emission.rateOverTime = emitter.baseRate * amount * VisualQualityController.ParticleMultiplier;
        }

        if (fogSmooth > 0.001f)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.075f * fogSmooth;
            Color dayFog = new Color(0.82f, 0.86f, 0.90f, 1f);
            Color nightFog = new Color(0.24f, 0.28f, 0.36f, 1f);
            RenderSettings.fogColor = Color.Lerp(dayFog, nightFog, nightAmount * 0.85f);
        }
        else
        {
            float weatherFog = Mathf.Max(drizzleSmooth * 0.9f, snowSmooth * 0.85f);
            if (weatherFog > 0.001f)
            {
                Color drizzleDay = new Color(0.78f, 0.83f, 0.88f, 1f);
                Color drizzleNight = new Color(0.16f, 0.19f, 0.27f, 1f);
                Color snowDay = new Color(0.86f, 0.90f, 0.95f, 1f);
                Color snowNight = new Color(0.27f, 0.32f, 0.43f, 1f);

                float total = Mathf.Max(0.001f, drizzleSmooth + snowSmooth);
                Color dayFog = Color.Lerp(drizzleDay, snowDay, snowSmooth / total);
                Color nightFog = Color.Lerp(drizzleNight, snowNight, snowSmooth / total);

                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogDensity = Mathf.Lerp(0.028f, 0.032f, snowSmooth / total) * weatherFog;
                RenderSettings.fogColor = Color.Lerp(dayFog, nightFog, nightAmount * 0.85f);
            }
            else
            {
                RenderSettings.fog = false;
            }
        }
    }

    private void BuildWeather()
    {
        if (weatherRoot != null)
        {
            return;
        }

        rainTexture = CreateStreakTexture();
        splashTexture = CreateSplashTexture();
        mistTexture = CreateMistTexture();
        snowTexture = CreateSnowTexture();
        rainMaterial = CreateParticleMaterial("RuntimeRainMaterial", rainTexture);
        splashMaterial = CreateParticleMaterial("RuntimeSplashMaterial", splashTexture);
        mistMaterial = CreateParticleMaterial("RuntimeMistMaterial", mistTexture);
        snowMaterial = CreateParticleMaterial("RuntimeSnowMaterial", snowTexture);

        GameObject rootGo = new GameObject("WeatherParticles");
        rootGo.transform.SetParent(transform, false);
        weatherRoot = rootGo.transform;

        float hole = Mathf.Max(0.5f, interiorHalfExtent);

        // 细雨：稀疏雨丝 + 小水花 + 轻雾 + 屋檐滴水
        BuildBandSet("Drizzle", 6.5f, hole, CreateDrizzleStreakBand);
        BuildBandSet("DrizzleSplash", 4.25f, hole, CreateSplashBand);
        BuildBandSet("DrizzleMist", 4.6f, hole, CreateMistBand);
        BuildEaveDrips();

        // 雪：缓慢飘落的雪花
        BuildBandSet("Snow", 6.5f, hole, CreateSnowBand);
    }

    private void BuildBandSet(string prefix, float halfExtent, float hole,
                              System.Action<string, Vector3, Vector2> create)
    {
        float sideWidth = Mathf.Max(0.35f, halfExtent - hole);
        float sideDepth = halfExtent * 2f;
        float outerDepth = sideWidth;
        float middleWidth = hole * 2f;

        create(prefix + "West",
            new Vector3(-(hole + sideWidth * 0.5f), 0f, 0f),
            new Vector2(sideWidth, sideDepth));
        create(prefix + "East",
            new Vector3(hole + sideWidth * 0.5f, 0f, 0f),
            new Vector2(sideWidth, sideDepth));
        create(prefix + "North",
            new Vector3(0f, 0f, hole + outerDepth * 0.5f),
            new Vector2(middleWidth, outerDepth));
        create(prefix + "South",
            new Vector3(0f, 0f, -(hole + outerDepth * 0.5f)),
            new Vector2(middleWidth, outerDepth));
    }

    private ParticleSystem CreateBaseSystem(string name, Vector3 localPosition)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(weatherRoot, false);
        go.transform.localPosition = localPosition;
        return go.AddComponent<ParticleSystem>();
    }

    private void CreateDrizzleStreakBand(string name, Vector3 planarCenter, Vector2 size)
    {
        float area = Mathf.Max(1f, size.x * size.y);
        float baseRate = area * drizzleDropsPerSquareMeter;

        ParticleSystem system = CreateBaseSystem(name + "Drops",
            new Vector3(planarCenter.x, 7.2f, planarCenter.z));

        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f);
        main.startColor = new Color(0.8f, 0.88f, 1f, 0.42f);
        main.gravityModifier = 0f;
        main.maxParticles = Mathf.CeilToInt(baseRate * 2.0f) + 32;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(size.x, 0.25f, size.y);
        shape.rotation = Vector3.zero;

        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0.3f, 0.95f);
        velocity.y = new ParticleSystem.MinMaxCurve(-7.4f, -5.4f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);

        ParticleSystem.NoiseModule noise = system.noise;
        noise.enabled = true;
        noise.strength = 0.16f;
        noise.frequency = 0.28f;
        noise.scrollSpeed = 0.12f;
        noise.quality = ParticleSystemNoiseQuality.Low;

        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.12f),
                new GradientAlphaKey(1f, 0.78f),
                new GradientAlphaKey(0f, 1f)
            });
        color.color = new ParticleSystem.MinMaxGradient(fade);

        ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 1.8f;
        renderer.velocityScale = 0.04f;
        renderer.cameraVelocityScale = 0f;
        renderer.sharedMaterial = rainMaterial;

        emitters.Add(new Emitter { system = system, baseRate = baseRate, baseMaxParticles = system.main.maxParticles, kind = WeatherKind.Drizzle });
    }

    private void CreateSplashBand(string name, Vector3 planarCenter, Vector2 size)
    {
        float area = Mathf.Max(1f, size.x * size.y);
        float baseRate = area * 0.85f;

        ParticleSystem system = CreateBaseSystem(name + "Splash",
            new Vector3(planarCenter.x, -0.18f, planarCenter.z));

        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.4f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
        main.startColor = new Color(0.86f, 0.93f, 1f, 0.42f);
        main.gravityModifier = 0.5f;
        main.maxParticles = Mathf.CeilToInt(baseRate * 0.6f) + 8;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(size.x, 0.02f, size.y);
        shape.rotation = Vector3.zero;

        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);

        ParticleSystem.SizeOverLifetimeModule sizeModule = system.sizeOverLifetime;
        sizeModule.enabled = true;
        AnimationCurve curve = new AnimationCurve(
            new Keyframe(0f, 0.45f), new Keyframe(0.35f, 1.1f), new Keyframe(1f, 1.45f));
        sizeModule.size = new ParticleSystem.MinMaxCurve(1f, curve);

        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.15f),
                new GradientAlphaKey(0f, 1f)
            });
        color.color = new ParticleSystem.MinMaxGradient(fade);

        ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = splashMaterial;

        emitters.Add(new Emitter { system = system, baseRate = baseRate, baseMaxParticles = system.main.maxParticles, kind = WeatherKind.Drizzle });
    }

    private void CreateMistBand(string name, Vector3 planarCenter, Vector2 size)
    {
        float area = Mathf.Max(1f, size.x * size.y);
        float baseRate = area * 0.12f;

        ParticleSystem system = CreateBaseSystem(name + "Mist",
            new Vector3(planarCenter.x, 0.1f, planarCenter.z));

        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
        main.startColor = new Color(0.82f, 0.88f, 0.96f, 0.08f);
        main.gravityModifier = 0f;
        main.maxParticles = Mathf.CeilToInt(baseRate * 10f) + 4;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(size.x, 0.35f, size.y);
        shape.rotation = Vector3.zero;

        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.01f, 0.04f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);

        ParticleSystem.NoiseModule noise = system.noise;
        noise.enabled = true;
        noise.strength = 0.15f;
        noise.frequency = 0.12f;
        noise.scrollSpeed = 0.05f;
        noise.quality = ParticleSystemNoiseQuality.Low;

        ParticleSystem.SizeOverLifetimeModule sizeModule = system.sizeOverLifetime;
        sizeModule.enabled = true;
        AnimationCurve curve = new AnimationCurve(
            new Keyframe(0f, 0.8f), new Keyframe(1f, 1.3f));
        sizeModule.size = new ParticleSystem.MinMaxCurve(1f, curve);

        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.25f),
                new GradientAlphaKey(1f, 0.7f),
                new GradientAlphaKey(0f, 1f)
            });
        color.color = new ParticleSystem.MinMaxGradient(fade);

        ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = mistMaterial;

        emitters.Add(new Emitter { system = system, baseRate = baseRate, baseMaxParticles = system.main.maxParticles, kind = WeatherKind.Drizzle });
    }

    private void BuildEaveDrips()
    {
        const float roofHalf = 2.25f * 1.08f;
        const float eaveY = 2.92f;
        const float edgeLength = roofHalf * 2f;
        const float ratePerMeter = 3.2f;

        CreateEaveBand("EaveNorth", new Vector3(0f, eaveY, roofHalf), 0f, edgeLength, ratePerMeter);
        CreateEaveBand("EaveSouth", new Vector3(0f, eaveY, -roofHalf), 0f, edgeLength, ratePerMeter);
        CreateEaveBand("EaveEast", new Vector3(roofHalf, eaveY, 0f), 90f, edgeLength, ratePerMeter);
        CreateEaveBand("EaveWest", new Vector3(-roofHalf, eaveY, 0f), 90f, edgeLength, ratePerMeter);
    }

    private void CreateEaveBand(string name, Vector3 position, float yaw, float length,
                                float ratePerMeter)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(weatherRoot, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

        ParticleSystem system = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.46f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.016f);
        main.startColor = new Color(0.82f, 0.9f, 1f, 0.42f);
        main.gravityModifier = 0f;
        main.maxParticles = Mathf.CeilToInt(length * ratePerMeter * 0.6f) + 6;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(length, 0.02f, 0.05f);
        shape.rotation = Vector3.zero;

        Vector3 localOut = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(localOut.x * 0.8f, localOut.x * 0.8f);
        velocity.y = new ParticleSystem.MinMaxCurve(-7.5f, -5.8f);
        velocity.z = new ParticleSystem.MinMaxCurve(localOut.z * 0.8f, localOut.z * 0.8f);

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 1.8f;
        renderer.velocityScale = 0.04f;
        renderer.cameraVelocityScale = 0f;
        renderer.sharedMaterial = rainMaterial;

        emitters.Add(new Emitter { system = system, baseRate = length * ratePerMeter, baseMaxParticles = system.main.maxParticles, kind = WeatherKind.Drizzle });
    }

    private void CreateSnowBand(string name, Vector3 planarCenter, Vector2 size)
    {
        float area = Mathf.Max(1f, size.x * size.y);
        float baseRate = area * snowFlakesPerSquareMeter;

        // 雪花从屋顶上方 4m 左右开始生成，保证切换天气后几秒内就能落进画面
        ParticleSystem system = CreateBaseSystem(name + "Flakes",
            new Vector3(planarCenter.x, 4.2f, planarCenter.z));

        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.8f, 5.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.08f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.075f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(1f, 1f, 1f, 0.95f);
        main.gravityModifier = 0f;
        main.maxParticles = Mathf.CeilToInt(baseRate * 6.5f) + 32;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(size.x, 0.5f, size.y);
        shape.rotation = Vector3.zero;

        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0.12f, 0.55f);
        velocity.y = new ParticleSystem.MinMaxCurve(-1.45f, -0.75f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);

        ParticleSystem.NoiseModule noise = system.noise;
        noise.enabled = true;
        noise.strength = 0.32f;
        noise.frequency = 0.22f;
        noise.scrollSpeed = 0.12f;
        noise.quality = ParticleSystemNoiseQuality.Medium;
        noise.damping = true;

        ParticleSystem.RotationOverLifetimeModule rotation = system.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

        ParticleSystem.SizeOverLifetimeModule sizeModule = system.sizeOverLifetime;
        sizeModule.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 0.7f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0.8f));
        sizeModule.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.12f),
                new GradientAlphaKey(1f, 0.82f),
                new GradientAlphaKey(0f, 1f)
            });
        color.color = new ParticleSystem.MinMaxGradient(fade);

        ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = snowMaterial;

        emitters.Add(new Emitter { system = system, baseRate = baseRate, baseMaxParticles = system.main.maxParticles, kind = WeatherKind.Snow });
    }

    private Material CreateParticleMaterial(string name, Texture2D texture)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        Material material = new Material(shader) { name = name };
        if (material.HasProperty("_BaseMap"))
        {
            material.SetTexture("_BaseMap", texture);
        }
        if (material.HasProperty("_MainTex"))
        {
            material.SetTexture("_MainTex", texture);
        }
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", Color.white);
        }

        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        return material;
    }

    private Texture2D CreateStreakTexture()
    {
        const int width = 12;
        const int height = 48;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[width * height];

        for (int y = 0; y < height; y++)
        {
            float v = (y + 0.5f) / height;
            float vertical = Mathf.Pow(Mathf.Sin(v * Mathf.PI), 0.6f);
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width * 2f - 1f;
                float horizontal = Mathf.Clamp01(1f - Mathf.Abs(u));
                horizontal = horizontal * horizontal * (3f - 2f * horizontal);
                pixels[y * width + x] = new Color(0.88f, 0.94f, 1f, vertical * horizontal * 0.8f);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        return texture;
    }

    private Texture2D CreateSplashTexture()
    {
        const int size = 32;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.62f) / 0.16f, 2f));
                float centerDrop = Mathf.Clamp01(1f - r * 4.5f);
                float alpha = Mathf.Clamp01(ring * 0.85f + centerDrop * 0.5f);
                alpha *= Mathf.SmoothStep(1f, 0.8f, r);
                pixels[y * size + x] = new Color(0.86f, 0.93f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        return texture;
    }

    private Texture2D CreateMistTexture()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float soft = Mathf.Clamp01(1f - r);
                float lobe = 0.72f + 0.28f * Mathf.Sin(Mathf.Atan2(ny, nx) * 3f + r * 5f);
                float alpha = Mathf.Pow(soft, 1.5f) * lobe;
                pixels[y * size + x] = new Color(0.88f, 0.93f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        return texture;
    }

    private Texture2D CreateSnowTexture()
    {
        const int size = 48;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float core = Mathf.Clamp01(1f - r);
                core = core * core * (3f - 2f * core);
                float angle = Mathf.Atan2(ny, nx);
                float star = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 3f)), 10f);
                float rays = Mathf.Clamp01(1f - r * 1.15f) * star * 0.45f;
                float alpha = Mathf.Clamp01(core + rays);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        return texture;
    }

    private void OnDestroy()
    {
        DestroyMaterial(rainMaterial);
        DestroyMaterial(splashMaterial);
        DestroyMaterial(mistMaterial);
        DestroyMaterial(snowMaterial);
        if (rainTexture != null) Destroy(rainTexture);
        if (splashTexture != null) Destroy(splashTexture);
        if (mistTexture != null) Destroy(mistTexture);
        if (snowTexture != null) Destroy(snowTexture);
    }

    private static void DestroyMaterial(Material material)
    {
        if (material != null)
        {
            Destroy(material);
        }
    }
}
