using System.Text.Json;
using Microsoft.Maui.Devices.Sensors;
using NanoStarControl.Interfaces;

namespace NanoStarControl.Modules;

public class LocationHandler : IActionHandler
{
    public string ActionName => "GET_LOCATION";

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
            // 获取异常（如室内无 GPS），降级获取系统缓存最后位置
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
        }
        
        return new { error = "Location unavailable", request_id = requestId };
    }
}