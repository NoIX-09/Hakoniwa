using System;
using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// 真实天气服务：优先 Open-Meteo（免 Key），网络不可达时回退到 api.met.no；
/// 结果本地缓存，断网时使用缓存或默认晴天。天气同步给 RainController，温度供 HUD 显示。
/// </summary>
public class WeatherService : MonoBehaviour
{
    public static WeatherService Instance { get; private set; }

    [Serializable]
    private class MetNoResponse
    {
        public MetNoProperties properties;
    }

    [Serializable]
    private class MetNoProperties
    {
        public MetNoTimeseries[] timeseries;
    }

    [Serializable]
    private class MetNoTimeseries
    {
        public string time;
        public MetNoData data;
    }

    [Serializable]
    private class MetNoData
    {
        public MetNoInstant instant;
        public MetNoNext1 next_1_hours;
    }

    [Serializable]
    private class MetNoInstant
    {
        public MetNoDetails details;
    }

    [Serializable]
    private class MetNoNext1
    {
        public MetNoSummary summary;
        public MetNoDetails details;
    }

    [Serializable]
    private class MetNoSummary
    {
        public string symbol_code;
    }

    [Serializable]
    private class MetNoDetails
    {
        public float air_temperature;
        public float cloud_area_fraction;
        public float precipitation_amount;
    }

    [Header("位置")]
    [SerializeField] private float latitude = 31.2304f;
    [SerializeField] private float longitude = 121.4737f;

    [Header("刷新")]
    [SerializeField] private float refreshIntervalSeconds = 900f;
    [SerializeField] private float retryIntervalSeconds = 60f;
    [SerializeField] private float requestTimeoutSeconds = 20f;

    [Header("引用")]
    [SerializeField] private RainController rainController;

    private const string CacheTemperature = "Hakoniwa.Weather.Temp";
    private const string CacheCode = "Hakoniwa.Weather.Code";
    private const string CacheKind = "Hakoniwa.Weather.Kind";
    private const string CacheTimezone = "Hakoniwa.Weather.TZ";
    private const string CacheTime = "Hakoniwa.Weather.Time";
    private const string CacheHasData = "Hakoniwa.Weather.HasData";

    private bool hasData;
    private bool fetching;
    private bool fromNetwork;
    private float nextFetchTime;
    private float temperature = 22f;
    private int weatherCode = -1;
    private string timezone = "Asia/Shanghai";
    private string apiLocalTime = string.Empty;
    private WeatherKind mappedWeather = WeatherKind.Clear;
    private string sourceLabel = "默认";

    public bool HasData => hasData;
    public float Temperature => temperature;
    public int TemperatureCelsius => Mathf.RoundToInt(temperature);
    public int WeatherCode => weatherCode;
    public WeatherKind MappedWeather => mappedWeather;
    public bool IsLive => fromNetwork;
    public string Timezone => timezone;
    public string ApiLocalTime => apiLocalTime;
    public string SourceLabel => sourceLabel;

    public void Setup(RainController controller)
    {
        rainController = controller;
    }

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (rainController == null)
        {
            rainController = FindFirstObjectByType<RainController>();
        }

