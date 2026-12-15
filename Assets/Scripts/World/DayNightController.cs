using System;
using UnityEngine;

/// <summary>
/// 昼夜系统：只有两个阶段——亮（黄昏晚霞天空）和暗（夜晚天空）；
/// 默认跟随系统真实时间在两阶段间平滑过渡，按 T 可在自动 / 黄昏 / 夜 之间切换。
/// </summary>
public class DayNightController : MonoBehaviour
{
    public enum TimeMode
    {
        Auto = 0,
        Bright = 1,
        Dark = 2
    }

    [Header("引用")]
    [SerializeField] private Light sun;
    [SerializeField] private Light roomWarm;
    [SerializeField] private Light engawaWarm;
    [SerializeField] private Light gardenLantern;

    [Header("初始状态")]
    [SerializeField] private TimeMode startMode = TimeMode.Auto;

    private static readonly string[] ModeLabels = { "自动", "黄昏", "夜" };

    private TimeMode mode;
    [Header("亮阶段天空盒（CC0 Poly Haven；暗阶段为程序化星空）")]
    [SerializeField] private Texture2D skyBright;

    private Material skyMaterial;
    private bool hasSkyExposure;
    private bool hasSkyTint;
    private bool hasSkyGradient;
    private bool hasBlendSky;
    private Texture2D[] skyTextures;

    private const int SkyBright = 0;
    private const int SkyDark = 1;

    private static readonly float[] SkyExposures = { 0.52f, 1.00f };
    private const float SkyBrightPitch = 24f;
    private static readonly Vector3 SkyMoonDir = new Vector3(0.69f, -0.14f, 0.71f);
    private static readonly Vector3 SkyGalaxyNormal = new Vector3(0.719f, 0.0f, -0.695f);
    private static readonly Color[] SkyTints =
    {
        new Color(1.00f, 0.91f, 0.84f, 1f), // 亮：晚霞暖色
        new Color(1.00f, 1.00f, 1.00f, 1f)  // 暗：程序化夜空自带配色
    };

    private float roomWarmBase;
    private float engawaWarmBase;
    private float lanternBase;

    private bool snapped;
    private float currentSunIntensity;
    private Color currentSunColor = Color.white;
    private Quaternion currentSunRotation = Quaternion.identity;
    private Color currentAmbientSky;
    private Color currentAmbientEquator;
    private Color currentAmbientGround;
    private float currentAmbientIntensity;
    private Color currentSkyTint = Color.white;
    private float currentSkyExposure;
    private float currentRoomWarm;
    private float currentEngawaWarm;
    private float currentLantern;

    private float rainAmount;

    public float RainAmount
    {
        get { return rainAmount; }
        set { rainAmount = Mathf.Clamp01(value); }
    }

    /// <summary>当前夜晚程度：0 = 白天，1 = 深夜。</summary>
    public float NightAmount { get; private set; }

    public TimeMode Mode
    {
        get { return mode; }
    }

    public bool IsTimeOverridden
    {
        get { return mode != TimeMode.Auto; }
    }

    public string TimeModeLabel
    {
        get { return ModeLabels[(int)mode]; }
    }

    public DateTime DisplayDateTime
    {
        get
        {
            DateTime now = DateTime.Now;
            switch (mode)
            {
                case TimeMode.Bright:
                    return now.Date.AddHours(18).AddMinutes(30);
                case TimeMode.Dark:
                    return now.Date.AddHours(22).AddMinutes(30);
                default:
                    return now;
            }
        }
    }

    public void Setup(Light sunLight, Light roomWarmLight, Light engawaWarmLight,
                      Light gardenLanternLight)
    {
        sun = sunLight;
        roomWarm = roomWarmLight;
        engawaWarm = engawaWarmLight;
        gardenLantern = gardenLanternLight;
    }

    /// <summary>编辑器构建脚本用：注入亮阶段 CC0 晚霞天空 HDRI。</summary>
    public void SetupSkies(Texture2D bright)
    {
        skyBright = bright;
    }

    private const string TimeModePrefKey = "Hakoniwa.Sky.TimeMode";

    private void Awake()
    {
        mode = startMode;
        if (PlayerPrefs.HasKey(TimeModePrefKey))
        {
            mode = (TimeMode)Mathf.Clamp(PlayerPrefs.GetInt(TimeModePrefKey, (int)startMode),
                0, 2);
        }
        CacheBaseIntensities();
    }

    private void Start()
    {
        if (sun == null)
        {
            GameObject sunGo = GameObject.Find("Sun");
            if (sunGo != null)
            {
                sun = sunGo.GetComponent<Light>();
            }
        }

        CacheBaseIntensities();

        if (RenderSettings.skybox != null)
        {
            skyMaterial = new Material(RenderSettings.skybox);
            RenderSettings.skybox = skyMaterial;
        }

        hasBlendSky = skyMaterial != null &&
                      skyMaterial.HasProperty("_TexA") && skyMaterial.HasProperty("_Blend");
        hasSkyExposure = !hasBlendSky && skyMaterial != null && skyMaterial.HasProperty("_Exposure");
        hasSkyTint = !hasBlendSky && skyMaterial != null && skyMaterial.HasProperty("_Tint");
        hasSkyGradient = !hasBlendSky && skyMaterial != null && skyMaterial.HasProperty("_TopColor");

        skyTextures = new[] { skyBright };

        ApplyAll(1f, true);
        snapped = true;
    }

