using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 画面档位：光效 / 阴影 / 粒子各自分 低(0) 中(1) 高(2) 三档，设置保存在 PlayerPrefs。
/// 运行时直接调整 URP 资产、相机抗锯齿、后处理 Volume、SSAO、反射探针与粒子系统。
/// </summary>
public class VisualQualityController : MonoBehaviour
{
    public const int LevelLow = 0;
    public const int LevelMid = 1;
    public const int LevelHigh = 2;

    public static readonly string[] LevelLabels = { "低", "中", "高" };
    public static readonly string[] LevelDescriptions =
    {
        "关闭泛光与暗角，降低分辨率与抗锯齿",
        "保留主要光效，平衡画面与性能",
        "完整泛光、SSAO、反射与高精度抗锯齿"
    };

    private const string KeyLighting = "Hakoniwa.Quality.Lighting";
    private const string KeyShadows = "Hakoniwa.Quality.Shadows";
    private const string KeyParticles = "Hakoniwa.Quality.Particles";

    public static VisualQualityController Instance { get; private set; }

    public static event Action Changed;

    private static int lighting = LevelHigh;
    private static int shadows = LevelHigh;
    private static int particles = LevelHigh;
    private static bool loaded;

    public static int LightingLevel => lighting;
    public static int ShadowLevel => shadows;
    public static int ParticleLevel => particles;

    public static float ParticleMultiplier
    {
        get
        {
            switch (particles)
            {
                case LevelLow: return 0.3f;
                case LevelMid: return 0.65f;
                default: return 1f;
            }
        }
    }

    private UniversalRenderPipelineAsset urp;
    private ScreenSpaceAmbientOcclusion ssao;
    private float ssaoIntensityBase = 0.85f;
    private readonly List<Camera> cameras = new List<Camera>();
    private readonly Dictionary<Camera, AntialiasingMode> cameraAaBase = new Dictionary<Camera, AntialiasingMode>();
    private readonly Dictionary<Camera, AntialiasingQuality> cameraAaQualityBase = new Dictionary<Camera, AntialiasingQuality>();

    private Bloom bloom;
    private Vignette vignette;
    private float bloomIntensityBase = 0.5f;
    private float bloomScatterBase = 0.66f;
    private float bloomThresholdBase = 1f;
    private bool bloomHqBase = true;
    private float vignetteIntensityBase = 0.12f;
    private float vignetteSmoothnessBase = 0.45f;
    private bool postBaselineCaptured;

    private ReflectionProbeUpdater probeUpdater;

    private class ParticleBaseline
    {
        public ParticleSystem system;
        public float maxParticles;
        public float rate;
    }

