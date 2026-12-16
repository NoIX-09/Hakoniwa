using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 相机取景器 HUD：时间、日期、天气。
/// 时间由 DayNightController 提供（可被演示模式固定），天气由 RainController 驱动；
/// 温度优先使用 WeatherService 的实时 / 缓存数据，离线时回退到展示值。
/// </summary>
public class CameraHudController : MonoBehaviour
{
    [Header("文本")]
    [SerializeField] private Text timeText;
    [SerializeField] private Text dateText;
    [SerializeField] private Text weatherText;
    [SerializeField] private Text weatherIconText;
    [SerializeField] private Text batteryText;
    [SerializeField] private Text cameraInfoText;

    [Header("环境系统")]
    [SerializeField] private DayNightController dayNight;
    [SerializeField] private RainController rain;
    [SerializeField] private WeatherService weatherService;

    [Header("展示数据")]
    [SerializeField] private int clearTemperature = 22;
    [SerializeField] private int cloudyTemperature = 20;
    [SerializeField] private int rainTemperature = 18;
    [SerializeField] private int snowTemperature = 0;
    [SerializeField] private int fogTemperature = 16;
    [SerializeField] private int batteryPercent = 87;
    [SerializeField] private string cameraInfo = "1/125   F2.8   ISO 400";

    private float clockTimer;
    private WeatherKind lastWeather = (WeatherKind)(-1);

    private const int SunnyGlyph = 0xE430;
    private const int CloudyGlyph = 0xE2BD;
    private const int SnowGlyph = 0xEB3B;

    /// <summary>编辑器构建脚本用。</summary>
    public void Setup(Text time, Text date, Text weatherLabel, Text battery, Text info,
                      Text weatherIcon = null)
    {
        timeText = time;
        dateText = date;
        weatherText = weatherLabel;
        weatherIconText = weatherIcon;
        batteryText = battery;
        cameraInfoText = info;
    }

    public void SetupEnvironment(DayNightController dayNightController,
                                 RainController rainController,
                                 WeatherService service = null)
    {
        dayNight = dayNightController;
        rain = rainController;
        weatherService = service;
    }

    private void Start()
    {
        ApplyStatic();
        UpdateClock(true);
    }

    private void Update()
    {
        clockTimer += Time.unscaledDeltaTime;

        if (clockTimer >= 1f)
        {
            clockTimer = 0f;
            UpdateClock(false);
        }
    }

    private void ApplyStatic()
    {
        if (batteryText != null)
        {
            batteryText.text = $"{batteryPercent}%";
        }

        if (cameraInfoText != null)
        {
            cameraInfoText.text = cameraInfo;
        }
    }

    private void UpdateClock(bool force)
    {
        DateTime now = dayNight != null ? dayNight.DisplayDateTime : DateTime.Now;

        if (timeText != null)
        {
            timeText.text = now.ToString("HH:mm");
        }

        if (dateText != null)
        {
            string suffix = dayNight != null && dayNight.IsTimeOverridden ? " · 固定" : "";
            dateText.text = now.ToString("MM/dd") + suffix;
        }

        WeatherKind weather = rain != null ? rain.Weather : WeatherKind.Clear;
        if (weatherText != null)
        {
            string label;
            int temperature;
            bool useLive = weatherService != null && weatherService.HasData &&
                           (rain == null || !rain.IsManualOverride);
            switch (weather)
            {
                case WeatherKind.Cloudy:
                    label = "多云";
                    temperature = cloudyTemperature;
                    break;
                case WeatherKind.Drizzle:
                    label = "细雨";
                    temperature = rainTemperature;
                    break;
                case WeatherKind.Snow:
                    label = "雪";
                    temperature = snowTemperature;
                    break;
                case WeatherKind.Fog:
                    label = "雾";
                    temperature = fogTemperature;
                    break;
                default:
                    label = "晴";
                    temperature = clearTemperature;
                    break;
            }

            if (useLive)
            {
                temperature = weatherService.TemperatureCelsius;
            }

            weatherText.text = $"{label}  {temperature}°C";
        }

        if (weatherIconText != null && (force || weather != lastWeather))
        {
            int glyph = weather == WeatherKind.Clear
                ? SunnyGlyph
                : weather == WeatherKind.Snow ? SnowGlyph : CloudyGlyph;
            weatherIconText.text = char.ConvertFromUtf32(glyph);
        }

        lastWeather = weather;
    }
}
