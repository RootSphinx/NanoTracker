using System.Text.Json;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Maui.Devices.Sensors;
using NanoStarControl.Interfaces;
using NanoStarControl.Messages;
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
            var request = new GeolocationRequest(GeolocationAccuracy.Best, TimeSpan.FromSeconds(8));
            var location = await Geolocation.Default.GetLocationAsync(request);

            if (location != null)
            {
                BroadcastLocation("gps", location.Latitude, location.Longitude, location.Accuracy ?? 0);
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
        }

        // GPS 失败 → 尝试系统缓存最后位置
        var lastKnown = await Geolocation.Default.GetLastKnownLocationAsync();
        if (lastKnown != null)
        {
            BroadcastLocation("cached", lastKnown.Latitude, lastKnown.Longitude, 9999.0);
            return new
            {
                action = "REPORT_LOCATION",
                request_id = requestId,
                latitude = lastKnown.Latitude,
                longitude = lastKnown.Longitude,
                accuracy = 9999.0,
                timestamp = lastKnown.Timestamp.ToUnixTimeMilliseconds()
            };
        }

        // 缓存也无 → IP 地理定位
        try
        {
            var ipGeo = await GetIpLocationAsync();
            if (ipGeo != null)
            {
                BroadcastLocation("ip_fallback", ipGeo.latitude, ipGeo.longitude, 9999.0);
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

        return new { error = "Location unavailable", request_id = requestId };
    }

    private static void BroadcastLocation(string source, double lat, double lng, double accuracy)
    {
        MainThread.BeginInvokeOnMainThread(() =>
            WeakReferenceMessenger.Default.Send(
                new DeviceLocationUpdatedMessage(source, lat, lng, accuracy)));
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