        LoadCache();
        ApplyLatestWeather();
        StartCoroutine(FetchWeather());
    }

    private void Update()
    {
        if (!fetching && Time.unscaledTime >= nextFetchTime)
        {
            StartCoroutine(FetchWeather());
        }
    }

    private IEnumerator FetchWeather()
    {
        fetching = true;
        bool success = false;

        // 1) Open-Meteo
        string openMeteoUrl = "https://api.open-meteo.com/v1/forecast" +
            "?latitude=" + latitude.ToString("F4", CultureInfo.InvariantCulture) +
            "&longitude=" + longitude.ToString("F4", CultureInfo.InvariantCulture) +
            "&current=temperature_2m,is_day,weather_code,cloud_cover,precipitation,wind_speed_10m" +
            "&timezone=auto";

        using (UnityWebRequest request = UnityWebRequest.Get(openMeteoUrl))
        {
            request.timeout = 6;
            request.SetRequestHeader("Accept-Encoding", "gzip");
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                success = ParseOpenMeteo(request.downloadHandler.text);
                if (success)
                {
                    fromNetwork = true;
                    sourceLabel = "Open-Meteo";
                }
            }
        }

        // 2) 回退到 api.met.no（部分网络对 Open-Meteo 的 IPv4 不可达）
        if (!success)
        {
            string metNoUrl = "https://api.met.no/weatherapi/locationforecast/2.0/compact" +
                "?lat=" + latitude.ToString("F4", CultureInfo.InvariantCulture) +
                "&lon=" + longitude.ToString("F4", CultureInfo.InvariantCulture);

            using (UnityWebRequest request = UnityWebRequest.Get(metNoUrl))
            {
                request.timeout = Mathf.RoundToInt(requestTimeoutSeconds);
                request.SetRequestHeader("User-Agent", "HakoniwaCourseProject/1.0 (educational demo)");
                request.SetRequestHeader("Accept-Encoding", "gzip");
                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    success = ParseMetNo(request.downloadHandler.text);
                    if (success)
                    {
                        fromNetwork = true;
                        sourceLabel = "MET Norway";
                    }
                }
                else
                {
                    Debug.Log("[WeatherService] 天气获取失败，使用缓存/默认数据：" + request.error);
                }
            }
        }

        if (success)
        {
            SaveCache();
            nextFetchTime = Time.unscaledTime + refreshIntervalSeconds;
            ApplyLatestWeather();
            Debug.Log("[WeatherService] 天气已更新：" + sourceLabel + " " +
                      Mathf.RoundToInt(temperature) + "°C " + mappedWeather);
        }
        else
        {
            nextFetchTime = Time.unscaledTime + retryIntervalSeconds;
        }

        fetching = false;
    }

    private bool ParseOpenMeteo(string json)
    {
        try
        {
            OpenMeteoResponse response = JsonUtility.FromJson<OpenMeteoResponse>(json);
            if (response == null || response.current == null)
            {
                return false;
            }

            CurrentWeather current = response.current;
            hasData = true;
            temperature = current.temperature_2m;
            weatherCode = current.weather_code;
            timezone = string.IsNullOrEmpty(response.timezone) ? timezone : response.timezone;
            apiLocalTime = current.time ?? string.Empty;
            mappedWeather = MapWeatherCode(weatherCode, current.cloud_cover, current.precipitation);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[WeatherService] Open-Meteo 解析失败：" + e.Message);
            return false;
        }
    }

    private bool ParseMetNo(string json)
    {
        try
        {
            MetNoResponse response = JsonUtility.FromJson<MetNoResponse>(json);
            if (response == null || response.properties == null ||
                response.properties.timeseries == null ||
                response.properties.timeseries.Length == 0)
            {
                return false;
            }

            MetNoTimeseries first = response.properties.timeseries[0];
            if (first.data == null || first.data.instant == null ||
                first.data.instant.details == null)
            {
                return false;
            }

            MetNoDetails details = first.data.instant.details;
            float precipitation = 0f;
            string symbol = string.Empty;
            if (first.data.next_1_hours != null)
            {
                if (first.data.next_1_hours.details != null)
                {
                    precipitation = first.data.next_1_hours.details.precipitation_amount;
                }
                if (first.data.next_1_hours.summary != null)
                {
                    symbol = first.data.next_1_hours.summary.symbol_code ?? string.Empty;
                }
            }

            hasData = true;
            temperature = details.air_temperature;
            timezone = "local";
            apiLocalTime = first.time ?? string.Empty;
            weatherCode = -1;
            mappedWeather = MapMetNoSymbol(symbol, details.cloud_area_fraction, precipitation);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[WeatherService] MET Norway 解析失败：" + e.Message);
            return false;
        }
    }

    private static WeatherKind MapMetNoSymbol(string symbol, float cloudCover, float precipitation)
    {
        string s = (symbol ?? string.Empty).ToLowerInvariant();
        if (s.Contains("snow") || s.Contains("sleet"))
        {
            return WeatherKind.Snow;
        }
        if (s.Contains("fog"))
        {
            return WeatherKind.Fog;
        }
        if (s.Contains("rain") || s.Contains("shower") || precipitation > 0.05f)
        {
            return WeatherKind.Drizzle;
        }
        if (s.Contains("cloudy"))
        {
            return WeatherKind.Cloudy;
        }
        if (s.Contains("clear") || s.Contains("fair"))
        {
            return WeatherKind.Clear;
        }
        return cloudCover >= 65f ? WeatherKind.Cloudy : WeatherKind.Clear;
    }

    private static WeatherKind MapWeatherCode(int code, float cloudCover, float precipitation)
    {
        if (code == 0 || code == 1)
        {
            return WeatherKind.Clear;
        }
        if (code == 2 || code == 3)
        {
            return WeatherKind.Cloudy;
        }
        if (code == 45 || code == 48)
        {
            return WeatherKind.Fog;
        }
        if ((code >= 71 && code <= 77) || code == 85 || code == 86)
        {
            return WeatherKind.Snow;
        }
        if ((code >= 51 && code <= 67) || (code >= 80 && code <= 82) ||
            (code >= 95 && code <= 99))
        {
            return WeatherKind.Drizzle;
        }
        if (precipitation > 0.05f)
        {
            return WeatherKind.Drizzle;
        }
        return cloudCover >= 65f ? WeatherKind.Cloudy : WeatherKind.Clear;
    }

    [Serializable]
    private class OpenMeteoResponse
    {
        public float latitude;
        public float longitude;
        public string timezone;
        public int utc_offset_seconds;
        public CurrentWeather current;
    }

    [Serializable]
    private class CurrentWeather
    {
        public string time;
        public float temperature_2m;
        public int is_day;
        public int weather_code;
        public float cloud_cover;
        public float precipitation;
        public float wind_speed_10m;
    }

    private void SaveCache()
    {
        PlayerPrefs.SetInt(CacheHasData, 1);
        PlayerPrefs.SetFloat(CacheTemperature, temperature);
        PlayerPrefs.SetInt(CacheCode, weatherCode);
        PlayerPrefs.SetInt(CacheKind, (int)mappedWeather);
        PlayerPrefs.SetString(CacheTimezone, timezone ?? string.Empty);
        PlayerPrefs.SetString(CacheTime, apiLocalTime ?? string.Empty);
        PlayerPrefs.Save();
    }

    private void LoadCache()
    {
        if (PlayerPrefs.GetInt(CacheHasData, 0) == 0)
        {
            return;
        }

        hasData = true;
        temperature = PlayerPrefs.GetFloat(CacheTemperature, 22f);
        weatherCode = PlayerPrefs.GetInt(CacheCode, -1);
        mappedWeather = (WeatherKind)PlayerPrefs.GetInt(CacheKind, 0);
        timezone = PlayerPrefs.GetString(CacheTimezone, "Asia/Shanghai");
        apiLocalTime = PlayerPrefs.GetString(CacheTime, string.Empty);
        sourceLabel = "缓存";
    }

    /// <summary>把手头最新的天气应用到场景（手动演示天气期间不覆盖）。</summary>
    public void ApplyLatestWeather()
    {
        if (rainController == null)
        {
            rainController = FindFirstObjectByType<RainController>();
        }

        if (rainController != null && hasData)
        {
            rainController.ApplyLiveWeather(mappedWeather);
        }
    }

    public void RefreshNow()
    {
        if (!fetching)
        {
            StartCoroutine(FetchWeather());
        }
    }
}