    private readonly List<ParticleBaseline> particleBaselines = new List<ParticleBaseline>();
    private bool particleBaselineCaptured;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("VisualQualityController");
        DontDestroyOnLoad(go);
        go.AddComponent<VisualQualityController>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        LoadPrefs();
        urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null) urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
        CaptureBaselines();
    }

    private void Start()
    {
        ApplyAll();
        StartCoroutine(ApplyDeferred());
    }

    private System.Collections.IEnumerator ApplyDeferred()
    {
        yield return null;
        CaptureSceneReferences();
        ApplyAll();
        yield return new WaitForSecondsRealtime(0.5f);
        ApplyParticles();
    }

    public static int GetLevel(QualityChannel channel)
    {
        switch (channel)
        {
            case QualityChannel.Lighting: return lighting;
            case QualityChannel.Shadows: return shadows;
            default: return particles;
        }
    }

    public enum QualityChannel
    {
        Lighting = 0,
        Shadows = 1,
        Particles = 2
    }

    public static void SetLevel(QualityChannel channel, int level)
    {
        level = Mathf.Clamp(level, LevelLow, LevelHigh);
        switch (channel)
        {
            case QualityChannel.Lighting:
                if (lighting == level) return;
                lighting = level;
                PlayerPrefs.SetInt(KeyLighting, level);
                break;
            case QualityChannel.Shadows:
                if (shadows == level) return;
                shadows = level;
                PlayerPrefs.SetInt(KeyShadows, level);
                break;
            default:
                if (particles == level) return;
                particles = level;
                PlayerPrefs.SetInt(KeyParticles, level);
                break;
        }
        PlayerPrefs.Save();
        if (Instance != null) Instance.ApplyAll();
        Changed?.Invoke();
    }

    /// <summary>恢复设备默认档位并清除已保存的画质设置。</summary>
    public static void ResetToDefaults()
    {
        bool mobile = Application.isMobilePlatform || SystemInfo.deviceType == DeviceType.Handheld;
        lighting = mobile ? LevelMid : LevelHigh;
        shadows = mobile ? LevelMid : LevelHigh;
        particles = mobile ? LevelLow : LevelHigh;
        PlayerPrefs.DeleteKey(KeyLighting);
        PlayerPrefs.DeleteKey(KeyShadows);
        PlayerPrefs.DeleteKey(KeyParticles);
        PlayerPrefs.Save();
        if (Instance != null) Instance.ApplyAll();
        Changed?.Invoke();
    }

    public static string LevelDescription(int level)
    {
        return LevelDescriptions[Mathf.Clamp(level, 0, LevelDescriptions.Length - 1)];
    }

    private static void LoadPrefs()
    {
        if (loaded) return;
        loaded = true;
        bool mobile = Application.isMobilePlatform || SystemInfo.deviceType == DeviceType.Handheld;
        int defLighting = mobile ? LevelMid : LevelHigh;
        int defShadows = mobile ? LevelMid : LevelHigh;
        int defParticles = mobile ? LevelLow : LevelHigh;
        lighting = Mathf.Clamp(PlayerPrefs.GetInt(KeyLighting, defLighting), LevelLow, LevelHigh);
        shadows = Mathf.Clamp(PlayerPrefs.GetInt(KeyShadows, defShadows), LevelLow, LevelHigh);
        particles = Mathf.Clamp(PlayerPrefs.GetInt(KeyParticles, defParticles), LevelLow, LevelHigh);
    }

    private void CaptureBaselines()
    {
        if (urp == null) return;

        if (urp.rendererDataList.Length > 0)
        {
            ScriptableRendererData data = urp.rendererDataList[0];
            if (data != null)
            {
                for (int i = 0; i < data.rendererFeatures.Count; i++)
                {
                    ScreenSpaceAmbientOcclusion feature = data.rendererFeatures[i] as ScreenSpaceAmbientOcclusion;
                    if (feature != null && ssao == null)
                    {
                        ssao = feature;
                        object settings = GetMember(feature, "m_Settings");
                        if (settings != null)
                        {
                            object value = GetMember(settings, "Intensity");
                            if (value is float) ssaoIntensityBase = (float)value;
                        }
                    }
                }
            }
        }

        CaptureCameras();
        CapturePostProcessing();
    }

    private void CaptureCameras()
    {
        cameras.Clear();
        cameraAaBase.Clear();
        cameraAaQualityBase.Clear();
        Camera[] all = Camera.allCameras;
        for (int i = 0; i < all.Length; i++)
        {
            Camera cam = all[i];
            if (cam == null || cam.targetTexture != null) continue;
            UniversalAdditionalCameraData data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) continue;
            cameras.Add(cam);
            cameraAaBase[cam] = data.antialiasing;
            cameraAaQualityBase[cam] = data.antialiasingQuality;
        }
    }

    private void CapturePostProcessing()
    {
        if (postBaselineCaptured) return;
        Volume[] volumes = FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < volumes.Length && bloom == null; i++)
        {
            Volume volume = volumes[i];
            if (volume == null || volume.profile == null) continue;
            Bloom b;
            if (volume.profile.TryGet(out b) && b != null)
            {
                bloom = b;
                bloomIntensityBase = b.intensity.value;
                bloomScatterBase = b.scatter.value;
                bloomThresholdBase = b.threshold.value;
                bloomHqBase = b.highQualityFiltering.value;
            }
            Vignette v;
            if (volume.profile.TryGet(out v) && v != null)
            {
                vignette = v;
                vignetteIntensityBase = v.intensity.value;
                vignetteSmoothnessBase = v.smoothness.value;
            }
        }
        postBaselineCaptured = bloom != null || vignette != null;
    }

    private void CaptureSceneReferences()
    {
        CaptureBaselines();
        if (probeUpdater == null) probeUpdater = FindFirstObjectByType<ReflectionProbeUpdater>();
        if (!particleBaselineCaptured)
        {
            particleBaselines.Clear();
            ParticleSystem[] systems = FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps == null) continue;
                if (ps.GetComponentInParent<RainController>() != null) continue;
                ParticleSystem.EmissionModule emission = ps.emission;
                particleBaselines.Add(new ParticleBaseline
                {
                    system = ps,
                    maxParticles = ps.main.maxParticles,
                    rate = emission.rateOverTime.constant
                });
            }
            particleBaselineCaptured = true;
        }
    }

    public void ApplyAll()
    {
        if (urp == null && GraphicsSettings.currentRenderPipeline != null)
        {
            urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null) CaptureBaselines();
        }
        if (!postBaselineCaptured) CapturePostProcessing();
        ApplyLighting();
        ApplyShadows();
        ApplyParticles();
    }

    private void ApplyLighting()
    {
        if (urp != null)
        {
            switch (lighting)
            {
                case LevelLow:
                    urp.renderScale = 0.85f;
                    urp.msaaSampleCount = 1;
                    break;
                case LevelMid:
                    urp.renderScale = Mathf.Min(1f, urp.renderScale > 1.2f ? 1.05f : 1f);
                    urp.msaaSampleCount = 2;
                    break;
                default:
                    urp.renderScale = 1.15f;
                    urp.msaaSampleCount = 4;
                    break;
            }
        }

        if (ssao != null)
        {
            bool active = lighting != LevelLow;
            ssao.SetActive(active);
            if (active)
            {
                object settings = GetMember(ssao, "m_Settings");
                if (settings != null)
                {
                    SetMember(settings, "Intensity", lighting == LevelMid ? ssaoIntensityBase * 0.62f : ssaoIntensityBase);
                }
            }
        }

        if (bloom != null)
        {
            if (lighting == LevelLow)
            {
                bloom.intensity.value = 0f;
            }
            else if (lighting == LevelMid)
            {
                bloom.intensity.value = bloomIntensityBase * 0.62f;
                bloom.scatter.value = bloomScatterBase * 0.92f;
                bloom.threshold.value = bloomThresholdBase;
                bloom.highQualityFiltering.value = false;
            }
            else
            {
                bloom.intensity.value = bloomIntensityBase;
                bloom.scatter.value = bloomScatterBase;
                bloom.threshold.value = bloomThresholdBase;
                bloom.highQualityFiltering.value = bloomHqBase;
            }
        }

        if (vignette != null)
        {
            vignette.intensity.value = lighting == LevelLow
                ? 0f
                : (lighting == LevelMid ? vignetteIntensityBase * 0.65f : vignetteIntensityBase);
            vignette.smoothness.value = vignetteSmoothnessBase;
        }

        for (int i = 0; i < cameras.Count; i++)
        {
            Camera cam = cameras[i];
            if (cam == null) continue;
            UniversalAdditionalCameraData data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) continue;
            if (lighting == LevelLow)
            {
                data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }
            else if (lighting == LevelMid)
            {
                data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }
            else
            {
                data.antialiasing = cameraAaBase.ContainsKey(cam)
                    ? cameraAaBase[cam] : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                if (data.antialiasing == AntialiasingMode.SubpixelMorphologicalAntiAliasing)
                {
                    data.antialiasingQuality = cameraAaQualityBase.ContainsKey(cam)
                        ? cameraAaQualityBase[cam] : AntialiasingQuality.High;
                }
            }
        }

        if (probeUpdater != null)
        {
            bool enabled = lighting != LevelLow;
            float interval = lighting == LevelMid ? 12f : 5f;
            probeUpdater.SetQuality(enabled, interval);
        }
        QualitySettings.realtimeReflectionProbes = lighting != LevelLow;
    }

    private void ApplyShadows()
    {
        if (urp == null) return;

        switch (shadows)
        {
            case LevelLow:
                urp.shadowDistance = 12f;
                urp.shadowCascadeCount = 1;
                urp.mainLightShadowmapResolution = 1024;
                urp.additionalLightsShadowmapResolution = 1024;
                urp.shadowDepthBias = 0.05f;
                urp.shadowNormalBias = 0.3f;
                SetUrpBool("supportsAdditionalLightShadows", false);
                SetUrpBool("supportsSoftShadows", false);
                break;
            case LevelMid:
                urp.shadowDistance = 18f;
                urp.shadowCascadeCount = 2;
                urp.mainLightShadowmapResolution = 2048;
                urp.additionalLightsShadowmapResolution = 2048;
                urp.shadowDepthBias = 0.07f;
                urp.shadowNormalBias = 0.4f;
                SetUrpBool("supportsAdditionalLightShadows", true);
                SetUrpBool("supportsSoftShadows", true);
                break;
            default:
                urp.shadowDistance = 26f;
                urp.shadowCascadeCount = 4;
                urp.cascade4Split = new Vector3(0.08f, 0.22f, 0.52f);
                urp.mainLightShadowmapResolution = 4096;
                urp.additionalLightsShadowmapResolution = 4096;
                urp.shadowDepthBias = 0.08f;
                urp.shadowNormalBias = 0.45f;
                SetUrpBool("supportsAdditionalLightShadows", true);
                SetUrpBool("supportsSoftShadows", true);
                break;
        }
    }

    private void ApplyParticles()
    {
        float mult = ParticleMultiplier;

        if (!particleBaselineCaptured)
        {
            CaptureSceneReferences();
        }

        for (int i = 0; i < particleBaselines.Count; i++)
        {
            ParticleBaseline baseline = particleBaselines[i];
            if (baseline.system == null) continue;
            ParticleSystem.MainModule main = baseline.system.main;
            main.maxParticles = Mathf.Max(1, Mathf.CeilToInt(baseline.maxParticles * mult));
            ParticleSystem.EmissionModule emission = baseline.system.emission;
            emission.rateOverTime = baseline.rate * mult;
        }

        RainController rain = FindFirstObjectByType<RainController>();
        if (rain != null) rain.RefreshParticleDensity();
    }

    private void SetUrpBool(string propertyName, bool value)
    {
        if (urp == null) return;
        try
        {
            PropertyInfo prop = typeof(UniversalRenderPipelineAsset).GetProperty(
                propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (prop != null)
            {
                MethodInfo setter = prop.GetSetMethod(true);
                if (setter != null)
                {
                    setter.Invoke(urp, new object[] { value });
                    return;
                }
            }
            FieldInfo field = typeof(UniversalRenderPipelineAsset).GetField(
                propertyName == "supportsAdditionalLightShadows"
                    ? "m_AdditionalLightShadowsSupported"
                    : "m_SoftShadowsSupported",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (field != null) field.SetValue(urp, value);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[VisualQuality] 设置 " + propertyName + " 失败：" + e.Message);
        }
    }

    private static object GetMember(object target, string name)
    {
        if (target == null) return null;
        Type type = target.GetType();
        FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (field != null) return field.GetValue(target);
        PropertyInfo prop = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (prop != null) return prop.GetValue(target, null);
        return null;
    }

    private static void SetMember(object target, string name, object value)
    {
        if (target == null) return;
        Type type = target.GetType();
        FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (field != null)
        {
            field.SetValue(target, value);
            return;
        }
        PropertyInfo prop = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (prop != null && prop.CanWrite)
        {
            prop.SetValue(target, value, null);
        }
    }
}