    private void CacheBaseIntensities()
    {
        roomWarmBase = roomWarm != null ? roomWarm.intensity : 0.9f;
        engawaWarmBase = engawaWarm != null ? engawaWarm.intensity : 0.5f;
        lanternBase = gardenLantern != null ? gardenLantern.intensity : 1.1f;
    }

    public void SetTimeMode(TimeMode newMode)
    {
        mode = newMode;
        SaveTimeMode();
    }

    public void CycleTimeMode()
    {
        mode = (TimeMode)(((int)mode + 1) % 3);
        SaveTimeMode();
    }

    private void SaveTimeMode()
    {
        PlayerPrefs.SetInt(TimeModePrefKey, (int)mode);
        PlayerPrefs.Save();
    }

    private void Update()
    {
        if (!GameInput.ModalUiOpen && GameInput.TimeTogglePressed)
        {
            CycleTimeMode();
        }

        float blend = snapped ? 1f - Mathf.Exp(-3.2f * Time.unscaledDeltaTime) : 1f;
        ApplyAll(blend, false);
    }

    private void ApplyAll(float blend, bool forceSnap)
    {
        DateTime time = DisplayDateTime;
        float hour = time.Hour + time.Minute / 60f + time.Second / 3600f;

        // 6:00 日出，18:00 日落；sunHeight 在 6~18 点为正。
        float sunHeight = Mathf.Sin((hour - 6f) / 12f * Mathf.PI);
        float nightT = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01((sunHeight + 0.42f) / 0.42f));
        NightAmount = nightT;
        float rain = Mathf.Clamp01(rainAmount);

        // ---------- 太阳 / 月亮（亮阶段用黄昏暖色，暗阶段用月光）----------
        Color brightSun = Hex("#FFB073");
        Color moon = Hex("#8FA8E0");
        Color sunColor = Color.Lerp(brightSun, moon, nightT);

        float sunIntensity = Mathf.Lerp(0.62f, 0.12f, nightT);
        sunIntensity *= Mathf.Lerp(1f, 0.32f, rain);

        float elev = Mathf.Lerp(20f, 44f, nightT);
        float azimuth = 240f + (hour - 15f) * 12f;
        Quaternion sunRotation = Quaternion.Euler(elev, azimuth, 0f);

        // ---------- 环境光 ----------
        Color brightSky = Hex("#8E7DB0");
        Color brightEq = Hex("#E9A57A");
        Color brightGround = Hex("#5F4E40");
        Color nightSky = Hex("#3A4A78");
        Color nightEq = Hex("#424560");
        Color nightGround = Hex("#232538");

        Color ambientSky = Color.Lerp(brightSky, nightSky, nightT);
        Color ambientEq = Color.Lerp(brightEq, nightEq, nightT);
        Color ambientGround = Color.Lerp(brightGround, nightGround, nightT);
        float ambientIntensity = Mathf.Lerp(0.64f, 0.56f, nightT);

        // ---------- 雨雪云雾：阴天化 ----------
        if (rain > 0.001f)
        {
            ambientSky = Color.Lerp(ambientSky, Hex("#8A95AA"), rain * 0.6f);
            ambientEq = Color.Lerp(ambientEq, Hex("#969CA8"), rain * 0.6f);
            ambientGround = Color.Lerp(ambientGround, Hex("#5C6068"), rain * 0.6f);
            ambientIntensity *= Mathf.Lerp(1f, 0.85f, rain);
        }

        // ---------- 室内暖光 ----------
        float warmBoost = Mathf.Lerp(1.45f, 2.05f, nightT);
        warmBoost *= 1f + rain * 0.25f;
        float roomTarget = roomWarmBase * warmBoost;
        float engawaTarget = engawaWarmBase * warmBoost;
        float lanternBoost = Mathf.Lerp(1.2f, 2.0f, nightT);
        lanternBoost *= 1f + rain * 0.2f;
        float lanternTarget = lanternBase * lanternBoost;

        // 兜底单张天空材质时用的参数
        Color skyTint = Color.Lerp(SkyTints[SkyBright], SkyTints[SkyDark], nightT);
        float skyExposure = Mathf.Lerp(SkyExposures[SkyBright], SkyExposures[SkyDark], nightT);
        if (rain > 0.001f)
        {
            skyExposure *= Mathf.Lerp(1f, 0.62f, rain);
            skyTint = Color.Lerp(skyTint, Hex("#9AA4B8"), rain * 0.72f);
        }

