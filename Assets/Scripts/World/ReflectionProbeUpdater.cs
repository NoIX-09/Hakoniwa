using UnityEngine;
using UnityEngine.Rendering;

/// <summary>按昼夜变化定时刷新室内实时反射探针，让地板、玻璃、陶器有真实环境反射。</summary>
public class ReflectionProbeUpdater : MonoBehaviour
{
    [SerializeField] private ReflectionProbe probe;
    [SerializeField] private float refreshInterval = 5f;

    private float nextRefresh;
    private float lastNight = -1f;
    private bool renderedOnce;
    private bool active = true;
    private DayNightController dayNight;

    private void Start()
    {
        if (probe == null) probe = GetComponent<ReflectionProbe>();
        dayNight = FindFirstObjectByType<DayNightController>();
        nextRefresh = Time.time + 0.4f;
    }

    /// <summary>画面档位调用：是否启用实时反射以及刷新间隔（秒）。</summary>
    public void SetQuality(bool enabled, float interval)
    {
        active = enabled;
        refreshInterval = Mathf.Max(1f, interval);
        if (probe == null) probe = GetComponent<ReflectionProbe>();
        if (probe != null) probe.enabled = enabled;
        nextRefresh = 0f;
        renderedOnce = false;
    }

    private void Update()
    {
        if (!active || probe == null) return;
        if (dayNight == null) dayNight = FindFirstObjectByType<DayNightController>();
        float night = dayNight != null ? dayNight.NightAmount : 0f;
        bool nightChanged = !renderedOnce || Mathf.Abs(night - lastNight) > 0.28f;
        if (Time.time < nextRefresh && !nightChanged) return;

        probe.RenderProbe();
        renderedOnce = true;
        lastNight = night;
        nextRefresh = Time.time + refreshInterval;
    }
}
