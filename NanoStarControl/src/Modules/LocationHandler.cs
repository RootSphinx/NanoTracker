using System.Text.Json;
using Microsoft.Maui.Devices.Sensors;
using NanoStarControl.Interfaces;
using NanoStarControl.Services;

namespace NanoStarControl.Modules;

public class LocationHandler : IActionHandler
{
    public string ActionName => "GET_LOCATION";

    private readonly AppConfig _appConfig;
    private readonly IHttpClientFactory _httpClientFactory;

    private record IpGeoResponse(string ip, string region, string isp, double latitude, double longitude);

    public LocationHandler(AppConfig appConfig, IHttpClientFactory httpClientFactory)
    {
        _appConfig = appConfig;
        _httpClientFactory = httpClientFactory;
    }

    public async Task<object?> ExecuteAsync(string requestId, JsonElement requestData)
    {
        try
        {
            // 强制要求高精度，超时设为 8 秒
            var request = new GeolocationRequest(GeolocationAccuracy.Best, TimeSpan.FromSeconds(8));
            var location = await Geolocation.Default.GetLocationAsync(request);

            if (location != null)
            {
                return new
                {
                    action = "REPORT_LOCATION",
                    request_id = requestId,
                    latitude = location.Latitude,
                    longitude = location.Longitude,
                    accuracy = location.Accuracy,
                    timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                };
            }
        }
        catch (Exception)
        {
            LogService.Warn("GPS location failed, falling back to last known / IP geo");
            // 获取异常（如室内无 GPS），先尝试系统缓存最后位置
            var lastKnown = await Geolocation.Default.GetLastKnownLocationAsync();
            if (lastKnown != null)
            {
                return new
                {
                    action = "REPORT_LOCATION",
                    request_id = requestId,
                    latitude = lastKnown.Latitude,
                    longitude = lastKnown.Longitude,
                    accuracy = 9999.0, // 标记为陈旧高误差数据
                    timestamp = lastKnown.Timestamp.ToUnixTimeMilliseconds()
                };
            }

            // 缓存也无数据，降级为 IP 地理定位（与 TrackingViewModel 一致）
            try
            {
                var ipGeo = await GetIpLocationAsync();
                if (ipGeo != null)
                {
                    return new
                    {
                        action = "REPORT_LOCATION",
                        request_id = requestId,
                        latitude = ipGeo.latitude,
                        longitude = ipGeo.longitude,
                        accuracy = 9999.0,
                        source = "ip_fallback",
                        timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                    };
                }
            }
            catch (Exception ex)
            {
                LogService.Error(ex, "IP fallback location also failed");
            }
        }

        return new { error = "Location unavailable", request_id = requestId };
    }

    private async Task<IpGeoResponse?> GetIpLocationAsync()
    {
        var client = _httpClientFactory.CreateClient("NanoStarServer");
        var url = $"{_appConfig.IpApiEndpoint}?source=commercial&key={_appConfig.IpApiKey}";
        var json = await client.GetStringAsync(url);
        return JsonSerializer.Deserialize<IpGeoResponse>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
    }
}