        if (forceSnap)
        {
            currentSunIntensity = sunIntensity;
            currentSunColor = sunColor;
            currentSunRotation = sunRotation;
            currentAmbientSky = ambientSky;
            currentAmbientEquator = ambientEq;
            currentAmbientGround = ambientGround;
            currentAmbientIntensity = ambientIntensity;
            currentSkyTint = skyTint;
            currentSkyExposure = skyExposure;
            currentRoomWarm = roomTarget;
            currentEngawaWarm = engawaTarget;
            currentLantern = lanternTarget;
        }
        else
        {
            currentSunIntensity = Mathf.Lerp(currentSunIntensity, sunIntensity, blend);
            currentSunColor = Color.Lerp(currentSunColor, sunColor, blend);
            currentSunRotation = Quaternion.Slerp(currentSunRotation, sunRotation, blend);
            currentAmbientSky = Color.Lerp(currentAmbientSky, ambientSky, blend);
            currentAmbientEquator = Color.Lerp(currentAmbientEquator, ambientEq, blend);
            currentAmbientGround = Color.Lerp(currentAmbientGround, ambientGround, blend);
            currentAmbientIntensity = Mathf.Lerp(currentAmbientIntensity, ambientIntensity, blend);
            currentSkyTint = Color.Lerp(currentSkyTint, skyTint, blend);
            currentSkyExposure = Mathf.Lerp(currentSkyExposure, skyExposure, blend);
            currentRoomWarm = Mathf.Lerp(currentRoomWarm, roomTarget, blend);
            currentEngawaWarm = Mathf.Lerp(currentEngawaWarm, engawaTarget, blend);
            currentLantern = Mathf.Lerp(currentLantern, lanternTarget, blend);
        }

        if (sun != null)
        {
            sun.intensity = currentSunIntensity;
            sun.color = currentSunColor;
            sun.transform.rotation = currentSunRotation;
        }

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = currentAmbientSky;
        RenderSettings.ambientEquatorColor = currentAmbientEquator;
        RenderSettings.ambientGroundColor = currentAmbientGround;
        RenderSettings.ambientIntensity = currentAmbientIntensity;

        if (hasBlendSky)
        {
            ApplyTwoPhaseSky(nightT, rain);
        }
        else
        {
            if (hasSkyExposure)
            {
                skyMaterial.SetFloat("_Exposure", currentSkyExposure);
            }

            if (hasSkyTint)
            {
                skyMaterial.SetColor("_Tint", currentSkyTint);
            }

            if (hasSkyGradient)
            {
                skyMaterial.SetColor("_TopColor", currentAmbientSky);
                skyMaterial.SetColor("_HorizonColor", currentAmbientEquator);
                skyMaterial.SetColor("_BottomColor", currentAmbientGround);
            }
        }

        if (roomWarm != null)
        {
            roomWarm.intensity = currentRoomWarm;
        }

        if (engawaWarm != null)
        {
            engawaWarm.intensity = currentEngawaWarm;
        }

        if (gardenLantern != null)
        {
            gardenLantern.intensity = currentLantern;
        }
    }

    private void ApplyTwoPhaseSky(float nightT, float rain)
    {
        if (skyMaterial == null || skyTextures == null) return;
        Texture2D bright = skyTextures != null && skyTextures.Length > 0 ? skyTextures[SkyBright] : null;
        if (bright == null) return;

        float overcast = Mathf.Clamp01(rain * 1.2f);
        float exposure = Mathf.Lerp(SkyExposures[SkyBright], SkyExposures[SkyDark], nightT);
        Color tint = Color.Lerp(SkyTints[SkyBright], SkyTints[SkyDark], nightT);
        exposure *= Mathf.Lerp(1f, 0.55f, overcast);
        tint = Color.Lerp(tint, new Color(0.62f, 0.66f, 0.76f, 1f), overcast * 0.65f);
        tint.a = 1f;

        skyMaterial.SetTexture("_TexA", bright);
        skyMaterial.SetFloat("_Blend", nightT);
        skyMaterial.SetFloat("_Yaw", 20f);
        skyMaterial.SetFloat("_PitchA", SkyBrightPitch);
        skyMaterial.SetVector("_MoonDir", new Vector4(SkyMoonDir.x, SkyMoonDir.y, SkyMoonDir.z, 0f));
        skyMaterial.SetVector("_GalaxyNormal", new Vector4(SkyGalaxyNormal.x, SkyGalaxyNormal.y, SkyGalaxyNormal.z, 0f));
        skyMaterial.SetFloat("_Exposure", exposure);
        skyMaterial.SetColor("_Tint", tint);
        skyMaterial.SetFloat("_Saturation", Mathf.Lerp(1f, 0.58f, overcast));
    }

    private static Color Hex(string hex)
    {
        Color color;
        return ColorUtility.TryParseHtmlString(hex, out color) ? color : Color.magenta;
    }
}
