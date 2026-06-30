using System.Text.Json;
using CommunityToolkit.Mvvm.Messaging;
using NanoStarControl.Interfaces;
using NanoStarControl.Messages;
using NanoStarControl.Models;
using NanoStarControl.Services;

namespace NanoStarControl.Modules;

// 处理服务器下发的 SHOW_NOTIFICATION 指令
// 成功 → 系统通知 + 写库；失败 → 仅静默写库，不打扰用户
public class NotificationHandler : IActionHandler
{
    private readonly LocalNotificationService _notify;

    public NotificationHandler(LocalNotificationService notify)
    {
        _notify = notify;
    }

    public string ActionName => "SHOW_NOTIFICATION";

    public Task<object?> ExecuteAsync(string requestId, JsonElement requestData)
    {
        try
        {
            string title = "提醒";
            string body = string.Empty;
            string visitorIp = string.Empty;
            double distance = 0;
            var comment = string.Empty;
            bool isSuccess = false;
            double? visitorLat = null;
            double? visitorLng = null;
            double? deviceLat = null;
            double? deviceLng = null;
            string visitorAddress = string.Empty;
            string deviceAddress = string.Empty;

            if (requestData.TryGetProperty("title", out var titleElement))
                title = titleElement.GetString() ?? title;

            if (requestData.TryGetProperty("body", out var bodyElement))
                body = bodyElement.GetString() ?? body;

            if (requestData.TryGetProperty("visitor_ip", out var ipElement))
                visitorIp = ipElement.GetString() ?? visitorIp;

            if (requestData.TryGetProperty("distance", out var distElement) &&
                distElement.ValueKind == JsonValueKind.Number)
                distance = distElement.GetDouble();

            if (requestData.TryGetProperty("comment", out var commentElement))
                comment = commentElement.GetString() ?? string.Empty;

            if (requestData.TryGetProperty("is_success", out var successElement))
                isSuccess = successElement.ValueKind == JsonValueKind.True ||
                            (successElement.ValueKind == JsonValueKind.String &&
                             bool.TryParse(successElement.GetString(), out var b) && b);

            if (requestData.TryGetProperty("visitor_latitude", out var vLatElement) &&
                vLatElement.ValueKind == JsonValueKind.Number)
                visitorLat = vLatElement.GetDouble();

            if (requestData.TryGetProperty("visitor_longitude", out var vLngElement) &&
                vLngElement.ValueKind == JsonValueKind.Number)
                visitorLng = vLngElement.GetDouble();

            if (requestData.TryGetProperty("device_latitude", out var dLatElement) &&
                dLatElement.ValueKind == JsonValueKind.Number)
                deviceLat = dLatElement.GetDouble();

            if (requestData.TryGetProperty("device_longitude", out var dLngElement) &&
                dLngElement.ValueKind == JsonValueKind.Number)
                deviceLng = dLngElement.GetDouble();

            if (requestData.TryGetProperty("visitor_address", out var vAddrElement))
                visitorAddress = vAddrElement.GetString() ?? string.Empty;

            if (requestData.TryGetProperty("device_address", out var dAddrElement))
                deviceAddress = dAddrElement.GetString() ?? string.Empty;

            // 优先使用服务器下发的 timestamp，缺失时退回到本地时间
            long timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (requestData.TryGetProperty("timestamp", out var tsElement) &&
                tsElement.ValueKind == JsonValueKind.Number)
                timestamp = tsElement.GetInt64();

            var record = new VisitorRecord
            {
                RequestId = requestId,
                IpAddress = visitorIp,
                Distance = distance,
                Timestamp = timestamp,
                IsSuccess = isSuccess,
                Comment = comment,
                VisitorLatitude = visitorLat,
                VisitorLongitude = visitorLng,
                VisitorAddress = visitorAddress,
                DeviceLatitude = deviceLat,
                DeviceLongitude = deviceLng,
                DeviceAddress = deviceAddress
            };

            // 仅成功时弹出系统通知，失败静默写库
            if (isSuccess)
            {
                _notify.Show(title, body);
            }

            // 广播消息 → VisitorRecordSubscriber 写 SQLite → TrackingViewModel 刷新 UI
            WeakReferenceMessenger.Default.Send(new NewVisitorArrivedMessage(record));

            return Task.FromResult<object?>(new
            {
                action = "NOTIFICATION_ACK",
                request_id = requestId,
                status = "delivered",
                timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "NotificationHandler failed");
            return Task.FromResult<object?>(new
            {
                action = "NOTIFICATION_ACK",
                request_id = requestId,
                status = "error",
                error = ex.Message,
                timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
        }
    }
}
